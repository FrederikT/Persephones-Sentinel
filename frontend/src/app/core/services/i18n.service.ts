import { Injectable, computed, signal } from '@angular/core';
import {
  CareEventType,
  CareTarget,
  FertilizerType,
  GrowthPhase,
  MoistureDataSource,
  MoisturePreference,
  MoistureStatus,
  RecommendedActionType,
  SensorFreshness,
  SensorKind,
  SensorSuitability,
  SubstrateType,
  TaskPriority
} from '../models/plant.models';

export type AppLanguage = 'de' | 'en';

const STORAGE_KEY = 'ps.language';

const TRANSLATIONS = {
  de: {
    // App shell & navigation
    'app.homeAria': "Persephone's Sentinel Startseite",
    'app.subtitle': 'Pflanzenpflege · V1.0',
    'app.mainNavAria': 'Hauptnavigation',
    'app.mobileNavAria': 'Mobile Navigation',
    'app.moreAria': 'Weitere Bereiche öffnen',
    'nav.plants': 'Pflanzen',
    'nav.tasks': 'Aufgaben',
    'nav.sensors': 'Sensoren',
    'nav.species': 'Artprofile',
    'nav.speciesShort': 'Arten',
    'nav.containers': 'Gefäße',
    'nav.fertilizers': 'Dünger',
    'nav.backups': 'Backup & Einstellungen',
    'nav.backupsShort': 'Backup',
    'nav.more': 'Mehr',
    'app.offline': 'Offline',
    'app.switchDark': 'In den dunklen Modus wechseln',
    'app.switchLight': 'In den hellen Modus wechseln',
    'app.darkMode': 'Dunkler Modus',
    'app.lightMode': 'Heller Modus',
    'app.switchLanguage': 'Sprache wechseln (Deutsch / English)',
    'app.demoLabel': 'Demo-Modus:',
    'app.demoText': 'Synthetische Beispieldaten lokal im Browser (ohne Server).',
    'app.demoReset': 'Demo zurücksetzen',

    // Settings / Language
    'settings.title': 'Sprache & Darstellung',
    'settings.description':
      'Wähle die Anzeigesprache der Oberfläche (Standard: Deutsch). Die Einstellung wird lokal im Browser gespeichert.',
    'settings.languageLabel': 'Sprache',
    'settings.langDe': 'Deutsch (Standard)',
    'settings.langEn': 'English',
    'settings.themeLabel': 'Farbschema',
    'settings.themeToggle': 'Heller / Dunkler Modus umschalten',

    // Plant list
    'plants.title': 'Meine Pflanzen',
    'plants.subtitle':
      'Sensorlose Verwaltung, lokale Artprofile, gemeinsame Gefäße und manuelles Gießprotokoll.',
    'plants.add': 'Pflanze anlegen',
    'plants.filtersAria': 'Filter und Suche',
    'plants.searchLabel': 'Pflanzen suchen',
    'plants.searchPlaceholder': 'Spitzname, Art, Raum, Gefäß…',
    'plants.locationLabel': 'Raum / Standort',
    'plants.allLocations': 'Alle Standorte',
    'plants.includeArchived': 'Archivierte anzeigen',
    'plants.selectedCount': '{count} Pflanzen ausgewählt',
    'plants.bulkStart': 'Sammelaktion starten',
    'plants.saving': 'Speichert…',
    'plants.clearSelection': 'Auswahl aufheben',
    'plants.selectAll': 'Alle ({count}) für Sammelaktion auswählen',
    'plants.retry': 'Erneut versuchen',
    'plants.loading': 'Pflanzen werden geladen…',
    'plants.emptyTitle': 'Noch keine Pflanzen gefunden',
    'plants.emptyText':
      'Lege deine erste Zimmerpflanze an – mit lokalem Artprofil oder ganz ohne vollständige Artbestimmung.',
    'plants.emptyCta': 'Erste Pflanze anlegen',
    'plants.archivedBadge': 'Archiviert',
    'plants.containerConflict': 'Gefäßkonflikt',
    'plants.mossPolePrefix': 'Moosstab',
    'plants.lastWatered': 'Zuletzt gegossen:',
    'plants.noWateringYet': 'Noch kein Gießereignis',
    'plants.quickWater': 'Jetzt gegossen',
    'plants.details': 'Details',

    // Plant detail
    'detail.back': 'Zurück zur Übersicht',
    'detail.loading': 'Pflanzendetails werden geladen…',
    'detail.waterNow': 'Gießen erfassen',
    'detail.careEvent': 'Pflegeereignis',
    'detail.manualCheck': 'Manuelle Prüfung',
    'detail.edit': 'Bearbeiten',
    'detail.profileOverride': 'Profil anpassen',
    'detail.archive': 'Archivieren',
    'detail.restore': 'Wiederherstellen',
    'detail.mossPoleSection': 'Moosstab',
    'detail.mossPoleWater': 'Moosstab befeuchten',
    'detail.mossPoleCheck': 'Moosstab prüfen',
    'detail.masterData': 'Stammdaten & Substrat',
    'detail.profileGuidance': 'Pflegeprofil & Richtwerte',
    'detail.careHistory': 'Pflegehistorie',
    'detail.manualChecks': 'Manuelle Feuchteprüfungen',
    'detail.photos': 'Fotodokumentation',
    'detail.uploadPhoto': 'Foto hochladen',
    'detail.comparePhotos': 'Fotos vergleichen',
    'detail.locationHistory': 'Standorthistorie',

    // Tasks
    'tasks.title': 'Aufgaben & Benachrichtigungen',
    'tasks.subtitle':
      'Alle Pflegeaufgaben und Prioritäten werden serverseitig berechnet. Verschieben ändert nur die Wiedervorlage – es werden keine Pflegeereignisse erfunden.',
    'tasks.dispatchSummary': 'Tageszusammenfassung erstellen',
    'tasks.prioritized': 'Priorisierte Aufgaben',
    'tasks.showSnoozed': 'Verschobene anzeigen',
    'tasks.loading': 'Aufgaben werden geladen…',
    'tasks.empty': 'Aktuell stehen keine offenen Aufgaben an.',
    'tasks.goToPlant': 'Zur Pflanze',
    'tasks.snoozedUntil': 'Verschoben bis',
    'tasks.unsnooze': 'Wieder aktivieren',
    'tasks.snooze1d': '+1 Tag',
    'tasks.snooze3d': '+3 Tage',
    'tasks.snooze7d': '+7 Tage',
    'tasks.notifications': 'Benachrichtigungen',
    'tasks.markAllRead': 'Alle gelesen',
    'tasks.settings': 'Benachrichtigungseinstellungen',
    'tasks.saveSettings': 'Einstellungen speichern',

    // Sensors
    'sensors.title': 'Optionale Sensoren',
    'sensors.subtitle':
      'Sensoren sind freiwillig. Externe Gateways (z. B. Zigbee2MQTT, Home Assistant oder lokale Skripte) können Messwerte per authentifiziertem HTTP-JSON-Vertrag senden. Rohwerte bleiben unverändert erhalten.',
    'sensors.registerTitle': 'Neuen Sensor registrieren',
    'sensors.listTitle': 'Registrierte Sensoren',

    // Species
    'species.title': 'Lokaler Artprofil-Katalog',
    'species.subtitle':
      'Pflegerichtwerte mit transparenter Datenherkunft und Unsicherheitshinweisen – offline nutzbar und pro Pflanze überschreibbar.',
    'species.searchLabel': 'Artprofil suchen (botanischer Name oder Trivialname)',

    // Containers
    'containers.title': 'Pflanzgefäße',
    'containers.subtitle':
      'Gemeinsame Gefäße teilen Substrat und optional einen Sensor. Gegensätzliche Feuchtebedarfe werden automatisch als Konflikt markiert.',
    'containers.createTitle': 'Neues Gefäß anlegen',

    // Fertilizers
    'fertilizers.title': 'Düngerbibliothek',
    'fertilizers.subtitle':
      'Eigene Dünger mit NPK-Verhältnis, Wirkdauer und Dosierhinweisen verwalten und bei Pflegeereignissen zuordnen.',
    'fertilizers.createTitle': 'Neuen Dünger anlegen',

    // Backups & Security
    'backups.title': 'Backup, Export & Einstellungen',
    'backups.subtitle':
      'Sprache & Darstellung, konsistente SQLite- und Foto-Sicherungen, Pflegehistorien-Export (CSV/JSON) sowie Zugangsverwaltung.',
    'backups.createNow': 'Backup jetzt erstellen',
    'backups.exportCsv': 'Pflegehistorie als CSV',
    'backups.exportJson': 'Pflegehistorie als JSON',

    // Login
    'login.title': 'Anmeldung',
    'login.setupTitle': 'Ersteinrichtung',
    'login.signIn': 'Anmelden',
    'login.createAdmin': 'Benutzerkonto anlegen'
  },
  en: {
    // App shell & navigation
    'app.homeAria': "Persephone's Sentinel Home",
    'app.subtitle': 'Plant Care · V1.0',
    'app.mainNavAria': 'Main navigation',
    'app.mobileNavAria': 'Mobile navigation',
    'app.moreAria': 'Open more sections',
    'nav.plants': 'Plants',
    'nav.tasks': 'Tasks',
    'nav.sensors': 'Sensors',
    'nav.species': 'Species',
    'nav.speciesShort': 'Species',
    'nav.containers': 'Containers',
    'nav.fertilizers': 'Fertilizers',
    'nav.backups': 'Backup & Settings',
    'nav.backupsShort': 'Settings',
    'nav.more': 'More',
    'app.offline': 'Offline',
    'app.switchDark': 'Switch to dark mode',
    'app.switchLight': 'Switch to light mode',
    'app.darkMode': 'Dark mode',
    'app.lightMode': 'Light mode',
    'app.switchLanguage': 'Switch language (Deutsch / English)',
    'app.demoLabel': 'Demo mode:',
    'app.demoText': 'Synthetic sample data stored locally in your browser (no server).',
    'app.demoReset': 'Reset demo',

    // Settings / Language
    'settings.title': 'Language & Appearance',
    'settings.description':
      'Choose the interface display language (default: German). Your preference is saved locally in your browser.',
    'settings.languageLabel': 'Language',
    'settings.langDe': 'Deutsch (Default)',
    'settings.langEn': 'English',
    'settings.themeLabel': 'Color theme',
    'settings.themeToggle': 'Toggle light / dark mode',

    // Plant list
    'plants.title': 'My Plants',
    'plants.subtitle':
      'Sensor-free plant care, local species profiles, shared containers, and manual watering log.',
    'plants.add': 'Add plant',
    'plants.filtersAria': 'Search and filters',
    'plants.searchLabel': 'Search plants',
    'plants.searchPlaceholder': 'Nickname, species, room, container…',
    'plants.locationLabel': 'Room / Location',
    'plants.allLocations': 'All locations',
    'plants.includeArchived': 'Show archived',
    'plants.selectedCount': '{count} plants selected',
    'plants.bulkStart': 'Start bulk care',
    'plants.saving': 'Saving…',
    'plants.clearSelection': 'Clear selection',
    'plants.selectAll': 'Select all ({count}) for bulk care',
    'plants.retry': 'Try again',
    'plants.loading': 'Loading plants…',
    'plants.emptyTitle': 'No plants found yet',
    'plants.emptyText':
      'Add your first houseplant — with a local species profile or even without full species identification.',
    'plants.emptyCta': 'Add first plant',
    'plants.archivedBadge': 'Archived',
    'plants.containerConflict': 'Container conflict',
    'plants.mossPolePrefix': 'Moss pole',
    'plants.lastWatered': 'Last watered:',
    'plants.noWateringYet': 'No watering logged yet',
    'plants.quickWater': 'Watered now',
    'plants.details': 'Details',

    // Plant detail
    'detail.back': 'Back to overview',
    'detail.loading': 'Loading plant details…',
    'detail.waterNow': 'Log watering',
    'detail.careEvent': 'Care event',
    'detail.manualCheck': 'Manual check',
    'detail.edit': 'Edit',
    'detail.profileOverride': 'Customize profile',
    'detail.archive': 'Archive',
    'detail.restore': 'Restore',
    'detail.mossPoleSection': 'Moss pole',
    'detail.mossPoleWater': 'Water moss pole',
    'detail.mossPoleCheck': 'Check moss pole',
    'detail.masterData': 'Details & Substrate',
    'detail.profileGuidance': 'Care Profile & Guidance',
    'detail.careHistory': 'Care History',
    'detail.manualChecks': 'Manual Moisture Checks',
    'detail.photos': 'Photo Documentation',
    'detail.uploadPhoto': 'Upload photo',
    'detail.comparePhotos': 'Compare photos',
    'detail.locationHistory': 'Location History',

    // Tasks
    'tasks.title': 'Tasks & Notifications',
    'tasks.subtitle':
      'All care tasks and priorities are computed on the server. Snoozing only defers reminders — no care events are fabricated.',
    'tasks.dispatchSummary': 'Create daily summary',
    'tasks.prioritized': 'Prioritized tasks',
    'tasks.showSnoozed': 'Show snoozed',
    'tasks.loading': 'Loading tasks…',
    'tasks.empty': 'No open tasks right now.',
    'tasks.goToPlant': 'Open plant',
    'tasks.snoozedUntil': 'Snoozed until',
    'tasks.unsnooze': 'Reactivate',
    'tasks.snooze1d': '+1 day',
    'tasks.snooze3d': '+3 days',
    'tasks.snooze7d': '+7 days',
    'tasks.notifications': 'Notifications',
    'tasks.markAllRead': 'Mark all read',
    'tasks.settings': 'Notification settings',
    'tasks.saveSettings': 'Save settings',

    // Sensors
    'sensors.title': 'Optional Sensors',
    'sensors.subtitle':
      'Sensors are optional. External gateways (e.g. Zigbee2MQTT, Home Assistant, or local scripts) can push readings via the authenticated HTTP JSON contract. Raw values are preserved unchanged.',
    'sensors.registerTitle': 'Register new sensor',
    'sensors.listTitle': 'Registered sensors',

    // Species
    'species.title': 'Local Species Catalog',
    'species.subtitle':
      'Care guidelines with transparent data provenance and uncertainty notes — available offline and overridable per plant.',
    'species.searchLabel': 'Search species profile (botanical or common name)',

    // Containers
    'containers.title': 'Plant Containers',
    'containers.subtitle':
      'Shared containers share substrate and optionally a sensor. Conflicting moisture needs are flagged automatically.',
    'containers.createTitle': 'Create new container',

    // Fertilizers
    'fertilizers.title': 'Fertilizer Library',
    'fertilizers.subtitle':
      'Manage your fertilizers with NPK ratios, effect duration, and dosage notes and link them to care events.',
    'fertilizers.createTitle': 'Add new fertilizer',

    // Backups & Security
    'backups.title': 'Backup, Export & Settings',
    'backups.subtitle':
      'Language & appearance, consistent SQLite and photo backups, care history export (CSV/JSON), and access settings.',
    'backups.createNow': 'Create backup now',
    'backups.exportCsv': 'Export care history (CSV)',
    'backups.exportJson': 'Export care history (JSON)',

    // Login
    'login.title': 'Sign in',
    'login.setupTitle': 'Initial setup',
    'login.signIn': 'Sign in',
    'login.createAdmin': 'Create user account'
  }
} as const;

