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

export type SensorKind =
  | 'Unknown'
  | 'CapacitiveSoilMoisture'
  | 'ResistiveSoilMoisture'
  | 'MultiSensor'
  | 'Other';

export type SensorAvailability = 'Unknown' | 'Online' | 'Offline';

export type SensorFreshness = 'NoData' | 'Current' | 'Stale' | 'Unreachable';

export type MeasurementValueKind = 'Raw' | 'Calibrated' | 'Physical';

export type MeasurementQuality = 'Valid' | 'Suspect' | 'OutOfRange';

export type TaskPriority = 'Info' | 'Check' | 'CareRecommended' | 'Critical';

export type CareTarget = 'Pot' | 'MossPole';

export type CareTaskCategory =
  | 'CheckMoisture'
  | 'Water'
  | 'HoldWateringWarning'
  | 'FertilizeCheck'
  | 'ContainerConflict'
  | 'SensorAlert'
  | 'CheckMossPole'
  | 'WaterMossPole'
  | 'HoldMossPoleWateringWarning';

export interface MossPoleAssessment {
  substrateType: SubstrateType;
  checkIntervalDays: number;
  moistureStatus: MoistureStatus;
  moistureDataSource: MoistureDataSource;
  recommendedAction: RecommendedActionType;
  dataBasisLabel: string;
  recommendationReason: string;
  lastWateredAtUtc: string | null;
  daysSinceLastWatering: number | null;
  moistureObservedAtUtc: string | null;
}

export type NotificationType = 'DailySummary' | 'CriticalAlert';

export interface AdaptiveIntervalInfo {
  baseIntervalDays: number;
  effectiveIntervalDays: number;
  isEnabled: boolean;
  wasAdjusted: boolean;
  blockedByGuardrail: boolean;
  explanation: string | null;
}

export interface CareTask {
  plantId: string;
  plantLabel: string;
  locationName: string | null;
  category: CareTaskCategory;
  priority: TaskPriority;
  title: string;
  reason: string;
  dataBasisLabel: string;
  resolvingActionHint: string;
  isSnoozed: boolean;
  snoozedUntilUtc: string | null;
  snoozeReason: string | null;
}

export interface SnoozeCareTaskRequest {
  plantId: string;
  category: CareTaskCategory;
  snoozedUntilUtc: string;
  reason: string | null;
}

export interface NotificationPreference {
  dailySummaryEnabled: boolean;
  dailySummaryHourLocal: number;
  timeZoneId: string;
  criticalAlertsEnabled: boolean;
  webhookEnabled: boolean;
  webhookUrl: string | null;
  minRepeatIntervalHours: number;
  updatedAtUtc: string;
}

export interface UpdateNotificationPreferenceRequest {
  dailySummaryEnabled: boolean;
  dailySummaryHourLocal: number;
  timeZoneId: string;
  criticalAlertsEnabled: boolean;
  webhookEnabled: boolean;
  webhookUrl: string | null;
  minRepeatIntervalHours: number;
}

export interface NotificationRecord {
  id: string;
  type: NotificationType;
  priority: TaskPriority;
  plantId: string | null;
  category: CareTaskCategory | null;
  title: string;
  message: string;
  createdAtUtc: string;
  isRead: boolean;
  readAtUtc: string | null;
  deliveredViaWebhook: boolean;
  deliveryError: string | null;
}

export interface NotificationDispatchResult {
  createdCount: number;
  suppressedDuplicateCount: number;
  createdNotifications: NotificationRecord[];
}

export interface ManualCheck {
  id: string;
  plantId: string | null;
  containerId: string | null;
  observedAtUtc: string;
  recordedAtUtc: string;
  checkMethod: string | null;
  moistureStatus: MoistureStatus;
  notes: string | null;
  target: CareTarget;
}

export interface RecordManualCheckRequest {
  plantId: string | null;
  containerId: string | null;
  moistureStatus: MoistureStatus;
  observedAtUtc: string | null;
  checkMethod: string | null;
  notes: string | null;
  target?: CareTarget;
}

