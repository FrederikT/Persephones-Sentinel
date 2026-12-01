import { HttpEvent, HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { Observable, of } from 'rxjs';
import {
  AssignSensorRequest,
  AuthStatus,
  BackupArchiveInfo,
  BulkCareEventsRequest,
  BulkCareEventsResult,
  CareEvent,
  CareTask,
  CareTaskCategory,
  ContainerConflict,
  CreateCareEventRequest,
  CreateSensorCalibrationRequest,
  CreateSensorRequest,
  EffectiveProfileGuidance,
  Fertilizer,
  ImportSpeciesProfileItem,
  ImportSpeciesProfilesResult,
  ManualCheck,
  MoisturePreference,
  MoistureStatus,
  MossPoleAssessment,
  NotificationDispatchResult,
  NotificationPreference,
  NotificationRecord,
  PhotoStorageSummary,
  PlantCareAssessment,
  PlantContainer,
  PlantDetail,
  PlantPhoto,
  PlantSummary,
  RecommendedActionType,
  RecordManualCheckRequest,
  RecordWateringRequest,
  SensorDetail,
  SensorFreshness,
  SensorSuitability,
  SensorSummary,
  SnoozeCareTaskRequest,
  SpeciesProfile,
  SubstrateType,
  UpdateCareEventRequest,
  UpdateNotificationPreferenceRequest,
  UpdatePlantPhotoRequest,
  UpdatePlantProfileOverrideRequest,
  UpsertContainerRequest,
  UpsertFertilizerRequest,
  UpsertPlantRequest
} from '../models/plant.models';
import {
  DemoPlantRecord,
  DemoSensorRecord,
  DemoStoreState,
  createInitialDemoState
} from './demo-seed-data';

const DEMO_STORAGE_KEY = 'ps.demo.state.v1';
let memoryState: DemoStoreState | null = null;

function newId(prefix: string): string {
  return `${prefix}-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 7)}`;
}

function loadState(): DemoStoreState {
  if (memoryState) {
    return memoryState;
  }

  try {
    if (typeof localStorage !== 'undefined') {
      const raw = localStorage.getItem(DEMO_STORAGE_KEY);
      if (raw) {
        const parsed = JSON.parse(raw) as DemoStoreState;
        if (parsed && parsed.version === 1 && Array.isArray(parsed.plants)) {
          memoryState = parsed;
          return memoryState;
        }
      }
    }
  } catch {
    // Fallback to fresh seed data when storage is unavailable or corrupted.
  }

  memoryState = createInitialDemoState();
  saveState(memoryState);
  return memoryState;
}

function saveState(state: DemoStoreState): void {
  memoryState = state;
  try {
    if (typeof localStorage !== 'undefined') {
      localStorage.setItem(DEMO_STORAGE_KEY, JSON.stringify(state));
    }
  } catch {
    // Ignore quota errors in demo mode (state remains active in memory).
  }
}

export function resetDemoState(): void {
  const fresh = createInitialDemoState();
  saveState(fresh);
}

function ok<T>(body: T, status = 200): Observable<HttpEvent<T>> {
  return of(new HttpResponse({ status, body }));
}

function daysBetween(isoUtc: string | null): number | null {
  if (!isoUtc) {
    return null;
  }
  const diffMs = Date.now() - new Date(isoUtc).getTime();
  return Math.max(0, Math.floor(diffMs / 86400000));
}

function computePrimaryLabel(p: DemoPlantRecord): string {
  return (
    p.nickname?.trim() ||
    p.commonName?.trim() ||
    p.speciesName?.trim() ||
    'Unbenannte Pflanze'
  );
}

function computeSecondaryLabel(p: DemoPlantRecord, primary: string): string | null {
  const parts = [p.speciesName?.trim(), p.commonName?.trim()].filter(
    (v): v is string => Boolean(v && v !== primary)
  );
  return parts.length > 0 ? parts.join(' · ') : null;
}

function computeSensorSuitability(substrate: SubstrateType): SensorSuitability {
  switch (substrate) {
    case 'UniversalPottingMix':
    case 'AroidMix':
    case 'CactusSucculentMix':
      return 'Suitable';
    case 'SphagnumMoss':
    case 'MineralSubstrate':
      return 'Limited';
    case 'OrchidBark':
    case 'ExpandedClayLeca':
      return 'NotRecommended';
    default:
      return 'Unknown';
  }
}

function buildEffectiveProfile(
  plant: DemoPlantRecord,
  profile: SpeciesProfile | null
): EffectiveProfileGuidance {
  const ov = plant.profileOverride;
  return {
    moisturePreference:
      ov?.moisturePreferenceOverride ?? profile?.moisturePreference ?? 'Unknown',
    isMoisturePreferenceOverridden: Boolean(ov?.moisturePreferenceOverride),
    checkIntervalDays:
      ov?.checkIntervalDaysOverride ?? profile?.recommendedCheckIntervalDays ?? 7,
    isCheckIntervalOverridden: Boolean(ov?.checkIntervalDaysOverride),
    recommendedCheckMethod:
      ov?.checkMethodOverride ?? profile?.recommendedCheckMethod ?? 'Fingerprobe',
    fertilizingGuidance:
      ov?.fertilizingGuidanceOverride ?? profile?.fertilizingGuidance ?? null,
    seasonalGrowthNotes: profile?.seasonalGrowthNotes ?? null,
    growthPhase: ov?.growthPhaseOverride ?? 'Unknown',
    profileDataSource: profile?.dataSource ?? null,
    profileSourceUpdatedAtUtc: profile?.sourceUpdatedAtUtc ?? null,
    profileUncertaintyNotes: profile?.uncertaintyNotes ?? null
  };
}

function computeContainerConflict(
  state: DemoStoreState,
  containerId: string | null
): ContainerConflict {
  if (!containerId) {
    return { hasConflict: false, conflictSummary: null, conflictingPreferences: [] };
  }

  const members = state.plants.filter((p) => !p.isArchived && p.containerId === containerId);
  const prefs = new Set<MoisturePreference>();
  for (const m of members) {
    const sp = state.speciesProfiles.find((s) => s.id === m.speciesProfileId) ?? null;
    const pref = buildEffectiveProfile(m, sp).moisturePreference;
    if (pref !== 'Unknown') {
      prefs.add(pref);
    }
  }

  if (prefs.has('DryBetweenWaterings') && prefs.has('ConsistentlyMoist')) {
    return {
      hasConflict: true,
      conflictSummary:
        'Gegensätzlicher Feuchtebedarf im gemeinsamen Gefäß (durchtrocknen lassen vs. gleichmäßig feucht). Automatische Gießempfehlung bewusst ausgesetzt.',
      conflictingPreferences: Array.from(prefs)
    };
  }

  return { hasConflict: false, conflictSummary: null, conflictingPreferences: [] };
}

function buildSensorSummary(sensor: DemoSensorRecord): SensorSummary {
  const activeAssignment = sensor.assignments.find((a) => a.isActive) ?? null;
  const activeCalibration = sensor.calibrations.find((c) => c.isActive) ?? null;
  const sorted = [...sensor.measurements].sort(
    (a, b) => new Date(b.observedAtUtc).getTime() - new Date(a.observedAtUtc).getTime()
  );
  const latestMoisture = sorted.find((m) => m.metricType === 'soil_moisture') ?? null;
  const latestBattery = sorted.find((m) => m.metricType === 'battery') ?? null;
  const lastSeenAtUtc = sorted[0]?.observedAtUtc ?? null;

  let freshness: SensorFreshness = 'NoData';
  if (lastSeenAtUtc) {
    const ageMinutes = (Date.now() - new Date(lastSeenAtUtc).getTime()) / 60000;
    freshness = ageMinutes <= sensor.staleAfterMinutes ? 'Current' : 'Stale';
  }

  return {
    id: sensor.id,
    sourceSystem: sensor.sourceSystem,
    externalDeviceId: sensor.externalDeviceId,
    displayName: sensor.displayName,
    sensorKind: sensor.sensorKind,
    staleAfterMinutes: sensor.staleAfterMinutes,
    availability: lastSeenAtUtc ? 'Online' : 'Unknown',
    freshness,
    lastSeenAtUtc,
    isActive: sensor.isActive,
    activeAssignment,
    activeCalibration,
    latestMoistureMeasurement: latestMoisture,
    latestBatteryMeasurement: latestBattery
  };
}

function evaluateCalibratedMoisture(sensor: SensorSummary): MoistureStatus {
  const cal = sensor.activeCalibration;
  const meas = sensor.latestMoistureMeasurement;
  if (!cal || !meas || sensor.freshness !== 'Current') {
    return 'Unknown';
  }

  const span = cal.wetRawValue - cal.dryRawValue;
  if (Math.abs(span) < 1e-6) {
    return 'Unknown';
  }

  const ratio = (meas.rawValue - cal.dryRawValue) / span;
  if (ratio < 0.2) {
    return 'Dry';
  }
  if (ratio < 0.4) {
    return 'SlightlyMoist';
  }
  if (ratio < 0.72) {
    return 'Optimal';
  }
  if (ratio < 0.9) {
    return 'Moist';
  }
  return 'TooWet';
}

function buildAssessment(state: DemoStoreState, plant: DemoPlantRecord): PlantCareAssessment {
  const sp = state.speciesProfiles.find((s) => s.id === plant.speciesProfileId) ?? null;
  const container = state.containers.find((c) => c.id === plant.containerId) ?? null;
  const effectiveSubstrate = container?.substrateType ?? plant.substrateType;
  const effectiveProfile = buildEffectiveProfile(plant, sp);
  const conflict = computeContainerConflict(state, plant.containerId);

  const potEvents = state.careEvents
    .filter((e) => e.plantId === plant.id && !e.isCancelled && (e.target ?? 'Pot') === 'Pot')
    .sort((a, b) => new Date(b.occurredAtUtc).getTime() - new Date(a.occurredAtUtc).getTime());

  const lastWatering = potEvents.find((e) => e.eventType === 'Watering') ?? null;
  const lastFertilizing =
    potEvents.find((e) => e.eventType === 'Fertilizing' || Boolean(e.fertilizerId)) ?? null;
  const lastRepotting = potEvents.find((e) => e.eventType === 'Repotting') ?? null;
  const daysSinceWatering = daysBetween(lastWatering?.occurredAtUtc ?? null);

  const potChecks = state.manualChecks
    .filter(
      (c) =>
        (c.plantId === plant.id || (plant.containerId && c.containerId === plant.containerId)) &&
        (c.target ?? 'Pot') === 'Pot'
    )
    .sort((a, b) => new Date(b.observedAtUtc).getTime() - new Date(a.observedAtUtc).getTime());
  const latestCheck = potChecks[0] ?? null;

  const activeSensorRec =
    state.sensors.find(
      (s) =>
        s.isActive &&
        s.assignments.some(
          (a) =>
            a.isActive &&
            (a.plantId === plant.id || (plant.containerId && a.containerId === plant.containerId))
        )
    ) ?? null;
  const sensorSummary = activeSensorRec ? buildSensorSummary(activeSensorRec) : null;

  let moistureStatus: MoistureStatus = 'Unknown';
  let moistureDataSource: PlantCareAssessment['moistureDataSource'] = 'None';
  let moistureObservedAtUtc: string | null = null;
  let dataBasisLabel = 'Sensorlos · Pflegehistorie';
  let recommendedAction: RecommendedActionType = 'None';
  let recommendationReason = 'Keine akute Maßnahme erforderlich.';

  if (sensorSummary && sensorSummary.freshness === 'Current' && sensorSummary.activeCalibration) {
    moistureStatus = evaluateCalibratedMoisture(sensorSummary);
    moistureDataSource = 'Sensor';
    moistureObservedAtUtc = sensorSummary.latestMoistureMeasurement?.observedAtUtc ?? null;
    dataBasisLabel = `Sensor (${sensorSummary.displayName}, kalibriert)`;
  } else if (latestCheck && (daysBetween(latestCheck.observedAtUtc) ?? 99) <= 4) {
    moistureStatus = latestCheck.moistureStatus;
    moistureDataSource = 'ManualCheck';
    moistureObservedAtUtc = latestCheck.observedAtUtc;
    dataBasisLabel = 'Manuelle Prüfung';
  }

  const checkInterval = effectiveProfile.checkIntervalDays ?? 7;

  if (plant.isArchived) {
    recommendedAction = 'None';
    recommendationReason = 'Pflanze ist archiviert.';
  } else if (conflict.hasConflict) {
    recommendedAction = 'CheckMoisture';
    recommendationReason =
      conflict.conflictSummary ?? 'Gefäßkonflikt – bitte manuell prüfen.';
  } else if (moistureStatus === 'TooWet') {
    recommendedAction = 'HoldWatering';
    recommendationReason = 'Substrat ist aktuell zu nass – vorerst nicht gießen.';
  } else if (moistureStatus === 'Dry') {
    recommendedAction = 'Water';
    recommendationReason = 'Substrat wurde als trocken erkannt – Gießen empfohlen.';
  } else if (moistureDataSource === 'Sensor' && moistureStatus !== 'Unknown') {
    recommendedAction = 'None';
    recommendationReason = 'Aktueller kalibrierter Sensorwert liegt im guten Bereich.';
  } else if (daysSinceWatering === null || daysSinceWatering >= checkInterval) {
    recommendedAction = 'CheckMoisture';
    recommendationReason =
      daysSinceWatering === null
        ? 'Noch kein Gießereignis dokumentiert – bitte Substratfeuchte prüfen.'
        : `Letztes Gießen vor ${daysSinceWatering} Tagen (Prüfintervall: ${checkInterval} Tage) – bitte Feuchte prüfen.`;
  } else {
    recommendedAction = 'None';
    recommendationReason = `Letztes Gießen vor ${daysSinceWatering} Tagen (nächste Prüfung in ${Math.max(1, checkInterval - daysSinceWatering)} Tagen).`;
  }

  // Moss pole assessment (independent from pot!)
  let mossPole: MossPoleAssessment | null = null;
  if (plant.hasMossPole) {
    const mpInterval = plant.mossPoleCheckIntervalDays ?? 4;
    const mpEvents = state.careEvents
      .filter((e) => e.plantId === plant.id && !e.isCancelled && e.target === 'MossPole')
      .sort((a, b) => new Date(b.occurredAtUtc).getTime() - new Date(a.occurredAtUtc).getTime());
    const mpLastWater = mpEvents.find((e) => e.eventType === 'Watering') ?? null;
    const mpDays = daysBetween(mpLastWater?.occurredAtUtc ?? null);
    const mpChecks = state.manualChecks
      .filter((c) => c.plantId === plant.id && c.target === 'MossPole')
      .sort((a, b) => new Date(b.observedAtUtc).getTime() - new Date(a.observedAtUtc).getTime());
    const mpCheck = mpChecks[0] ?? null;

    let mpStatus: MoistureStatus = 'Unknown';
    let mpSource: MossPoleAssessment['moistureDataSource'] = 'None';
    let mpObs: string | null = null;
    if (mpCheck && (daysBetween(mpCheck.observedAtUtc) ?? 99) <= 3) {
      mpStatus = mpCheck.moistureStatus;
      mpSource = 'ManualCheck';
      mpObs = mpCheck.observedAtUtc;
    }

    let mpAction: RecommendedActionType = 'None';
    let mpReason = 'Moosstab wurde kürzlich befeuchtet.';
    if (mpStatus === 'TooWet') {
      mpAction = 'HoldWatering';
      mpReason = 'Moosstab ist sehr nass – erst leicht abtrocknen lassen.';
    } else if (mpStatus === 'Dry') {
      mpAction = 'Water';
      mpReason = 'Moosstab ist trocken – bitte befeuchten.';
    } else if (mpDays === null || mpDays >= mpInterval) {
      mpAction = 'CheckMoisture';
      mpReason =
        mpDays === null
          ? 'Moosstab noch nicht dokumentiert – bitte Feuchte prüfen.'
          : `Moosstab zuletzt vor ${mpDays} Tagen befeuchtet (Prüfintervall: ${mpInterval} Tage).`;
    }

    mossPole = {
      substrateType: plant.mossPoleSubstrateType,
      checkIntervalDays: mpInterval,
      moistureStatus: mpStatus,
      moistureDataSource: mpSource,
      recommendedAction: mpAction,
      dataBasisLabel: mpSource === 'ManualCheck' ? 'Moosstab · Manuelle Prüfung' : 'Moosstab · Pflegehistorie',
      recommendationReason: mpReason,
      lastWateredAtUtc: mpLastWater?.occurredAtUtc ?? null,
      daysSinceLastWatering: mpDays,
      moistureObservedAtUtc: mpObs
    };
  }

  const suitability = computeSensorSuitability(effectiveSubstrate);
  return {
    moistureStatus,
    moistureDataSource,
    recommendedAction,
    dataBasisLabel,
    recommendationReason,
    lastWateredAtUtc: lastWatering?.occurredAtUtc ?? null,
    daysSinceLastWatering: daysSinceWatering,
    lastFertilizedAtUtc: lastFertilizing?.occurredAtUtc ?? null,
    lastRepottedAtUtc: lastRepotting?.occurredAtUtc ?? null,
    fertilizingStatusNote: effectiveProfile.fertilizingGuidance,
    substrateSensorSuitability: suitability,
    effectiveProfile,
    containerConflict: conflict.hasConflict ? conflict : null,
    sensorFreshness: sensorSummary?.freshness ?? 'NoData',
    moistureObservedAtUtc,
    sensorDisplayName: sensorSummary?.displayName ?? null,
    latestMoistureRawValue: sensorSummary?.latestMoistureMeasurement?.rawValue ?? null,
    latestMoistureUnit: sensorSummary?.latestMoistureMeasurement?.unit ?? null,
    isSensorCalibrated: Boolean(sensorSummary?.activeCalibration),
    sensorSuitabilityWarning:
      suitability === 'NotRecommended'
        ? 'Für dieses grobe Substrat werden Bodensensoren nicht empfohlen.'
        : null,
    adaptiveInterval: plant.profileOverride?.adaptiveIntervalEnabled
      ? {
          baseIntervalDays: checkInterval,
          effectiveIntervalDays: checkInterval,
          isEnabled: true,
          wasAdjusted: false,
          blockedByGuardrail: false,
          explanation: 'Demo-Modus: Adaptives Intervall aktiv (bisher keine Anpassung nötig).'
        }
      : null,
    mossPole
  };
}

function buildPlantSummary(state: DemoStoreState, plant: DemoPlantRecord): PlantSummary {
  const primaryLabel = computePrimaryLabel(plant);
  const container = state.containers.find((c) => c.id === plant.containerId) ?? null;
  const photos = state.photos
    .filter((ph) => ph.plantId === plant.id)
    .sort((a, b) => new Date(b.capturedAtUtc).getTime() - new Date(a.capturedAtUtc).getTime());
  const latestPhoto = photos[0] ?? null;

  return {
    id: plant.id,
    primaryLabel,
    secondaryLabel: computeSecondaryLabel(plant, primaryLabel),
    nickname: plant.nickname,
    speciesName: plant.speciesName,
    commonName: plant.commonName,
    speciesProfileId: plant.speciesProfileId,
    containerId: plant.containerId,
    containerName: container?.name ?? null,
    locationName: plant.locationName,
    substrateType: plant.substrateType,
    effectiveSubstrateType: container?.substrateType ?? plant.substrateType,
    isArchived: plant.isArchived,
    createdAtUtc: plant.createdAtUtc,
    assessment: buildAssessment(state, plant),
    hasMossPole: plant.hasMossPole,
    mossPoleSubstrateType: plant.mossPoleSubstrateType,
    mossPoleCheckIntervalDays: plant.mossPoleCheckIntervalDays,
    primaryPhotoId: latestPhoto?.id ?? null,
    primaryPhotoThumbnailUrl: latestPhoto?.thumbnailUrl ?? null
  };
}

function buildPlantDetail(state: DemoStoreState, plant: DemoPlantRecord): PlantDetail {
  const summary = buildPlantSummary(state, plant);
  const sp = state.speciesProfiles.find((s) => s.id === plant.speciesProfileId) ?? null;
  const container = state.containers.find((c) => c.id === plant.containerId) ?? null;
  const activeSensorRec =
    state.sensors.find(
      (s) =>
        s.isActive &&
        s.assignments.some(
          (a) =>
            a.isActive &&
            (a.plantId === plant.id || (plant.containerId && a.containerId === plant.containerId))
        )
    ) ?? null;

  return {
    ...summary,
    speciesProfile: sp,
    substrateNotes: plant.substrateNotes,
    effectiveSubstrateNotes: container?.substrateNotes ?? plant.substrateNotes,
    notes: plant.notes,
    archivedAtUtc: plant.archivedAtUtc,
    updatedAtUtc: plant.updatedAtUtc,
    profileOverride: plant.profileOverride,
    locationHistory: plant.locationHistory,
    careEvents: state.careEvents
      .filter((e) => e.plantId === plant.id)
      .sort((a, b) => new Date(b.occurredAtUtc).getTime() - new Date(a.occurredAtUtc).getTime()),
    manualChecks: state.manualChecks
      .filter((c) => c.plantId === plant.id || (plant.containerId && c.containerId === plant.containerId))
      .sort((a, b) => new Date(b.observedAtUtc).getTime() - new Date(a.observedAtUtc).getTime()),
    activeSensor: activeSensorRec ? buildSensorSummary(activeSensorRec) : null
  };
}

function buildTasks(state: DemoStoreState, includeSnoozed: boolean): CareTask[] {
  const now = Date.now();
  const tasks: CareTask[] = [];

  for (const plant of state.plants.filter((p) => !p.isArchived)) {
    const summary = buildPlantSummary(state, plant);
    const a = summary.assessment;

    const pushTask = (
      category: CareTaskCategory,
      priority: CareTask['priority'],
      title: string,
      reason: string,
      dataBasisLabel: string,
      resolvingActionHint: string
    ) => {
      const snooze = state.snoozes.find(
        (s) =>
          s.plantId === plant.id &&
          s.category === category &&
          new Date(s.snoozedUntilUtc).getTime() > now
      );
      if (snooze && !includeSnoozed) {
        return;
      }
      tasks.push({
        plantId: plant.id,
        plantLabel: summary.primaryLabel,
        locationName: plant.locationName,
        category,
        priority,
        title,
        reason,
        dataBasisLabel,
        resolvingActionHint,
        isSnoozed: Boolean(snooze),
        snoozedUntilUtc: snooze?.snoozedUntilUtc ?? null,
        snoozeReason: snooze?.reason ?? null
      });
    };

    if (a.containerConflict?.hasConflict) {
      pushTask(
        'ContainerConflict',
        'Critical',
        'Gefäßkonflikt prüfen',
        a.containerConflict.conflictSummary ?? 'Unterschiedlicher Wasserbedarf im gemeinsamen Gefäß.',
        'Gemeinsames Gefäß',
        'Pflanzen getrennt pflegen oder in eigene Gefäße umtopfen.'
      );
    } else if (a.recommendedAction === 'Water') {
      pushTask(
        'Water',
        'CareRecommended',
        'Gießen empfohlen',
        a.recommendationReason,
        a.dataBasisLabel,
        'Gießereignis erfassen.'
      );
    } else if (a.recommendedAction === 'HoldWatering') {
      pushTask(
        'HoldWateringWarning',
        'Critical',
        'Nicht gießen (zu nass)',
        a.recommendationReason,
        a.dataBasisLabel,
        'Substrat abtrocknen lassen und erneut prüfen.'
      );
    } else if (a.recommendedAction === 'CheckMoisture') {
      pushTask(
        'CheckMoisture',
        'Check',
        'Substratfeuchte prüfen',
        a.recommendationReason,
        a.dataBasisLabel,
        'Manuelle Prüfung oder Gießereignis erfassen.'
      );
    }

    if (a.mossPole && a.mossPole.recommendedAction !== 'None') {
      const mpCat: CareTaskCategory =
        a.mossPole.recommendedAction === 'Water'
          ? 'WaterMossPole'
          : a.mossPole.recommendedAction === 'HoldWatering'
            ? 'HoldMossPoleWateringWarning'
            : 'CheckMossPole';
      pushTask(
        mpCat,
        a.mossPole.recommendedAction === 'HoldWatering' ? 'Critical' : 'Check',
        mpCat === 'WaterMossPole'
          ? 'Moosstab befeuchten'
          : mpCat === 'HoldMossPoleWateringWarning'
            ? 'Moosstab nicht gießen'
            : 'Moosstab prüfen',
        a.mossPole.recommendationReason,
        a.mossPole.dataBasisLabel,
        'Moosstab-Prüfung oder Befeuchtung dokumentieren.'
      );
    }
  }

  return tasks;
}

function buildContainers(state: DemoStoreState): PlantContainer[] {
  return state.containers.map((c) => {
    const members = state.plants
      .filter((p) => p.containerId === c.id)
      .map((p) => {
        const sp = state.speciesProfiles.find((s) => s.id === p.speciesProfileId) ?? null;
        const primary = computePrimaryLabel(p);
        return {
          plantId: p.id,
          primaryLabel: primary,
          secondaryLabel: computeSecondaryLabel(p, primary),
          isArchived: p.isArchived,
          effectiveMoisturePreference: buildEffectiveProfile(p, sp).moisturePreference
        };
      });
    return {
      ...c,
      conflict: computeContainerConflict(state, c.id),
      plants: members
    };
  });
}

function buildSensorDetail(sensor: DemoSensorRecord): SensorDetail {
  return {
    ...buildSensorSummary(sensor),
    createdAtUtc: sensor.createdAtUtc,
    updatedAtUtc: sensor.updatedAtUtc,
    assignments: [...sensor.assignments],
    calibrations: [...sensor.calibrations],
    recentMeasurements: [...sensor.measurements].sort(
      (a, b) => new Date(b.observedAtUtc).getTime() - new Date(a.observedAtUtc).getTime()
    )
  };
}

export const demoBackendInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/')) {
    return next(req);
  }

  const state = loadState();
  const path = req.url.split('?')[0];
  const method = req.method.toUpperCase();
  const nowIso = new Date().toISOString();

  // --- Auth (Demo mode is always open without login gate) ---
  if (path === '/api/v1/auth/status' && method === 'GET') {
    const status: AuthStatus = {
      authMode: 'LocalTrusted',
      isAuthRequired: false,
      isAuthenticated: true,
      username: 'demo',
      displayName: 'Demo-Modus',
      hasConfiguredUser: false
    };
    return ok(status);
  }

  // --- Plants ---
  if (path === '/api/v1/plants/locations' && method === 'GET') {
    const locs = Array.from(
      new Set(state.plants.map((p) => p.locationName).filter((x): x is string => Boolean(x?.trim())))
    ).sort();
    return ok(locs);
  }

  if (path === '/api/v1/plants' && method === 'GET') {
    const search = (req.params.get('search') ?? '').trim().toLowerCase();
    const location = (req.params.get('location') ?? '').trim();
    const includeArchived = req.params.get('includeArchived') === 'true';

    const list = state.plants
      .filter((p) => includeArchived || !p.isArchived)
      .filter((p) => !location || p.locationName === location)
      .map((p) => buildPlantSummary(state, p))
      .filter((s) => {
        if (!search) {
          return true;
        }
        const hay = [
          s.primaryLabel,
          s.secondaryLabel,
          s.nickname,
          s.speciesName,
          s.commonName,
          s.locationName,
          s.containerName
        ]
          .filter(Boolean)
          .join(' ')
          .toLowerCase();
        return hay.includes(search);
      });

    return ok(list);
  }

  if (path === '/api/v1/plants' && method === 'POST') {
    const body = req.body as UpsertPlantRequest;
    const created: DemoPlantRecord = {
      id: newId('plant'),
      nickname: body.nickname ?? null,
      speciesName: body.speciesName ?? null,
      commonName: body.commonName ?? null,
      speciesProfileId: body.speciesProfileId ?? null,
      containerId: body.containerId ?? null,
      locationName: body.locationName ?? null,
      substrateType: body.substrateType ?? 'Unknown',
      substrateNotes: body.substrateNotes ?? null,
      notes: body.notes ?? null,
      isArchived: false,
      archivedAtUtc: null,
      createdAtUtc: nowIso,
      updatedAtUtc: nowIso,
      hasMossPole: Boolean(body.hasMossPole),
      mossPoleSubstrateType: body.mossPoleSubstrateType ?? 'SphagnumMoss',
      mossPoleCheckIntervalDays: body.mossPoleCheckIntervalDays ?? null,
      profileOverride: null,
      locationHistory: []
    };
    state.plants.unshift(created);
    saveState(state);
    return ok(buildPlantDetail(state, created), 201);
  }

  const plantMatch = path.match(/^\/api\/v1\/plants\/([^/]+)$/);
  if (plantMatch) {
    const plantId = decodeURIComponent(plantMatch[1]);
    const plant = state.plants.find((p) => p.id === plantId);
    if (!plant) {
      return ok({ title: 'Pflanze nicht gefunden' }, 404);
    }

    if (method === 'GET') {
      return ok(buildPlantDetail(state, plant));
    }

    if (method === 'PUT') {
      const body = req.body as UpsertPlantRequest;
      if ((plant.locationName ?? null) !== (body.locationName ?? null)) {
        plant.locationHistory.unshift({
          id: newId('loc'),
          previousLocationName: plant.locationName,
          newLocationName: body.locationName ?? null,
          changedAtUtc: nowIso
        });
      }
      plant.nickname = body.nickname ?? null;
      plant.speciesName = body.speciesName ?? null;
      plant.commonName = body.commonName ?? null;
      plant.speciesProfileId = body.speciesProfileId ?? null;
      plant.containerId = body.containerId ?? null;
      plant.locationName = body.locationName ?? null;
      plant.substrateType = body.substrateType ?? 'Unknown';
      plant.substrateNotes = body.substrateNotes ?? null;
      plant.notes = body.notes ?? null;
      plant.hasMossPole = Boolean(body.hasMossPole);
      plant.mossPoleSubstrateType = body.mossPoleSubstrateType ?? 'SphagnumMoss';
      plant.mossPoleCheckIntervalDays = body.mossPoleCheckIntervalDays ?? null;
      plant.updatedAtUtc = nowIso;
      saveState(state);
      return ok(buildPlantDetail(state, plant));
    }
  }

  const plantActionMatch = path.match(/^\/api\/v1\/plants\/([^/]+)\/(archive|restore|profile-override|waterings|care-events|photos)$/);
  if (plantActionMatch) {
    const plantId = decodeURIComponent(plantActionMatch[1]);
    const action = plantActionMatch[2];
    const plant = state.plants.find((p) => p.id === plantId);
    if (!plant) {
      return ok({ title: 'Pflanze nicht gefunden' }, 404);
    }

    if (action === 'archive' && method === 'POST') {
      plant.isArchived = true;
      plant.archivedAtUtc = nowIso;
      plant.updatedAtUtc = nowIso;
      saveState(state);
      return ok(buildPlantDetail(state, plant));
    }

    if (action === 'restore' && method === 'POST') {
      plant.isArchived = false;
      plant.archivedAtUtc = null;
      plant.updatedAtUtc = nowIso;
      saveState(state);
      return ok(buildPlantDetail(state, plant));
    }

    if (action === 'profile-override' && method === 'PUT') {
      const body = req.body as UpdatePlantProfileOverrideRequest;
      plant.profileOverride = {
        ...body,
        updatedAtUtc: nowIso
      };
      plant.updatedAtUtc = nowIso;
      saveState(state);
      return ok(buildPlantDetail(state, plant));
    }

    if (action === 'waterings' && method === 'POST') {
      const body = req.body as RecordWateringRequest;
      const ev: CareEvent = {
        id: newId('ce'),
        plantId: plant.id,
        containerId: plant.containerId,
        eventType: 'Watering',
        customEventLabel: null,
        occurredAtUtc: body.occurredAtUtc ?? nowIso,
        recordedAtUtc: nowIso,
        updatedAtUtc: null,
        waterAmountMl: body.waterAmountMl ?? null,
        fertilizerId: null,
        fertilizerName: null,
        dosageText: null,
        repottingPreFertilized: null,
        preFertilizedDurationWeeks: null,
        newSubstrateType: null,
        notes: body.notes ?? null,
        isCancelled: false,
        cancelledAtUtc: null,
        cancellationReason: null,
        target: body.target ?? 'Pot'
      };
      state.careEvents.unshift(ev);
      saveState(state);
      return ok(ev, 201);
    }

    if (action === 'care-events' && method === 'POST') {
      const body = req.body as CreateCareEventRequest;
      const fert = state.fertilizers.find((f) => f.id === body.fertilizerId) ?? null;
      const ev: CareEvent = {
        id: newId('ce'),
        plantId: plant.id,
        containerId: plant.containerId,
        eventType: body.eventType,
        customEventLabel: body.customEventLabel ?? null,
        occurredAtUtc: body.occurredAtUtc ?? nowIso,
        recordedAtUtc: nowIso,
        updatedAtUtc: null,
        waterAmountMl: body.waterAmountMl ?? null,
        fertilizerId: body.fertilizerId ?? null,
        fertilizerName: fert?.name ?? null,
        dosageText: body.dosageText ?? null,
        repottingPreFertilized: body.repottingPreFertilized ?? null,
        preFertilizedDurationWeeks: body.preFertilizedDurationWeeks ?? null,
        newSubstrateType: body.newSubstrateType ?? null,
        notes: body.notes ?? null,
        isCancelled: false,
        cancelledAtUtc: null,
        cancellationReason: null,
        target: body.target ?? 'Pot'
      };
      if (body.eventType === 'Repotting' && body.newSubstrateType) {
        plant.substrateType = body.newSubstrateType;
      }
      state.careEvents.unshift(ev);
      saveState(state);
      return ok(ev, 201);
    }

    if (action === 'photos' && method === 'GET') {
      return ok(
        state.photos
          .filter((ph) => ph.plantId === plant.id)
          .sort((a, b) => new Date(b.capturedAtUtc).getTime() - new Date(a.capturedAtUtc).getTime())
      );
    }

    if (action === 'photos' && method === 'POST') {
      const form = req.body as FormData;
      const file = form.get('file') as File | null;
      const capturedAtUtc = (form.get('capturedAtUtc') as string | null) || nowIso;
      const careEventId = (form.get('careEventId') as string | null) || null;
      const notes = (form.get('notes') as string | null) || null;
      const objectUrl = file && typeof URL !== 'undefined' ? URL.createObjectURL(file) : 'logo.png';
      const photo: PlantPhoto = {
        id: newId('photo'),
        plantId: plant.id,
        careEventId,
        originalFileName: file?.name ?? 'demo-photo.jpg',
        contentType: file?.type || 'image/jpeg',
        fileSizeBytes: file?.size ?? 120000,
        thumbnailSizeBytes: Math.round((file?.size ?? 120000) * 0.2),
        widthPx: 800,
        heightPx: 600,
        capturedAtUtc,
        uploadedAtUtc: nowIso,
        notes,
        originalUrl: objectUrl,
        thumbnailUrl: objectUrl
      };
      state.photos.unshift(photo);
      saveState(state);
      return ok(photo, 201);
    }
  }

  // --- Care events (bulk, update, cancel) ---
  if (path === '/api/v1/care-events/bulk' && method === 'POST') {
    const body = req.body as BulkCareEventsRequest;
    const createdEvents: CareEvent[] = [];
    for (const item of body.items) {
      const plant = state.plants.find((p) => p.id === item.plantId);
      if (!plant) {
        continue;
      }
      const fertId = item.fertilizerId ?? body.defaultFertilizerId ?? null;
      const fert = state.fertilizers.find((f) => f.id === fertId) ?? null;
      const ev: CareEvent = {
        id: newId('ce'),
        plantId: plant.id,
        containerId: plant.containerId,
        eventType: body.eventType,
        customEventLabel: null,
        occurredAtUtc: body.occurredAtUtc ?? nowIso,
        recordedAtUtc: nowIso,
        updatedAtUtc: null,
        waterAmountMl: item.waterAmountMl ?? null,
        fertilizerId: fertId,
        fertilizerName: fert?.name ?? null,
        dosageText: item.dosageText ?? body.defaultDosageText ?? null,
        repottingPreFertilized: null,
        preFertilizedDurationWeeks: null,
        newSubstrateType: null,
        notes: item.notes ?? body.defaultNotes ?? null,
        isCancelled: false,
        cancelledAtUtc: null,
        cancellationReason: null,
        target: body.target ?? 'Pot'
      };
      state.careEvents.unshift(ev);
      createdEvents.push(ev);
    }
    saveState(state);
    const result: BulkCareEventsResult = {
      createdCount: createdEvents.length,
      events: createdEvents
    };
    return ok(result, 201);
  }

  const careEventMatch = path.match(/^\/api\/v1\/care-events\/([^/]+)(\/cancel)?$/);
  if (careEventMatch) {
    const eventId = decodeURIComponent(careEventMatch[1]);
    const isCancel = Boolean(careEventMatch[2]);
    const ev = state.careEvents.find((e) => e.id === eventId);
    if (!ev) {
      return ok({ title: 'Pflegeereignis nicht gefunden' }, 404);
    }
    if (isCancel && method === 'POST') {
      const body = req.body as { reason?: string | null };
      ev.isCancelled = true;
      ev.cancelledAtUtc = nowIso;
      ev.cancellationReason = body?.reason ?? null;
      saveState(state);
      return ok(ev);
    }
    if (!isCancel && method === 'PUT') {
      const body = req.body as UpdateCareEventRequest;
      const fert = state.fertilizers.find((f) => f.id === body.fertilizerId) ?? null;
      ev.occurredAtUtc = body.occurredAtUtc;
      ev.waterAmountMl = body.waterAmountMl ?? null;
      ev.fertilizerId = body.fertilizerId ?? null;
      ev.fertilizerName = fert?.name ?? null;
      ev.dosageText = body.dosageText ?? null;
      ev.notes = body.notes ?? null;
      ev.updatedAtUtc = nowIso;
      saveState(state);
      return ok(ev);
    }
  }

  // --- Manual Checks ---
  if (path === '/api/v1/manual-checks' && method === 'POST') {
    const body = req.body as RecordManualCheckRequest;
    const mc: ManualCheck = {
      id: newId('mc'),
      plantId: body.plantId ?? null,
      containerId: body.containerId ?? null,
      observedAtUtc: body.observedAtUtc ?? nowIso,
      recordedAtUtc: nowIso,
      checkMethod: body.checkMethod ?? null,
      moistureStatus: body.moistureStatus,
      notes: body.notes ?? null,
      target: body.target ?? 'Pot'
    };
    state.manualChecks.unshift(mc);
    saveState(state);
    return ok(mc, 201);
  }

  // --- Species Profiles ---
  if (path === '/api/v1/species-profiles' && method === 'GET') {
    const q = (req.params.get('q') ?? '').trim().toLowerCase();
    const list = state.speciesProfiles.filter(
      (s) =>
        !q ||
        s.botanicalName.toLowerCase().includes(q) ||
        (s.commonNameDe ?? '').toLowerCase().includes(q)
    );
    return ok(list);
  }

  if (path === '/api/v1/species-profiles/import' && method === 'POST') {
    const body = req.body as { profiles: ImportSpeciesProfileItem[] };
    let createdCount = 0;
    let updatedCount = 0;
    for (const item of body.profiles ?? []) {
      const existing = state.speciesProfiles.find(
        (s) => s.botanicalName.toLowerCase() === item.botanicalName.trim().toLowerCase()
      );
      if (existing) {
        Object.assign(existing, item, { dataSource: item.dataSource || 'Import (Demo)' });
        updatedCount++;
      } else {
        state.speciesProfiles.push({
          id: newId('sp'),
          botanicalName: item.botanicalName.trim(),
          commonNameDe: item.commonNameDe ?? null,
          moisturePreference: item.moisturePreference,
          recommendedCheckIntervalDays: item.recommendedCheckIntervalDays ?? null,
          recommendedCheckMethod: item.recommendedCheckMethod ?? null,
          preferredSubstrateType: item.preferredSubstrateType ?? null,
          fertilizingGuidance: item.fertilizingGuidance ?? null,
          seasonalGrowthNotes: item.seasonalGrowthNotes ?? null,
          dataSource: item.dataSource || 'Import (Demo)',
          sourceUpdatedAtUtc: item.sourceUpdatedAtUtc ?? nowIso,
          uncertaintyNotes: item.uncertaintyNotes ?? null
        });
        createdCount++;
      }
    }
    saveState(state);
    const result: ImportSpeciesProfilesResult = {
      createdCount,
      updatedCount,
      profiles: state.speciesProfiles
    };
    return ok(result);
  }

  // --- Containers ---
  if (path === '/api/v1/containers' && method === 'GET') {
    return ok(buildContainers(state));
  }

  if (path === '/api/v1/containers' && method === 'POST') {
    const body = req.body as UpsertContainerRequest;
    const created = {
      id: newId('cnt'),
      name: body.name,
      locationName: body.locationName ?? null,
      substrateType: body.substrateType,
      substrateNotes: body.substrateNotes ?? null,
      notes: body.notes ?? null,
      createdAtUtc: nowIso,
      updatedAtUtc: nowIso
    };
    state.containers.push(created);
    saveState(state);
    return ok(buildContainers(state).find((c) => c.id === created.id)!, 201);
  }

  const containerMatch = path.match(/^\/api\/v1\/containers\/([^/]+)$/);
  if (containerMatch && method === 'PUT') {
    const id = decodeURIComponent(containerMatch[1]);
    const c = state.containers.find((x) => x.id === id);
    if (!c) {
      return ok({ title: 'Gefäß nicht gefunden' }, 404);
    }
    const body = req.body as UpsertContainerRequest;
    c.name = body.name;
    c.locationName = body.locationName ?? null;
    c.substrateType = body.substrateType;
    c.substrateNotes = body.substrateNotes ?? null;
    c.notes = body.notes ?? null;
    c.updatedAtUtc = nowIso;
    saveState(state);
    return ok(buildContainers(state).find((x) => x.id === id)!);
  }

  // --- Fertilizers ---
  if (path === '/api/v1/fertilizers' && method === 'GET') {
    return ok(state.fertilizers);
  }

  if (path === '/api/v1/fertilizers' && method === 'POST') {
    const body = req.body as UpsertFertilizerRequest;
    const fert: Fertilizer = {
      id: newId('fert'),
      name: body.name,
      type: body.type,
      npkRatio: body.npkRatio ?? null,
      effectDurationDays: body.effectDurationDays ?? null,
      dosageGuidance: body.dosageGuidance ?? null,
      notes: body.notes ?? null,
      createdAtUtc: nowIso,
      updatedAtUtc: nowIso
    };
    state.fertilizers.push(fert);
    saveState(state);
    return ok(fert, 201);
  }

  const fertMatch = path.match(/^\/api\/v1\/fertilizers\/([^/]+)$/);
  if (fertMatch && method === 'PUT') {
    const id = decodeURIComponent(fertMatch[1]);
    const fert = state.fertilizers.find((f) => f.id === id);
    if (!fert) {
      return ok({ title: 'Dünger nicht gefunden' }, 404);
    }
    const body = req.body as UpsertFertilizerRequest;
    Object.assign(fert, body, { updatedAtUtc: nowIso });
    saveState(state);
    return ok(fert);
  }

  // --- Sensors ---
  if (path === '/api/v1/sensors' && method === 'GET') {
    const includeInactive = req.params.get('includeInactive') !== 'false';
    return ok(
      state.sensors
        .filter((s) => includeInactive || s.isActive)
        .map((s) => buildSensorSummary(s))
    );
  }

  if (path === '/api/v1/sensors' && method === 'POST') {
    const body = req.body as CreateSensorRequest;
    const sensor: DemoSensorRecord = {
      id: newId('sensor'),
      sourceSystem: body.sourceSystem,
      externalDeviceId: body.externalDeviceId,
      displayName: body.displayName,
      sensorKind: body.sensorKind,
      staleAfterMinutes: body.staleAfterMinutes ?? 360,
      isActive: true,
      createdAtUtc: nowIso,
      updatedAtUtc: nowIso,
      assignments: [],
      calibrations: [],
      measurements: []
    };
    state.sensors.unshift(sensor);
    saveState(state);
    return ok(buildSensorDetail(sensor), 201);
  }

  const sensorMatch = path.match(
    /^\/api\/v1\/sensors\/([^/]+)(?:\/(assignments|unassign|calibrations|measurements))?$/
  );
  if (sensorMatch) {
    const sensorId = decodeURIComponent(sensorMatch[1]);
    const sub = sensorMatch[2];
    const sensor = state.sensors.find((s) => s.id === sensorId);
    if (!sensor) {
      return ok({ title: 'Sensor nicht gefunden' }, 404);
    }

    if (!sub && method === 'GET') {
      return ok(buildSensorDetail(sensor));
    }

    if (sub === 'assignments' && method === 'POST') {
      const body = req.body as AssignSensorRequest;
      for (const a of sensor.assignments) {
        if (a.isActive) {
          a.isActive = false;
          a.assignedUntilUtc = nowIso;
        }
      }
      sensor.assignments.unshift({
        id: newId('sa'),
        sensorId: sensor.id,
        plantId: body.plantId ?? null,
        containerId: body.containerId ?? null,
        assignedFromUtc: body.assignedFromUtc ?? nowIso,
        assignedUntilUtc: null,
        isActive: true,
        notes: body.notes ?? null
      });
      sensor.updatedAtUtc = nowIso;
      saveState(state);
      return ok(buildSensorDetail(sensor));
    }

    if (sub === 'unassign' && method === 'POST') {
      for (const a of sensor.assignments) {
        if (a.isActive) {
          a.isActive = false;
          a.assignedUntilUtc = nowIso;
        }
      }
      sensor.updatedAtUtc = nowIso;
      saveState(state);
      return ok(buildSensorDetail(sensor));
    }

    if (sub === 'calibrations' && method === 'POST') {
      const body = req.body as CreateSensorCalibrationRequest;
      for (const c of sensor.calibrations) {
        if (c.isActive) {
          c.isActive = false;
          c.validUntilUtc = nowIso;
        }
      }
      sensor.calibrations.unshift({
        id: newId('cal'),
        sensorId: sensor.id,
        substrateType: body.substrateType,
        validFromUtc: body.validFromUtc ?? nowIso,
        validUntilUtc: null,
        dryRawValue: body.dryRawValue,
        wetRawValue: body.wetRawValue,
        invertedScale: body.dryRawValue > body.wetRawValue,
        isActive: true,
        notes: body.notes ?? null,
        createdAtUtc: nowIso
      });
      sensor.updatedAtUtc = nowIso;
      saveState(state);
      return ok(buildSensorDetail(sensor));
    }

    if (sub === 'measurements' && method === 'GET') {
      const limit = Number(req.params.get('limit') ?? '50') || 50;
      return ok(
        [...sensor.measurements]
          .sort((a, b) => new Date(b.observedAtUtc).getTime() - new Date(a.observedAtUtc).getTime())
          .slice(0, limit)
      );
    }
  }

  // --- Tasks ---
  if (path === '/api/v1/tasks' && method === 'GET') {
    const includeSnoozed = req.params.get('includeSnoozed') !== 'false';
    return ok(buildTasks(state, includeSnoozed));
  }

  if (path === '/api/v1/tasks/snooze' && method === 'POST') {
    const body = req.body as SnoozeCareTaskRequest;
    state.snoozes = state.snoozes.filter(
      (s) => !(s.plantId === body.plantId && s.category === body.category)
    );
    state.snoozes.push({
      plantId: body.plantId,
      category: body.category,
      snoozedUntilUtc: body.snoozedUntilUtc,
      reason: body.reason ?? null
    });
    saveState(state);
    return ok({ ok: true });
  }

  const snoozeDeleteMatch = path.match(/^\/api\/v1\/tasks\/snooze\/([^/]+)\/([^/]+)$/);
  if (snoozeDeleteMatch && method === 'DELETE') {
    const plantId = decodeURIComponent(snoozeDeleteMatch[1]);
    const category = decodeURIComponent(snoozeDeleteMatch[2]);
    state.snoozes = state.snoozes.filter(
      (s) => !(s.plantId === plantId && s.category === category)
    );
    saveState(state);
    return ok(null, 204);
  }

  // --- Notifications ---
  if (path === '/api/v1/notifications' && method === 'GET') {
    const unreadOnly = req.params.get('unreadOnly') === 'true';
    const limit = Number(req.params.get('limit') ?? '50') || 50;
    return ok(
      state.notifications
        .filter((n) => !unreadOnly || !n.isRead)
        .slice(0, limit)
    );
  }

  if (path === '/api/v1/notifications/read-all' && method === 'POST') {
    let updatedCount = 0;
    for (const n of state.notifications) {
      if (!n.isRead) {
        n.isRead = true;
        n.readAtUtc = nowIso;
        updatedCount++;
      }
    }
    saveState(state);
    return ok({ updatedCount });
  }

  const notifReadMatch = path.match(/^\/api\/v1\/notifications\/([^/]+)\/read$/);
  if (notifReadMatch && method === 'POST') {
    const id = decodeURIComponent(notifReadMatch[1]);
    const n = state.notifications.find((x) => x.id === id);
    if (n) {
      n.isRead = true;
      n.readAtUtc = nowIso;
      saveState(state);
      return ok(n);
    }
    return ok({ title: 'Benachrichtigung nicht gefunden' }, 404);
  }

  if (path === '/api/v1/notifications/preferences' && method === 'GET') {
    return ok(state.notificationPreferences);
  }

  if (path === '/api/v1/notifications/preferences' && method === 'PUT') {
    const body = req.body as UpdateNotificationPreferenceRequest;
    state.notificationPreferences = { ...body, updatedAtUtc: nowIso };
    saveState(state);
    return ok(state.notificationPreferences);
  }

  if (path === '/api/v1/notifications/dispatch-summary' && method === 'POST') {
    const openTasks = buildTasks(state, false);
    const notif: NotificationRecord = {
      id: newId('notif'),
      type: 'DailySummary',
      priority: openTasks.some((t) => t.priority === 'Critical') ? 'Critical' : 'Check',
      plantId: null,
      category: null,
      title: 'Tageszusammenfassung (Demo)',
      message:
        openTasks.length === 0
          ? 'Aktuell stehen keine offenen Aufgaben an.'
          : `${openTasks.length} offene Aufgaben: ${openTasks.map((t) => `${t.plantLabel} (${t.title})`).join(', ')}.`,
      createdAtUtc: nowIso,
      isRead: false,
      readAtUtc: null,
      deliveredViaWebhook: false,
      deliveryError: null
    };
    state.notifications.unshift(notif);
    saveState(state);
    const result: NotificationDispatchResult = {
      createdCount: 1,
      suppressedDuplicateCount: 0,
      createdNotifications: [notif]
    };
    return ok(result);
  }

  // --- Photos ---
  if (path === '/api/v1/photos/storage-summary' && method === 'GET') {
    const byPlant = state.plants
      .map((p) => {
        const pPhotos = state.photos.filter((ph) => ph.plantId === p.id);
        return {
          plantId: p.id,
          plantLabel: computePrimaryLabel(p),
          photoCount: pPhotos.length,
          originalBytes: pPhotos.reduce((acc, ph) => acc + ph.fileSizeBytes, 0),
          thumbnailBytes: pPhotos.reduce((acc, ph) => acc + ph.thumbnailSizeBytes, 0)
        };
      })
      .filter((x) => x.photoCount > 0);
    const totalOriginalBytes = byPlant.reduce((acc, x) => acc + x.originalBytes, 0);
    const totalThumbnailBytes = byPlant.reduce((acc, x) => acc + x.thumbnailBytes, 0);
    const summary: PhotoStorageSummary = {
      totalPhotoCount: state.photos.length,
      totalOriginalBytes,
      totalThumbnailBytes,
      totalBytes: totalOriginalBytes + totalThumbnailBytes,
      maxUploadSizeMb: 25,
      byPlant
    };
    return ok(summary);
  }

  const photoMatch = path.match(/^\/api\/v1\/photos\/([^/]+)$/);
  if (photoMatch) {
    const photoId = decodeURIComponent(photoMatch[1]);
    const idx = state.photos.findIndex((p) => p.id === photoId);
    if (idx === -1) {
      return ok({ title: 'Foto nicht gefunden' }, 404);
    }
    if (method === 'PUT') {
      const body = req.body as UpdatePlantPhotoRequest;
      const ph = state.photos[idx];
      ph.capturedAtUtc = body.capturedAtUtc ?? ph.capturedAtUtc;
      ph.careEventId = body.careEventId ?? null;
      ph.notes = body.notes ?? null;
      saveState(state);
      return ok(ph);
    }
    if (method === 'DELETE') {
      state.photos.splice(idx, 1);
      saveState(state);
      return ok(null, 204);
    }
  }

  // --- Backups (simulated in static demo) ---
  if (path === '/api/v1/backups' && method === 'GET') {
    return ok(state.backups);
  }

  if (path === '/api/v1/backups' && method === 'POST') {
    const entry: BackupArchiveInfo = {
      fileName: `sentinel-demo-${new Date().toISOString().replace(/[:.]/g, '-').slice(0, 19)}.zip`,
      sizeBytes: 185000 + state.careEvents.length * 1024,
      createdAtUtc: nowIso,
      photoCount: state.photos.length,
      formatVersion: '1.0',
      downloadUrl: '#demo-backup'
    };
    state.backups.unshift(entry);
    saveState(state);
    return ok(entry, 201);
  }

  const backupDeleteMatch = path.match(/^\/api\/v1\/backups\/([^/]+)$/);
  if (backupDeleteMatch && method === 'DELETE') {
    const fileName = decodeURIComponent(backupDeleteMatch[1]);
    state.backups = state.backups.filter((b) => b.fileName !== fileName);
    saveState(state);
    return ok(null, 204);
  }

  return ok({ title: 'Endpunkt im statischen Demo-Modus nicht aktiv.' }, 404);
};
