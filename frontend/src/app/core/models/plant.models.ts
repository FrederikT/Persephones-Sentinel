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

export interface PlantCareAssessment {
  moistureStatus: MoistureStatus;
  moistureDataSource: MoistureDataSource;
  recommendedAction: RecommendedActionType;
  dataBasisLabel: string;
  recommendationReason: string;
  lastWateredAtUtc: string | null;
  daysSinceLastWatering: number | null;
  substrateSensorSuitability: SensorSuitability;
}

export interface CareEvent {
  id: string;
  plantId: string;
  eventType: CareEventType;
  occurredAtUtc: string;
  recordedAtUtc: string;
  waterAmountMl: number | null;
  notes: string | null;
}

export interface PlantSummary {
  id: string;
  primaryLabel: string;
  secondaryLabel: string | null;
  nickname: string | null;
  speciesName: string | null;
  commonName: string | null;
  locationName: string | null;
  substrateType: SubstrateType;
  isArchived: boolean;
  createdAtUtc: string;
  assessment: PlantCareAssessment;
}

export interface PlantDetail extends PlantSummary {
  substrateNotes: string | null;
  notes: string | null;
  archivedAtUtc: string | null;
  updatedAtUtc: string;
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

export function formatSubstrateLabel(type: SubstrateType): string {
  return SUBSTRATE_OPTIONS.find((o) => o.value === type)?.label ?? 'Unbekannt';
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
