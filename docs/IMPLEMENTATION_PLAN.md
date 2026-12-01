# Implementierungsplan – Persephone's Sentinel (V1.0)

**Fachliche Grundlage:** `Persephones_Sentinel_Anforderungskatalog_V1.1.md`  
**Architektur- und Qualitätsregeln:** `AGENTS.md`  
**Stand:** 30. November 2026

Dieser Plan gliedert den vollständigen vereinbarten **V1.0-Umfang** in kleine, testbare, vertikale Meilensteine (Slices). Jeder Meilenstein liefert lauffähige Funktionalität über Backend, Persistenz, Frontend und automatisierte Tests.

---

## 1. Projektstruktur

```text
PersephonesSentinel/
├── backend/
│   ├── PersephonesSentinel.sln
│   ├── Dockerfile
│   ├── src/
│   │   ├── PersephonesSentinel.Domain/         # Entitäten, Value Objects, fachliche Regeln & Invarianten
│   │   ├── PersephonesSentinel.Application/    # Use-Cases, DTOs, Schnittstellen, Validierung
│   │   ├── PersephonesSentinel.Infrastructure/ # EF Core + SQLite, Migrationen, Dateispeicher, Adapter
│   │   └── PersephonesSentinel.Api/            # REST-Endpunkte, OpenAPI, Problem Details, Auth, DI
│   └── tests/
│       ├── PersephonesSentinel.Domain.Tests/   # xUnit-Tests für Domänenregeln & Grenzfälle
│       └── PersephonesSentinel.Api.Tests/      # xUnit-Integrationstests (WebApplicationFactory + SQLite)
├── frontend/
│   ├── Dockerfile
│   ├── nginx.conf                              # SPA-Routing + Reverse-Proxy /api -> backend
│   └── src/
│       ├── app/
│       │   ├── core/                           # API-Client, Theme-Service, Error-Handling
│       │   ├── features/                       # Feature-Bereiche (plants, care, sensors, photos, backups)
│       │   └── shared/                         # Wiederverwendbare UI-Bausteine
│       └── styles/                             # Eigenes Light/Dark-Designsystem (Tokens, Material-Overrides)
├── docs/
│   ├── ARCHITECTURE.md
│   ├── IMPLEMENTATION_PLAN.md
│   └── adr/
├── docker-compose.yml
├── .env.example
└── README.md
```

---

## 2. Meilensteine und PS-/QS-Zuordnung

### Meilenstein 1 (Slice 1) – Fundament, Pflanzenverwaltung & manuelles Gießen (sensorlos)
**Ziel:** Sofort ausführbarer End-to-End-Durchstich ohne Sensorhardware: Pflanzen anlegen, anzeigen, bearbeiten, archivieren, nach Raum/Name filtern und manuelle Gießereignisse (mit optionaler Menge und rückwirkendem Zeitstempel) erfassen. Serverseitige Zustandsbewertung („Unbekannt“ statt vorgetäuschter Feuchte).

- **Abgedeckte Anforderungen (vollständig oder Basis):**
  - `PS-PL-001`, `PS-PL-002`, `PS-PL-004`, `PS-PL-005`, `PS-PL-007` (Basis), `PS-PL-009` (Substratfeld)
  - `PS-SE-001`, `PS-SE-010` (sensorlos / unbekannter Feuchtigkeitszustand)
  - `PS-CA-001`, `PS-CA-002`, `PS-CA-008` (Gießen inkl. optionaler Menge & Zeitpunkt)
  - `PS-UI-001`, `PS-UI-002` (Basis ohne Foto), `PS-UI-003`, `PS-UI-004` (Basis), `PS-UI-006`, `PS-UI-008`
  - `PS-AR-001` bis `PS-AR-005`, `PS-AR-008`
  - Geschäftsregeln: `PS-RU-001`, `PS-RU-002`, `PS-RU-007`, `PS-RU-014` (Basis), `PS-RU-015` (Basis), `PS-RU-018`
- **Verknüpfte Qualitätsszenarien:** `QS-11`, `QS-13` (Basis), `QS-14`, `QS-15` (Basis), `QS-16` (Basis)
- **Status:** Umgesetzt (Backend, EF-Core-Migrationen, Angular-PWA, Docker Compose, 13 Backend-Tests & 4 Frontend-Tests bestanden)

---