export interface SensorAssignment {
  id: string;
  sensorId: string;
  plantId: string | null;
  containerId: string | null;
  assignedFromUtc: string;
  assignedUntilUtc: string | null;
  isActive: boolean;
  notes: string | null;
}

export interface SensorCalibration {
  id: string;
  sensorId: string;
  substrateType: SubstrateType;
  validFromUtc: string;
  validUntilUtc: string | null;
  dryRawValue: number;
  wetRawValue: number;
  invertedScale: boolean;
  isActive: boolean;
  notes: string | null;
  createdAtUtc: string;
}

export interface SensorMeasurement {
  id: string;
  sensorId: string;
  observedAtUtc: string;
  receivedAtUtc: string;
  metricType: string;
  rawValue: number;
  unit: string;
  valueKind: MeasurementValueKind;
  quality: MeasurementQuality;
  externalReadingId: string | null;
}

export interface SensorSummary {
  id: string;
  sourceSystem: string;
  externalDeviceId: string;
  displayName: string;
  sensorKind: SensorKind;
  staleAfterMinutes: number;
  availability: SensorAvailability;
  freshness: SensorFreshness;
  lastSeenAtUtc: string | null;
  isActive: boolean;
  activeAssignment: SensorAssignment | null;
  activeCalibration: SensorCalibration | null;
  latestMoistureMeasurement: SensorMeasurement | null;
  latestBatteryMeasurement: SensorMeasurement | null;
}

export interface SensorDetail extends SensorSummary {
  createdAtUtc: string;
  updatedAtUtc: string;
  assignments: SensorAssignment[];
  calibrations: SensorCalibration[];
  recentMeasurements: SensorMeasurement[];
}

export interface CreateSensorRequest {
  sourceSystem: string;
  externalDeviceId: string;
  displayName: string;
  sensorKind: SensorKind;
  staleAfterMinutes: number | null;
}

export interface AssignSensorRequest {
  plantId: string | null;
  containerId: string | null;
  assignedFromUtc: string | null;
  notes: string | null;
}

export interface CreateSensorCalibrationRequest {
  substrateType: SubstrateType;
  dryRawValue: number;
  wetRawValue: number;
  validFromUtc: string | null;
  notes: string | null;
}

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
  target?: CareTarget;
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
  target?: CareTarget;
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
  adaptiveIntervalEnabled: boolean;
}

export interface UpdatePlantProfileOverrideRequest {
  moisturePreferenceOverride: MoisturePreference | null;
  checkIntervalDaysOverride: number | null;
  checkMethodOverride: string | null;
  fertilizingGuidanceOverride: string | null;
  growthPhaseOverride: GrowthPhase;
  customNotes: string | null;
  adaptiveIntervalEnabled: boolean;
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
  sensorFreshness: SensorFreshness;
  moistureObservedAtUtc: string | null;
  sensorDisplayName: string | null;
  latestMoistureRawValue: number | null;
  latestMoistureUnit: string | null;
  isSensorCalibrated: boolean;
  sensorSuitabilityWarning: string | null;
  adaptiveInterval: AdaptiveIntervalInfo | null;
  mossPole: MossPoleAssessment | null;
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
  target: CareTarget;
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
  hasMossPole: boolean;
  mossPoleSubstrateType: SubstrateType;
  mossPoleCheckIntervalDays: number | null;
  primaryPhotoId: string | null;
  primaryPhotoThumbnailUrl: string | null;
}

export interface PlantPhoto {
  id: string;
  plantId: string;
  careEventId: string | null;
  originalFileName: string;
  contentType: string;
  fileSizeBytes: number;
  thumbnailSizeBytes: number;
  widthPx: number | null;
  heightPx: number | null;
  capturedAtUtc: string;
  uploadedAtUtc: string;
  notes: string | null;
  originalUrl: string;
  thumbnailUrl: string;
}

export interface UpdatePlantPhotoRequest {
  capturedAtUtc: string | null;
  careEventId: string | null;
  notes: string | null;
}