export type TranslationKey = keyof typeof TRANSLATIONS.de;

@Injectable({ providedIn: 'root' })
export class I18nService {
  readonly lang = signal<AppLanguage>(this.resolveInitialLanguage());
  readonly isEnglish = computed(() => this.lang() === 'en');

  constructor() {
    this.applyLanguage(this.lang());
  }

  setLanguage(language: AppLanguage): void {
    this.lang.set(language);
    this.applyLanguage(language);
  }

  toggle(): void {
    const next: AppLanguage = this.lang() === 'de' ? 'en' : 'de';
    this.setLanguage(next);
  }

  private applyLanguage(language: AppLanguage): void {
    if (typeof document !== 'undefined') {
      document.documentElement.lang = language;
    }
    try {
      if (typeof localStorage !== 'undefined') {
        localStorage.setItem(STORAGE_KEY, language);
      }
    } catch {
      // Ignore storage errors in restricted contexts.
    }
  }

  t(key: TranslationKey, params?: Record<string, string | number>): string {
    const table = TRANSLATIONS[this.lang()];
    let text: string = table[key] ?? TRANSLATIONS.de[key] ?? key;
    if (params) {
      for (const [k, v] of Object.entries(params)) {
        text = text.replace(`{${k}}`, String(v));
      }
    }
    return text;
  }