### Meilenstein 2 – Artprofile, lokale Wissensbasis, Standorthistorie & gemeinsame Gefäße
**Ziel:** Lokale Pflanzenprofil-Bibliothek mit deutschen Trivialnamen und botanischen Namen, pflanzenspezifische Überschreibungen (`PlantProfileOverride`), historisierte Standortwechsel, gemeinsame Pflanzgefäße (`Container`) inkl. Konflikterkennung und JSON-Importpfad für externe Profile.

- **Abgedeckte Anforderungen:**
  - `PS-PL-003`, `PS-PL-006`, `PS-PL-008`, `PS-PL-010`, `PS-PL-011`
  - `PS-PF-001` bis `PS-PF-009`
  - Geschäftsregeln: `PS-RU-006`
- **Verknüpfte Qualitätsszenarien:** `QS-01` (Profilteil), `QS-02`, `QS-07`
- **Status:** Umgesetzt (lokaler Beispielkatalog + JSON-Import, `PlantProfileOverride`, `LocationHistory`, gemeinsame `PlantContainer` inkl. Konflikterkennung, Migration `AddMilestone2ProfilesContainersHistory`, 20 Backend-Tests & 5 Frontend-Tests bestanden)

---

### Meilenstein 3 – Düngerbibliothek, erweiterte Pflegeereignisse & Sammelaktionen
**Ziel:** Vollständiges Pflegeprotokoll (Düngen, Umtopfen inkl. vorgedüngtem Substrat, Rückschnitt, freie Ereignisse), wiederverwendbare Düngerbibliothek, Korrektur/Storno von Fehleingaben sowie Sammelaktionen mit Vorschau und individuellen Abweichungen.

- **Abgedeckte Anforderungen:**
  - `PS-CA-003` bis `PS-CA-007`, `PS-CA-009` bis `PS-CA-013`
  - `PS-UI-007`
  - Geschäftsregeln: `PS-RU-008`, `PS-RU-009`, `PS-RU-015`
- **Verknüpfte Qualitätsszenarien:** `QS-04`
- **Status:** Umgesetzt (`Fertilizer`-Bibliothek, `CareEventService` für Düngen/Umtopfen mit vorgedüngtem Substrat/Rückschnitt/Korrektur/Storno, atomare Sammelaktionen mit Vorschau & individuellen Abweichungen, Migration `AddMilestone3FertilizersAndCareEvents`, 46 Backend-Tests & 6 Frontend-Tests bestanden)

---

### Meilenstein 4 – Manuelle Feuchtigkeitskontrollen & optionale Sensorik
**Ziel:** Pflanzenabhängige manuelle Feuchtigkeitskontrollen (z. B. Orchidee in Rinde), Sensorverwaltung als eigenständige Geräte `(SourceSystem, ExternalDeviceId)`, zeitlich historisierte Sensorzuordnungen, optionale versionierte Kalibrierung unter Erhalt aller Rohwerte, qualitative Feuchtigkeitsstufen, Aktualitäts-/Erreichbarkeitsüberwachung, Aufbewahrungsbegrenzung für Rohmessungen sowie ein versionierter, per API-Key abgesicherter HTTP-JSON-Ingest-Endpunkt gemäß ADR 0006.

- **Abgedeckte Anforderungen:**
  - `PS-SE-002` bis `PS-SE-009`, `PS-SE-011` bis `PS-SE-013`
  - `PS-AR-006`, `PS-AR-007`
  - `PS-SC-001` bis `PS-SC-004` (Ingest-Absicherung vorab in M4 gemäß ADR 0006)
  - Geschäftsregeln: `PS-RU-003`, `PS-RU-004`, `PS-RU-005`
- **Verknüpfte Qualitätsszenarien:** `QS-01`, `QS-03`, `QS-10`
- **Status:** Umgesetzt (`ManualCheck`, `Sensor`, `SensorAssignment`, `SensorCalibration`, `Measurement`, ADR 0006 HTTP-JSON-Ingest v1.0 mit Fail-Closed-API-Key-Auth, Retention-Pruning, Migration `AddMilestone4ManualChecksAndSensors`, Sensor-UI & manuelle Kontroll-UI)

---

