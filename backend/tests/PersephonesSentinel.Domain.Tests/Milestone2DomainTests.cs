using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Services;
using Xunit;

namespace PersephonesSentinel.Domain.Tests;

public sealed class Milestone2DomainTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void LocationChange_CreatesHistoryEntry_PS_PL_006()
    {
        var plant = Plant.Create("Alfons", "Monstera deliciosa", "Fensterblatt", "Wohnzimmer", SubstrateType.AroidMix, null, null, FixedNow);
        Assert.Single(plant.LocationHistory);

        var entry = plant.Update(
            "Alfons",
            "Monstera deliciosa",
            "Fensterblatt",
            "Arbeitszimmer",
            SubstrateType.AroidMix,
            null,
            null,
            FixedNow.AddDays(2));

        Assert.NotNull(entry);
        Assert.Equal("Wohnzimmer", entry!.PreviousLocationName);
        Assert.Equal("Arbeitszimmer", entry.NewLocationName);
        Assert.Equal(2, plant.LocationHistory.Count);
    }

    [Fact]
    public void LocationUnchanged_DoesNotDuplicateHistoryEntry()
    {
        var plant = Plant.Create("Alfons", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.AroidMix, null, null, FixedNow);

        var entry = plant.Update(
            "Alfons",
            "Monstera deliciosa",
            null,
            "Wohnzimmer",
            SubstrateType.AroidMix,
            null,
            "Neue Notiz",
            FixedNow.AddHours(1));

        Assert.Null(entry);
        Assert.Single(plant.LocationHistory);
    }

    [Fact]
    public void ProfileOverride_OverridesCheckIntervalAndPreservesUncertaintyOnUnknownGrowthPhase_PS_PF_002_PS_PF_006()
    {
        var plant = Plant.Create("Monsti A", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.AroidMix, null, null, FixedNow);
        plant.SetProfileOverride(
            moisturePreferenceOverride: MoisturePreference.DryBetweenWaterings,
            checkIntervalDaysOverride: 8,
            checkMethodOverride: "Holzstäbchen bis Topfboden",
            fertilizingGuidanceOverride: "Alle 4 Wochen schwach düngen",
            growthPhaseOverride: GrowthPhase.Unknown,
            customNotes: "Steht kühler im Flur",
            nowUtc: FixedNow);

        var effective = PlantCareEvaluator.ResolveEffectiveProfile(plant);

        Assert.Equal(MoisturePreference.DryBetweenWaterings, effective.MoisturePreference);
        Assert.True(effective.IsMoisturePreferenceOverridden);
        Assert.Equal(8, effective.CheckIntervalDays);
        Assert.True(effective.IsCheckIntervalOverridden);
        Assert.Contains("Wachstumsphase unbekannt", effective.FertilizingGuidance);
    }

    [Fact]
    public void SharedContainer_WithConflictingPreferences_ReportsConflict_PS_PL_011_QS_07()
    {
        var container = PlantContainer.Create("Fensterbank-Schale", "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, FixedNow);
        var cactus = Plant.Create("Stachel", "Echinocactus", "Kaktus", "Wohnzimmer", SubstrateType.CactusSucculentMix, null, null, FixedNow, containerId: container.Id);
        cactus.SetProfileOverride(MoisturePreference.DryBetweenWaterings, null, null, null, GrowthPhase.Unknown, null, FixedNow);

        var peaceLily = Plant.Create("Frieda", "Spathiphyllum wallisii", "Einblatt", "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, FixedNow, containerId: container.Id);
        peaceLily.SetProfileOverride(MoisturePreference.ConsistentlyMoist, null, null, null, GrowthPhase.Unknown, null, FixedNow);

        var plantsField = typeof(PlantContainer).GetField("_plants", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var list = (List<Plant>)plantsField.GetValue(container)!;
        list.Add(cactus);
        list.Add(peaceLily);

        var conflict = PlantCareEvaluator.EvaluateContainerConflicts(container);

        Assert.True(conflict.HasConflict);
        Assert.Contains("Stachel", conflict.ConflictSummary);
        Assert.Contains("Frieda", conflict.ConflictSummary);
        Assert.Equal(2, conflict.ConflictingPreferences.Count);

        // Archiving one conflicting member resolves the conflict
        cactus.Archive(FixedNow.AddDays(1));
        var afterArchive = PlantCareEvaluator.EvaluateContainerConflicts(container);
        Assert.False(afterArchive.HasConflict);
    }

    [Fact]
    public void DormantGrowthPhase_OverridesSpeciesFertilizingGuidanceWithRestWarning_PS_PF_006()
    {
        var profile = SpeciesProfile.Create(
            "Spathiphyllum wallisii",
            "Einblatt",
            MoisturePreference.ConsistentlyMoist,
            4,
            "Substrat prüfen",
            SubstrateType.UniversalPottingMix,
            "In der Wachstumsphase regelmäßig düngen.",
            "Wachstum Frühjahr bis Herbst",
            "local-curated",
            FixedNow,
            null,
            FixedNow);

        var plant = Plant.Create("Frieda", null, null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, FixedNow, profile.Id);
        typeof(Plant).GetProperty(nameof(Plant.SpeciesProfile))!.SetValue(plant, profile);
        plant.SetProfileOverride(null, null, null, null, GrowthPhase.Dormant, null, FixedNow);

        var effective = PlantCareEvaluator.ResolveEffectiveProfile(plant);

        Assert.Contains("Ruhephase aktiv", effective.FertilizingGuidance);
        Assert.Equal("Wachstum Frühjahr bis Herbst", effective.SeasonalGrowthNotes);
    }

    [Fact]
    public void InvalidEnumValues_ThrowDomainValidationException()
    {
        Assert.Throws<Domain.Exceptions.DomainValidationException>(() =>
            Plant.Create("Test", null, null, null, (SubstrateType)99, null, null, FixedNow));

        var plant = Plant.Create("Test", null, null, null, SubstrateType.Unknown, null, null, FixedNow);
        Assert.Throws<Domain.Exceptions.DomainValidationException>(() =>
            plant.SetProfileOverride((MoisturePreference)99, null, null, null, GrowthPhase.Unknown, null, FixedNow));
    }

    [Fact]
    public void SpeciesProfile_UpdateFromImport_ValidatesDataSourceLengthAndDefaultsToExternalImport_PS_PF_008()
    {
        var profile = SpeciesProfile.Create(
            "Ficus lyrata",
            "Geigenfeige",
            MoisturePreference.LightlyMoist,
            5,
            null,
            null,
            null,
            null,
            "local-curated",
            FixedNow,
            null,
            FixedNow);

        profile.UpdateFromImport("Geigenfeige", MoisturePreference.LightlyMoist, 6, null, null, null, null, "   ", FixedNow, null, FixedNow);
        Assert.Equal("external-import", profile.DataSource);

        var tooLongSource = new string('x', SpeciesProfile.MaxSourceLength + 1);
        Assert.Throws<Domain.Exceptions.DomainValidationException>(() =>
            profile.UpdateFromImport("Geigenfeige", MoisturePreference.LightlyMoist, 6, null, null, null, null, tooLongSource, FixedNow, null, FixedNow));
    }

    [Fact]
    public void GrowthPhase_ActiveGrowthAndDormantWithCustomOverride_BehaveCorrectly_PS_PF_006()
    {
        var profile = SpeciesProfile.Create(
            "Monstera deliciosa",
            "Fensterblatt",
            MoisturePreference.LightlyMoist,
            5,
            null,
            SubstrateType.AroidMix,
            "Alle 2 Wochen düngen.",
            null,
            "local-curated",
            FixedNow,
            null,
            FixedNow);

        var activePlant = Plant.Create("Aktiv", null, null, null, SubstrateType.AroidMix, null, null, FixedNow, profile.Id);
        typeof(Plant).GetProperty(nameof(Plant.SpeciesProfile))!.SetValue(activePlant, profile);
        activePlant.SetProfileOverride(null, null, null, null, GrowthPhase.ActiveGrowth, null, FixedNow);

        var activeEffective = PlantCareEvaluator.ResolveEffectiveProfile(activePlant);
        Assert.Equal("Alle 2 Wochen düngen.", activeEffective.FertilizingGuidance);

        var dormantCustom = Plant.Create("Ruhe-Spezial", null, null, null, SubstrateType.AroidMix, null, null, FixedNow, profile.Id);
        typeof(Plant).GetProperty(nameof(Plant.SpeciesProfile))!.SetValue(dormantCustom, profile);
        dormantCustom.SetProfileOverride(null, null, null, "Nur einmal im Winter mit halber Dosis.", GrowthPhase.Dormant, null, FixedNow);

        var dormantEffective = PlantCareEvaluator.ResolveEffectiveProfile(dormantCustom);
        Assert.Equal("Nur einmal im Winter mit halber Dosis.", dormantEffective.FertilizingGuidance);
    }

    [Fact]
    public void SharedContainer_MatchingOrUnknownPreferences_ReportNoConflict_PS_PL_011()
    {
        var container = PlantContainer.Create("Harmonie-Topf", "Wohnzimmer", SubstrateType.AroidMix, null, null, FixedNow);
        var p1 = Plant.Create("Monsti 1", null, null, "Wohnzimmer", SubstrateType.AroidMix, null, null, FixedNow, containerId: container.Id);
        p1.SetProfileOverride(MoisturePreference.LightlyMoist, null, null, null, GrowthPhase.Unknown, null, FixedNow);
        var p2 = Plant.Create("Unbekannt", null, null, "Wohnzimmer", SubstrateType.AroidMix, null, null, FixedNow, containerId: container.Id);

        var plantsField = typeof(PlantContainer).GetField("_plants", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var list = (List<Plant>)plantsField.GetValue(container)!;
        list.Add(p1);
        list.Add(p2);

        var conflict = PlantCareEvaluator.EvaluateContainerConflicts(container);
        Assert.False(conflict.HasConflict);
    }
}
