# Architektur – Persephone's Sentinel

Diese Dokumentation beschreibt die Systemgrenzen, Schichtenverantwortlichkeiten, Datenflüsse und Erweiterungspunkte von **Persephone's Sentinel** (V1.0).

---

## 1. Systemkontext

Persephone's Sentinel ist eine eigenständige, selbst gehostete Pflanzenpflege-Webanwendung (PWA) mit optionaler Sensoranbindung. Es besteht **keine Laufzeit- oder Codeabhängigkeit** zu einem separaten Raumklima-Projekt.

```text
+----------------------------------------------------+
|  Angular PWA (Desktop & Smartphone Browser)        |
|  - Standalone Components, Signals, Angular Material|
|  - Eigenes Light/Dark-Designsystem                 |
|  - Keine biologische/Pflege-Geschäftslogik         |
+-------------------------+--------------------------+
                          | HTTPS / REST (JSON + Multipart)
                          v
+----------------------------------------------------+
|  ASP.NET Core (.NET 10) – Modularer Monolith       |
|  +----------------------------------------------+  |
|  | Api: REST-Endpunkte, OpenAPI, ProblemDetails |  |
|  +----------------------------------------------+  |
|  | Application: Use-Cases, DTOs, Validierung    |  |
|  +----------------------------------------------+  |
|  | Domain: Entitäten, Invarianten, Regeln       |  |
|  +----------------------------------------------+  |
|  | Infrastructure: EF Core/SQLite, Dateispeicher|  |
|  |                 Backup, Sensor-/Notify-Adapter|  |
|  +----------------------------------------------+  |
+------------------+--------------------+------------+
                   |                    |
                   v                    v
      +---------------------+  +---------------------+
      | SQLite (WAL-Modus)  |  | Persistente Dateien |
      | Versionierte EF-    |  | - photos/originals  |
      | Core-Migrationen    |  | - photos/thumbnails |
      +---------------------+  | - backups/          |
                               +---------------------+
                   ^
                   | Optionaler austauschbarer Sensoradapter
      +------------+--------------------------------+
      | Externer Datensammler / Gateway (optional)  |
      | z. B. HTTP-Push, später optional MQTT       |
      +---------------------------------------------+
```

---

## 2. Schichten und Abhängigkeitsregeln

Die Abhängigkeiten zeigen strikt nach innen:

1. **`PersephonesSentinel.Domain`**
   - Enthält fachliche Entitäten (`Plant`, `SpeciesProfile`, `PlantProfileOverride`, `LocationHistoryEntry`, `PlantContainer`, `Fertilizer`, `CareEvent`, `ManualCheck`, `Sensor`, `SensorAssignment`, `SensorCalibration`, `Measurement`, `CareTaskSnooze`, `NotificationPreference`, `NotificationRecord`, `PlantPhoto`, `UserAccount`), Enums/Value Objects (inkl. `CareTarget`: `Pot` vs. `MossPole`) und reine Domänenregeln (`PlantCareEvaluator`: Feuchtigkeits-/Pflegezustand inkl. `MossPoleAssessment`, Gefäßkonflikterkennung, Vordüngungs-/Wirkungsdauer-Hinweise; `CareTaskEvaluator`: priorisierte Aufgaben-Engine & vorsichtig adaptive Kontrollintervalle mit biologischen Schutzgrenzen).
   - **Keine** Abhängigkeiten zu EF Core, ASP.NET Core, HTTP oder Dateisystem.
   - Zeitstempel werden konsequent als `DateTimeOffset` in **UTC** gespeichert; die lokale Darstellung erfolgt im Frontend.

2. **`PersephonesSentinel.Application`**
   - Enthält Use-Case-Services (`PlantService`, `SpeciesProfileService`, `ContainerService`, `FertilizerService`, `CareEventService`, `ManualCheckService`, `SensorService`, `CareTaskService`, `NotificationService`, `PhotoService`, `AuthService`, `CareHistoryExportService`), DTOs/Contracts, fachliche Validierung sowie stabile Schnittstellen für Persistenz, Medienspeicher (`IPhotoStorage`), Backups (`IBackupManager`) und spätere externe Adapter.
   - Trennt API-DTOs ausdrücklich von Persistenzmodellen.