  tx(de: string, en: string): string {
    return this.lang() === 'en' ? en : de;
  }

  localizeServerText(text: string | null | undefined): string {
    if (!text) {
      return '';
    }
    if (this.lang() !== 'en') {
      return text;
    }

    // Exact matches first (fast path)
    const exactMap: Record<string, string> = {
      'Sensorlos · Pflegehistorie': 'Sensor-free · Care history',
      'Manuelle Prüfung': 'Manual check',
      'Manuelle Kontrolle': 'Manual check',
      'Gemeinsames Gefäß': 'Shared container',
      'Moosstab · Pflegehistorie': 'Moss pole · Care history',
      'Moosstab · Manuelle Prüfung': 'Moss pole · Manual check',
      'Moosstab · Manuelle Kontrolle': 'Moss pole · Manual check',
      'Keine akute Maßnahme erforderlich.': 'No urgent action required.',
      'Pflanze ist archiviert.': 'Plant is archived.',
      'Substrat ist aktuell zu nass – vorerst nicht gießen.': 'Substrate is currently too wet — hold watering for now.',
      'Substrat wurde als trocken erkannt – Gießen empfohlen.': 'Substrate detected as dry — watering recommended.',
      'Aktueller kalibrierter Sensorwert liegt im guten Bereich.': 'Current calibrated sensor reading is within the healthy range.',
      'Noch kein Gießereignis dokumentiert – bitte Substratfeuchte prüfen.': 'No watering logged yet — please check substrate moisture.',
      'Moosstab wurde kürzlich befeuchtet.': 'Moss pole was watered recently.',
      'Moosstab ist sehr nass – erst leicht abtrocknen lassen.': 'Moss pole is very wet — let it dry slightly first.',
      'Moosstab ist trocken – bitte befeuchten.': 'Moss pole is dry — watering recommended.',
      'Moosstab noch nicht dokumentiert – bitte Feuchte prüfen.': 'Moss pole not yet logged — please check moisture.',
      'Gefäßkonflikt prüfen': 'Review container conflict',
      'Gießen empfohlen': 'Watering recommended',
      'Nicht gießen (zu nass)': 'Hold watering (too wet)',
      'Substratfeuchte prüfen': 'Check substrate moisture',
      'Feuchtigkeit prüfen': 'Check moisture',
      'Moosstab befeuchten': 'Water moss pole',
      'Moosstab nicht gießen': 'Hold moss pole watering',
      'Moosstab prüfen': 'Check moss pole',
      'Pflanzen getrennt pflegen oder in eigene Gefäße umtopfen.': 'Care for plants separately or repot into individual containers.',
      'Gießereignis erfassen.': 'Log a watering event.',
      'Substrat abtrocknen lassen und erneut prüfen.': 'Allow substrate to dry and check again.',
      'Manuelle Prüfung oder Gießereignis erfassen.': 'Log a manual check or watering event.',
      'Moosstab-Prüfung oder Befeuchtung dokumentieren.': 'Log a moss pole check or watering.',
      'Gegensätzlicher Feuchtebedarf im gemeinsamen Gefäß (durchtrocknen lassen vs. gleichmäßig feucht). Automatische Gießempfehlung bewusst ausgesetzt.':
        'Conflicting moisture needs in shared container (dry between waterings vs. consistently moist). Automatic watering recommendation intentionally paused.',
      'Für dieses grobe Substrat werden Bodensensoren nicht empfohlen.':
        'Soil moisture sensors are not recommended for this coarse substrate.',
      'Demo-Modus: Adaptives Intervall aktiv (bisher keine Anpassung nötig).':
        'Demo mode: Adaptive interval active (no adjustment needed yet).',
      'Aktive Wachstumsphase und noch keine Düngung dokumentiert – Düngebedarf prüfen (kein gemessener Nährstoffmangel).':
        'Active growth phase with no fertilizing logged yet — check fertilizing needs (not a measured nutrient deficiency).',
      'Hinweis: Eingeschränkte Sensoreignung für dieses strukturreiche Substrat – Kalibrierung und gelegentliche manuelle Gegenkontrolle empfohlen.':
        'Note: Limited sensor reliability in this chunky substrate — calibration and occasional manual cross-checks recommended.'
    };

    if (exactMap[text]) {
      return exactMap[text];
    }

    // Parameterized pattern replacements for dynamic backend / demo strings
    let out = text;
    out = out.replace(
      /^Sensor \((.+), kalibriert\)$/,
      'Sensor ($1, calibrated)'
    );
    out = out.replace(
      /^Letztes Gießen vor (\d+) Tagen \(Prüfintervall: (\d+) Tage\) – bitte Feuchte prüfen\.$/,
      'Last watered $1 days ago (check interval: $2 days) — please check moisture.'
    );
    out = out.replace(
      /^Letztes Gießen vor (\d+) Tagen \(nächste Prüfung in (\d+) Tagen\)\.$/,
      'Last watered $1 days ago (next check in $2 days).'
    );
    out = out.replace(
      /^Moosstab zuletzt vor (\d+) Tagen befeuchtet \(Prüfintervall: (\d+) Tage\)\.$/,
      'Moss pole last watered $1 days ago (check interval: $2 days).'
    );
    out = out.replace(
      /^Letzte Düngung vor (\d+) Tagen – Düngebedarf anhand von Art und Wachstumsphase prüfen \(kein gemessener Nährstoffmangel\)\.$/,
      'Last fertilized $1 days ago — review fertilizing needs based on species and growth phase (not a measured nutrient deficiency).'
    );
    out = out.replace(
      /^Aktive Düngerwirkung \((.+)\): noch ca\. (\d+) Tage Wirkungsdauer verbleibend\.$/,
      'Active fertilizer effect ($1): approx. $2 days remaining.'
    );
    out = out.replace(
      /^Kürzlich in vorgedüngtes Substrat umgetopft \((.+)\): Düngung vorerst pausieren bzw\. vorsichtig prüfen\.$/,
      'Recently repotted into pre-fertilized substrate ($1): pause or carefully review fertilizing for now.'
    );
    return out;
  }

