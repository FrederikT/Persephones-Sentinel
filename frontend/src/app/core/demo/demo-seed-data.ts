import {
  BackupArchiveInfo,
  CareEvent,
  Fertilizer,
  ManualCheck,
  NotificationPreference,
  NotificationRecord,
  PlantContainer,
  PlantPhoto,
  PlantProfileOverride,
  SensorAssignment,
  SensorCalibration,
  SensorMeasurement,
  SensorSummary,
  SpeciesProfile,
  SubstrateType
} from '../models/plant.models';

export interface DemoPlantRecord {
  id: string;
  nickname: string | null;
  speciesName: string | null;
  commonName: string | null;
  speciesProfileId: string | null;
  containerId: string | null;
  locationName: string | null;
  substrateType: SubstrateType;
  substrateNotes: string | null;
  notes: string | null;
  isArchived: boolean;
  archivedAtUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  hasMossPole: boolean;
  mossPoleSubstrateType: SubstrateType;
  mossPoleCheckIntervalDays: number | null;
  profileOverride: PlantProfileOverride | null;
  locationHistory: Array<{
    id: string;
    previousLocationName: string | null;
    newLocationName: string | null;
    changedAtUtc: string;
  }>;
}

export interface DemoSensorRecord {
  id: string;
  sourceSystem: string;
  externalDeviceId: string;
  displayName: string;
  sensorKind: SensorSummary['sensorKind'];
  staleAfterMinutes: number;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
  assignments: SensorAssignment[];
  calibrations: SensorCalibration[];
  measurements: SensorMeasurement[];
}

export interface DemoSnoozeRecord {
  plantId: string;
  category: string;
  snoozedUntilUtc: string;
  reason: string | null;
}

export interface DemoStoreState {
  version: number;
  plants: DemoPlantRecord[];
  speciesProfiles: SpeciesProfile[];
  containers: Array<{
    id: string;
    name: string;
    locationName: string | null;
    substrateType: SubstrateType;
    substrateNotes: string | null;
    notes: string | null;
    createdAtUtc: string;
    updatedAtUtc: string;
  }>;
  fertilizers: Fertilizer[];
  careEvents: CareEvent[];
  manualChecks: ManualCheck[];
  sensors: DemoSensorRecord[];
  snoozes: DemoSnoozeRecord[];
  notifications: NotificationRecord[];
  notificationPreferences: NotificationPreference;
  photos: PlantPhoto[];
  backups: BackupArchiveInfo[];
}

function hoursAgo(hours: number): string {
  return new Date(Date.now() - hours * 3600 * 1000).toISOString();
}

function daysAgo(days: number): string {
  return new Date(Date.now() - days * 86400 * 1000).toISOString();
}

