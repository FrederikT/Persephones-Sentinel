using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Domain.Enums;
using Xunit;

namespace PersephonesSentinel.Api.Tests;

public sealed class PlantsApiTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(
        Path.GetTempPath(),
        $"sentinel-api-test-{Guid.NewGuid():N}.db");

    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public Task InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("Sentinel:Database:ConnectionString", $"Data Source={_dbPath}");
                builder.UseSetting("Sentinel:Database:ApplyMigrationsOnStartup", "true");
                builder.UseSetting("Sentinel:Security:AuthMode", "LocalTrusted");
            });

        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();

        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _dbPath + suffix;
            if (File.Exists(path))
            {
                try { File.Delete(path); } catch { /* ignore temp cleanup lock on Windows */ }
            }
        }
    }

    [Fact]
    public async Task HealthAndOpenApiEndpoints_ReturnOk()
    {
        var health = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        var openApi = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
    }

    [Fact]
    public async Task PlantLifecycle_CreateFilterWaterArchiveRestore_WorksEndToEnd()
    {
        // 1. Create plant without sensor
        var createRequest = new CreatePlantRequest(
            Nickname: "Alfons",
            SpeciesName: "Monstera deliciosa",
            CommonName: "Fensterblatt",
            LocationName: "Wohnzimmer",
            SubstrateType: SubstrateType.AroidMix,
            SubstrateNotes: "Locker mit Pinienrinde",
            Notes: "Steht hell ohne direkte Mittagssonne");

        var createResponse = await _client.PostAsJsonAsync("/api/v1/plants", createRequest, JsonOptions);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("Alfons", created!.PrimaryLabel);
        Assert.Equal(MoistureStatus.Unknown, created.Assessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, created.Assessment.RecommendedAction);

        // 2. Create a second plant in another room and verify location filtering & /locations endpoint (PS-PL-005)
        var kitchenResp = await _client.PostAsJsonAsync("/api/v1/plants", new CreatePlantRequest(
            Nickname: "Basilikum",
            SpeciesName: "Ocimum basilicum",
            CommonName: "Basilikum",
            LocationName: "Küche",
            SubstrateType: SubstrateType.UniversalPottingMix,
            SubstrateNotes: null,
            Notes: null), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, kitchenResp.StatusCode);

        var listResponse = await _client.GetFromJsonAsync<List<PlantSummaryDto>>(
            "/api/v1/plants?location=Wohnzimmer&search=Monstera", JsonOptions);
        Assert.NotNull(listResponse);
        Assert.Single(listResponse!);
        Assert.Equal(created.Id, listResponse[0].Id);

        var locations = await _client.GetFromJsonAsync<List<string>>("/api/v1/plants/locations", JsonOptions);
        Assert.NotNull(locations);
        Assert.Contains("Wohnzimmer", locations!);
        Assert.Contains("Küche", locations!);

        // 3. Record manual watering without water amount (PS-CA-002) and a retroactive watering (PS-CA-008)
        var wateringResponse = await _client.PostAsJsonAsync(
            $"/api/v1/plants/{created.Id}/waterings",
            new RecordWateringRequest(OccurredAtUtc: null, WaterAmountMl: null, Notes: "Schnell gegossen"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, wateringResponse.StatusCode);

        var retroactiveDate = DateTimeOffset.UtcNow.AddDays(-4);
        var retroResp = await _client.PostAsJsonAsync(
            $"/api/v1/plants/{created.Id}/waterings",
            new RecordWateringRequest(OccurredAtUtc: retroactiveDate, WaterAmountMl: 200, Notes: "Rückwirkend"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, retroResp.StatusCode);

        var futureWateringResp = await _client.PostAsJsonAsync(
            $"/api/v1/plants/{created.Id}/waterings",
            new RecordWateringRequest(OccurredAtUtc: DateTimeOffset.UtcNow.AddHours(3), WaterAmountMl: 100, Notes: null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, futureWateringResp.StatusCode);

        // 4. Fetch detail and verify chronological descending history & updated assessment
        var detail = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{created.Id}", JsonOptions);
        Assert.NotNull(detail);
        Assert.Equal(2, detail!.CareEvents.Count);
        Assert.True(detail.CareEvents[0].OccurredAtUtc > detail.CareEvents[1].OccurredAtUtc);
        Assert.NotNull(detail.Assessment.LastWateredAtUtc);
        Assert.Equal(MoistureStatus.Unknown, detail.Assessment.MoistureStatus);

        // 5. Archive plant -> hidden from default list, history preserved on detail (PS-PL-007)
        var archiveResponse = await _client.PostAsync($"/api/v1/plants/{created.Id}/archive", null);
        Assert.Equal(HttpStatusCode.OK, archiveResponse.StatusCode);

        var archivedDetail = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{created.Id}", JsonOptions);
        Assert.True(archivedDetail!.IsArchived);
        Assert.Equal(2, archivedDetail.CareEvents.Count);

        var activeList = await _client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        Assert.Single(activeList!); // Only the kitchen plant remains active

        var allList = await _client.GetFromJsonAsync<List<PlantSummaryDto>>(
            "/api/v1/plants?includeArchived=true", JsonOptions);
        Assert.Equal(2, allList!.Count);
        var archivedSummary = allList.Single(p => p.Id == created.Id);
        Assert.True(archivedSummary.IsArchived);
        Assert.Equal(RecommendedActionType.None, archivedSummary.Assessment.RecommendedAction);

        // 6. Restore plant
        var restoreResponse = await _client.PostAsync($"/api/v1/plants/{created.Id}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restoreResponse.StatusCode);

        var restoredList = await _client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        Assert.Equal(2, restoredList!.Count);
    }

    [Fact]
    public async Task CreatePlant_InvalidPayload_ReturnsBadRequestProblemDetails()
    {
        var invalidRequest = new CreatePlantRequest(
            Nickname: null,
            SpeciesName: null,
            CommonName: null,
            LocationName: "Flur",
            SubstrateType: SubstrateType.Unknown,
            SubstrateNotes: null,
            Notes: null);

        var response = await _client.PostAsJsonAsync("/api/v1/plants", invalidRequest, JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        Assert.NotNull(problem);
        Assert.Equal(400, problem!.Status);
    }

    [Fact]
    public async Task GetPlant_UnknownId_ReturnsNotFoundProblemDetails()
    {
        var response = await _client.GetAsync($"/api/v1/plants/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