### Meilenstein 5 – Empfehlungssystem, vorsichtige Lernlogik, Aufgaben & Benachrichtigungen
**Ziel:** Serverseitige Empfehlungs- und Aufgaben-Engine: klare Trennung von „Kontrollieren“ und „Gießen“, Datenherkunft & Unsicherheit, vorsichtig adaptive Kontrollintervalle mit biologischen Schutzgrenzen und Abschaltbarkeit, Düngeempfehlungen, Dashboard-Priorisierung, Verschieben mit Wiedervorlage, korrekte Erledigungs-/Neubewertungsregeln sowie serverseitige tägliche Zusammenfassung und konfigurierbare Sofortmeldungen.

- **Abgedeckte Anforderungen:**
  - `PS-RE-001` bis `PS-RE-012`
  - `PS-UI-005`
  - `PS-NT-001` bis `PS-NT-009`
  - Geschäftsregeln: `PS-RU-010` bis `PS-RU-014`
- **Verknüpfte Qualitätsszenarien:** `QS-05`, `QS-06`, `QS-12`, `QS-13`
- **Status:** Umgesetzt (vorsichtig adaptive Kontrollintervalle mit biologischen Schutzgrenzen & Abschaltbarkeit, serverseitige Aufgaben-Engine mit Prioritäten & Snooze ohne erfundene Pflegeereignisse, In-App-Benachrichtigungszentrum, konfigurierbarer Webhook-Kanal, Deduplizierung, serverseitiger Scheduler, Migration `AddMilestone5TasksAndNotifications`, `/tasks`-UI)

---

### Meilenstein 5.5 – Getrennte Moosstab-Bewässerung & -Kontrolle
**Ziel:** Optionale Moosstab-Unterstützung pro Pflanze als eigenständiges Pflegeziel (`CareTarget`: `Pot` vs. `MossPole`) mit getrenntem Substrat (Standard `SphagnumMoss`), eigenem Kontrollintervall, separaten Gießereignissen (inkl. Sammelaktionen), separaten manuellen Feuchtigkeitskontrollen sowie unabhängiger Moosstab-Zustandsbewertung und -Aufgaben (`CheckMossPole`, `WaterMossPole`, `HoldMossPoleWateringWarning`) ohne Beeinflussung des Topf-Zyklus. Bewusst **vor** M7 (Backup/Restore/Export) eingeordnet, damit das erweiterte Schema direkt vollständig im Export-/Backup-Format abgebildet wird.

- **Abgedeckte Anforderungen:**
  - `PS-PL-012` (optionale Moosstab-Konfiguration an der Pflanze)
  - `PS-SE-014` (getrennte manuelle Feuchtigkeitskontrolle für Topf vs. Moosstab)
  - `PS-CA-014` (getrenntes Gießen für Topf vs. Moosstab inkl. Menge, Rückdatierung & Sammelaktionen)
  - `PS-RE-013` (eigenständiger Moosstab-Status, Kontrollzyklus, Aufgaben & Snooze)
  - Geschäftsregel: `PS-RU-019`
- **Verknüpfte Qualitätsszenarien:** `QS-17`
- **Status:** Umgesetzt (`CareTarget` Topf vs. Moosstab, optionale Moosstab-Konfiguration an der Pflanze, getrennte Gießereignisse & Sammelaktionen, getrennte manuelle Feuchtigkeitskontrollen, unabhängige `MossPoleAssessment`-Bewertung & Moosstab-Aufgaben `CheckMossPole`/`WaterMossPole`/`HoldMossPoleWateringWarning`, Migration `AddMilestone55MossPoleSupport`, UI-Integration in Pflanzenformular, Detailansicht, Übersicht, Gieß-/Kontroll-/Sammelaktions-Dialogen)

---

### Meilenstein 6 – Fotos, chronologische Galerie & Vorher-Nachher-Vergleich
**Ziel:** Upload mehrerer Fotos pro Pflanze mit getrenntem Aufnahme- und Uploadzeitpunkt, Erhalt der Originaldatei, automatische Vorschaubilder, Fotonotizen, optionale Verknüpfung mit Pflegeereignissen, konfigurierbare Upload-Limits, Speicherübersicht und manueller Zwei-Bilder-Vergleich (ohne KI-Analyse).

- **Abgedeckte Anforderungen:**
  - `PS-IM-001` bis `PS-IM-008` (`PS-IM-009` bleibt ausgeschlossen)
  - `PS-UI-002` (inkl. Foto)
  - Geschäftsregeln: `PS-RU-016`
