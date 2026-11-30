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
    }
}