  substrateOptions(): ReadonlyArray<{ value: SubstrateType; label: string }> {
    const values: SubstrateType[] = [
      'Unknown',
      'UniversalPottingMix',
      'AroidMix',
      'OrchidBark',
      'CactusSucculentMix',
      'SphagnumMoss',
      'ExpandedClayLeca',
      'MineralSubstrate',
      'Other'
    ];
    return values.map((value) => ({ value, label: this.formatSubstrate(value) }));
  }

  moisturePreferenceOptions(): ReadonlyArray<{ value: MoisturePreference; label: string }> {
    const values: MoisturePreference[] = [
      'Unknown',
      'DryBetweenWaterings',
      'LightlyMoist',
      'ConsistentlyMoist'
    ];
    return values.map((value) => ({ value, label: this.formatMoisturePreference(value) }));
  }

  growthPhaseOptions(): ReadonlyArray<{ value: GrowthPhase; label: string }> {
    const values: GrowthPhase[] = ['Unknown', 'ActiveGrowth', 'Dormant'];
    return values.map((value) => ({ value, label: this.formatGrowthPhase(value) }));
  }

  fertilizerTypeOptions(): ReadonlyArray<{ value: FertilizerType; label: string }> {
    const values: FertilizerType[] = ['Liquid', 'SlowRelease', 'Organic', 'Foliar', 'Other'];
    return values.map((value) => ({ value, label: this.formatFertilizerType(value) }));
  }

