using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Species;

/// <summary>
/// Curated, license-safe local starter catalog of common houseplants (PS-PF-001, PS-PF-007, PS-PF-008).
/// Values are conservative and qualitative; missing details remain null rather than fabricated.
/// </summary>
public static class LocalSpeciesSeedCatalog
{
    private static readonly DateTimeOffset CatalogTimestampUtc = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<SpeciesProfile> CreateSeedProfiles() =>
    [
        SpeciesProfile.Create(
            botanicalName: "Monstera deliciosa",
            commonNameDe: "Fensterblatt",
            moisturePreference: MoisturePreference.LightlyMoist,
            recommendedCheckIntervalDays: 5,
            recommendedCheckMethod: "Fingerprobe in den oberen 3–5 cm Substrat; erst gießen, wenn die obere Schicht abgetrocknet ist.",
            preferredSubstrateType: SubstrateType.AroidMix,
            fertilizingGuidance: "In der aktiven Wachstumsphase (Frühjahr–Herbst) moderat mit Grünpflanzendünger versorgen; im Winter stark reduzieren.",
            seasonalGrowthNotes: "Wachstumsphase typischerweise Frühjahr bis Frühherbst, abhängig von Lichtangebot.",
            dataSource: "local-curated",
            sourceUpdatedAtUtc: CatalogTimestampUtc,
            uncertaintyNotes: "Wasserbedarf hängt stark von Topfgröße, Licht und Luftfeuchte ab.",
            nowUtc: CatalogTimestampUtc,
            explicitId: Guid.Parse("a1000000-0000-0000-0000-000000000001")),

        SpeciesProfile.Create(
            botanicalName: "Phalaenopsis",
            commonNameDe: "Nachtfalter-Orchidee",
            moisturePreference: MoisturePreference.DryBetweenWaterings,
            recommendedCheckIntervalDays: 7,
            recommendedCheckMethod: "Wurzel- und Rindenzustand visuell prüfen: silbrig-graue Wurzeln und trockene Rinde deuten auf Gießbedarf hin; grüne Wurzeln nicht gießen.",
            preferredSubstrateType: SubstrateType.OrchidBark,
            fertilizingGuidance: "Während aktiven Wurzel-/Blattwachstums schwach dosierten Orchideendünger verwenden; nicht bei trockenen Wurzeln düngen.",
            seasonalGrowthNotes: "Wachstums- und Blütephasen variieren je nach Hybrid und Standort.",
            dataSource: "local-curated",
            sourceUpdatedAtUtc: CatalogTimestampUtc,
            uncertaintyNotes: "Gewöhnliche kapazitive Bodenfeuchtesensoren sind in grober Orchideenrinde meist ungeeignet.",
            nowUtc: CatalogTimestampUtc,
            explicitId: Guid.Parse("a1000000-0000-0000-0000-000000000002")),

        SpeciesProfile.Create(
            botanicalName: "Yucca elephantipes",
            commonNameDe: "Yucca-Palme",
            moisturePreference: MoisturePreference.DryBetweenWaterings,
            recommendedCheckIntervalDays: 10,
            recommendedCheckMethod: "Substrat tief prüfen (Holzstäbchen oder Fingerprobe); zwischen dem Gießen gut abtrocknen lassen, Staunässe unbedingt vermeiden.",
            preferredSubstrateType: SubstrateType.CactusSucculentMix,
            fertilizingGuidance: "Im Frühjahr und Sommer sparsam düngen; im Winter in der Regel nicht düngen.",
            seasonalGrowthNotes: "Im Winter bei wenig Licht deutlich geringerer Wasserbedarf.",
            dataSource: "local-curated",
            sourceUpdatedAtUtc: CatalogTimestampUtc,
            uncertaintyNotes: "Trockenheitsverträglich; häufigste Ursache für Schäden ist zu frühes Gießen.",
            nowUtc: CatalogTimestampUtc,
            explicitId: Guid.Parse("a1000000-0000-0000-0000-000000000003")),

        SpeciesProfile.Create(
            botanicalName: "Spathiphyllum wallisii",
            commonNameDe: "Einblatt",
            moisturePreference: MoisturePreference.ConsistentlyMoist,
            recommendedCheckIntervalDays: 4,
            recommendedCheckMethod: "Obere Substratschicht prüfen; gleichmäßig leicht feucht halten, ohne Staunässe im Übertopf.",
            preferredSubstrateType: SubstrateType.UniversalPottingMix,
            fertilizingGuidance: "In der Wachstumsphase regelmäßig schwach dosiert düngen.",
            seasonalGrowthNotes: "Leicht hängende Blätter deuten oft auf akuten Wassermangel hin, sollten aber per Substratprobe verifiziert werden.",
            dataSource: "local-curated",
            sourceUpdatedAtUtc: CatalogTimestampUtc,
            uncertaintyNotes: "Empfindlich gegenüber vollständiger Ballentrockenheit und Überdüngung.",
            nowUtc: CatalogTimestampUtc,
            explicitId: Guid.Parse("a1000000-0000-0000-0000-000000000004")),

        SpeciesProfile.Create(
            botanicalName: "Epipremnum aureum",
            commonNameDe: "Efeutute",
            moisturePreference: MoisturePreference.LightlyMoist,
            recommendedCheckIntervalDays: 6,
            recommendedCheckMethod: "Fingerprobe 2–4 cm tief; obere Schicht zwischen den Wassergaben antrocknen lassen.",
            preferredSubstrateType: SubstrateType.AroidMix,
            fertilizingGuidance: "Während der Wachstumsphase alle 2–4 Wochen moderat düngen.",
            seasonalGrowthNotes: "An dunkleren Standorten langsameres Wachstum und geringerer Wasserverbrauch.",
            dataSource: "local-curated",
            sourceUpdatedAtUtc: CatalogTimestampUtc,
            uncertaintyNotes: "Verträgt kurze Trockenphasen besser als dauerhafte Nässe.",
            nowUtc: CatalogTimestampUtc,
            explicitId: Guid.Parse("a1000000-0000-0000-0000-000000000005")),

        SpeciesProfile.Create(
            botanicalName: "Dracaena trifasciata",
            commonNameDe: "Bogenhanf",
            moisturePreference: MoisturePreference.DryBetweenWaterings,
            recommendedCheckIntervalDays: 14,
            recommendedCheckMethod: "Substrat vollständig durchtrocknen lassen (Holzstäbchen-Test bis in den unteren Topfbereich).",
            preferredSubstrateType: SubstrateType.CactusSucculentMix,
            fertilizingGuidance: "Sehr sparsam in Frühjahr/Sommer düngen; im Winter pausieren.",
            seasonalGrowthNotes: "Langsames Wachstum; extrem anfällig für Wurzelfäule bei zu häufigem Gießen.",
            dataSource: "local-curated",
            sourceUpdatedAtUtc: CatalogTimestampUtc,
            uncertaintyNotes: "Im Winter können Gießabstände deutlich über 14 Tagen liegen.",
            nowUtc: CatalogTimestampUtc,
            explicitId: Guid.Parse("a1000000-0000-0000-0000-000000000006"))
    ];
}
