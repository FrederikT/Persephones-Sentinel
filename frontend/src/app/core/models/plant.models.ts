export type SubstrateType =
  | 'Unknown'
  | 'UniversalPottingMix'
  | 'AroidMix'
  | 'OrchidBark'
  | 'CactusSucculentMix'
  | 'SphagnumMoss'
  | 'ExpandedClayLeca'
  | 'MineralSubstrate'
  | 'Other';

export type MoistureStatus =
  | 'Unknown'
  | 'Dry'
  | 'SlightlyMoist'
  | 'Optimal'
  | 'Moist'
  | 'TooWet';

export type MoistureDataSource = 'None' | 'ManualCheck' | 'Sensor';

export type RecommendedActionType = 'None' | 'CheckMoisture' | 'Water' | 'HoldWatering';

export type CareEventType =
  | 'Watering'
  | 'Fertilizing'
  | 'Repotting'
  | 'Pruning'
  | 'ManualCheck'
  | 'Note';

export type SensorSuitability = 'Unknown' | 'Suitable' | 'Limited' | 'NotRecommended';

export type MoisturePreference =
  | 'Unknown'
  | 'DryBetweenWaterings'
  | 'LightlyMoist'
  | 'ConsistentlyMoist';

export type GrowthPhase = 'Unknown' | 'ActiveGrowth' | 'Dormant';

export type FertilizerType = 'Liquid' | 'SlowRelease' | 'Organic' | 'Foliar' | 'Other';