  manualMoistureOptions(): ReadonlyArray<{ value: MoistureStatus; label: string }> {
    const values: MoistureStatus[] = ['Dry', 'SlightlyMoist', 'Optimal', 'Moist', 'TooWet'];
    return values.map((value) => ({ value, label: this.formatMoistureStatus(value) }));
  }

  sensorKindOptions(): ReadonlyArray<{ value: SensorKind; label: string }> {
    const values: SensorKind[] = [
      'CapacitiveSoilMoisture',
      'ResistiveSoilMoisture',
      'MultiSensor',
      'Other',
      'Unknown'
    ];
    return values.map((value) => ({ value, label: this.formatSensorKind(value) }));
  }

  formatSubstrate(type: SubstrateType | null | undefined): string {
    const en = this.lang() === 'en';
    switch (type) {
      case 'UniversalPottingMix':
        return en ? 'All-purpose potting mix' : 'Blumenerde / Universal';
      case 'AroidMix':
        return en ? 'Chunky aroid mix' : 'Grober Aroid-Mix';
      case 'OrchidBark':
        return en ? 'Orchid bark (coarse)' : 'Orchideenrinde (grob)';
      case 'CactusSucculentMix':
        return en ? 'Cactus & succulent mix' : 'Kakteen- & Sukkulentenerde';
      case 'SphagnumMoss':
        return en ? 'Sphagnum moss' : 'Sphagnum-Moos';
      case 'ExpandedClayLeca':
        return en ? 'Expanded clay / LECA' : 'Blähton / LECA';
      case 'MineralSubstrate':
        return en ? 'Mineral substrate' : 'Mineralisches Substrat';
      case 'Other':
        return en ? 'Other substrate' : 'Sonstiges Substrat';
      default:
        return en ? 'Unknown' : 'Unbekannt';
    }
  }

