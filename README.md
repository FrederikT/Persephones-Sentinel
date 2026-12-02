<p align="center">
  <img src="frontend/public/logo.png" alt="Persephone's Sentinel Logo" width="128" height="128" />
</p>

<h1 align="center">Persephone's Sentinel</h1>

<p align="center">
  <strong>Self-hosted houseplant care management (PWA) with optional soil moisture sensor support.</strong><br/>
  <em>Eigenständige, selbst gehostete Zimmerpflanzen-Pflegeverwaltung (PWA) mit optionaler Bodenfeuchtigkeitssensorik.</em>
</p>

<p align="center">
  <a href="https://frederikt.github.io/Persephones-Sentinel/"><strong>Live-Demo im Browser testen (GitHub Pages)</strong></a>
  &nbsp;·&nbsp;
  <a href="#quickstart-mit-docker-compose">Docker Quickstart</a>
  &nbsp;·&nbsp;
  <a href="docs/ARCHITECTURE.md">Architektur</a>
  &nbsp;·&nbsp;
  <a href="LICENSE">MIT-Lizenz</a>
</p>

---

## Überblick / Overview

**Persephone's Sentinel** verbindet Pflanzenverwaltung, Pflegeprotokolle, manuelle Feuchtigkeitskontrollen, Fotodokumentation und vorsichtige, nachvollziehbare Pflegeempfehlungen in einer schlanken, selbst gehosteten Webanwendung (PWA).

Das zentrale Prinzip ist **defensive Klarheit statt Scheingenauigkeit**: Fehlende, veraltete oder unplausible Messwerte werden explizit als *Unbekannt* bzw. *Feuchtigkeit prüfen* ausgewiesen – niemals als erfundene Feuchte-Prozentwerte. Die gesamte Anwendung funktioniert **vollständig ohne Sensorhardware**.

---

## Features (V1.0)

- **Pflanzenverwaltung ohne Sensorzwang:** Pflanzen anlegen, filtern, bearbeiten, archivieren und wiederherstellen – auch ohne vollständige Artbestimmung.
- **Lokaler Artprofil-Katalog & JSON-Import:** Offline nutzbare Zimmerpflanzen-Profile mit Suche nach deutschem Trivialnamen oder botanischem Namen, Datenherkunft, Unsicherheitshinweisen und geschützten pflanzenspezifischen Überschreibungen.
- **Gemeinsame Pflanzgefäße & Konflikterkennung:** Getrennte Modellierung von Pflanze, Gefäß und Substrat; gegensätzliche Feuchtigkeitsansprüche im selben Gefäß werden automatisch als Konflikt markiert.
- **Getrennte Moosstab-Unterstützung:** Optionaler Moosstab pro Pflanze mit eigenem Substrat, eigenem Kontrollintervall sowie getrennter Bewertung, Befeuchtung, manueller Prüfung und eigenen Aufgaben (`Topf` vs. `Moosstab`).
- **Pflegeprotokoll, Düngerbibliothek & Sammelaktionen:** Gießen, Düngen (inkl. NPK/Wirkdauer), Umtopfen (inkl. vorgedüngtem Substrat), Rückschnitt, Notizen, rückwirkende Korrektur, nicht-destruktives Storno und atomare Sammelaktionen.
- **Manuelle Kontrollen & optionale Sensorik:** Manuelle Feuchtigkeitsprüfungen (z. B. für Orchideen in Rinde), eigenständige Sensorverwaltung, historisierte Sensorzuordnungen, versionierte Kalibrierungen unter Rohwerterhalt und ein per `X-Api-Key` abgesicherter HTTP-JSON-Ingest-Vertrag v1.0.
- **Vorsichtige Empfehlungen, Aufgaben & Benachrichtigungen:** Vorsichtig adaptive Kontrollintervalle mit biologischen Schutzgrenzen (pro Pflanze abschaltbar), priorisierte Aufgabenliste mit Wiedervorlage (Snooze), In-App-Benachrichtigungen, tägliche Zusammenfassung, SSRF-gehärteter Webhook-Kanal und serverseitiger Scheduler.
- **Fotodokumentation & Vorher-Nachher-Vergleich:** Mehrere Fotos pro Pflanze (JPEG, PNG, WebP) mit Magic-Bytes-Prüfung, unverändertem Originalerhalt, automatischen WebP-Vorschaubildern, Speicherübersicht und manuellem Zwei-Bilder-Vergleich (ohne KI-Analyse).
- **Konsistente Backups, Restore & Exporte:** Manuelle und zeitgesteuerte Komplettbackups als `.zip`-Archiv (SQLite `VACUUM INTO`-Snapshot + Originalfotos + `export.json` + SHA-256-`manifest.json`), verifizierter Restore sowie eigenständiger CSV-/JSON-Pflegehistorien-Export.
- **Mobile-first PWA mit Botanik-Theme & DE/EN-Umschaltung:** Installierbare Progressive Web App mit ruhigem Salbei-/Pergament-Designsystem (Light & Dark Mode), Mobile-Bottom-Navigation sowie direktem `DE`/`EN`-Sprachumschalter (Standard: Deutsch).

