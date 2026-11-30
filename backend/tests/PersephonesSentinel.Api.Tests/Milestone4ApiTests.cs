using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using PersephonesSentinel.Application.Containers;
using PersephonesSentinel.Application.ManualChecks;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Application.Sensors;
using PersephonesSentinel.Domain.Enums;
using Xunit;

namespace PersephonesSentinel.Api.Tests;

public sealed class Milestone4ApiTests : IDisposable
{
    private const string ValidTestApiKey = "test-sentinel-ingest-secret-key-2026";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly List<string> _tempDbPaths = [];

    private WebApplicationFactory<Program> CreateFactory(
        bool ingestEnabled = false,
        string? ingestApiKey = null,
        bool allowUnauth = false,
        string environment = "Development",
        int retentionDays = 365)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"sentinel-m4-test-{Guid.NewGuid():N}.db");
        _tempDbPaths.Add(dbPath);

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(environment);
                builder.UseSetting("Sentinel:Database:ConnectionString", $"Data Source={dbPath}");
                builder.UseSetting("Sentinel:Database:ApplyMigrationsOnStartup", "true");
                builder.UseSetting("Sentinel:Sensors:IngestEnabled", ingestEnabled.ToString());
                if (ingestApiKey is not null)
                {
                    builder.UseSetting("Sentinel:Sensors:IngestApiKey", ingestApiKey);
                }

                builder.UseSetting("Sentinel:Sensors:AllowUnauthenticatedIngest", allowUnauth.ToString());
                builder.UseSetting("Sentinel:Sensors:RetentionDays", retentionDays.ToString());
            });
    }

    public void Dispose()
    {
        foreach (var path in _tempDbPaths)
        {
            TryDelete(path);
            TryDelete($"{path}-wal");
            TryDelete($"{path}-shm");
        }
    }

    [Fact]
    public async Task DefaultSensorlessConfig_DisablesIngestBeforeModelBinding_WhileManualChecksWork()
    {
        await using var factory = CreateFactory(ingestEnabled: false);
        var client = factory.CreateClient();

        // Even with invalid JSON, disabled ingest returns 503 BEFORE model binding (ADR 0006)
        using var invalidContent = new StringContent("{not-json", Encoding.UTF8, "application/json");
        var ingestResponse = await client.PostAsync("/api/v1/sensors/readings", invalidContent);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ingestResponse.StatusCode);

        // Orchid in bark + manual check works cleanly without any sensors (QS-01, QS-11)
        var plantResponse = await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Orchidee Ost", "Phalaenopsis", "Orchidee", "Wohnzimmer", SubstrateType.OrchidBark, null, null),
            JsonOptions);
        plantResponse.EnsureSuccessStatusCode();
        var plant = await plantResponse.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(plant);

        var checkResponse = await client.PostAsJsonAsync(
            "/api/v1/manual-checks",
            new RecordManualCheckRequest(plant.Id, null, MoistureStatus.Dry, null, "Wurzeln silbrig-grau", "Vor dem Tauchen"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, checkResponse.StatusCode);

        var updatedPlant = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plant.Id}", JsonOptions);
        Assert.NotNull(updatedPlant);
        Assert.Equal(MoistureDataSource.ManualCheck, updatedPlant.Assessment.MoistureDataSource);
        Assert.Equal(MoistureStatus.Dry, updatedPlant.Assessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.Water, updatedPlant.Assessment.RecommendedAction);
        Assert.Single(updatedPlant.ManualChecks);

        // Also verify batch list endpoint GET /api/v1/plants reflects the manual check
        var list = await client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        Assert.NotNull(list);
        Assert.Equal(MoistureStatus.Dry, list.Single(p => p.Id == plant.Id).Assessment.MoistureStatus);
    }

    [Fact]
    public async Task SensorIngest_EnforcesFailClosedAuthentication_ShortKey_DevOptIn_AndPreBindingAuth()
    {
        var payload = new SensorIngestRequest(
            "1.0",
            "http-push",
            [new SensorIngestReadingItem("dev-auth", DateTimeOffset.UtcNow.AddMinutes(-1), "soil_moisture", 42, "%", "calibrated")]);

        // Case A: Enabled without API key or too-short key -> fail-closed 503
        await using (var shortKeyFactory = CreateFactory(ingestEnabled: true, ingestApiKey: "too-short", allowUnauth: false))
        {
            var client = shortKeyFactory.CreateClient();
            var res = await client.PostAsJsonAsync("/api/v1/sensors/readings", payload, JsonOptions);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        }

        // Case B: AllowUnauthenticatedIngest=true in Production is ignored (fail-closed 503)
        await using (var prodUnauthFactory = CreateFactory(ingestEnabled: true, ingestApiKey: null, allowUnauth: true, environment: "Production"))
        {
            var client = prodUnauthFactory.CreateClient();
            var res = await client.PostAsJsonAsync("/api/v1/sensors/readings", payload, JsonOptions);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        }

        // Case C: AllowUnauthenticatedIngest=true in Development explicitly allowed -> 200
        await using (var devUnauthFactory = CreateFactory(ingestEnabled: true, ingestApiKey: null, allowUnauth: true, environment: "Development"))
        {
            var client = devUnauthFactory.CreateClient();
            var res = await client.PostAsJsonAsync("/api/v1/sensors/readings", payload, JsonOptions);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        }

        // Case D: Valid API key configured -> missing header=401 (even on bad JSON!), wrong=403, valid=200
        await using (var authFactory = CreateFactory(ingestEnabled: true, ingestApiKey: ValidTestApiKey))
        {
            var client = authFactory.CreateClient();

            using var malformedContent = new StringContent("{bad-json", Encoding.UTF8, "application/json");
            var missingRes = await client.PostAsync("/api/v1/sensors/readings", malformedContent);
            Assert.Equal(HttpStatusCode.Unauthorized, missingRes.StatusCode);

            using var wrongReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/sensors/readings")
            {
                Content = JsonContent.Create(payload, options: JsonOptions)
            };
            wrongReq.Headers.Add("X-Api-Key", "wrong-secret-key-000000000000");
            var wrongRes = await client.SendAsync(wrongReq);
            Assert.Equal(HttpStatusCode.Forbidden, wrongRes.StatusCode);

            using var validReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/sensors/readings")
            {
                Content = JsonContent.Create(payload, options: JsonOptions)
            };
            validReq.Headers.Add("X-Api-Key", ValidTestApiKey);
            var validRes = await client.SendAsync(validReq);
            Assert.Equal(HttpStatusCode.OK, validRes.StatusCode);
        }
    }

    [Fact]
    public async Task SensorIngest_ValidatesContract_Idempotency_Conflicts_NullItems_AndComboSensors()
    {
        await using var factory = CreateFactory(ingestEnabled: true, ingestApiKey: ValidTestApiKey);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ValidTestApiKey);

        var sensor = await (await client.PostAsJsonAsync(
            "/api/v1/sensors",
            new CreateSensorRequest("zigbee2mqtt", "0x00158d0000001001", "Combo-Sensor", SensorKind.MultiSensor, 180),
            JsonOptions)).Content.ReadFromJsonAsync<SensorDetailDto>(JsonOptions);
        Assert.NotNull(sensor);

        var t1 = DateTimeOffset.UtcNow.AddMinutes(-20);

        // 1) Combo-sensor batch + within-batch duplicate + within-batch conflict + null item + oversized externalReadingId + omitted value/timestamp + out_of_range
        var rawJson = $$"""
        {
          "schemaVersion": "1.0",
          "sourceSystem": "zigbee2mqtt",
          "readings": [
            { "externalDeviceId": "0x00158d0000001001", "observedAtUtc": "{{t1:O}}", "metric": "soil_moisture", "value": 820, "unit": "raw", "valueKind": "raw", "quality": "valid", "availability": "online" },
            { "externalDeviceId": "0x00158d0000001001", "observedAtUtc": "{{t1:O}}", "metric": "soil_moisture", "value": 820, "unit": "raw", "valueKind": "raw" },
            { "externalDeviceId": "0x00158d0000001001", "observedAtUtc": "{{t1:O}}", "metric": "soil_moisture", "value": 400, "unit": "raw", "valueKind": "raw", "availability": "offline" },
            { "externalDeviceId": "0x00158d0000001001", "observedAtUtc": "{{t1:O}}", "metric": "battery", "value": 95, "unit": "%", "valueKind": "physical" },
            { "externalDeviceId": "0x00158d0000001001", "observedAtUtc": "{{t1:O}}", "metric": "air_temperature", "value": 21.5, "unit": "C", "valueKind": "physical" },
            { "externalDeviceId": "0x00158d0000001001", "observedAtUtc": "{{t1:O}}", "metric": "relative_humidity", "value": 54, "unit": "%", "valueKind": "physical" },
            { "externalDeviceId": "0x00158d0000001001", "observedAtUtc": "{{t1:O}}", "metric": "illuminance", "value": 350, "unit": "lx", "valueKind": "physical" },
            { "externalDeviceId": "0x00158d0000001001", "observedAtUtc": "{{t1:O}}", "metric": "co2", "value": 620, "unit": "ppm", "valueKind": "physical" },
            null,
            { "externalDeviceId": "0x00158d0000001001", "metric": "soil_moisture", "unit": "raw", "valueKind": "raw" },
            { "externalDeviceId": "0x00158d0000001001", "observedAtUtc": "{{t1.AddMinutes(1):O}}", "metric": "soil_moisture", "value": 500, "unit": "raw", "valueKind": "raw", "externalReadingId": "{{new string('x', 130)}}" },
            { "externalDeviceId": "0xUNREGISTERED", "observedAtUtc": "{{t1:O}}", "metric": "soil_moisture", "value": 500, "unit": "raw", "valueKind": "raw" }
          ]
        }
        """;

        using var content = new StringContent(rawJson, Encoding.UTF8, "application/json");
        var res = await client.PostAsync("/api/v1/sensors/readings", content);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<SensorIngestResponseDto>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal(2, body.Accepted);        // soil_moisture + battery
        Assert.Equal(1, body.Duplicates);      // exact dup
        Assert.Equal(1, body.Conflicts);       // 400 vs 820 (and must NOT flip sensor to offline!)
        Assert.Equal(4, body.Ignored);         // 4 room-climate metrics
        Assert.Equal(3, body.Rejected);        // null + missing value/timestamp + oversized externalReadingId
        Assert.Equal(1, body.UnknownSensors);  // 0xUNREGISTERED

        // Conflicting reading with availability=offline must NOT have flipped sensor availability to Offline
        var sensorDetail = await client.GetFromJsonAsync<SensorDetailDto>($"/api/v1/sensors/{sensor.Id}", JsonOptions);
        Assert.NotNull(sensorDetail);
        Assert.Equal(SensorAvailability.Online, sensorDetail.Availability);
        Assert.Equal(820, sensorDetail.LatestMoistureMeasurement?.RawValue);
    }

    [Fact]
    public async Task SharedContainer_InheritsContainerManualCheckAndSensor_WhilePreservingConflictWarning()
    {
        await using var factory = CreateFactory(ingestEnabled: true, ingestApiKey: ValidTestApiKey);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ValidTestApiKey);

        // Create shared container with two plants having conflicting moisture preferences (PS-PL-010, PS-RU-006)
        var container = await (await client.PostAsJsonAsync(
            "/api/v1/containers",
            new CreateContainerRequest("Wohnzimmer-Schale", "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<ContainerDto>(JsonOptions);
        Assert.NotNull(container);

        var plantDry = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Sukkulent", "Crassula", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, ContainerId: container.Id),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        var plantMoist = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Farn", "Nephrolepis", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, ContainerId: container.Id),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(plantDry);
        Assert.NotNull(plantMoist);

        await client.PutAsJsonAsync(
            $"/api/v1/plants/{plantDry.Id}/profile-override",
            new UpdatePlantProfileOverrideRequest(MoisturePreference.DryBetweenWaterings, null, null, null, GrowthPhase.ActiveGrowth, null),
            JsonOptions);
        await client.PutAsJsonAsync(
            $"/api/v1/plants/{plantMoist.Id}/profile-override",
            new UpdatePlantProfileOverrideRequest(MoisturePreference.ConsistentlyMoist, null, null, null, GrowthPhase.ActiveGrowth, null),
            JsonOptions);

        // Record container-level manual check -> both plants inherit status, yet conflict STILL forces CheckMoisture!
        var checkRes = await client.PostAsJsonAsync(
            "/api/v1/manual-checks",
            new RecordManualCheckRequest(null, container.Id, MoistureStatus.Dry, null, "Fingerprobe Schale", null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, checkRes.StatusCode);

        var detailDry = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantDry.Id}", JsonOptions);
        Assert.NotNull(detailDry);
        Assert.Equal(MoistureStatus.Dry, detailDry.Assessment.MoistureStatus);
        Assert.Equal(MoistureDataSource.ManualCheck, detailDry.Assessment.MoistureDataSource);
        Assert.True(detailDry.Assessment.ContainerConflict?.HasConflict);
        Assert.Equal(RecommendedActionType.CheckMoisture, detailDry.Assessment.RecommendedAction);

        // Assign calibrated sensor to container -> inherited by plants in GET /api/v1/plants and GET /api/v1/plants/{id}
        var sensor = await (await client.PostAsJsonAsync(
            "/api/v1/sensors",
            new CreateSensorRequest("http-push", "container-sensor-1", "Schalen-Sensor", SensorKind.CapacitiveSoilMoisture, 180),
            JsonOptions)).Content.ReadFromJsonAsync<SensorDetailDto>(JsonOptions);
        Assert.NotNull(sensor);

        (await client.PostAsJsonAsync(
            $"/api/v1/sensors/{sensor.Id}/assignments",
            new AssignSensorRequest(null, container.Id, DateTimeOffset.UtcNow.AddHours(-1), null),
            JsonOptions)).EnsureSuccessStatusCode();

        var detailWithSensor = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantMoist.Id}", JsonOptions);
        Assert.NotNull(detailWithSensor?.ActiveSensor);
        Assert.Equal(sensor.Id, detailWithSensor!.ActiveSensor!.Id);

        // Verify GET /api/v1/plants batch list also inherits container manual check, conflict, and container sensor
        var batchList = await client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        Assert.NotNull(batchList);
        var listedDry = batchList.Single(p => p.Id == plantDry.Id);
        Assert.Equal(MoistureStatus.Dry, listedDry.Assessment.MoistureStatus);
        Assert.True(listedDry.Assessment.ContainerConflict?.HasConflict);
        Assert.Equal("Schalen-Sensor", listedDry.Assessment.SensorDisplayName);
    }

    [Fact]
    public async Task CalibrationUiWorkflow_SensorSwap_AndRetentionKeepLatestInvariant_WorkEndToEnd()
    {
        await using var factory = CreateFactory(ingestEnabled: true, ingestApiKey: ValidTestApiKey, retentionDays: 30);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ValidTestApiKey);

        var plant = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Monstera Swap", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(plant);

        var sensorA = await (await client.PostAsJsonAsync(
            "/api/v1/sensors",
            new CreateSensorRequest("http-push", "swap-a", "Sensor A", SensorKind.CapacitiveSoilMoisture, 180),
            JsonOptions)).Content.ReadFromJsonAsync<SensorDetailDto>(JsonOptions);
        var sensorB = await (await client.PostAsJsonAsync(
            "/api/v1/sensors",
            new CreateSensorRequest("http-push", "swap-b", "Sensor B", SensorKind.CapacitiveSoilMoisture, 180),
            JsonOptions)).Content.ReadFromJsonAsync<SensorDetailDto>(JsonOptions);
        Assert.NotNull(sensorA);
        Assert.NotNull(sensorB);

        (await client.PostAsJsonAsync(
            $"/api/v1/sensors/{sensorA.Id}/assignments",
            new AssignSensorRequest(plant.Id, null, DateTimeOffset.UtcNow.AddHours(-2), null),
            JsonOptions)).EnsureSuccessStatusCode();

        // 1) Ingest raw reading FIRST, THEN calibrate via UI (validFromUtc: null) -> must immediately evaluate!
        var tRecent = DateTimeOffset.UtcNow.AddMinutes(-10);
        (await client.PostAsJsonAsync(
            "/api/v1/sensors/readings",
            new SensorIngestRequest("1.0", "http-push", [
                new SensorIngestReadingItem("swap-a", tRecent, "soil_moisture", 820, "raw", "raw")
            ]),
            JsonOptions)).EnsureSuccessStatusCode();

        (await client.PostAsJsonAsync(
            $"/api/v1/sensors/{sensorA.Id}/calibrations",
            new CreateSensorCalibrationRequest(SubstrateType.UniversalPottingMix, 850, 350, null, "UI-Kalibrierung"),
            JsonOptions)).EnsureSuccessStatusCode();

        var afterCal = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plant.Id}", JsonOptions);
        Assert.Equal(MoistureStatus.Dry, afterCal!.Assessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.Water, afterCal.Assessment.RecommendedAction);

        // Confirm raw value is preserved untouched after recalibration
        var measurements = await client.GetFromJsonAsync<List<MeasurementDto>>($"/api/v1/sensors/{sensorA.Id}/measurements", JsonOptions);
        Assert.Equal(820, measurements!.Single().RawValue);

        // 2) Swap to Sensor B -> Plant switches immediately to Sensor B (NoData / CheckMoisture) and Sensor A assignment closes (QS-03)
        (await client.PostAsJsonAsync(
            $"/api/v1/sensors/{sensorB.Id}/assignments",
            new AssignSensorRequest(plant.Id, null, null, "Sensortausch"),
            JsonOptions)).EnsureSuccessStatusCode();

        var afterSwap = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plant.Id}", JsonOptions);
        Assert.Equal("Sensor B", afterSwap!.Assessment.SensorDisplayName);
        Assert.Equal(SensorFreshness.NoData, afterSwap.Assessment.SensorFreshness);
        Assert.Equal(MoistureStatus.Unknown, afterSwap.Assessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, afterSwap.Assessment.RecommendedAction);

        var sensorADetail = await client.GetFromJsonAsync<SensorDetailDto>($"/api/v1/sensors/{sensorA.Id}", JsonOptions);
        Assert.Null(sensorADetail!.ActiveAssignment);
        Assert.NotNull(sensorADetail.Assignments.Single().AssignedUntilUtc);

        // 3) Retention keepLatestIds invariant: Sensor B has two readings BOTH older than 30d (60d and 45d) -> 60d deleted, 45d preserved!
        (await client.PostAsJsonAsync(
            "/api/v1/sensors/readings",
            new SensorIngestRequest("1.0", "http-push", [
                new SensorIngestReadingItem("swap-b", DateTimeOffset.UtcNow.AddDays(-60), "soil_moisture", 700, "raw", "raw"),
                new SensorIngestReadingItem("swap-b", DateTimeOffset.UtcNow.AddDays(-45), "soil_moisture", 650, "raw", "raw")
            ]),
            JsonOptions)).EnsureSuccessStatusCode();

        var prune = await (await client.PostAsync("/api/v1/sensors/maintenance/prune", null))
            .Content.ReadFromJsonAsync<SensorPruneResultDto>(JsonOptions);
        Assert.NotNull(prune);
        Assert.Equal(1, prune.DeletedMeasurements);

        var sensorBMeasurements = await client.GetFromJsonAsync<List<MeasurementDto>>($"/api/v1/sensors/{sensorB.Id}/measurements", JsonOptions);
        Assert.Single(sensorBMeasurements!);
        Assert.Equal(650, sensorBMeasurements![0].RawValue);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore cleanup lock on temp files.
        }
    }
}