  formatMoistureStatus(status: MoistureStatus): string {
    const en = this.lang() === 'en';
    switch (status) {
      case 'Dry':
        return en ? 'Dry' : 'Trocken';
      case 'SlightlyMoist':
        return en ? 'Slightly moist' : 'Leicht feucht';
      case 'Optimal':
        return 'Optimal';
      case 'Moist':
        return en ? 'Moist' : 'Feucht';
      case 'TooWet':
        return en ? 'Too wet' : 'Zu nass';
      default:
        return en ? 'Moisture unknown' : 'Feuchte unbekannt';
    }
  }

  formatAction(action: RecommendedActionType): string {
    const en = this.lang() === 'en';
    switch (action) {
      case 'CheckMoisture':
        return en ? 'Check moisture' : 'Feuchtigkeit prüfen';
      case 'Water':
        return en ? 'Watering recommended' : 'Gießen empfohlen';
      case 'HoldWatering':
        return en ? 'Hold watering' : 'Nicht gießen';
      default:
        return en ? 'No urgent action' : 'Kein akuter Bedarf';
    }
  }

  formatTaskPriority(priority: TaskPriority): string {
    const en = this.lang() === 'en';
    switch (priority) {
      case 'Critical':
        return en ? 'Critical' : 'Kritisch';
      case 'CareRecommended':
        return en ? 'Care recommended' : 'Pflege empfohlen';
      case 'Check':
        return en ? 'Check' : 'Kontrolle';
      default:
        return en ? 'Info' : 'Information';
    }
  }