---

## Technologie-Stack

| Ebene | Technologie |
|---|---|
| Frontend | Angular 20 (Standalone Components, Signals, Angular Router, Reactive Forms), TypeScript (`strict`), Angular Material, PWA (Manifest + Service Worker) |
| Backend | C# / ASP.NET Core auf .NET 10, REST API mit OpenAPI & RFC 7807 Problem Details |
| Datenbank & Medien | SQLite + Entity Framework Core (versionierte Migrationen, WAL-Modus), SkiaSharp (WebP-Thumbnails) |
| Betrieb | Docker Compose mit persistentem Volume (`sentinel_data`), Nginx-Reverse-Proxy für SPA + `/api` |
| Tests | xUnit (Backend Domain- & API-Integrationstests), Vitest (Frontend-Logik-, Service- & Interceptor-Tests) |

---

## Voraussetzungen

- **Empfohlen (Docker Compose):** Docker Engine & Docker Compose v2
- **Lokale Entwicklung (ohne Docker):**
  - .NET 10 SDK
  - Node.js 22+ & npm
  - Optional für neue EF-Core-Migrationen: `dotnet tool install --global dotnet-ef`

---

## Quickstart mit Docker Compose

1. **Konfiguration anlegen:**
   ```bash
   cp .env.example .env
   ```
   > **Wichtig für lokales HTTP-Testing (ohne TLS-Reverse-Proxy):**  
   > Aus Sicherheitsgründen nutzt Docker Compose standardmäßig `AuthMode=Required` und `RequireHttpsCookie=true`. Wenn du lokal direkt über unverschlüsseltes `http://localhost:8080` (z. B. mit Safari) oder eine LAN-IP ohne HTTPS testest, setze in `.env` explizit `Sentinel__Security__RequireHttpsCookie=false` (oder für ein rein lokales, vertrauenswürdiges Netz `Sentinel__Security__AuthMode=LocalTrusted`).  
   > Wenn du eine frische Instanz direkt hinter einem **öffentlichen HTTPS-Reverse-Proxy** betreibst, setze zusätzlich `Sentinel__Security__SetupToken` (oder `BootstrapAdminUsername`/`BootstrapAdminPassword`), um die Erstregistrierung abzusichern.

2. **Container bauen und starten:**
   ```bash
   docker compose up --build -d
   ```

3. **Ersteinrichtung & Anwendung öffnen:**
   - **Weboberfläche (PWA):** `http://localhost:8080`
   - Im Standardmodus (`AuthMode=Required`) wirst du beim ersten Aufruf zu `/login` geleitet und legst dort einmalig das Admin-Konto an (Passwort mind. 10 Zeichen).
   - **Health-Check:** `http://localhost:8080/health`
   - **OpenAPI-Spezifikation (optional):** Standardmäßig in `Production` deaktiviert; aktivierbar über `Sentinel__OpenApi__Enabled=true` in `.env` (erfordert bei `AuthMode=Required` eine angemeldete Session unter `http://localhost:8080/openapi/v1.json`).