export interface Fertilizer {
  id: string;
  name: string;
  type: FertilizerType;
  npkRatio: string | null;
  effectDurationDays: number | null;
  dosageGuidance: string | null;
  notes: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface UpsertFertilizerRequest {
  name: string;
  type: FertilizerType;
  npkRatio: string | null;
  effectDurationDays: number | null;
  dosageGuidance: string | null;
  notes: string | null;
}

export interface CreateCareEventRequest {
  eventType: CareEventType;
  occurredAtUtc: string | null;
  waterAmountMl?: number | null;
  fertilizerId?: string | null;
  dosageText?: string | null;
  repottingPreFertilized?: boolean | null;
  preFertilizedDurationWeeks?: number | null;
  newSubstrateType?: SubstrateType | null;
  customEventLabel?: string | null;
  notes?: string | null;
}

export interface UpdateCareEventRequest {
  occurredAtUtc: string;
  waterAmountMl?: number | null;
  fertilizerId?: string | null;
  dosageText?: string | null;
  repottingPreFertilized?: boolean | null;
  preFertilizedDurationWeeks?: number | null;
  newSubstrateType?: SubstrateType | null;
  customEventLabel?: string | null;
  notes?: string | null;
}

export interface BulkCareEventItemRequest {
  plantId: string;
  waterAmountMl?: number | null;
  fertilizerId?: string | null;
  dosageText?: string | null;
  notes?: string | null;
}

export interface BulkCareEventsRequest {
  eventType: CareEventType;
  occurredAtUtc: string | null;
  defaultFertilizerId: string | null;
  defaultDosageText: string | null;
  defaultNotes: string | null;
  items: BulkCareEventItemRequest[];
}

export interface BulkCareEventsResult {
  createdCount: number;
  events: CareEvent[];
}

export interface SpeciesProfile {
  id: string;
  botanicalName: string;
  commonNameDe: string | null;
  moisturePreference: MoisturePreference;
  recommendedCheckIntervalDays: number | null;
  recommendedCheckMethod: string | null;
  preferredSubstrateType: SubstrateType | null;
  fertilizingGuidance: string | null;
  seasonalGrowthNotes: string | null;
  dataSource: string;
  sourceUpdatedAtUtc: string | null;
  uncertaintyNotes: string | null;
}

export interface ImportSpeciesProfileItem {
  botanicalName: string;
  commonNameDe: string | null;
  moisturePreference: MoisturePreference;
  recommendedCheckIntervalDays: number | null;
  recommendedCheckMethod: string | null;
  preferredSubstrateType: SubstrateType | null;
  fertilizingGuidance: string | null;
  seasonalGrowthNotes: string | null;
  dataSource: string | null;
  sourceUpdatedAtUtc: string | null;
  uncertaintyNotes: string | null;
}

export interface ImportSpeciesProfilesResult {
  createdCount: number;
  updatedCount: number;
  profiles: SpeciesProfile[];
}

export interface ContainerConflict {
  hasConflict: boolean;
  conflictSummary: string | null;
  conflictingPreferences: string[];
}

export interface ContainerPlantMember {
  plantId: string;
  primaryLabel: string;
  secondaryLabel: string | null;
  isArchived: boolean;
  effectiveMoisturePreference: MoisturePreference;
}

export interface PlantContainer {
  id: string;
  name: string;
  locationName: string | null;
  substrateType: SubstrateType;
  substrateNotes: string | null;
  notes: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  conflict: ContainerConflict;
  plants: ContainerPlantMember[];
}

export interface UpsertContainerRequest {
  name: string;
  locationName: string | null;
  substrateType: SubstrateType;
  substrateNotes: string | null;
  notes: string | null;
}

export interface EffectiveProfileGuidance {
  moisturePreference: MoisturePreference;
  isMoisturePreferenceOverridden: boolean;
  checkIntervalDays: number | null;
  isCheckIntervalOverridden: boolean;
  recommendedCheckMethod: string | null;
  fertilizingGuidance: string | null;
  seasonalGrowthNotes: string | null;
  growthPhase: GrowthPhase;
  profileDataSource: string | null;
  profileSourceUpdatedAtUtc: string | null;
  profileUncertaintyNotes: string | null;
}

export interface PlantProfileOverride {
  moisturePreferenceOverride: MoisturePreference | null;
  checkIntervalDaysOverride: number | null;
  checkMethodOverride: string | null;
  fertilizingGuidanceOverride: string | null;
  growthPhaseOverride: GrowthPhase;
  customNotes: string | null;
  updatedAtUtc: string;
}

export interface UpdatePlantProfileOverrideRequest {
  moisturePreferenceOverride: MoisturePreference | null;
  checkIntervalDaysOverride: number | null;
  checkMethodOverride: string | null;
  fertilizingGuidanceOverride: string | null;
  growthPhaseOverride: GrowthPhase;
  customNotes: string | null;
}

export interface LocationHistoryEntry {
  id: string;
  previousLocationName: string | null;
  newLocationName: string | null;
  changedAtUtc: string;
}

export interface PlantCareAssessment {
  moistureStatus: MoistureStatus;
  moistureDataSource: MoistureDataSource;
  recommendedAction: RecommendedActionType;
  dataBasisLabel: string;
  recommendationReason: string;
  lastWateredAtUtc: string | null;
  daysSinceLastWatering: number | null;
  lastFertilizedAtUtc: string | null;
  lastRepottedAtUtc: string | null;
  fertilizingStatusNote: string | null;
  substrateSensorSuitability: SensorSuitability;
  effectiveProfile: EffectiveProfileGuidance;
  containerConflict: ContainerConflict | null;
}

export interface CareEvent {
  id: string;
  plantId: string;
  containerId: string | null;
  eventType: CareEventType;
  customEventLabel: string | null;
  occurredAtUtc: string;
  recordedAtUtc: string;
  updatedAtUtc: string | null;
  waterAmountMl: number | null;
  fertilizerId: string | null;
  fertilizerName: string | null;
  dosageText: string | null;
  repottingPreFertilized: boolean | null;
  preFertilizedDurationWeeks: number | null;
  newSubstrateType: SubstrateType | null;
  notes: string | null;
  isCancelled: boolean;
  cancelledAtUtc: string | null;
  cancellationReason: string | null;
}

export interface PlantSummary {
  id: string;
  primaryLabel: string;
  secondaryLabel: string | null;
  nickname: string | null;
  speciesName: string | null;
  commonName: string | null;
  speciesProfileId: string | null;
  containerId: string | null;
  containerName: string | null;
  locationName: string | null;
  substrateType: SubstrateType;
  effectiveSubstrateType: SubstrateType;
  isArchived: boolean;
  createdAtUtc: string;
  assessment: PlantCareAssessment;
}

export interface PlantDetail extends PlantSummary {
  speciesProfile: SpeciesProfile | null;
  substrateNotes: string | null;
  effectiveSubstrateNotes: string | null;
  notes: string | null;
  archivedAtUtc: string | null;
  updatedAtUtc: string;
  profileOverride: PlantProfileOverride | null;
  locationHistory: LocationHistoryEntry[];
  careEvents: CareEvent[];
}

export interface UpsertPlantRequest {
  nickname: string | null;
  speciesName: string | null;
  commonName: string | null;
  locationName: string | null;
  substrateType: SubstrateType;
  substrateNotes: string | null;
  notes: string | null;
  speciesProfileId: string | null;
  containerId: string | null;
}

export interface RecordWateringRequest {
  occurredAtUtc: string | null;
  waterAmountMl: number | null;
  notes: string | null;
}

export const SUBSTRATE_OPTIONS: ReadonlyArray<{ value: SubstrateType; label: string }> = [
  { value: 'Unknown', label: 'Unbekannt' },
  { value: 'UniversalPottingMix', label: 'Blumenerde / Universal' },
  { value: 'AroidMix', label: 'Grober Aroid-Mix' },
  { value: 'OrchidBark', label: 'Orchideenrinde (grob)' },
  { value: 'CactusSucculentMix', label: 'Kakteen- & Sukkulentenerde' },
  { value: 'SphagnumMoss', label: 'Sphagnum-Moos' },
  { value: 'ExpandedClayLeca', label: 'Blähton / LECA' },
  { value: 'MineralSubstrate', label: 'Mineralisches Substrat' },
  { value: 'Other', label: 'Sonstiges Substrat' }
];

export const MOISTURE_PREFERENCE_OPTIONS: ReadonlyArray<{ value: MoisturePreference; label: string }> = [
  { value: 'Unknown', label: 'Unbekannt' },
  { value: 'DryBetweenWaterings', label: 'Zwischen dem Gießen deutlich abtrocknen lassen' },
  { value: 'LightlyMoist', label: 'Leicht feucht halten, obere Schicht antrocknen lassen' },
  { value: 'ConsistentlyMoist', label: 'Gleichmäßig leicht feucht halten' }
];

export const GROWTH_PHASE_OPTIONS: ReadonlyArray<{ value: GrowthPhase; label: string }> = [
  { value: 'Unknown', label: 'Unbekannt' },
  { value: 'ActiveGrowth', label: 'Aktive Wachstumsphase' },
  { value: 'Dormant', label: 'Ruhephase' }
];

export const FERTILIZER_TYPE_OPTIONS: ReadonlyArray<{ value: FertilizerType; label: string }> = [
  { value: 'Liquid', label: 'Flüssigdünger' },
  { value: 'SlowRelease', label: 'Langzeitdünger' },
  { value: 'Organic', label: 'Organischer Dünger' },
  { value: 'Foliar', label: 'Blattdünger' },
  { value: 'Other', label: 'Sonstiger Dünger' }
];

export function formatFertilizerTypeLabel(type: FertilizerType): string {
  return FERTILIZER_TYPE_OPTIONS.find((o) => o.value === type)?.label ?? 'Sonstiger Dünger';
}

export function formatCareEventTypeLabel(type: CareEventType, customLabel?: string | null): string {
  if (customLabel?.trim()) {
    return customLabel.trim();
  }
  switch (type) {
    case 'Watering':
      return 'Gießen';
    case 'Fertilizing':
      return 'Düngen';
    case 'Repotting':
      return 'Umtopfen';
    case 'Pruning':
      return 'Rückschnitt';
    case 'ManualCheck':
      return 'Manuelle Kontrolle';
    default:
      return 'Pflegenotiz';
  }
}

export function formatSubstrateLabel(type: SubstrateType | null | undefined): string {
  if (!type) {
    return 'Unbekannt';
  }
  return SUBSTRATE_OPTIONS.find((o) => o.value === type)?.label ?? 'Unbekannt';
}

export function formatMoisturePreferenceLabel(pref: MoisturePreference | null | undefined): string {
  if (!pref) {
    return 'Unbekannt';
  }
  return MOISTURE_PREFERENCE_OPTIONS.find((o) => o.value === pref)?.label ?? 'Unbekannt';
}

export function formatGrowthPhaseLabel(phase: GrowthPhase): string {
  return GROWTH_PHASE_OPTIONS.find((o) => o.value === phase)?.label ?? 'Unbekannt';
}

export function formatMoistureStatusLabel(status: MoistureStatus): string {
  switch (status) {
    case 'Dry':
      return 'Trocken';
    case 'SlightlyMoist':
      return 'Leicht feucht';
    case 'Optimal':
      return 'Optimal';
    case 'Moist':
      return 'Feucht';
    case 'TooWet':
      return 'Zu nass';
    default:
      return 'Feuchte unbekannt';
  }
}

export function formatActionLabel(action: RecommendedActionType): string {
  switch (action) {
    case 'CheckMoisture':
      return 'Feuchtigkeit prüfen';
    case 'Water':
      return 'Gießen empfohlen';
    case 'HoldWatering':
      return 'Nicht gießen';
    default:
      return 'Kein akuter Bedarf';
  }
}

export function formatSensorSuitabilityLabel(suitability: SensorSuitability): string {
  switch (suitability) {
    case 'Suitable':
      return 'Standard-Feuchtesensor grundsätzlich geeignet';
    case 'Limited':
      return 'Eingeschränkte Aussagekraft bei gewöhnlichem Feuchtesensor';
    case 'NotRecommended':
      return 'Gewöhnlicher Bodenfeuchtesensor nicht empfohlen – manuelle Kontrolle bevorzugen';
    default:
      return 'Sensoreignung unbekannt';
  }
}
