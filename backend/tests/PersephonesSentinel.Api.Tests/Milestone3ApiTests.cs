using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using PersephonesSentinel.Application.Care;
using PersephonesSentinel.Application.Fertilizers;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Domain.Enums;
using Xunit;

namespace PersephonesSentinel.Api.Tests;

public sealed class Milestone3ApiTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(
        Path.GetTempPath(),
        $"sentinel-m3-test-{Guid.NewGuid():N}.db");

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
                try { File.Delete(path); } catch { /* ignore temp cleanup lock */ }
            }
        }
    }

    [Fact]
    public async Task FertilizerLibrary_AndExtendedCareEvents_EditCancelAndRepottingWork_PS_CA_003_To_009_013()
    {
        // 1. Create, list, get, and update fertilizer (PS-CA-004, PS-CA-005)
        var fertResp = await _client.PostAsJsonAsync("/api/v1/fertilizers", new CreateFertilizerRequest(
            Name: "Bio-Grünpflanzendünger",
            Type: FertilizerType.Liquid,
            NpkRatio: "6-3-5",
            EffectDurationDays: 14,
            DosageGuidance: "5 ml pro Liter",
            Notes: "Gut schütteln"), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, fertResp.StatusCode);
        var fert = await fertResp.Content.ReadFromJsonAsync<FertilizerDto>(JsonOptions);

        var fertList = await _client.GetFromJsonAsync<List<FertilizerDto>>("/api/v1/fertilizers", JsonOptions);
        Assert.Contains(fertList!, f => f.Id == fert!.Id);

        var fertUpdateResp = await _client.PutAsJsonAsync($"/api/v1/fertilizers/{fert!.Id}", new UpdateFertilizerRequest(
            Name: "Bio-Grünpflanzendünger",
            Type: FertilizerType.Liquid,
            NpkRatio: "6-3-5",
            EffectDurationDays: 14,
            DosageGuidance: "5 ml auf 1 L Wasser",
            Notes: "Aktualisiert"), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, fertUpdateResp.StatusCode);

        var missingFertResp = await _client.GetAsync($"/api/v1/fertilizers/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missingFertResp.StatusCode);

        var plantResp = await _client.PostAsJsonAsync("/api/v1/plants", new CreatePlantRequest(
            Nickname: "Calathea",
            SpeciesName: "Calathea orbifolia",
            CommonName: "Korbmarante",
            LocationName: "Wohnzimmer",
            SubstrateType: SubstrateType.UniversalPottingMix,
            SubstrateNotes: null,
            Notes: null), JsonOptions);
        var plant = await plantResp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);

        // 2. Record fertilizing without dosage (valid per PS-CA-006 / PS-RU-008)
        var fertEventResp = await _client.PostAsJsonAsync(
            $"/api/v1/plants/{plant!.Id}/care-events",
            new CreateCareEventRequest(
                EventType: CareEventType.Fertilizing,
                FertilizerId: fert!.Id,
                DosageText: null,
                Notes: "Schwach gedüngt"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, fertEventResp.StatusCode);
        var fertEvent = await fertEventResp.Content.ReadFromJsonAsync<CareEventDto>(JsonOptions);
        Assert.Equal("Bio-Grünpflanzendünger", fertEvent!.FertilizerName);
        Assert.Null(fertEvent.DosageText);

        // 3. Edit/correct care event (PS-CA-008, PS-CA-013)
        var editResp = await _client.PutAsJsonAsync(
            $"/api/v1/care-events/{fertEvent.Id}",
            new UpdateCareEventRequest(
                OccurredAtUtc: DateTimeOffset.UtcNow.AddDays(-1),
                FertilizerId: fert.Id,
                DosageText: "halbe Dosierung",
                Notes: "Korrigierte Dosierung"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);
        var edited = await editResp.Content.ReadFromJsonAsync<CareEventDto>(JsonOptions);
        Assert.Equal("halbe Dosierung", edited!.DosageText);
        Assert.NotNull(edited.UpdatedAtUtc);

        // Verify active fertilizer effect duration is propagated via EF Core Include before repotting
        var detailAfterFert = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plant.Id}", JsonOptions);
        Assert.Contains("Aktive Düngerwirkung", detailAfterFert!.Assessment.FertilizingStatusNote);

        // Record Pruning and custom Note events (PS-CA-007)
        var pruneResp = await _client.PostAsJsonAsync(
            $"/api/v1/plants/{plant.Id}/care-events",
            new CreateCareEventRequest(EventType: CareEventType.Pruning, Notes: "Trockene Spitzen entfernt"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, pruneResp.StatusCode);

        var noteResp = await _client.PostAsJsonAsync(
            $"/api/v1/plants/{plant.Id}/care-events",
            new CreateCareEventRequest(EventType: CareEventType.Note, CustomEventLabel: "Blätter abgeduscht", Notes: "Lauwarm"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, noteResp.StatusCode);

        // 4. Record repotting with pre-fertilized substrate (PS-CA-007, PS-CA-009)
        var repotResp = await _client.PostAsJsonAsync(
            $"/api/v1/plants/{plant.Id}/care-events",
            new CreateCareEventRequest(
                EventType: CareEventType.Repotting,
                RepottingPreFertilized: true,
                PreFertilizedDurationWeeks: 4,
                NewSubstrateType: SubstrateType.AroidMix,
                Notes: "Größerer Topf"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, repotResp.StatusCode);

        var detailAfterRepot = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plant.Id}", JsonOptions);
        Assert.Equal(SubstrateType.AroidMix, detailAfterRepot!.SubstrateType);
        Assert.Contains("vorgedüngtes Substrat", detailAfterRepot.Assessment.FertilizingStatusNote);

        // 5. Cancel the fertilizing event non-destructively (PS-CA-013)
        var cancelResp = await _client.PostAsJsonAsync(
            $"/api/v1/care-events/{fertEvent.Id}/cancel",
            new CancelCareEventRequest("Fehleintrag"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

        var detailAfterCancel = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plant.Id}", JsonOptions);
        Assert.Null(detailAfterCancel!.Assessment.LastFertilizedAtUtc);
        Assert.Contains(detailAfterCancel.CareEvents, e => e.Id == fertEvent.Id && e.IsCancelled);

        // Editing a cancelled event must be rejected with 400
        var editCancelledResp = await _client.PutAsJsonAsync(
            $"/api/v1/care-events/{fertEvent.Id}",
            new UpdateCareEventRequest(OccurredAtUtc: DateTimeOffset.UtcNow, Notes: "Sollte scheitern"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, editCancelledResp.StatusCode);

        // Missing OccurredAtUtc (default 0001-01-01) must be rejected with 400
        var repotEvent = detailAfterCancel.CareEvents.First(e => e.EventType == CareEventType.Repotting);
        var defaultDateResp = await _client.PutAsync(
            $"/api/v1/care-events/{repotEvent.Id}",
            new StringContent("""{"notes":"ohne Datum"}""", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, defaultDateResp.StatusCode);

        // Cancel with empty body succeeds (EmptyBodyBehavior.Allow) and syncs Plant.SubstrateType
        var emptyCancelResp = await _client.PostAsync($"/api/v1/care-events/{repotEvent.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, emptyCancelResp.StatusCode);
    }

    [Fact]
    public async Task BulkWatering_ThreeSelectedPlantsWithIndividualAmounts_FourthUntouched_QS_04()
    {
        var p1 = await CreatePlantAsync("Pflanze 1", "Wohnzimmer");
        var p2 = await CreatePlantAsync("Pflanze 2", "Wohnzimmer");
        var p3 = await CreatePlantAsync("Pflanze 3", "Wohnzimmer");
        var p4 = await CreatePlantAsync("Pflanze 4", "Schlafzimmer");

        var bulkResp = await _client.PostAsJsonAsync(
            "/api/v1/care-events/bulk",
            new BulkCareEventsRequest(
                EventType: CareEventType.Watering,
                OccurredAtUtc: null,
                DefaultFertilizerId: null,
                DefaultDosageText: null,
                DefaultNotes: "Sammelgießen Wohnzimmer",
                Items:
                [
                    new BulkCareEventItemRequest(p1.Id, WaterAmountMl: 150),
                    new BulkCareEventItemRequest(p2.Id, WaterAmountMl: 300),
                    new BulkCareEventItemRequest(p3.Id, WaterAmountMl: null, Notes: "Nur leicht angegossen")
                ]),
            JsonOptions);

        Assert.Equal(HttpStatusCode.Created, bulkResp.StatusCode);
        var result = await bulkResp.Content.ReadFromJsonAsync<BulkCareEventsResult>(JsonOptions);
        Assert.Equal(3, result!.CreatedCount);

        var d1 = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{p1.Id}", JsonOptions);
        var d2 = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{p2.Id}", JsonOptions);
        var d3 = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{p3.Id}", JsonOptions);
        var d4 = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{p4.Id}", JsonOptions);

        Assert.Equal(150, d1!.CareEvents[0].WaterAmountMl);
        Assert.Equal(300, d2!.CareEvents[0].WaterAmountMl);
        Assert.Null(d3!.CareEvents[0].WaterAmountMl);
        Assert.Equal("Nur leicht angegossen", d3.CareEvents[0].Notes);
        Assert.Empty(d4!.CareEvents); // 4th plant untouched!

        // Duplicate plant ID in bulk request must be rejected with 400
        var dupResp = await _client.PostAsJsonAsync(
            "/api/v1/care-events/bulk",
            new BulkCareEventsRequest(
                CareEventType.Watering, null, null, null, null,
                [new BulkCareEventItemRequest(p1.Id), new BulkCareEventItemRequest(p1.Id)]),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, dupResp.StatusCode);

        // Empty bulk items rejected with 400
        var emptyBulkResp = await _client.PostAsJsonAsync(
            "/api/v1/care-events/bulk",
            new BulkCareEventsRequest(CareEventType.Watering, null, null, null, null, []),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, emptyBulkResp.StatusCode);

        // Unsupported bulk EventType (e.g. ManualCheck before M4) rejected with 400
        var unsupportedBulkResp = await _client.PostAsJsonAsync(
            "/api/v1/care-events/bulk",
            new BulkCareEventsRequest(CareEventType.ManualCheck, null, null, null, null, [new BulkCareEventItemRequest(p1.Id)]),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, unsupportedBulkResp.StatusCode);
    }

    [Fact]
    public async Task BulkFertilizing_SupportsDefaultsAndIndividualDeviations_AndIsAtomicOnError_PS_CA_006_012()
    {
        var fertResp = await _client.PostAsJsonAsync("/api/v1/fertilizers", new CreateFertilizerRequest(
            "Orchideendünger", FertilizerType.Liquid, "4-4-6", 14, null, null), JsonOptions);
        var fert = await fertResp.Content.ReadFromJsonAsync<FertilizerDto>(JsonOptions);

        var p1 = await CreatePlantAsync("Orchidee 1", "Fensterbank");
        var p2 = await CreatePlantAsync("Orchidee 2", "Fensterbank");

        // Atomicity: 2nd item has unknown plant ID -> 404, 1st plant must remain untouched (0 events)
        var failingBulk = await _client.PostAsJsonAsync(
            "/api/v1/care-events/bulk",
            new BulkCareEventsRequest(
                CareEventType.Fertilizing,
                null,
                fert!.Id,
                "halbe Dosierung",
                null,
                [
                    new BulkCareEventItemRequest(p1.Id),
                    new BulkCareEventItemRequest(Guid.NewGuid())
                ]),
            JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, failingBulk.StatusCode);

        var p1AfterFail = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{p1.Id}", JsonOptions);
        Assert.Empty(p1AfterFail!.CareEvents);

        // Successful bulk fertilizing with default + individual dosage override (PS-CA-012)
        var bulkFert = await _client.PostAsJsonAsync(
            "/api/v1/care-events/bulk",
            new BulkCareEventsRequest(
                CareEventType.Fertilizing,
                null,
                fert.Id,
                "halbe Dosierung",
                "Sammeldüngung",
                [
                    new BulkCareEventItemRequest(p1.Id),
                    new BulkCareEventItemRequest(p2.Id, DosageText: "viertel Dosierung")
                ]),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, bulkFert.StatusCode);

        var d1 = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{p1.Id}", JsonOptions);
        var d2 = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{p2.Id}", JsonOptions);
        Assert.Equal("halbe Dosierung", d1!.CareEvents[0].DosageText);
        Assert.Equal("viertel Dosierung", d2!.CareEvents[0].DosageText);
        Assert.Equal("Orchideendünger", d2.CareEvents[0].FertilizerName);
    }

    private async Task<PlantDetailDto> CreatePlantAsync(string nickname, string location)
    {
        var resp = await _client.PostAsJsonAsync("/api/v1/plants", new CreatePlantRequest(
            Nickname: nickname,
            SpeciesName: null,
            CommonName: null,
            LocationName: location,
            SubstrateType: SubstrateType.UniversalPottingMix,
            SubstrateNotes: null,
            Notes: null), JsonOptions);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions))!;
    }
}