  formatCareEventType(type: CareEventType, customLabel?: string | null): string {
    if (customLabel?.trim()) {
      return customLabel.trim();
    }
    const en = this.lang() === 'en';
    switch (type) {
      case 'Watering':
        return en ? 'Watering' : 'Gießen';
      case 'Fertilizing':
        return en ? 'Fertilizing' : 'Düngen';
      case 'Repotting':
        return en ? 'Repotting' : 'Umtopfen';
      case 'Pruning':
        return en ? 'Pruning' : 'Rückschnitt';
      case 'ManualCheck':
        return en ? 'Manual check' : 'Manuelle Kontrolle';
      default:
        return en ? 'Care note' : 'Pflegenotiz';
    }
  }

  formatMoisturePreference(pref: MoisturePreference | null | undefined): string {
    const en = this.lang() === 'en';
    switch (pref) {
      case 'DryBetweenWaterings':
        return en
          ? 'Let dry thoroughly between waterings'
          : 'Zwischen dem Gießen deutlich abtrocknen lassen';
      case 'LightlyMoist':
        return en
          ? 'Keep lightly moist, let top layer dry'
          : 'Leicht feucht halten, obere Schicht antrocknen lassen';
      case 'ConsistentlyMoist':
        return en ? 'Keep evenly lightly moist' : 'Gleichmäßig leicht feucht halten';
      default:
        return en ? 'Unknown' : 'Unbekannt';
    }
  }

