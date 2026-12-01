# Persephone's Sentinel

**Persephone's Sentinel** ist eine eigenständige, selbst gehostete Pflanzenpflege-Webanwendung (PWA) mit optionaler Bodenfeuchtigkeitssensor-Unterstützung. Sie verbindet Pflanzenverwaltung, Pflegeprotokolle, manuelle Kontrollen und vorsichtige, nachvollziehbare Pflegeempfehlungen – ohne fehlende Messwerte als Scheingenauigkeit auszugeben.

> **Projektstatus:** Meilenstein 1–6 (Pflanzenverwaltung, Artprofile + JSON-Import, Standorthistorie, gemeinsame Gefäße inkl. Konflikterkennung, Düngerbibliothek, Pflegeprotokoll + Sammelaktionen, manuelle Feuchtigkeitskontrollen, optionale Sensorik + ADR-0006-Ingest, vorsichtig adaptive Kontrollintervalle, priorisierte Aufgaben-Engine mit Snooze, In-App-Benachrichtigungen, Webhook-Kanal & serverseitiger Scheduler, getrennte Moosstab-Bewässerung/-Kontrolle sowie chronologische Fotogalerie, Originalerhalt, WebP-Vorschaubilder & manueller Vorher-Nachher-Vergleich) sind implementiert. Die vollständige Roadmap für V1.0 findest du in [docs/IMPLEMENTATION_PLAN.md](docs/IMPLEMENTATION_PLAN.md).

---

## Wesentliche Features (aktueller Stand & V1.0-Scope)

### Bereits in Meilenstein 1–6 verfügbar
- **Pflanzenverwaltung ohne Sensorzwang:** Pflanzen einzeln anlegen, bearbeiten, anzeigen, archivieren/wiederherstellen – auch bei noch unbekannter Pflanzenart (`PS-PL-001` bis `PS-PL-011`).
- **Getrennte Moosstab-Unterstützung:** Optionale Moosstab-Konfiguration pro Pflanze (Substrattyp, eigenes Kontrollintervall) mit sauberer Trennung von Topf und Moosstab (`CareTarget`: `Pot` vs. `MossPole`) bei Gießereignissen (inkl. Sammelaktionen), manuellen Feuchtigkeitskontrollen, Zustandsbewertung und eigenständigen Moosstab-Aufgaben (`PS-PL-012`, `PS-SE-014`, `PS-CA-014`, `PS-RE-013`, `PS-RU-019`).
- **Fotogalerie & manueller Vorher-Nachher-Vergleich:** Upload mehrerer Fotos pro Pflanze (JPEG, PNG, WebP) mit Magic-Bytes-Prüfung, konfigurierbarem Größenlimit (`Sentinel__Media__MaxUploadSizeMb`, Speicherpfad `Sentinel__Media__StorageRoot`), unverändertem Originalerhalt, automatischen WebP-Vorschaubildern, getrenntem Aufnahme- und Uploadzeitpunkt, Fotonotizen, optionaler Pflegeereignis-Verknüpfung, Speicherübersicht, Primärfoto in der Übersicht und manuellem Zwei-Bilder-Vergleich (`PS-IM-001` bis `PS-IM-008`, `PS-UI-002`, `PS-RU-016`, `QS-08`; ohne KI-Analyse).
- **Lokale Artprofile & JSON-Import:** Kuratierte Zimmerpflanzen-Bibliothek mit Suche nach deutschem Trivialnamen oder botanischem Namen, Datenherkunft/Unsicherheitshinweisen, JSON-Import und geschützten pflanzenspezifischen Überschreibungen (`PS-PF-001` bis `PS-PF-009`).
- **Standorthistorie & gemeinsame Gefäße:** Automatische Historisierung von Standortwechseln sowie optionale gemeinsame Pflanzgefäße mit automatischer Konflikterkennung bei widersprüchlichen Feuchtigkeitsansprüchen (`PS-PL-006`, `PS-PL-008`, `PS-PL-010`, `PS-PL-011`).
- **Düngerbibliothek, Pflegeprotokoll & Sammelaktionen:** Wiederverwendbare Düngerbibliothek (Flüssig-/Langzeitdünger, optional NPK & Wirkungsdauer), Gießen, Düngen, Umtopfen (inkl. vorgedüngtem Substrat), Rückschnitt, freie Notizen, rückwirkende Korrektur, nicht-destruktives Storno sowie atomare Sammelaktionen mit Vorschau und individuellen Abweichungen (`PS-CA-001` bis `PS-CA-013`).
- **Manuelle Feuchtigkeitskontrollen & optionale Sensorik:** Pflanzenabhängige manuelle Kontrollen (z. B. Orchidee in Rinde), eigenständige Sensorverwaltung über `(SourceSystem, ExternalDeviceId)`, historisierte Zuordnungen/Sensortausch, versionierte Kalibrierungen unter Rohwerterhalt, Aktualitäts-/Erreichbarkeitsüberwachung, Aufbewahrungs-Pruning und ein versionierter, per `X-Api-Key` abgesicherter HTTP-JSON-Ingest-Endpunkt (`PS-SE-001` bis `PS-SE-013`, [ADR 0006](docs/adr/0006-sensor-interoperability-and-ingest-contract.md)).
- **Empfehlungen, vorsichtige Lernlogik, Aufgaben & Benachrichtigungen:** Vorsichtig adaptive Kontrollintervalle mit biologischen Schutzgrenzen (abschaltbar pro Pflanze), priorisierte Aufgabenliste (`Kritisch`, `Pflege empfohlen`, `Kontrolle`, `Information`), Verschieben/Wiedervorlage ohne erfundene Pflegeereignisse, In-App-Benachrichtigungszentrum, konfigurierbare tägliche Zusammenfassung, optionale kritische Sofortmeldungen, Deduplizierung, SSRF-gehärteter Webhook-Kanal und serverseitiger Scheduler ohne offenen Browser-Tab (`PS-RE-001` bis `PS-RE-012`, `PS-NT-001` bis `PS-NT-009`).
- **Defensive Zustandsbewertung im Backend:** Sensorlose Pflanzen ohne aktuelle Kontrolle oder mit veralteten/unplausiblen Sensordaten zeigen explizit „Unbekannt“ / „Feuchtigkeit prüfen“ statt erfundener Feuchte-Prozentwerte (`PS-SE-001`, `PS-SE-010`, `PS-SE-013`, `PS-UI-008`).
- **Responsive PWA mit Light/Dark-Design:** Eigenes botanisches Designsystem auf Basis von Angular Material mit lokal gebündelten Icons, mobile-first bedienbar und als PWA installierbar (`PS-UI-001`, `PS-AR-004`).