export interface PlantPhotoStorageBreakdown {
  plantId: string;
  plantLabel: string;
  photoCount: number;
  originalBytes: number;
  thumbnailBytes: number;
}

export interface PhotoStorageSummary {
  totalPhotoCount: number;
  totalOriginalBytes: number;
  totalThumbnailBytes: number;
  totalBytes: number;
  maxUploadSizeMb: number;
  byPlant: PlantPhotoStorageBreakdown[];
}

export interface AuthStatus {
  authMode: string;
  isAuthRequired: boolean;
  isAuthenticated: boolean;
  username: string | null;
  displayName: string | null;
  hasConfiguredUser: boolean;
  requiresSetupToken?: boolean;
}

export interface BackupArchiveInfo {
  fileName: string;
  sizeBytes: number;
  createdAtUtc: string;
  photoCount: number | null;
  formatVersion: string | null;
  downloadUrl: string;
}

export interface RestoreBackupResult {
  formatVersion: string;
  backupCreatedAtUtc: string;
  restoredPhotoCount: number;
  verifiedFileCount: number;
  restoredAtUtc: string;
}

export function formatBytes(bytes: number): string {
  if (!Number.isFinite(bytes) || bytes < 0) {
    return '0 B';
  }
  if (bytes < 1024) {
    return `${bytes} B`;
  }
  if (bytes < 1024 * 1024) {
    return `${(bytes / 1024).toFixed(1)} KB`;
  }
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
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
  manualChecks: ManualCheck[];
  activeSensor: SensorSummary | null;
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
  hasMossPole?: boolean;
  mossPoleSubstrateType?: SubstrateType | null;
  mossPoleCheckIntervalDays?: number | null;
}

export interface RecordWateringRequest {
  occurredAtUtc: string | null;
  waterAmountMl: number | null;
  notes: string | null;
  target?: CareTarget;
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

export const MANUAL_MOISTURE_STATUS_OPTIONS: ReadonlyArray<{ value: MoistureStatus; label: string }> = [
  { value: 'Dry', label: 'Trocken' },
  { value: 'SlightlyMoist', label: 'Leicht feucht' },
  { value: 'Optimal', label: 'Optimal' },
  { value: 'Moist', label: 'Feucht' },
  { value: 'TooWet', label: 'Zu nass' }
];

export const SENSOR_KIND_OPTIONS: ReadonlyArray<{ value: SensorKind; label: string }> = [
  { value: 'CapacitiveSoilMoisture', label: 'Kapazitiver Bodenfeuchtesensor' },
  { value: 'ResistiveSoilMoisture', label: 'Resistiver Bodenfeuchtesensor' },
  { value: 'MultiSensor', label: 'Kombisensor (z. B. Feuchte + Licht/Temp)' },
  { value: 'Other', label: 'Sonstiger Sensor' },
  { value: 'Unknown', label: 'Unbekannt' }
];

export function formatSensorKindLabel(kind: SensorKind): string {
  return SENSOR_KIND_OPTIONS.find((o) => o.value === kind)?.label ?? 'Unbekannt';
}

export function formatSensorFreshnessLabel(freshness: SensorFreshness): string {
  switch (freshness) {
    case 'Current':
      return 'Aktuell';
    case 'Stale':
      return 'Veraltet';
    case 'Unreachable':
      return 'Nicht erreichbar';
    default:
      return 'Keine Sensordaten';
  }
}

export function formatMoistureDataSourceLabel(source: MoistureDataSource): string {
  switch (source) {
    case 'ManualCheck':
      return 'Manuelle Kontrolle';
    case 'Sensor':
      return 'Bodenfeuchtesensor';
    default:
      return 'Keine aktuelle Messung';
  }
}

export function formatTaskPriorityLabel(priority: TaskPriority): string {
  switch (priority) {
    case 'Critical':
      return 'Kritisch';
    case 'CareRecommended':
      return 'Pflege empfohlen';
    case 'Check':
      return 'Kontrolle';
    default:
      return 'Information';
  }
}

export function formatCareTargetLabel(target: CareTarget): string {
  return target === 'MossPole' ? 'Moosstab' : 'Topf';
}
