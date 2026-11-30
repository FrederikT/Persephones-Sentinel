using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using PersephonesSentinel.Application.Containers;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Application.Species;
using PersephonesSentinel.Domain.Enums;
using Xunit;

namespace PersephonesSentinel.Api.Tests;

public sealed class Milestone2ApiTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(
        Path.GetTempPath(),
        $"sentinel-m2-test-{Guid.NewGuid():N}.db");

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
    public async Task SpeciesCatalog_SearchByGermanAndBotanicalName_AndImport_PS_PL_003_PS_PF_001_PS_PF_003()
    {
        // Search by German common name
        var byGerman = await _client.GetFromJsonAsync<List<SpeciesProfileDto>>(
            "/api/v1/species-profiles?q=Fensterblatt", JsonOptions);
        Assert.NotNull(byGerman);
        Assert.Contains(byGerman!, p => p.BotanicalName == "Monstera deliciosa" && p.DataSource == "local-curated");

        // Search by botanical name (Orchid -> QS-01)
        var byBotanical = await _client.GetFromJsonAsync<List<SpeciesProfileDto>>(
            "/api/v1/species-profiles?q=Phalaenopsis", JsonOptions);
        Assert.NotNull(byBotanical);
        Assert.Single(byBotanical!);
        Assert.Contains("Wurzel", byBotanical![0].RecommendedCheckMethod);

        // Import new species profile
        var importRequest = new ImportSpeciesProfilesRequest([
            new ImportSpeciesProfileItem(
                BotanicalName: "Calathea orbifolia",
                CommonNameDe: "Korbmarante",
                MoisturePreference: MoisturePreference.ConsistentlyMoist,
                RecommendedCheckIntervalDays: 4,
                RecommendedCheckMethod: "Substratoberfläche regelmäßig auf leichte Restfeuchte prüfen.",
                PreferredSubstrateType: SubstrateType.AroidMix,
                FertilizingGuidance: "In der Wachstumsphase schwach dosiert düngen.",
                SeasonalGrowthNotes: null,
                DataSource: "custom-json-import",
                SourceUpdatedAtUtc: DateTimeOffset.UtcNow,
                UncertaintyNotes: "Empfindlich gegenüber kalkhaltigem Wasser.")
        ]);

        var importResponse = await _client.PostAsJsonAsync("/api/v1/species-profiles/import", importRequest, JsonOptions);
        Assert.Equal(HttpStatusCode.OK, importResponse.StatusCode);

        var result = await importResponse.Content.ReadFromJsonAsync<ImportSpeciesProfilesResult>(JsonOptions);
        Assert.NotNull(result);
        Assert.Equal(1, result!.CreatedCount);
        Assert.Equal(0, result.UpdatedCount);
    }

    [Fact]
    public async Task TwoMonsterasWithSharedProfile_OverrideIsolatesPlantAAndSurvivesCatalogUpdate_QS_02()
    {
        var profiles = await _client.GetFromJsonAsync<List<SpeciesProfileDto>>(
            "/api/v1/species-profiles?q=Monstera", JsonOptions);
        var monsteraId = profiles![0].Id;

        var plantAResp = await _client.PostAsJsonAsync("/api/v1/plants", new CreatePlantRequest(
            Nickname: "Monstera A",
            SpeciesName: null,
            CommonName: null,
            LocationName: "Wohnzimmer",
            SubstrateType: SubstrateType.AroidMix,
            SubstrateNotes: null,
            Notes: null,
            SpeciesProfileId: monsteraId), JsonOptions);
        var plantA = await plantAResp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);

        var plantBResp = await _client.PostAsJsonAsync("/api/v1/plants", new CreatePlantRequest(
            Nickname: "Monstera B",
            SpeciesName: null,
            CommonName: null,
            LocationName: "Schlafzimmer",
            SubstrateType: SubstrateType.UniversalPottingMix,
            SubstrateNotes: null,
            Notes: null,
            SpeciesProfileId: monsteraId), JsonOptions);
        var plantB = await plantBResp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);

        // Override Plant A check interval to 9 days
        var overrideResp = await _client.PutAsJsonAsync(
            $"/api/v1/plants/{plantA!.Id}/profile-override",
            new UpdatePlantProfileOverrideRequest(
                MoisturePreferenceOverride: MoisturePreference.DryBetweenWaterings,
                CheckIntervalDaysOverride: 9,
                CheckMethodOverride: null,
                FertilizingGuidanceOverride: null,
                GrowthPhaseOverride: GrowthPhase.ActiveGrowth,
                CustomNotes: "Kühler Standort"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, overrideResp.StatusCode);

        var updatedA = await overrideResp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        var reloadedB = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantB!.Id}", JsonOptions);

        Assert.Equal(9, updatedA!.Assessment.EffectiveProfile.CheckIntervalDays);
        Assert.True(updatedA.Assessment.EffectiveProfile.IsCheckIntervalOverridden);

        // Plant B remains unaffected
        Assert.Equal(5, reloadedB!.Assessment.EffectiveProfile.CheckIntervalDays);
        Assert.False(reloadedB.Assessment.EffectiveProfile.IsCheckIntervalOverridden);

        // Re-import catalog update for Monstera deliciosa -> Plant A keeps override, Plant B gets new catalog value (PS-PF-009)
        var reimportResp = await _client.PostAsJsonAsync(
            "/api/v1/species-profiles/import",
            new ImportSpeciesProfilesRequest([
                new ImportSpeciesProfileItem(
                    BotanicalName: "monstera deliciosa",
                    CommonNameDe: "Fensterblatt",
                    MoisturePreference: MoisturePreference.LightlyMoist,
                    RecommendedCheckIntervalDays: 6,
                    RecommendedCheckMethod: "Aktualisierte Fingerprobe",
                    PreferredSubstrateType: SubstrateType.AroidMix,
                    FertilizingGuidance: "Aktualisierter Düngehinweis",
                    SeasonalGrowthNotes: "Frühjahr bis Herbst",
                    DataSource: null,
                    SourceUpdatedAtUtc: DateTimeOffset.UtcNow,
                    UncertaintyNotes: null)
            ]),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, reimportResp.StatusCode);
        var reimportResult = await reimportResp.Content.ReadFromJsonAsync<ImportSpeciesProfilesResult>(JsonOptions);
        Assert.Equal(0, reimportResult!.CreatedCount);
        Assert.Equal(1, reimportResult.UpdatedCount);
        Assert.Equal("external-import", reimportResult.Profiles[0].DataSource);

        var afterReimportA = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantA.Id}", JsonOptions);
        var afterReimportB = await _client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantB.Id}", JsonOptions);
        Assert.Equal(9, afterReimportA!.Assessment.EffectiveProfile.CheckIntervalDays);
        Assert.Equal(MoisturePreference.DryBetweenWaterings, afterReimportA.Assessment.EffectiveProfile.MoisturePreference);
        Assert.Equal(6, afterReimportB!.Assessment.EffectiveProfile.CheckIntervalDays);

        // Update existing override and reset CheckIntervalDaysOverride to null -> falls back to catalog value (6)
        var resetOverrideResp = await _client.PutAsJsonAsync(
            $"/api/v1/plants/{plantA.Id}/profile-override",
            new UpdatePlantProfileOverrideRequest(
                MoisturePreferenceOverride: MoisturePreference.DryBetweenWaterings,
                CheckIntervalDaysOverride: null,
                CheckMethodOverride: null,
                FertilizingGuidanceOverride: null,
                GrowthPhaseOverride: GrowthPhase.ActiveGrowth,
                CustomNotes: "Intervall zurückgesetzt"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, resetOverrideResp.StatusCode);
        var resetA = await resetOverrideResp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.Equal(6, resetA!.Assessment.EffectiveProfile.CheckIntervalDays);
        Assert.False(resetA.Assessment.EffectiveProfile.IsCheckIntervalOverridden);

        // Update location of Plant A -> LocationHistory records change (PS-PL-006)
        var moveResp = await _client.PutAsJsonAsync(
            $"/api/v1/plants/{plantA.Id}",
            new UpdatePlantRequest(
                "Monstera A",
                "Monstera deliciosa",
                "Fensterblatt",
                "Wintergarten",
                SubstrateType.AroidMix,
                null,
                null,
                monsteraId,
                null),
            JsonOptions);
        var movedA = await moveResp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.Equal(2, movedA!.LocationHistory.Count);
        Assert.Equal("Wohnzimmer", movedA.LocationHistory[0].PreviousLocationName);
        Assert.Equal("Wintergarten", movedA.LocationHistory[0].NewLocationName);
    }

    [Fact]
    public async Task SharedContainer_ConflictingPreferencesFlaggedAndSubstrateShared_QS_07_PS_PL_010()
    {
        var yuccaProfiles = await _client.GetFromJsonAsync<List<SpeciesProfileDto>>(
            "/api/v1/species-profiles?q=Yucca", JsonOptions);
        var einblattProfiles = await _client.GetFromJsonAsync<List<SpeciesProfileDto>>(
            "/api/v1/species-profiles?q=Einblatt", JsonOptions);

        var containerResp = await _client.PostAsJsonAsync("/api/v1/containers", new CreateContainerRequest(
            Name: "Großer Keramik-Kübel",
            LocationName: "Wohnzimmer",
            SubstrateType: SubstrateType.MineralSubstrate,
            SubstrateNotes: "Bims + Lava",
            Notes: "Gemeinsamer Pflanztrog"), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, containerResp.StatusCode);
        var container = await containerResp.Content.ReadFromJsonAsync<ContainerDto>(JsonOptions);

        var yuccaResp = await _client.PostAsJsonAsync("/api/v1/plants", new CreatePlantRequest(
            Nickname: "Yucca im Trog",
            SpeciesName: null,
            CommonName: null,
            LocationName: "Wohnzimmer",
            SubstrateType: SubstrateType.Unknown,
            SubstrateNotes: null,
            Notes: null,
            SpeciesProfileId: yuccaProfiles![0].Id,
            ContainerId: container!.Id), JsonOptions);
        var yucca = await yuccaResp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);

        var einblattResp = await _client.PostAsJsonAsync("/api/v1/plants", new CreatePlantRequest(
            Nickname: "Einblatt im Trog",
            SpeciesName: null,
            CommonName: null,
            LocationName: "Wohnzimmer",
            SubstrateType: SubstrateType.Unknown,
            SubstrateNotes: null,
            Notes: null,
            SpeciesProfileId: einblattProfiles![0].Id,
            ContainerId: container.Id), JsonOptions);
        var einblatt = await einblattResp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);

        // Shared container substrate applies to both plants (PS-PL-010)
        Assert.Equal(SubstrateType.MineralSubstrate, yucca!.EffectiveSubstrateType);
        Assert.Equal(SubstrateType.MineralSubstrate, einblatt!.EffectiveSubstrateType);

        // Conflict is flagged on both the container and the plants (PS-PL-011 / QS-07)
        Assert.True(einblatt.Assessment.ContainerConflict?.HasConflict);
        Assert.Equal("Gefäßkonflikt", einblatt.Assessment.DataBasisLabel);

        var reloadedContainer = await _client.GetFromJsonAsync<ContainerDto>(
            $"/api/v1/containers/{container.Id}", JsonOptions);
        Assert.True(reloadedContainer!.Conflict.HasConflict);
        Assert.Equal(2, reloadedContainer.Plants.Count);

        // Update container substrate -> propagates to member plants and GET /api/v1/plants returns conflict
        var updateContainerResp = await _client.PutAsJsonAsync(
            $"/api/v1/containers/{container.Id}",
            new UpdateContainerRequest("Großer Keramik-Kübel", "Wohnzimmer", SubstrateType.OrchidBark, "Umgetopft", null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, updateContainerResp.StatusCode);

        var plantList = await _client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        var einblattSummary = plantList!.Single(p => p.Id == einblatt.Id);
        Assert.Equal(SubstrateType.OrchidBark, einblattSummary.EffectiveSubstrateType);
        Assert.Equal(SensorSuitability.NotRecommended, einblattSummary.Assessment.SubstrateSensorSuitability);
        Assert.True(einblattSummary.Assessment.ContainerConflict?.HasConflict);
    }

    [Fact]
    public async Task SensorlessOrchidInBark_UsesSpeciesCheckMethodAndUnknownMoisture_QS_01()
    {
        var orchidProfiles = await _client.GetFromJsonAsync<List<SpeciesProfileDto>>(
            "/api/v1/species-profiles?q=Phalaenopsis", JsonOptions);
        var orchidProfileId = orchidProfiles![0].Id;

        var createResp = await _client.PostAsJsonAsync("/api/v1/plants", new CreatePlantRequest(
            Nickname: "Orchi",
            SpeciesName: null,
            CommonName: null,
            LocationName: "Fensterbank",
            SubstrateType: SubstrateType.OrchidBark,
            SubstrateNotes: "Grobe Pinienrinde",
            Notes: null,
            SpeciesProfileId: orchidProfileId), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var orchid = await createResp.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(orchid);
        Assert.Equal(MoistureStatus.Unknown, orchid!.Assessment.MoistureStatus);
        Assert.Equal(MoistureDataSource.None, orchid.Assessment.MoistureDataSource);
        Assert.Equal(RecommendedActionType.CheckMoisture, orchid.Assessment.RecommendedAction);
        Assert.Equal(SensorSuitability.NotRecommended, orchid.Assessment.SubstrateSensorSuitability);
        Assert.Contains("Wurzel", orchid.Assessment.EffectiveProfile.RecommendedCheckMethod);
        Assert.Contains("Orchideenrinde", orchid.Assessment.EffectiveProfile.ProfileUncertaintyNotes);
    }

    [Fact]
    public async Task SpeciesImport_DuplicateCaseVariantsAndInvalidPayloads_HandledCleanly_PS_PF_003()
    {
        // Empty batch rejected with 400
        var emptyResp = await _client.PostAsJsonAsync(
            "/api/v1/species-profiles/import",
            new ImportSpeciesProfilesRequest([]),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, emptyResp.StatusCode);

        // Invalid interval rejected with 400
        var invalidIntervalResp = await _client.PostAsJsonAsync(
            "/api/v1/species-profiles/import",
            new ImportSpeciesProfilesRequest([
                new ImportSpeciesProfileItem("Bad Interval", null, MoisturePreference.Unknown, 0, null, null, null, null, null, null, null)
            ]),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, invalidIntervalResp.StatusCode);
        // Duplicate botanicalName with different casing in the same batch must deduplicate cleanly (no 500)
        var duplicateBatch = new ImportSpeciesProfilesRequest([
            new ImportSpeciesProfileItem("Ficus lyrata", "Geigenfeige", MoisturePreference.LightlyMoist, 5, null, null, null, null, "  ", null, null),
            new ImportSpeciesProfileItem("ficus lyrata", "Geigenfeige (aktualisiert)", MoisturePreference.LightlyMoist, 7, null, null, null, null, null, null, null)
        ]);

        var resp = await _client.PostAsJsonAsync("/api/v1/species-profiles/import", duplicateBatch, JsonOptions);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var result = await resp.Content.ReadFromJsonAsync<ImportSpeciesProfilesResult>(JsonOptions);
        Assert.Equal(1, result!.CreatedCount);
        Assert.Single(result.Profiles);
        Assert.Equal(7, result.Profiles[0].RecommendedCheckIntervalDays);
        Assert.Equal("external-import", result.Profiles[0].DataSource);

        // Invalid integer enum value must be rejected with 400
        var invalidEnumContent = new StringContent(
            """{"nickname":"BadEnum","substrateType":99}""",
            System.Text.Encoding.UTF8,
            "application/json");
        var badEnumResp = await _client.PostAsync("/api/v1/plants", invalidEnumContent);
        Assert.Equal(HttpStatusCode.BadRequest, badEnumResp.StatusCode);
    }
}