3. **`PersephonesSentinel.Infrastructure`**
   - Implementiert `SentinelDbContext` (EF Core + SQLite mit aktivierten Foreign Keys, WAL-Modus und `ValueGeneratedNever()` für domänengenerierte GUIDs), versionierte Migrationen, Repositories mit `.AsSplitQuery()` und SQL-begrenzten Zeitreihenabfragen, `LocalPhotoStorage` (`SkiaSharp`-WebP-Thumbnails + Magic-Bytes-Prüfung + unveränderter Originalerhalt), `BackupManager` (`VACUUM INTO` + SHA-256-Manifest + atomarer Restore), `Pbkdf2PasswordHasher` sowie den lokalen Beispielkatalog (`LocalSpeciesSeedCatalog`).
   - Datenbankmigrationen werden beim Start kontrolliert angewendet (`MigrateAsync`), konfigurierbar über Umgebungsvariablen.

4. **`PersephonesSentinel.Api`**
   - Schlanke REST-Controller unter `/api/v1/...` (`PlantsController`, `SpeciesProfilesController`, `ContainersController`, `FertilizersController`, `CareEventsController`, `ManualChecksController`, `SensorsController`, `TasksController`, `NotificationsController`, `PhotosController`, `BackupsController`, `ExportsController`, `AuthController`), OpenAPI-Dokumentation (Development / Opt-in), zentrales Exception-Handling via RFC 7807 `ProblemDetails`, Health-Endpoint (`/health`), `SensorIngestAuthorizationFilter` (Fail-Closed-`X-Api-Key`-Prüfung vor Model-Binding), Hintergrunddienste (`NotificationSchedulerService`, `BackupSchedulerService`), CORS-, Request-Size-Limit- und `AuthMode`-Konfiguration (`Required` via `HttpOnly`-Cookie-Session vs. `LocalTrusted`).
   - Keine direkte Datenbank- oder Domänenlogik in Controllern.

5. **`frontend/` (Angular PWA)**
   - Feature-orientierte Struktur mit Standalone Components, Signals, Angular Router, Reactive Forms und Angular Material.
   - Eigenes, ruhiges botanisches Designsystem (Light/Dark) über CSS Custom Properties und SCSS.
   - Zeigt Zustände, Unsicherheiten und Datenherkunft exakt so an, wie das Backend sie liefert (`QS-13`).

---

## 3. Zentrale Datenflüsse

### 3.1 Sensorlose Pflanzenanlage & manuelles Gießen (Slice 1)
1. Nutzer legt über Angular-UI eine Pflanze an (Name/Art, optionaler Spitzname, Raum/Standort, Substrattyp, Notizen).
2. `POST /api/v1/plants` validiert serverseitig, speichert die Entität in SQLite und liefert den berechneten initialen Status (`MoistureStatus = Unknown`, `MoistureDataSource = None`, `RecommendedAction = CheckMoisture`) zurück.
3. Nutzer protokolliert ein Gießereignis (Schnellaktion „Jetzt gegossen“ oder Dialog mit optionaler Milliliter-Angabe, rückwirkendem Zeitstempel und Notiz).
4. `POST /api/v1/plants/{id}/care-events` prüft, dass die Pflanze existiert, validiert Zeitstempel/Menge und speichert das `CareEvent` in UTC.
5. Das Backend berechnet `LastWateredAtUtc` und den qualitativen Status neu, ohne erfundene Bodenfeuchte-Prozentwerte auszugeben.

### 3.2 Erweiterungspunkte für Folge-Meilensteine
- **Sensorik & Raumklima-Interoperabilität (ADR 0006):** Optionaler, standardmäßig deaktivierter HTTP-JSON-Ingest-Endpunkt (`POST /api/v1/sensors/readings`, `schemaVersion: "1.0"`, siehe `docs/contracts/sensor-ingest-v1.schema.json` und `docs/SENSOR_INTEROPERABILITY.md`). Sensoren werden über `(SourceSystem, ExternalDeviceId)` identifiziert; Rohwerte bleiben append-only und von versionierten Sentinel-Kalibrierungen getrennt. Authentifizierung via `X-Api-Key` (zeitkonstant) ist bei aktiviertem Ingest standardmäßig verpflichtend. Raumklimamessgrößen (`air_temperature`, `relative_humidity`, `illuminance`, `co2`) sind im Vertrag für künftige unabhängige Konsumenten/Lieferanten reserviert, ohne dass eine Code- oder Laufzeitkopplung entsteht.
- **Pflanzenprofile:** Lokale Wissensbasis wird per JSON-Importer erweiterbar gehalten; `PlantProfileOverride` schützt individuelle Einstellungen vor Katalog-Updates.
- **Benachrichtigungen:** Hintergrunddienst (`IHostedService`) prüft periodisch fällige Aufgaben und leitet Meldungen an konfigurierte `INotificationChannel`-Implementierungen weiter.
- **Backup & Restore:** Konsistenter SQLite-Snapshot (`VACUUM INTO`) kombiniert mit Originalfotos und SHA-256-Manifest in einem versionierten Archiv.