4. **Stoppen (alle Daten bleiben im Volume `sentinel_data` erhalten):**
   ```bash
   docker compose down
   ```

---

## Lokaler Start (Entwicklung ohne Docker)

In der Entwicklungsumgebung (`appsettings.Development.json`) startet das Backend automatisch mit `AuthMode=LocalTrusted`, `RequireHttpsCookie=false`, aktivem OpenAPI und relativen Speicherpfaden unter `./data/`.

### Backend starten
```bash
dotnet run --project backend/src/PersephonesSentinel.Api
```
- API: `http://localhost:5080`
- OpenAPI: `http://localhost:5080/openapi/v1.json`
- Health-Check: `http://localhost:5080/health`

### Frontend starten
```bash
npm --prefix frontend install
npm --prefix frontend start
```
- Angular Dev-Server läuft auf `http://localhost:4200` und leitet `/api` über `frontend/proxy.conf.json` an `http://localhost:5080` weiter.

---

## Statische Demo (ohne Backend / GitHub Pages)

**Live-Demo:** [https://frederikt.github.io/Persephones-Sentinel/](https://frederikt.github.io/Persephones-Sentinel/)

Zum unverbindlichen Ausprobieren ohne laufendes .NET-Backend gibt es die Angular-Konfiguration `demo`. Sie bedient `/api/v1/*`-Aufrufe über einen clientseitigen Mock-Interceptor (`localStorage`) mit rein synthetischen Beispieldaten (inkl. Moosstab, kalibriertem Demo-Sensor und Gefäßkonflikt):

```bash
# Lokal im Demo-Modus starten (ohne Backend)
npm --prefix frontend run start:demo

# Statisches Bundle für GitHub Pages erzeugen
npm --prefix frontend run build:demo -- --base-href /<repository-name>/
```

- Der Workflow [.github/workflows/pages.yml](.github/workflows/pages.yml) baut und veröffentlicht dieses statische Demo-Bundle automatisch über GitHub Pages (sofern GitHub Pages im Repository aktiviert ist).
- Im regulären Produktions-Build (`npm --prefix frontend run build` / Docker Compose) ist der Demo-Interceptor nicht aktiv.
- **Hinweis zum Demo-Umfang:** Die statische Demo bildet eine vereinfachte UI-Vorschau im Browser ab; serverseitige Datei-Downloads (CSV/JSON-Export, Backup-Archive) und Restore stehen nur mit laufendem Backend zur Verfügung.

---

## Konfiguration

Alle Umgebungsvariablen sind kommentiert in [`.env.example`](.env.example) hinterlegt.

| Variable | Standard | Beschreibung |
|---|---|---|
| `SENTINEL_WEB_PORT` | `8080` | Host-Port für das Web-Frontend (in `docker-compose.yml` auf `127.0.0.1` gebunden) |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Laufzeitumgebung (**niemals** `Development` in Produktion verwenden) |
| `Sentinel__Database__ConnectionString` | `Data Source=/data/db/sentinel.db` | SQLite-Verbindungszeichenfolge |
| `Sentinel__Database__ApplyMigrationsOnStartup` | `true` | Wendet EF-Core-Migrationen beim Start automatisch an |
| `Sentinel__OpenApi__Enabled` | `false` | Schaltet `/openapi/v1.json` außerhalb von `Development` frei |
| `Sentinel__Security__AuthMode` | `Required` | `Required` (Cookie-Login, sicherer Standard) oder `LocalTrusted` (Opt-in für lokales LAN) |
| `Sentinel__Security__RequireHttpsCookie` | `true` | Erzwingt `Secure`-Cookie-Flag außerhalb von `Development` |
| `Sentinel__Security__TrustDockerProxy` | `true` (Compose) | Vertraut `X-Forwarded-For`/`X-Forwarded-Proto` privater Proxy-Netze (`false` setzen, falls ohne Reverse-Proxy betrieben) |
| `Sentinel__Security__SetupToken` | *(leer)* | Optionales Einmal-Token (`X-Setup-Token`) zum Schutz von `POST /api/v1/auth/setup` |
| `Sentinel__Security__SessionHours` | `24` | Session-Gültigkeit in Stunden (`1`–`720`) |
| `Sentinel__Security__BootstrapAdminUsername` | *(leer)* | Optionaler Benutzername für automatische Erstkonto-Anlage |
| `Sentinel__Security__BootstrapAdminPassword` | *(leer)* | Optionales Passwort (mind. 10 Zeichen) für automatische Erstkonto-Anlage |
| `Sentinel__Cors__AllowedOrigins__0` | `http://localhost:8080` | Indexierte CORS-Origins (`__0`, `__1`, …; nicht kommagetrennt) |
| `Sentinel__Media__StorageRoot` | `/data/photos` | Persistenter Speicherpfad für Originalfotos & WebP-Thumbnails |
| `Sentinel__Media__MaxUploadSizeMb` | `15` | Maximale Foto-Uploadgröße in MB (`1`–`50`) |
| `Sentinel__Backups__BackupRoot` | `/data/backups` | Zielverzeichnis für lokale Backup-Archive |
| `Sentinel__Backups__AutoBackupEnabled` | `true` | Aktiviert den serverseitigen Backup-Scheduler |
| `Sentinel__Backups__IntervalHours` | `24` | Backup-Intervall in Stunden (`1`–`720`) |
| `Sentinel__Backups__RetentionCount` | `14` | Anzahl lokal aufbewahrter Backup-Archive (`1`–`365`) |
| `Sentinel__Backups__MaxRestoreArchiveSizeMb` | `250` | Maximale Restore-Archivgröße in MB (technisches Upload-Limit: `260 MB`) |
| `Sentinel__Notifications__SchedulerEnabled` | `true` | Aktiviert den serverseitigen Benachrichtigungs-Scheduler |
| `Sentinel__Sensors__IngestEnabled` | `false` | Aktiviert `POST /api/v1/sensors/readings` (Standard: deaktiviert) |
| `Sentinel__Sensors__IngestApiKey` | *(leer)* | Pflicht-API-Key (mind. 16 Zeichen) bei aktiviertem Sensor-Ingest |
| `Sentinel__Sensors__AllowUnauthenticatedIngest` | `false` | Nur in `Development` wirksam; ungeschützter Ingest für lokales Testen |
| `Sentinel__Sensors__RetentionDays` | `365` | Aufbewahrungsfrist roher Sensormesswerte in Tagen (`0` = unbegrenzt; Bereinigung via `POST /api/v1/sensors/maintenance/prune`) |

---

## Tests & Datenbankmigrationen

```bash
# Backend-Tests (xUnit – Domain- & API-Integrationstests)
dotnet test backend/PersephonesSentinel.sln

# Frontend-Tests (Vitest) & Produktionsbuild
npm --prefix frontend test
npm --prefix frontend run build
```

Neue EF-Core-Migration anlegen (erfordert `dotnet-ef`):
```bash
dotnet ef migrations add <MigrationsName> \
  --project backend/src/PersephonesSentinel.Infrastructure \
  --startup-project backend/src/PersephonesSentinel.Api \
  --output-dir Persistence/Migrations
```

---

## Sensoroptionen & Interoperabilität

Persephone's Sentinel benötigt keine Sensoren (`Sentinel__Sensors__IngestEnabled=false`). Optionale Bodenfeuchtigkeitssensoren (z. B. über Zigbee2MQTT, Home Assistant oder eigene Skripte) werden über den sprach- und herstellerunabhängigen **HTTP-JSON-Ingest-Vertrag v1.0** (`POST /api/v1/sensors/readings`) mit `X-Api-Key`-Authentifizierung angebunden.

- Schnittstellendokumentation & Beispiele: [docs/SENSOR_INTEROPERABILITY.md](docs/SENSOR_INTEROPERABILITY.md)
- JSON-Schema: [docs/contracts/sensor-ingest-v1.schema.json](docs/contracts/sensor-ingest-v1.schema.json)
- Architekturentscheidung: [ADR 0006](docs/adr/0006-sensor-interoperability-and-ingest-contract.md)

---

## Sicherheit, Betrieb & bekannte Grenzen

- **HTTPS über Reverse Proxy (für Fernzugriff verpflichtend):** `docker-compose.yml` bindet den Web-Port standardmäßig auf `127.0.0.1:8080:80`. Betreibe die Anwendung für externen Zugriff immer hinter einem TLS-terminierenden Reverse Proxy (z. B. Caddy, Traefik oder Nginx mit Let's Encrypt), der `X-Forwarded-For` und `X-Forwarded-Proto: https` setzt:
  ```caddyfile
  sentinel.example.com {
      reverse_proxy 127.0.0.1:8080
  }
  ```
- **Vertrauliche Backup-Archive:** Komplettbackups (`.zip`) enthalten eine vollständige SQLite-Kopie (inkl. Passwort-Hashes und konfigurierter Webhook-URLs) sowie unveränderte Originalfotos inkl. EXIF-Metadaten. Speichere Backups außerhalb des Hosts stets geschützt bzw. verschlüsselt. Der eigenständige Historienexport (`/api/v1/exports/care-history`) enthält hingegen keinerlei Zugangsdaten.
- **Single-Instance-Architektur:** SQLite (WAL), lokaler Dateispeicher und In-Process-Scheduler sind bewusst auf genau eine Backend-Instanz pro Haushalt/Installation ausgelegt ([ADR 0001](docs/adr/0001-modular-monolith-and-sqlite.md)).
- **Sprachumfang (V1.0):** Die Oberfläche startet standardmäßig auf **Deutsch** (auch in der statischen Demo) und lässt sich über den `DE`/`EN`-Umschalter in Kopfleiste oder Einstellungen (`/backups`) sofort auf **Englisch** umstellen – inklusive aller Hauptansichten, Dialoge, Status-Badges und Bewertungs-/Aufgabenmeldungen. Lediglich benutzerdefinierte Freitexte (eigene Notizen, Spitznamen) bleiben unverändert.
- **PWA-Offline-Grenze:** Die App ist als PWA installierbar, setzt aber für Schreibaktionen eine Verbindung zum Backend voraus (keine implizite Offline-Synchronisation).
- **Bewusst ausgeschlossene Funktionen:** Keine KI-Fotoanalyse, keine automatische Pflanzenidentifikation per Bild, keine automatische Bewässerungssteuerung, keine erfundenen Feuchte-Prozentwerte.

---

## Weiterführende Dokumentation

- [Architekturdokumentation](docs/ARCHITECTURE.md)
- [Implementierungsplan & Anforderungszuordnung](docs/IMPLEMENTATION_PLAN.md)
- [Fachlicher Anforderungskatalog V1.1](Persephones_Sentinel_Anforderungskatalog_V1.1.md)
- [Architecture Decision Records (ADRs)](docs/adr/)
  - [ADR 0001 – Modular Monolith & SQLite](docs/adr/0001-modular-monolith-and-sqlite.md)
  - [ADR 0002 – Sensor Adapter Abstraction](docs/adr/0002-sensor-adapter-abstraction.md)
  - [ADR 0003 – Auth & Security Modes](docs/adr/0003-auth-and-security-modes.md)
  - [ADR 0004 – Backup Archive & Media Storage](docs/adr/0004-backup-archive-and-media-storage.md)
  - [ADR 0005 – Species Catalog & Notifications](docs/adr/0005-species-catalog-and-notifications.md)
  - [ADR 0006 – Sensor Interoperability & Ingest Contract](docs/adr/0006-sensor-interoperability-and-ingest-contract.md)

---

## Lizenz / License

Dieses Projekt steht unter der **MIT-Lizenz** – Details siehe [LICENSE](LICENSE).