### Geplante V1.0-Meilensteine (Roadmap)
- Konsistente Komplettbackups (DB + Fotos + Manifest), Restore, CSV/JSON-Export & Sicherheits-Hardening (Meilenstein 7)

---

## Technologie-Stack

| Ebene | Technologie |
|---|---|
| Frontend | Angular (Standalone Components, Signals, Angular Router, Reactive Forms), TypeScript (strict), Angular Material, PWA (Web App Manifest + Service Worker) |
| Backend | C# / ASP.NET Core auf .NET 10, REST API mit OpenAPI & RFC 7807 Problem Details |
| Datenbank | SQLite + Entity Framework Core (versionierte Migrationen, WAL-Modus) |
| Betrieb | Docker Compose mit persistenten Volumes, Nginx-Reverse-Proxy für SPA + `/api` |
| Tests | xUnit (Domain- & API-Integrationstests), Angular-Unit-Tests |

---

## Voraussetzungen

- **Für Docker Compose (empfohlen):** Docker Engine & Docker Compose v2
- **Für lokale Entwicklung:**
  - .NET 10 Runtime / .NET 10+ SDK
  - Node.js 22+ & npm

---

## Quickstart mit Docker Compose

1. Beispielkonfiguration kopieren (optional – Standardwerte funktionieren direkt lokal):
   ```bash
   cp .env.example .env
   ```
2. Container bauen und starten:
   ```bash
   docker compose up --build -d
   ```
3. Anwendung öffnen:
   - **Weboberfläche (PWA):** `http://localhost:8080`
   - **Health-Check:** `http://localhost:8080/health`
   - **OpenAPI-Spezifikation:** `http://localhost:8080/openapi/v1.json` (im Development-Modus oder bei aktiviertem OpenAPI)
4. Stoppen (Daten bleiben im Volume `sentinel_data` erhalten):
   ```bash
   docker compose down
   ```

---

## Lokaler Start (ohne Docker)

### Backend starten
```bash
dotnet run --project backend/src/PersephonesSentinel.Api
```
- API läuft standardmäßig auf `http://localhost:5080`
- OpenAPI-JSON: `http://localhost:5080/openapi/v1.json`
- Health-Check: `http://localhost:5080/health`

### Frontend starten
```bash
cd frontend
npm install
npm start
```
- Angular Dev-Server läuft auf `http://localhost:4200` und leitet `/api` über `proxy.conf.json` an `http://localhost:5080` weiter.