export function createInitialDemoState(): DemoStoreState {
  const created = daysAgo(45);

  const speciesProfiles: SpeciesProfile[] = [
    {
      id: 'sp-monstera',
      botanicalName: 'Monstera deliciosa',
      commonNameDe: 'Köstliches Fensterblatt',
      moisturePreference: 'LightlyMoist',
      recommendedCheckIntervalDays: 7,
      recommendedCheckMethod: 'Fingerprobe (obere 3–4 cm antrocknen lassen)',
      preferredSubstrateType: 'AroidMix',
      fertilizingGuidance: 'Alle 2–4 Wochen in der Wachstumsphase schwach dosiert düngen.',
      seasonalGrowthNotes: 'März–September aktiv; im Winter deutlich seltener gießen.',
      dataSource: 'Demo-Kuratierung (synthetisch)',
      sourceUpdatedAtUtc: daysAgo(30),
      uncertaintyNotes: 'Richtwert abhängig von Lichtangebot, Topfgröße und Substrat.'
    },
    {
      id: 'sp-phalaenopsis',
      botanicalName: 'Phalaenopsis',
      commonNameDe: 'Nachtfalter-Orchidee',
      moisturePreference: 'DryBetweenWaterings',
      recommendedCheckIntervalDays: 8,
      recommendedCheckMethod: 'Wurzeln durch transparenten Topf prüfen (silbrig = gießen)',
      preferredSubstrateType: 'OrchidBark',
      fertilizingGuidance: 'Alle 3–4 Wochen mit stark verdünntem Orchideendünger.',
      seasonalGrowthNotes: 'Keine Staunässe; Tauchbad 10–15 Minuten gut abtropfen lassen.',
      dataSource: 'Demo-Kuratierung (synthetisch)',
      sourceUpdatedAtUtc: daysAgo(30),
      uncertaintyNotes: 'Grobe Orchideenrinde eignet sich nur eingeschränkt für klassische Bodensensoren.'
    },
    {
      id: 'sp-epipremnum',
      botanicalName: 'Epipremnum aureum',
      commonNameDe: 'Efeutute',
      moisturePreference: 'LightlyMoist',
      recommendedCheckIntervalDays: 7,
      recommendedCheckMethod: 'Fingerprobe oder kalibrierter Feuchtesensor',
      preferredSubstrateType: 'UniversalPottingMix',
      fertilizingGuidance: 'Alle 3–4 Wochen in der Wachstumsphase.',
      seasonalGrowthNotes: 'Sehr anpassungsfähig; verträgt kurzes Antrocknen besser als Dauerfeuchte.',
      dataSource: 'Demo-Kuratierung (synthetisch)',
      sourceUpdatedAtUtc: daysAgo(30),
      uncertaintyNotes: null
    },
    {
      id: 'sp-calathea',
      botanicalName: 'Goeppertia orbifolia',
      commonNameDe: 'Korbmarante (Calathea)',
      moisturePreference: 'ConsistentlyMoist',
      recommendedCheckIntervalDays: 4,
      recommendedCheckMethod: 'Fingerprobe – Substrat gleichmäßig leicht feucht halten',
      preferredSubstrateType: 'UniversalPottingMix',
      fertilizingGuidance: 'Alle 4 Wochen niedrig dosiert, kalkarmes Wasser bevorzugen.',
      seasonalGrowthNotes: 'Reagiert empfindlich auf Ballentrockenheit und trockene Heizungsluft.',
      dataSource: 'Demo-Kuratierung (synthetisch)',
      sourceUpdatedAtUtc: daysAgo(30),
      uncertaintyNotes: null
    },
    {
      id: 'sp-sansevieria',
      botanicalName: 'Dracaena trifasciata',
      commonNameDe: 'Bogenhanf (Sansevieria)',
      moisturePreference: 'DryBetweenWaterings',
      recommendedCheckIntervalDays: 14,
      recommendedCheckMethod: 'Substrat vollständig durchtrocknen lassen (Holzstäbchen-Probe)',
      preferredSubstrateType: 'CactusSucculentMix',
      fertilizingGuidance: 'Mai–August alle 4–6 Wochen schwach düngen.',
      seasonalGrowthNotes: 'Im Winter sehr sparsam gießen; empfindlich gegen Staunässe.',
      dataSource: 'Demo-Kuratierung (synthetisch)',
      sourceUpdatedAtUtc: daysAgo(30),
      uncertaintyNotes: null
    }
  ];

  const containers = [
    {
      id: 'cnt-living-bowl',
      name: 'Fensterbank-Schale Süd',
      locationName: 'Bad',
      substrateType: 'UniversalPottingMix' as SubstrateType,
      substrateNotes: 'Gemeinsame Keramikschale mit Blähton-Drainageschicht',
      notes: 'Demo-Beispiel für ein gemeinsames Gefäß mit gegensätzlichem Feuchtebedarf.',
      createdAtUtc: created,
      updatedAtUtc: created
    }
  ];

  const fertilizers: Fertilizer[] = [
    {
      id: 'fert-green',
      name: 'Grünpflanzen-Flüssigdünger (Demo)',
      type: 'Liquid',
      npkRatio: '7-3-6',
      effectDurationDays: 14,
      dosageGuidance: '5 ml auf 1 Liter Gießwasser',
      notes: 'Synthetischer Demo-Dünger für Grünpflanzen.',
      createdAtUtc: created,
      updatedAtUtc: created
    },
    {
      id: 'fert-orchid',
      name: 'Orchideen-Spezialdünger (Demo)',
      type: 'Liquid',
      npkRatio: '4-6-6',
      effectDurationDays: 21,
      dosageGuidance: '2,5 ml auf 1 Liter kalkarmes Wasser',
      notes: 'Niedrig dosiert für epiphytische Orchideen.',
      createdAtUtc: created,
      updatedAtUtc: created
    }
  ];

  const plants: DemoPlantRecord[] = [
    {
      id: 'plant-alfons',
      nickname: 'Alfons',
      speciesName: 'Monstera deliciosa',
      commonName: 'Köstliches Fensterblatt',
      speciesProfileId: 'sp-monstera',
      containerId: null,
      locationName: 'Wohnzimmer',
      substrateType: 'AroidMix',
      substrateNotes: 'Pinienrinde, Perlit, Kokoserde und etwas Aktivkohle',
      notes: 'Klettert an einem selbst gefüllten Sphagnum-Moosstab.',
      isArchived: false,
      archivedAtUtc: null,
      createdAtUtc: created,
      updatedAtUtc: daysAgo(2),
      hasMossPole: true,
      mossPoleSubstrateType: 'SphagnumMoss',
      mossPoleCheckIntervalDays: 4,
      profileOverride: {
        moisturePreferenceOverride: null,
        checkIntervalDaysOverride: null,
        checkMethodOverride: null,
        fertilizingGuidanceOverride: null,
        growthPhaseOverride: 'ActiveGrowth',
        customNotes: 'Im Sommer 2× pro Woche den Moosstab prüfen.',
        updatedAtUtc: daysAgo(12),
        adaptiveIntervalEnabled: true
      },
      locationHistory: [
        {
          id: 'loc-1',
          previousLocationName: 'Flur',
          newLocationName: 'Wohnzimmer',
          changedAtUtc: daysAgo(20)
        }
      ]
    },
    {
      id: 'plant-milo',
      nickname: 'Milo',
      speciesName: 'Epipremnum aureum',
      commonName: 'Efeutute',
      speciesProfileId: 'sp-epipremnum',
      containerId: null,
      locationName: 'Arbeitszimmer',
      substrateType: 'UniversalPottingMix',
      substrateNotes: 'Lockere Zimmerpflanzenerde mit 20 % Perlit',
      notes: 'Demonstriert einen optionalen, kalibrierten Bodensensor mit Live-Messwerten.',
      isArchived: false,
      archivedAtUtc: null,
      createdAtUtc: created,
      updatedAtUtc: daysAgo(3),
      hasMossPole: false,
      mossPoleSubstrateType: 'SphagnumMoss',
      mossPoleCheckIntervalDays: null,
      profileOverride: null,
      locationHistory: []
    },
    {
      id: 'plant-luna',
      nickname: 'Luna',
      speciesName: 'Phalaenopsis',
      commonName: 'Nachtfalter-Orchidee',
      speciesProfileId: 'sp-phalaenopsis',
      containerId: null,
      locationName: 'Schlafzimmer',
      substrateType: 'OrchidBark',
      substrateNotes: 'Grobe Pinienrinde im transparenten Kulturtopf',
      notes: 'Rein sensorlos gepflegt – überfällige Sichtprüfung der Wurzeln.',
      isArchived: false,
      archivedAtUtc: null,
      createdAtUtc: created,
      updatedAtUtc: daysAgo(9),
      hasMossPole: false,
      mossPoleSubstrateType: 'SphagnumMoss',
      mossPoleCheckIntervalDays: null,
      profileOverride: null,
      locationHistory: []
    },
    {
      id: 'plant-klara',
      nickname: 'Klara',
      speciesName: 'Goeppertia orbifolia',
      commonName: 'Korbmarante (Calathea)',
      speciesProfileId: 'sp-calathea',
      containerId: 'cnt-living-bowl',
      locationName: 'Bad',
      substrateType: 'UniversalPottingMix',
      substrateNotes: null,
      notes: 'Teilt sich die Fensterbank-Schale mit Bruno – demonstriert die Konflikterkennung.',
      isArchived: false,
      archivedAtUtc: null,
      createdAtUtc: created,
      updatedAtUtc: daysAgo(4),
      hasMossPole: false,
      mossPoleSubstrateType: 'SphagnumMoss',
      mossPoleCheckIntervalDays: null,
      profileOverride: null,
      locationHistory: []
    },
    {
      id: 'plant-bruno',
      nickname: 'Bruno',
      speciesName: 'Dracaena trifasciata',
      commonName: 'Bogenhanf (Sansevieria)',
      speciesProfileId: 'sp-sansevieria',
      containerId: 'cnt-living-bowl',
      locationName: 'Bad',
      substrateType: 'UniversalPottingMix',
      substrateNotes: null,
      notes: 'Mag es deutlich trockener als Klara im selben Gefäß.',
      isArchived: false,
      archivedAtUtc: null,
      createdAtUtc: created,
      updatedAtUtc: daysAgo(4),
      hasMossPole: false,
      mossPoleSubstrateType: 'SphagnumMoss',
      mossPoleCheckIntervalDays: null,
      profileOverride: null,
      locationHistory: []
    }
  ];

  const careEvents: CareEvent[] = [
    {
      id: 'ce-1',
      plantId: 'plant-alfons',
      containerId: null,
      eventType: 'Watering',
      customEventLabel: null,
      occurredAtUtc: daysAgo(2),
      recordedAtUtc: daysAgo(2),
      updatedAtUtc: null,
      waterAmountMl: 450,
      fertilizerId: 'fert-green',
      fertilizerName: 'Grünpflanzen-Flüssigdünger (Demo)',
      dosageText: '2 ml auf 450 ml Wasser',
      repottingPreFertilized: null,
      preFertilizedDurationWeeks: null,
      newSubstrateType: null,
      notes: 'Durchdringend gegossen, Überschuss abgegossen.',
      isCancelled: false,
      cancelledAtUtc: null,
      cancellationReason: null,
      target: 'Pot'
    },
    {
      id: 'ce-2',
      plantId: 'plant-alfons',
      containerId: null,
      eventType: 'Watering',
      customEventLabel: null,
      occurredAtUtc: daysAgo(5),
      recordedAtUtc: daysAgo(5),
      updatedAtUtc: null,
      waterAmountMl: 200,
      fertilizerId: null,
      fertilizerName: null,
      dosageText: null,
      repottingPreFertilized: null,
      preFertilizedDurationWeeks: null,
      newSubstrateType: null,
      notes: 'Moosstab von oben langsam befeuchtet.',
      isCancelled: false,
      cancelledAtUtc: null,
      cancellationReason: null,
      target: 'MossPole'
    },
    {
      id: 'ce-3',
      plantId: 'plant-milo',
      containerId: null,
      eventType: 'Watering',
      customEventLabel: null,
      occurredAtUtc: daysAgo(3),
      recordedAtUtc: daysAgo(3),
      updatedAtUtc: null,
      waterAmountMl: 250,
      fertilizerId: null,
      fertilizerName: null,
      dosageText: null,
      repottingPreFertilized: null,
      preFertilizedDurationWeeks: null,
      newSubstrateType: null,
      notes: null,
      isCancelled: false,
      cancelledAtUtc: null,
      cancellationReason: null,
      target: 'Pot'
    },
    {
      id: 'ce-4',
      plantId: 'plant-luna',
      containerId: null,
      eventType: 'Watering',
      customEventLabel: null,
      occurredAtUtc: daysAgo(9),
      recordedAtUtc: daysAgo(9),
      updatedAtUtc: null,
      waterAmountMl: null,
      fertilizerId: 'fert-orchid',
      fertilizerName: 'Orchideen-Spezialdünger (Demo)',
      dosageText: 'Tauchbad 10 Min.',
      repottingPreFertilized: null,
      preFertilizedDurationWeeks: null,
      newSubstrateType: null,
      notes: 'Wurzeln nach dem Tauchen satt grün.',
      isCancelled: false,
      cancelledAtUtc: null,
      cancellationReason: null,
      target: 'Pot'
    },
    {
      id: 'ce-5',
      plantId: 'plant-klara',
      containerId: 'cnt-living-bowl',
      eventType: 'Watering',
      customEventLabel: null,
      occurredAtUtc: daysAgo(4),
      recordedAtUtc: daysAgo(4),
      updatedAtUtc: null,
      waterAmountMl: 200,
      fertilizerId: null,
      fertilizerName: null,
      dosageText: null,
      repottingPreFertilized: null,
      preFertilizedDurationWeeks: null,
      newSubstrateType: null,
      notes: 'Nur vorsichtig im Bereich von Klara gegossen.',
      isCancelled: false,
      cancelledAtUtc: null,
      cancellationReason: null,
      target: 'Pot'
    }
  ];

  const manualChecks: ManualCheck[] = [
    {
      id: 'mc-1',
      plantId: 'plant-alfons',
      containerId: null,
      observedAtUtc: daysAgo(2),
      recordedAtUtc: daysAgo(2),
      checkMethod: 'Fingerprobe',
      moistureStatus: 'Optimal',
      notes: 'Topfsubstrat nach dem Gießen angenehm feucht.',
      target: 'Pot'
    },
    {
      id: 'mc-2',
      plantId: 'plant-alfons',
      containerId: null,
      observedAtUtc: daysAgo(5),
      recordedAtUtc: daysAgo(5),
      checkMethod: 'Fingerprobe am Moosstab',
      moistureStatus: 'SlightlyMoist',
      notes: 'Oberes Drittel beginnt anzutrocknen.',
      target: 'MossPole'
    }
  ];

  const sensors: DemoSensorRecord[] = [
    {
      id: 'sensor-demo-01',
      sourceSystem: 'demo-gateway',
      externalDeviceId: 'demo-soil-01',
      displayName: 'Efeutute-Sensor (Demo)',
      sensorKind: 'CapacitiveSoilMoisture',
      staleAfterMinutes: 360,
      isActive: true,
      createdAtUtc: daysAgo(20),
      updatedAtUtc: hoursAgo(1),
      assignments: [
        {
          id: 'sa-1',
          sensorId: 'sensor-demo-01',
          plantId: 'plant-milo',
          containerId: null,
          assignedFromUtc: daysAgo(18),
          assignedUntilUtc: null,
          isActive: true,
          notes: 'Kalibrierter Demo-Sensor im Arbeitszimmer.'
        }
      ],
      calibrations: [
        {
          id: 'cal-1',
          sensorId: 'sensor-demo-01',
          substrateType: 'UniversalPottingMix',
          validFromUtc: daysAgo(18),
          validUntilUtc: null,
          dryRawValue: 2850,
          wetRawValue: 1350,
          invertedScale: true,
          isActive: true,
          notes: '2-Punkt-Kalibrierung (trocken = 2850 ADC, feucht = 1350 ADC).',
          createdAtUtc: daysAgo(18)
        }
      ],
      measurements: [
        {
          id: 'meas-1',
          sensorId: 'sensor-demo-01',
          observedAtUtc: hoursAgo(1),
          receivedAtUtc: hoursAgo(1),
          metricType: 'soil_moisture',
          rawValue: 1920,
          unit: 'raw_adc',
          valueKind: 'Raw',
          quality: 'Valid',
          externalReadingId: 'demo-r-003'
        },
        {
          id: 'meas-2',
          sensorId: 'sensor-demo-01',
          observedAtUtc: hoursAgo(1),
          receivedAtUtc: hoursAgo(1),
          metricType: 'battery',
          rawValue: 92,
          unit: '%',
          valueKind: 'Physical',
          quality: 'Valid',
          externalReadingId: 'demo-b-003'
        },
        {
          id: 'meas-3',
          sensorId: 'sensor-demo-01',
          observedAtUtc: hoursAgo(7),
          receivedAtUtc: hoursAgo(7),
          metricType: 'soil_moisture',
          rawValue: 1860,
          unit: 'raw_adc',
          valueKind: 'Raw',
          quality: 'Valid',
          externalReadingId: 'demo-r-002'
        },
        {
          id: 'meas-4',
          sensorId: 'sensor-demo-01',
          observedAtUtc: hoursAgo(19),
          receivedAtUtc: hoursAgo(19),
          metricType: 'soil_moisture',
          rawValue: 1740,
          unit: 'raw_adc',
          valueKind: 'Raw',
          quality: 'Valid',
          externalReadingId: 'demo-r-001'
        }
      ]
    }
  ];

  const notifications: NotificationRecord[] = [
    {
      id: 'notif-1',
      type: 'DailySummary',
      priority: 'Check',
      plantId: null,
      category: null,
      title: 'Tagesübersicht (Demo)',
      message:
        '3 Hinweise aktiv: Luna (Feuchte prüfen), Alfons (Moosstab prüfen) sowie Gefäßkonflikt in „Fensterbank-Schale Süd“.',
      createdAtUtc: hoursAgo(3),
      isRead: false,
      readAtUtc: null,
      deliveredViaWebhook: false,
      deliveryError: null
    }
  ];

  const notificationPreferences: NotificationPreference = {
    dailySummaryEnabled: true,
    dailySummaryHourLocal: 8,
    timeZoneId: 'Europe/Berlin',
    criticalAlertsEnabled: true,
    webhookEnabled: false,
    webhookUrl: null,
    minRepeatIntervalHours: 12,
    updatedAtUtc: daysAgo(10)
  };

  const backups: BackupArchiveInfo[] = [
    {
      fileName: 'sentinel-demo-backup-example.zip',
      sizeBytes: 184320,
      createdAtUtc: daysAgo(1),
      photoCount: 0,
      formatVersion: '1.0',
      downloadUrl: '#demo-backup'
    }
  ];

  return {
    version: 1,
    plants,
    speciesProfiles,
    containers,
    fertilizers,
    careEvents,
    manualChecks,
    sensors,
    snoozes: [],
    notifications,
    notificationPreferences,
    photos: [],
    backups
  };
}
