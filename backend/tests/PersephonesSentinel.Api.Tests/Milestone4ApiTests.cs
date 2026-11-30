using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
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
    public async Task DefaultSensorlessConfig_DisablesIngest_WhileManualChecksWork()
    {
        await using var factory = CreateFactory(ingestEnabled: false);
        var client = factory.CreateClient();

        // 1) Ingest returns 503 when disabled by default
        var ingestPayload = new SensorIngestRequest(
            "1.0",
            "http-push",
            [new SensorIngestReadingItem("dev-1", DateTimeOffset.UtcNow.AddMinutes(-2), "soil_moisture", 500, "raw", "raw")]);
        var ingestResponse = await client.PostAsJsonAsync("/api/v1/sensors/readings", ingestPayload, JsonOptions);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ingestResponse.StatusCode);

        // 2) Orchid in bark + manual check works cleanly without any sensors (QS-01, QS-11)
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
    }

    [Fact]
    public async Task SensorIngest_EnforcesFailClosedAuthentication_AndProductionGuard()
    {
        var payload = new SensorIngestRequest(
            "1.0",
            "http-push",
            [new SensorIngestReadingItem("dev-auth", DateTimeOffset.UtcNow.AddMinutes(-1), "soil_moisture", 42, "%", "calibrated")]);

        // Case A: Enabled without API key -> fail-closed 503
        await using (var noKeyFactory = CreateFactory(ingestEnabled: true, ingestApiKey: null, allowUnauth: false))
        {
            var client = noKeyFactory.CreateClient();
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

        // Case C: Valid API key configured -> missing header=401, wrong header=403, right header=200
        await using (var authFactory = CreateFactory(ingestEnabled: true, ingestApiKey: ValidTestApiKey))
        {
            var client = authFactory.CreateClient();

            var missingRes = await client.PostAsJsonAsync("/api/v1/sensors/readings", payload, JsonOptions);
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
    public async Task SensorIngest_SupportsIdempotency_Conflicts_LateReadings_ComboSensors_AndCalibrationHistory()
    {
        await using var factory = CreateFactory(ingestEnabled: true, ingestApiKey: ValidTestApiKey, retentionDays: 30);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ValidTestApiKey);

        // 1) Create plant and two sensors
        var plant = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Monstera Test", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(plant);

        var sensorA = await (await client.PostAsJsonAsync(
            "/api/v1/sensors",
            new CreateSensorRequest("zigbee2mqtt", "0x00158d0000001001", "Sensor A", SensorKind.MultiSensor, 180),
            JsonOptions)).Content.ReadFromJsonAsync<SensorDetailDto>(JsonOptions);
        Assert.NotNull(sensorA);

        var sensorB = await (await client.PostAsJsonAsync(
            "/api/v1/sensors",
            new CreateSensorRequest("zigbee2mqtt", "0x00158d0000001002", "Sensor B", SensorKind.CapacitiveSoilMoisture, 180),
            JsonOptions)).Content.ReadFromJsonAsync<SensorDetailDto>(JsonOptions);
        Assert.NotNull(sensorB);

        var assignedAt = DateTimeOffset.UtcNow.AddHours(-4);
        var assignARes = await client.PostAsJsonAsync(
            $"/api/v1/sensors/{sensorA.Id}/assignments",
            new AssignSensorRequest(plant.Id, null, assignedAt, "Erstzuordnung"),
            JsonOptions);
        assignARes.EnsureSuccessStatusCode();

        var cal1Res = await client.PostAsJsonAsync(
            $"/api/v1/sensors/{sensorA.Id}/calibrations",
            new CreateSensorCalibrationRequest(SubstrateType.UniversalPottingMix, 850, 350, assignedAt, "V1"),
            JsonOptions);
        cal1Res.EnsureSuccessStatusCode();

        // 2) Ingest combo-sensor payload (soil_moisture + battery + ignored room-climate metrics + unknown sensor)
        var t1 = DateTimeOffset.UtcNow.AddMinutes(-20);
        var ingest1 = await (await client.PostAsJsonAsync(
            "/api/v1/sensors/readings",
            new SensorIngestRequest(
                "1.0",
                "zigbee2mqtt",
                [
                    new SensorIngestReadingItem("0x00158d0000001001", t1, "soil_moisture", 820, "raw", "raw", "valid", "online", "r-1"),
                    new SensorIngestReadingItem("0x00158d0000001001", t1, "battery", 95, "%", "physical", "valid", "online"),
                    new SensorIngestReadingItem("0x00158d0000001001", t1, "air_temperature", 21.5, "C", "physical"),
                    new SensorIngestReadingItem("0x00158d0000001001", t1, "relative_humidity", 54, "%", "physical"),
                    new SensorIngestReadingItem("0x00158d0000001001", t1, "illuminance", 350, "lx", "physical"),
                    new SensorIngestReadingItem("0x00158d0000001001", t1, "co2", 620, "ppm", "physical"),
                    new SensorIngestReadingItem("0xUNREGISTERED", t1, "soil_moisture", 500, "raw", "raw")
                ]),
            JsonOptions)).Content.ReadFromJsonAsync<SensorIngestResponseDto>(JsonOptions);

        Assert.NotNull(ingest1);
        Assert.Equal(2, ingest1.Accepted);
        Assert.Equal(4, ingest1.Ignored);
        Assert.Equal(1, ingest1.UnknownSensors);
        Assert.Equal(0, ingest1.Rejected);

        // Verify plant assessment now reflects calibrated Dry -> Water
        var plantAfterIngest = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plant.Id}", JsonOptions);
        Assert.NotNull(plantAfterIngest);
        Assert.Equal(MoistureDataSource.Sensor, plantAfterIngest.Assessment.MoistureDataSource);
        Assert.Equal(MoistureStatus.Dry, plantAfterIngest.Assessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.Water, plantAfterIngest.Assessment.RecommendedAction);

        // 3) Duplicate + Conflict + Late reading + Future reading
        var oldReadingTime = DateTimeOffset.UtcNow.AddDays(-60);
        var futureTime = DateTimeOffset.UtcNow.AddMinutes(15);
        var ingest2 = await (await client.PostAsJsonAsync(
            "/api/v1/sensors/readings",
            new SensorIngestRequest(
                "1.0",
                "zigbee2mqtt",
                [
                    // Exact duplicate of t1
                    new SensorIngestReadingItem("0x00158d0000001001", t1, "soil_moisture", 820, "raw", "raw"),
                    // Conflicting value at same t1
                    new SensorIngestReadingItem("0x00158d0000001001", t1, "soil_moisture", 400, "raw", "raw"),
                    // Late reading (60 days ago, very wet) -> accepted historically, does NOT overwrite current Dry status
                    new SensorIngestReadingItem("0x00158d0000001001", oldReadingTime, "soil_moisture", 360, "raw", "raw"),
                    // Future reading -> rejected
                    new SensorIngestReadingItem("0x00158d0000001001", futureTime, "soil_moisture", 500, "raw", "raw")
                ]),
            JsonOptions)).Content.ReadFromJsonAsync<SensorIngestResponseDto>(JsonOptions);

        Assert.NotNull(ingest2);
        Assert.Equal(1, ingest2.Duplicates);
        Assert.Equal(1, ingest2.Conflicts);
        Assert.Equal(1, ingest2.Accepted);
        Assert.Equal(1, ingest2.Rejected);

        // Confirm raw value at t1 was NOT overwritten by conflict, and plant is still Dry (not Wet from 60d old reading)
        var measurements = await client.GetFromJsonAsync<List<MeasurementDto>>($"/api/v1/sensors/{sensorA.Id}/measurements", JsonOptions);
        Assert.NotNull(measurements);
        var t1Moisture = measurements.Single(m => m.MetricType == "soil_moisture" && Math.Abs((m.ObservedAtUtc - t1).TotalSeconds) < 1);
        Assert.Equal(820, t1Moisture.RawValue);

        var plantAfterLate = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plant.Id}", JsonOptions);
        Assert.Equal(MoistureStatus.Dry, plantAfterLate!.Assessment.MoistureStatus);

        // 4) Retention pruning removes 60-day old reading while keeping latest t1 reading
        var pruneRes = await (await client.PostAsync("/api/v1/sensors/maintenance/prune", null))
            .Content.ReadFromJsonAsync<SensorPruneResultDto>(JsonOptions);
        Assert.NotNull(pruneRes);
        Assert.Equal(1, pruneRes.DeletedMeasurements);

        var measurementsAfterPrune = await client.GetFromJsonAsync<List<MeasurementDto>>($"/api/v1/sensors/{sensorA.Id}/measurements", JsonOptions);
        Assert.NotNull(measurementsAfterPrune);
        Assert.Equal(2, measurementsAfterPrune.Count); // latest soil_moisture + latest battery preserved

        // 5) Recalibrating Sensor A preserves raw values and versions calibrations; assigning Sensor B closes Sensor A assignment (QS-03)
        var cal2 = await (await client.PostAsJsonAsync(
            $"/api/v1/sensors/{sensorA.Id}/calibrations",
            new CreateSensorCalibrationRequest(SubstrateType.UniversalPottingMix, 900, 300, null, "V2"),
            JsonOptions)).Content.ReadFromJsonAsync<SensorDetailDto>(JsonOptions);
        Assert.NotNull(cal2);
        Assert.Equal(2, cal2.Calibrations.Count);
        Assert.Single(cal2.Calibrations, c => c.IsActive);

        var assignB = await (await client.PostAsJsonAsync(
            $"/api/v1/sensors/{sensorB.Id}/assignments",
            new AssignSensorRequest(plant.Id, null, null, "Sensortausch"),
            JsonOptions)).Content.ReadFromJsonAsync<SensorDetailDto>(JsonOptions);
        Assert.NotNull(assignB);
        Assert.NotNull(assignB.ActiveAssignment);

        var sensorAAfterSwap = await client.GetFromJsonAsync<SensorDetailDto>($"/api/v1/sensors/{sensorA.Id}", JsonOptions);
        Assert.NotNull(sensorAAfterSwap);
        Assert.Null(sensorAAfterSwap.ActiveAssignment);
        Assert.Single(sensorAAfterSwap.Assignments);
        Assert.NotNull(sensorAAfterSwap.Assignments[0].AssignedUntilUtc);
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