- **Verknüpfte Qualitätsszenarien:** `QS-08`
- **Status:** Umgesetzt (`PlantPhoto`-Entität & Migration `AddMilestone6PlantPhotos`, `LocalPhotoStorage` mit Magic-Bytes-Prüfung, EXIF-Orientierung, unverändertem Originalerhalt & `SkiaSharp`-WebP-Thumbnails, `PhotosController` inkl. Speicherübersicht `/api/v1/photos/storage-summary`, Primärfoto-Vorschau in der Pflanzenübersicht, chronologische Galerie & manueller Zwei-Bilder-Vergleich in der Detailansicht; `PS-IM-009` KI-Analyse bewusst ausgeschlossen)

---

### Meilenstein 7 – Backup, Restore, Export & Sicherheits-Hardening
**Ziel:** Manuelle und zeitgesteuerte konsistente Komplettbackups (SQLite-Snapshot + Originalfotos + SHA-256-Manifest), vollständiger Restore auf eine frische Instanz, Aufbewahrungsregeln, CSV/JSON-Historienexport sowie konfigurierbare Authentifizierung (`Required` vs. `LocalTrusted`), HTTPS-Reverse-Proxy-Leitfaden und E2E-Abnahmetests.

- **Abgedeckte Anforderungen:**
  - `PS-DA-001` bis `PS-DA-008`
  - `PS-SC-001` bis `PS-SC-006`
  - Geschäftsregeln: `PS-RU-017`
- **Verknüpfte Qualitätsszenarien:** `QS-09`, `QS-15`, `QS-16`
- **Status:** Umgesetzt (`BackupManager` mit SQLite `VACUUM INTO`-Snapshot, Originalfotos, `export.json` ohne Geheimnisse & SHA-256-`manifest.json`, automatischer `BackupSchedulerService` inkl. Retention, atomarer verifizierter Restore mit Integritätsprüfung & Rollback, CSV/JSON-Historienexport inkl. Formula-Injection-Schutz, `UserAccount`-Migration `AddMilestone7UserAccounts`, `Pbkdf2PasswordHasher`, konfigurierbarer `AuthMode=Required|LocalTrusted` mit `HttpOnly`-Cookie-Session, `/backups`- & `/login`-UI, HTTPS-Reverse-Proxy-Hinweise)

---

## 3. Risiken und Gegenmaßnahmen

| Risiko | Auswirkung | Gegenmaßnahme |
|---|---|---|
| Duplizierte Pflege-/Regellogik im Frontend | Inkonsistente Empfehlungen zwischen Clients (`QS-13`) | Alle Status-, Intervall- und Empfehlungsberechnungen strikt in `Domain`/`Application`; Angular konsumiert fertige DTOs. |
| Inkonsistente Backups zwischen SQLite und Fotodateien | Datenverlust oder verwaiste Bildreferenzen (`QS-09`) | Konsistenter Snapshot via `VACUUM INTO` + Manifest mit Prüfsummen und atomarer Restore-Prüfung. |
| Unzureichende oder erfundene Pflanzenprofildaten | Falsche Pflegehinweise (`PS-PF-007`) | Minimaler, klar als `local-curated` markierter Beispielkatalog; fehlende Felder bleiben explizit `null`/unbekannt. |
| Scheinpräzision bei Sensoren/Substraten | Falsche Gießempfehlungen (`PS-SE-012`, `PS-RU-005`) | Substrat-Sensoreignung explizit modellieren; veraltete/unbekannte Werte führen zu „Prüfen“ statt „Gießen“. |
| Versehentlich ungeschützter Fernzugriff | Sicherheitslücke (`PS-SC-003`) | Sichere Defaults; ungeschützter LAN-Modus erfordert explizite Konfiguration mit sichtbarem Hinweis. |

---

## 4. Definition of Done je Meilenstein

1. Alle zugeordneten PS-IDs sind gemäß Akzeptanzkriterium implementiert.
2. Backend-Tests (`dotnet test`) und Frontend-Tests/Build (`npm test`, `npm run build`) laufen lokal erfolgreich durch.
3. OpenAPI-Vertrag und EF-Core-Migrationen sind aktuell und versioniert.
4. Dokumentation (`README.md`, `docs/ARCHITECTURE.md`, `docs/IMPLEMENTATION_PLAN.md`, relevante ADRs) ist aktualisiert.
5. Änderungen sind sauber mit Conventional Commits eingecheckt und auf das private GitHub-Repository gepusht.