  formatGrowthPhase(phase: GrowthPhase): string {
    const en = this.lang() === 'en';
    switch (phase) {
      case 'ActiveGrowth':
        return en ? 'Active growth' : 'Aktive Wachstumsphase';
      case 'Dormant':
        return en ? 'Dormant phase' : 'Ruhephase';
      default:
        return en ? 'Unknown' : 'Unbekannt';
    }
  }

  formatFertilizerType(type: FertilizerType): string {
    const en = this.lang() === 'en';
    switch (type) {
      case 'Liquid':
        return en ? 'Liquid fertilizer' : 'Flüssigdünger';
      case 'SlowRelease':
        return en ? 'Slow-release fertilizer' : 'Langzeitdünger';
      case 'Organic':
        return en ? 'Organic fertilizer' : 'Organischer Dünger';
      case 'Foliar':
        return en ? 'Foliar fertilizer' : 'Blattdünger';
      default:
        return en ? 'Other fertilizer' : 'Sonstiger Dünger';
    }
  }

  formatSensorKind(kind: SensorKind): string {
    const en = this.lang() === 'en';
    switch (kind) {
      case 'CapacitiveSoilMoisture':
        return en ? 'Capacitive soil moisture sensor' : 'Kapazitiver Bodenfeuchtesensor';
      case 'ResistiveSoilMoisture':
        return en ? 'Resistive soil moisture sensor' : 'Resistiver Bodenfeuchtesensor';
      case 'MultiSensor':
        return en ? 'Multi-sensor (e.g. moisture + light/temp)' : 'Kombisensor (z. B. Feuchte + Licht/Temp)';
      case 'Other':
        return en ? 'Other sensor' : 'Sonstiger Sensor';
      default:
        return en ? 'Unknown' : 'Unbekannt';
    }
  }

  formatSensorFreshness(freshness: SensorFreshness): string {
    const en = this.lang() === 'en';
    switch (freshness) {
      case 'Current':
        return en ? 'Current' : 'Aktuell';
      case 'Stale':
        return en ? 'Stale' : 'Veraltet';
      case 'Unreachable':
        return en ? 'Unreachable' : 'Nicht erreichbar';
      default:
        return en ? 'No sensor data' : 'Keine Sensordaten';
    }
  }

  formatMoistureDataSource(source: MoistureDataSource): string {
    const en = this.lang() === 'en';
    switch (source) {
      case 'ManualCheck':
        return en ? 'Manual check' : 'Manuelle Kontrolle';
      case 'Sensor':
        return en ? 'Soil moisture sensor' : 'Bodenfeuchtesensor';
      default:
        return en ? 'No recent measurement' : 'Keine aktuelle Messung';
    }
  }

  formatSensorSuitability(suitability: SensorSuitability): string {
    const en = this.lang() === 'en';
    switch (suitability) {
      case 'Suitable':
        return en
          ? 'Standard soil moisture sensor generally suitable'
          : 'Standard-Feuchtesensor grundsätzlich geeignet';
      case 'Limited':
        return en
          ? 'Limited reliability with standard soil moisture sensors'
          : 'Eingeschränkte Aussagekraft bei gewöhnlichem Feuchtesensor';
      case 'NotRecommended':
        return en
          ? 'Standard soil moisture sensor not recommended — prefer manual checks'
          : 'Gewöhnlicher Bodenfeuchtesensor nicht empfohlen – manuelle Kontrolle bevorzugen';
      default:
        return en ? 'Sensor suitability unknown' : 'Sensoreignung unbekannt';
    }
  }

  formatCareTarget(target: CareTarget): string {
    if (this.lang() === 'en') {
      return target === 'MossPole' ? 'Moss pole' : 'Pot';
    }
    return target === 'MossPole' ? 'Moosstab' : 'Topf';
  }

  private resolveInitialLanguage(): AppLanguage {
    try {
      if (typeof localStorage !== 'undefined') {
        const stored = localStorage.getItem(STORAGE_KEY);
        if (stored === 'de' || stored === 'en') {
          return stored;
        }
      }
    } catch {
      // Fall back to default German.
    }
    return 'de';
  }
}
