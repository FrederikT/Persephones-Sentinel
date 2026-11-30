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
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Sentinel:Database:ConnectionString"] = $"Data Source={_dbPath}",
                        ["Sentinel:Database:ApplyMigrationsOnStartup"] = "true",
                        ["Sentinel:Security:AuthMode"] = "LocalTrusted"
                    });
                });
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

        // 2. List & filter by location and search
        var listResponse = await _client.GetFromJsonAsync<List<PlantSummaryDto>>(
            "/api/v1/plants?location=Wohnzimmer&search=Monstera", JsonOptions);
        Assert.NotNull(listResponse);
        Assert.Single(listResponse!);
        Assert.Equal(created.Id, listResponse[0].Id);

        // 3. Record manual watering without water amount (valid per PS-CA-002)
        var wateringResponse = await _client.PostAsJsonAsync(
            $"/api/v1/plants/{created.Id}/waterings",
            new RecordWateringRequest(OccurredAtUtc: null, WaterAmountMl: null, Notes: "Schnell gegossen"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, wateringResponse.StatusCode);

        // 4. Fetch detail and verify history & updated assessment
        var detail = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{created.Id}", JsonOptions);
        Assert.NotNull(detail);
        Assert.Single(detail!.CareEvents);
        Assert.NotNull(detail.Assessment.LastWateredAtUtc);
        Assert.Equal(MoistureStatus.Unknown, detail.Assessment.MoistureStatus);

        // 5. Archive plant -> hidden from default list, shown with includeArchived=true
        var archiveResponse = await _client.PostAsync($"/api/v1/plants/{created.Id}/archive", null);
        Assert.Equal(HttpStatusCode.OK, archiveResponse.StatusCode);

        var activeList = await _client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        Assert.Empty(activeList!);

        var allList = await _client.GetFromJsonAsync<List<PlantSummaryDto>>(
            "/api/v1/plants?includeArchived=true", JsonOptions);
        Assert.Single(allList!);
        Assert.True(allList![0].IsArchived);
        Assert.Equal(RecommendedActionType.None, allList[0].Assessment.RecommendedAction);

        // 6. Restore plant
        var restoreResponse = await _client.PostAsync($"/api/v1/plants/{created.Id}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restoreResponse.StatusCode);

        var restoredList = await _client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        Assert.Single(restoredList!);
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