---

## Tests ausführen

### Backend-Tests (xUnit)
```bash
dotnet test backend/PersephonesSentinel.sln
```

### Frontend-Tests & Produktionsbuild
```bash
cd frontend
npm test
npm run build
```

---

## Konfiguration

Alle relevanten Umgebungsvariablen sind in [`.env.example`](.env.example) dokumentiert.

| Variable | Standard | Beschreibung |
|---|---|---|
| `SENTINEL_WEB_PORT` | `8080` | Host-Port für das Web-Frontend (inkl. `/api`-Proxy) |
| `Sentinel__Database__ConnectionString` | `Data Source=/data/db/sentinel.db` | SQLite-Verbindungszeichenfolge |
| `Sentinel__Database__ApplyMigrationsOnStartup` | `true` | Wendet EF-Core-Migrationen beim Start automatisch an |
| `Sentinel__Security__AuthMode` | `LocalTrusted` | Sicherheitsmodus (`LocalTrusted` für lokales LAN, `Required` ab Meilenstein 7) |

---

## Datenbankmigrationen

Migrationen liegen versioniert in `backend/src/PersephonesSentinel.Infrastructure/Persistence/Migrations`.

Neue Migration erstellen (mit `dotnet-ef`):
```bash
dotnet ef migrations add <MigrationsName> \
  --project backend/src/PersephonesSentinel.Infrastructure \
  --startup-project backend/src/PersephonesSentinel.Api \
  --output-dir Persistence/Migrations
```

---

## Backup & Restore

- **Aktueller Stand (Meilenstein 1–3):** Alle persistenten Daten liegen im Docker-Volume `sentinel_data` (Standardpfad im Container: `/data/db/sentinel.db`). Für eine manuelle Sicherung den Container kurz anhalten oder per `sqlite3` ein konsistentes Backup erstellen.
- **Vollständige Lösung (Meilenstein 7):** Automatische und manuelle Komplettbackups als versioniertes Archiv (SQLite-Snapshot via `VACUUM INTO` + Originalfotos + SHA-256-Manifest) inkl. Wiederherstellung über API/UI. Siehe [ADR 0004](docs/adr/0004-backup-archive-and-media-storage.md).

---

## Sensoroptionen

Persephone's Sentinel funktioniert **vollständig ohne Sensoren** (`Sentinel__Sensors__IngestEnabled=false`). Optionale Bodenfeuchtigkeitssensoren werden über den sprach- und herstellerunabhängigen HTTP-JSON-Ingest-Vertrag v1.0 (`POST /api/v1/sensors/readings`) eingebunden – ohne Pflichtabhängigkeit zu einem separaten Raumklima-Projekt oder MQTT-Broker. Details, JSON-Schema und Beispiel-Payloads findest du in [docs/SENSOR_INTEROPERABILITY.md](docs/SENSOR_INTEROPERABILITY.md) und [ADR 0006](docs/adr/0006-sensor-interoperability-and-ingest-contract.md).

---

## Sicherheit & bekannte Einschränkungen

- **Aktueller Stand (Meilenstein 1–3):** Die Anwendung ist aktuell für den **lokalen Betrieb (`LocalTrusted`)** ausgelegt. Das vollständige Authentifizierungs- und Session-Management für externen Zugriff (`AuthMode=Required`) folgt in Meilenstein 7 (siehe [ADR 0003](docs/adr/0003-auth-and-security-modes.md)). **Betreibe die Anwendung bis Meilenstein 7 nicht ungeschützt im öffentlichen Internet.**
- **Keine Secrets im Repository:** Sensible Werte gehören ausschließlich in lokale `.env`-Dateien (in `.gitignore` ausgeschlossen).
- **PWA-Offline-Grenze:** Die App ist als PWA installierbar, setzt aber für Schreibaktionen eine Verbindung zum eigenen Backend voraus (keine implizite Offline-Synchronisation).
- **Ausgeschlossene Funktionen:** Keine KI-Fotoanalyse, keine automatische Pflanzenidentifikation per Bild, keine automatische Bewässerungssteuerung, keine erfundenen Feuchte-Prozentwerte.

---

## Weiterführende Dokumentation

- [Fachlicher Anforderungskatalog V1.1](Persephones_Sentinel_Anforderungskatalog_V1.1.md)
- [Architekturdokumentation](docs/ARCHITECTURE.md)
- [Implementierungsplan & PS-/QS-Zuordnung](docs/IMPLEMENTATION_PLAN.md)
- [Architecture Decision Records (ADRs)](docs/adr/)
