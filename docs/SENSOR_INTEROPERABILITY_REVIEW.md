# Ergänzender Architekturreview – Sensor Interoperability

**Stand:** 30. November 2026 (historisches Review-Dokument aus Stand `cccdf7c`, vor Meilenstein 4)  
**Status:** Freigegeben & umgesetzt – die beschlossene Hybridarchitektur (Alternative E) ist verbindlich in [ADR 0006](adr/0006-sensor-interoperability-and-ingest-contract.md) dokumentiert und seit Meilenstein 4 implementiert.

---

## 1. Analyse des aktuellen Implementierungsstands

**Geprüfte Grundlagen:** `AGENTS.md`, `Persephones_Sentinel_Anforderungskatalog_V1.1.md`, `docs/IMPLEMENTATION_PLAN.md`, `docs/ARCHITECTURE.md`, `docs/adr/0001`–`0005` sowie der aktuelle Code- und Teststand (`cccdf7c`: 46/46 Backend-Tests, 6/6 Frontend-Tests, `ng build` & `dotnet ef migrations has-pending-model-changes` grün).

| Bereich | Bereits implementiert (M1–M3) | Geplant für V1.0 (M4–M7) | Bewusst offen / Zukunft |
|---|---|---|---|
| **Pflanzen & Gefäße** | `Plant`, `SpeciesProfile` (6 kuratierte Profile + JSON-Import), `PlantProfileOverride`, `LocationHistoryEntry`, `PlantContainer` (inkl. Konflikterkennung), `Fertilizer`, `CareEvent` (inkl. Korrektur, Storno, Sammelaktionen) | – | Normalisierte `Room`-Hierarchie erst bei Raumklima-Integration (`PS-FU-001`) |
| **Sensorik & Kontrollen** | Nur **vorbereitende Enums/Bewertung**: `MoistureStatus` (derzeit fest `Unknown`), `MoistureDataSource` (`None`), `SensorSuitability` (`GetSubstrateSensorSuitability` nur nach `SubstrateType`) | **Meilenstein 4:** `ManualCheck`, `Sensor`, `SensorAssignment` (historisiert), `SensorCalibration`, `Measurement` (Rohwerterhalt), Staleness-/Erreichbarkeitsprüfung, HTTP-Push-Ingest (`/api/v1/sensors/readings`) | Konkrete Hardware/Gateway, optionaler MQTT-Consumer-Adapter (`PS-AR-006`/`008`), Raumklima-Auswertung (`PS-FU-001`/`002`) |
| **Empfehlungen & Aufgaben** | Basis-Bewertung in `PlantCareEvaluator` (sensorlose Prüfintervalle, Gefäßkonflikt, Vordüngungs- & Düngerwirkungs-Hinweise) | **Meilenstein 5:** Adaptive Kontrollintervalle mit Schutzgrenzen, `CareTask`, Wiedervorlage, serverseitige Benachrichtigungen | – |
| **Fotos, Backup & Sicherheit** | `AuthMode=LocalTrusted` (fail-closed bei anderen Werten), `.dockerignore`, Nginx-Header, `[RequestSizeLimit]`, `ProblemDetails`, SQLite WAL + versionierte EF-Migrationen | **Meilenstein 6:** Fotogalerie/Vergleich; **Meilenstein 7:** Konsistentes `.zip`-Backup (`VACUUM INTO` + Originalfotos + SHA-256), `AuthMode=Required` | Multi-User (`PS-FU-003`) |

**Wichtige Beobachtung:** Der Zeitpunkt dieses Reviews ist ideal – **Meilenstein 4 (Sensorik & manuelle Kontrollen) ist noch nicht begonnen**, sodass saubere Schnittstellenentscheidungen ohne destruktive Migrationen oder Umbau bestehenden M1–M3-Codes getroffen werden können.

---

## 2. Bereits erfüllte Anforderungen (bezogen auf Architektur & Sensor-Unabhängigkeit)

- **`PS-AR-001` bis `PS-AR-005` & `QS-11`:** Eigenständiges privates Repository, unabhängiges Backend/SQLite-Schema, responsive installierbare Angular-PWA, vollständig sensorfreier Betrieb ohne Raumklima-Abhängigkeit.
- **`PS-AR-008` & `QS-14`:** Docker Compose mit persistentem Volume, ohne verpflichtenden Broker/Redis/Zweitdienst.
- **`PS-SE-001`, `PS-SE-010`, `PS-RU-001`, `PS-EX-004`:** Sensorlose Pflanzen zeigen konsequent `MoistureStatus.Unknown` / `MoistureDataSource.None` statt erfundener Feuchte-Prozentwerte.
- **`PS-PF-005` (Basis):** `GetSubstrateSensorSuitability` stuft `OrchidBark` und `ExpandedClayLeca` bereits als `NotRecommended` für gewöhnliche kapazitive Sensoren ein.
- **Saubere Schichttrennung (`QS-13`):** `Domain` (0 externe Abhängigkeiten) → `Application` → `Infrastructure` → `Api`; keine biologische Logik im Angular-Frontend.

---

## 3. Identifizierte Überschneidungen, Bewertung gemeinsamer Komponenten & Architekturprobleme

### 3.1 Bewertung potenziell gemeinsamer technischer Komponenten

| Komponente | Status in Sentinel | Fachlich neutral vs. pflanzenspezifisch | Sinnvoll wiederverwendbar? | Daten-/Verarbeitungs-Ownership | Architekturänderung gerechtfertigt? |
|---|---|---|---|---|---|
| **Sensor Discovery & Hardware-Anbindung** | Offen (nicht implementiert) | Neutral | **Ja** – über bestehende IoT-Infra (Zigbee2MQTT / Home Assistant) | Externes Gateway / Zigbee2MQTT / HA | **Nein** – nicht selbst bauen |
| **Sensor Registry (Geräte-Metadaten)** | Geplant (M4) | Hybrid (Hardware-ID neutral; Pflanzen-/Gefäßzuordnung pflanzenspezifisch) | Teilweise über stabile externe ID `(SourceSystem, ExternalDeviceId)` | Jede App besitzt ihre eigene fachliche Zuordnung; Hardware-ID kommt vom Gateway | **Minimale Schärfung** in M4-Schema |
| **MQTT / REST / HA-Integration** | HTTP-Push geplant (M4); MQTT optional (ADR 0002) | Neutral | **Ja** (MQTT-Broker / HA als gemeinsame Quelle) | Externer Broker / Gateway; jede App konsumiert unabhängig | **Nein** – ADR 0002 passt bereits |
| **Format-Normalisierung, Metriken, Einheiten, UTC** | UTC implementiert; Ingest-Format noch nicht spezifiziert | Neutral | **Ja** als schlanker, sprachneutraler JSON-Envelope | Transport/Bridge normalisiert Rohformat; Ziel-App validiert am Eingang | **Ja (minimal)** – Envelope-Vertrag vor M4 festlegen |
| **Kalibrierung & Korrekturwerte** | Geplant (M4) | **Pflanzenspezifisch** (Substrat-/Topf-Kalibrierung) vs. **Geräte-Offset** (CO₂/Temp) | **Nein** – fachlich grundverschieden | **Sentinel** besitzt Substrat-/Stufenkalibrierung; Raumklima besitzt Geräte-/Komfortkalibrierung | **Nein** – bewusst getrennt halten |
| **Staleness / Ausreißer / Verfügbarkeit** | Geplant (M4) | Semantisch domänenspezifisch (Batterie-Bodenfeuchte: Stunden; CO₂/Lüftung: Minuten) | Transport-Availability ja (z. B. Z2M `availability`-Topic); Fach-Schwellenwerte **nein** | Gateway liefert Online/Offline; jede App bewertet fachliche Veraltung selbst | **Ja (minimal)** – konfigurierbare Staleness je Sensor in M4 |
| **Historische Messwerte** | Geplant (M4) | Unterschiedliches Profil (Pflanzen: niedrigfrequent, gekoppelt an Backup `QS-09`; Raumklima: hochfrequente Zeitreihen) | **Nein** – direkte DB-Teilung verletzt `PS-AR-003` & `QS-09` | Jede App speichert ihre fachlich benötigten Messwerte selbst | **Nein** – getrennte Datenhaltung bewahren |
| **Raum-/Standortzuordnung** | `LocationName`-String implementiert | Hybrid | Nur lose über Namen/Mapping (später bei `PS-FU-001`) | Jede App führt eigene Standorte; kein geteiltes Raum-Master-System | **Nein** – kein vorzeitiges `Room`-Schema (YAGNI) |
| **Externe Wetter-/Umgebungsdaten** | Ausgeschlossen/Zukunft (`PS-FU-001`/`002`) | Raumklima-Domäne | Später optional als Read-only-Input (`PS-FU-001`) | Raumklima-App / externer Wetterdienst | **Nein** – strikt außerhalb V1.0 |

### 3.2 Konkrete Lücken vor Meilenstein 4 (aus dem bestehenden Stand & ADR 0002)

1. **Unpräziser Ingest-Vertrag in `docs/adr/0002-sensor-adapter-abstraction.md`:** Nennt nur pauschal „Geräte-ID, UTC-Zeitstempel, Rohwert“. Externe Systeme (Zigbee2MQTT-IEEE-Adresse, HA-`entity_id`, Pi-Skript) kennen keine Sentinel-`Guid`s. Außerdem würde ein geschlossener Soil-Moisture-Only-Enum-Vertrag (`JsonStringEnumConverter(allowIntegerValues: false)` in `Program.cs`) bei Kombisensoren (Bodenfeuchte + Temperatur + Batterie) mit `400` brechen.
2. **Auth-Lücke zwischen ADR 0002 (M4) und ADR 0003 (M7):** ADR 0002 verlangt für M4 einen *authentifizierten* HTTP-Ingest-Endpunkt, während `Program.cs` bis M7 strikt nur `AuthMode=LocalTrusted` zulässt. Ohne eine kleine API-Key-Option (`Sentinel:Sensors:IngestApiKey`) wäre der Ingest-Endpunkt bis M7 ungeschützt.
3. **`PlantCareEvaluator`-Kopplung an voll hydratisierte Aggregate:** `PlantCareEvaluator.Evaluate` erwartet das komplette `Plant`-Aggregat. Würde `PlantRepository.ListAsync` in M4 zusätzlich tausende `Measurement`-Zeilen per `.Include(...)` laden, leidet die Dashboard-Performance. Außerdem berücksichtigt `GetSubstrateSensorSuitability` bisher nur `SubstrateType`, nicht `SensorKind` (`PS-SE-012`).
4. **Kalibrierungs-Ownership & Historisierung (`QS-03`):** In ADR 0002 noch nicht eindeutig getrennt zwischen unveränderlichem Rohwert (`Measurement`) und historisierter Substratkalibrierung (`SensorCalibration` / `SensorAssignment`).

---

## 4. Vergleich der Architekturalternativen (inkl. Abgleich offizieller IoT-Dokumentation)

### Was bestehende IoT-Lösungen laut aktueller offizieller Dokumentation bereits abdecken
- **Zigbee2MQTT (offizielle Doku `zigbee2mqtt.io`):** Deckt Hardware-Discovery, Hersteller-Normalisierung auf JSON-Payloads, stabile Geräte-Identifikatoren (IEEE-Adresse / `friendly_name`) und **Device Availability** (`zigbee2mqtt/[FRIENDLY_NAME]/availability` mit `{"state":"online"|"offline"}` und `retain: true`) out-of-the-box ab.
- **Home Assistant (offizielle Doku `home-assistant.io`):** Deckt **MQTT Discovery** (`unique_id`, `device_class`, `state_class: measurement`, `unit_of_measurement`), einheitliche Sensor-Registry, Kurzzeit-Historie über **REST API** (`GET /api/history/period`), Langzeit-Statistiken (Downsampling `min/max/mean` über WebSocket `recorder/statistics_during_period`) sowie native **RESTful Sensors** ab.

> **Konsequenz:** Eine eigene Discovery-, Hardware-Treiber- oder zentrale Sensor-Plattform zu entwickeln, würde exakt das nachbauen, was Zigbee2MQTT / MQTT / Home Assistant bereits stabil und herstellerneutral leisten.

### Vergleich der Alternativen A–E

| Kriterium | A: Eigene Adapter je App | B: Etablierte Infra (Z2M/MQTT/HA) + unabhängige Consumer | C: Gemeinsame Sensorbibliothek / Shared Contracts | D: Eigenständiger Sensor Data Service | **E (Hybrid): B + schlanker, sprachneutraler JSON-Ingest-Envelope** |
|---|---|---|---|---|---|
| **Coupling & Cohesion** | Niedrig zw. Apps, aber Hardware-Treiber-Duplikation | Sehr gering; jedoch direkte Z2M/HA-Payload-Bindung im Consumer | Hoch (Release-, Schema- & Sprach-Kopplung) | Hoch zur Laufzeit (gemeinsame Abhängigkeit) | **Optimal:** Null Compile-/Runtime-Kopplung, klare Domänengrenze |
| **Bounded Contexts & Data Ownership** | Sauber | Sauber | Vermischt Domänen (CO₂/Wetter vs. Substrat) | Zentralisiert fremde Daten außerhalb Sentinels Backup (`QS-09`) | **Sauber:** Jede App besitzt ihr Datenmodell & Backup |
| **Unabhängige Deployments & `QS-14`** | Ja | Nur wenn Broker/HA optional bleibt | Nein (gemeinsame Paket-Releases) | Nein (Pflichtdienst + zweite DB) | **Ja:** Sentinel startet komplett ohne Broker/HA/Sensor |
| **Technologie-/Sprachneutralität** | Ja | Ja | Nein (erzwingt gemeinsamen Stack) | Ja (über HTTP) | **Ja:** Reiner JSON/HTTP-Contract (funktioniert mit C#, Python, Go, Rust, Node) |
| **Single Points of Failure** | Hardware-Dongle-Konflikt bei 2 Apps | Optionaler Broker (aber nur für Sensorik, App läuft weiter) | Kein Laufzeit-SPOF | **Ja:** Zentraler Dienst ist SPOF für beide Apps | **Minimal:** Sensor-Ausfall blockiert Sentinel nie (`PS-SE-001`) |
| **Wartbarkeit & Ressourcen** | Doppelter Pflegeaufwand | Sehr gering (Standardkomponenten) | Mittel–hoch (Versionierung) | Hoch (weiterer Container, DB, Auth, Backups) | **Sehr gut** |
| **Sicherheit** | Isoliert | Standard-MQTT/HTTP-Auth | Risiko geteilter Secrets | Neue Auth-Grenze nötig | **Klar:** Optionaler Ingest-API-Key + HTTPS |
| **YAGNI / Overengineering / Portfolio** | Pragmatisch, aber schwach bei Kombisensoren | Pragmatisch | Overengineering / vorzeitige Kopplung | **Klares Overengineering** (verletzt `PS-AR-008`) | **Hoher Praxis- & Portfolio-Wert** ohne Infra-Ballast |

---

## 5. Begründete Empfehlung für die kurzfristige Architektur (V1.0 / Meilenstein 4)

**Empfehlung: Bestehende Architektur im Kern beibehalten + Alternative E (Hybrid) über minimale Schärfung von ADR 0002 umsetzen.**

- **Kein Umbau von Meilenstein 1–3**, kein neuer Service, kein verpflichtender MQTT-Broker, kein geteiltes Paket/Repository.
- Persephone's Sentinel bleibt ein eigenständiger modularer .NET-10-Monolith mit SQLite und Docker Compose.
- Für Meilenstein 4 implementieren wir:
  1. Einen **sprachneutralen, versionierten HTTP/JSON-Push-Endpunkt** (`POST /api/v1/sensors/readings`) mit einem einfachen Envelope:
     - `sourceSystem` (z. B. `"zigbee2mqtt"`, `"homeassistant"`, `"pi-collector"`, `"manual-sim"`)
     - `externalDeviceId` (stabile Geräte-ID wie IEEE-Adresse oder `entity_id`)
     - `observedAtUtc` (UTC-Zeitstempel)
     - `readings[]`: `{ metricType, rawValue, unit }` (normalisierte String-Schlüssel wie `"soil_moisture"`, `"battery"`, `"temperature"` – **keine** geschlossenen Enums, damit Kombisensoren und spätere Raumklima-Metriken nicht abgewiesen werden; V1.0 speichert/bewertet Bodenfeuchte und ignoriert bzw. quittiert ungenutzte Metriken sauber)
     - optional `availability` (`"online"` / `"offline"`) und `externalReadingId` für Idempotenz.
  2. **Saubere Domänengrenzen in M4:** `ManualCheck` als eigene Entität (getrennt von `CareEvent`), `Sensor` mit `(SourceSystem, ExternalDeviceId)` + `SensorKind` + konfigurierbarer `StaleAfterMinutes`, `SensorAssignment` mit `PlantId` XOR `ContainerId` (zeitlich historisiert), `SensorCalibration` (historisiert, Eigentum von Sentinel) und unveränderliche `Measurement`-Rohwerte (mit Unique-Constraint zur Deduplizierung).
  3. **`PlantEvaluationContext`** als schlankes Eingabeobjekt für `PlantCareEvaluator`, damit das Dashboard nur die **jüngste** Messung je Pflanze/Gefäß lädt statt kompletter Zeitreihen.
  4. **Optionale Ingest-Absicherung** über `Sentinel:Sensors:IngestApiKey` (`X-Api-Key` mit Constant-Time-Vergleich; ab M7 bei `AuthMode=Required` verpflichtend).

---

## 6. Optionale langfristige Zielarchitektur (nach V1.0, z. B. mit Raumklima-App)

```text
  [Bodenfeuchte- & Raumklimasensoren (Zigbee / BLE / WiFi)]
                           |
                           v
   [Etablierte lokale Sensor-Infra: Zigbee2MQTT + Mosquitto
    oder Home Assistant oder schlanker Raspberry-Pi-Collector]
            /                                   \
           / (HTTP-Push / optionaler MQTT-       \ (MQTT / HA / eigene
          /   Adapter mit Envelope-Vertrag)       \  Zeitreihen-Pipeline)
         v                                         v
  [Persephone's Sentinel]                  [Raumklimaanwendung]
  - Eigene SQLite-DB & Backups             - Eigene DB/TSDB (z. B. Timescale/SQLite)
  - Pflanzen, Substrate, Kalibrierung      - Temp, rF, CO2, Lux, Wetter, Schimmel
  - Optional (PS-FU-001): Empfängt         - Optional: Pusht aggregierte Raumwerte
    Raum-Temp/rF per Envelope-Push           als `sourceSystem: "room-climate"`
```

- Beide Anwendungen bleiben 100 % unabhängig deploy-, update- und sicherbar (auch in unterschiedlichen Programmiersprachen).
- Für `PS-FU-001` (später) genügt ein kleines Zuordnungs-Mapping (`LocationName` ↔ externe Raum-ID) plus Freischaltung der Metriken `air_temperature` und `relative_humidity` im bestehenden Envelope-Endpunkt.

---

## 7. Konkrete Änderungsvorschläge (nur nach Freigabe, minimal & zielgerichtet)

| Betroffene Datei / Komponente | Geplante Änderung | Begründung |
|---|---|---|
| `docs/adr/0002-sensor-adapter-abstraction.md` | Schärfung um: `(SourceSystem, ExternalDeviceId)`, generischen JSON-Envelope, Idempotenz-Regel, Kalibrierungs-Ownership, `PlantId` XOR `ContainerId`, `StaleAfterMinutes` und `IngestApiKey` | Verbindliche Grundlage vor M4; verhindert Breaking Changes bei `PS-FU-001` |
| `docs/ARCHITECTURE.md` | Ergänzung des Sensor-Ingest-Datenflusses & `PlantEvaluationContext` | Synchronisation mit M4-Design |
| `docs/IMPLEMENTATION_PLAN.md` | Präzisierung der M4-Aufgabenliste (inkl. `PlantEvaluationContext` & `IngestApiKey`) | Klare DoD für Meilenstein 4 |
| `.env.example` | Optionaler Platzhalter `# Sentinel__Sensors__IngestApiKey=` (ohne echtes Secret) | Dokumentation der optionalen Ingest-Absicherung |
| **Meilenstein-4-Code (erst bei M4-Umsetzung):** `Domain` (`ManualCheck`, `Sensor`, `SensorAssignment`, `SensorCalibration`, `Measurement`, `PlantEvaluationContext`), `Application` (`SensorService`, `ManualCheckService`), `Infrastructure` (Migration + Repositories), `Api` (`SensorsController`, `ManualChecksController`) | Umsetzung gemäß geschärftem ADR 0002 | Keine Änderung an bestehenden M1–M3-Tabellen oder APIs |

**Ausdrücklich unverändert bleiben:** Alle M1–M3-Entitäten, bestehenden API-Endpunkte, bestehenden Migrationen, `docker-compose.yml` (kein Broker hinzugefügt) und der Stack.

---

## 8. Migrationsrisiken und Auswirkungen auf bestehende Funktionen

- **Risiko für M1–M3:** **Sehr gering.** Alle neuen Sensor-/Kontrolltabellen sind rein additiv; bestehende `Plants`-, `Containers`- und `CareEvents`-Daten bleiben unangetastet (`QS-16`).
- **Einzige interne Refactoring-Stelle:** Umstellung von `PlantCareEvaluator.Evaluate(Plant, ...)` auf `PlantEvaluationContext` (mit kompatibler Überladung/Factory-Methode für bestehende M1–M3-Tests, sodass alle 46 vorhandenen Tests ohne Bruch weiterlaufen).
- **SQLite-Wachstumsrisiko:** Hochfrequente Rohmessungen könnten die SQLite-Backup-Größe (`QS-09`) langfristig aufblähen – abgemildert durch Idempotenz-Deduplizierung und (in M4/M7) optional konfigurierbare Aufbewahrungs-/Abtastgrenzen für historische Messwerte.

---

## 9. Notwendige Anpassungen an Projektgrundlagen

- **Anforderungskatalog (`Persephones_Sentinel_Anforderungskatalog_V1.1.md`):** **Keine Änderung nötig.** Der Katalog deckt diese Lösung bereits exakt ab (`PS-AR-005`–`008`, `PS-SE-001`–`013`, `PS-FU-001`, Abschnitt 10.2).
- **ADRs:** Präzisierung von `docs/adr/0002-sensor-adapter-abstraction.md` (alternativ ergänzender `ADR 0006` für den sprachneutralen Ingest-Envelope & die Interoperabilitätsgrenze).
- **Implementierungsplan & Architektur:** Kleine Präzisierung in `docs/IMPLEMENTATION_PLAN.md` und `docs/ARCHITECTURE.md` für Meilenstein 4.

---

## 10. Teststrategie und überprüfbare Akzeptanzkriterien (für M4 & Interoperabilität)

1. **Idempotenz & Deduplizierung:** Zweimaliges Senden desselben `(SourceSystem, ExternalDeviceId, ObservedAtUtc, MetricType)` erzeugt genau eine `Measurement`-Zeile (HTTP 200/201 ohne Duplikat).
2. **Kombisensor-Toleranz:** Ein Payload mit `soil_moisture` + `temperature` + `co2` + `battery` wird fehlerfrei akzeptiert (`200`/`201`), Bodenfeuchte gespeichert, nicht genutzte Raumklima-Metriken sauber ignoriert (kein `400`).
3. **Sensortausch & Kalibrierung (`QS-03`, `PS-SE-003`–`005`, `PS-SE-011`):** Neuer Sensor an derselben Pflanze bewahrt alle alten Rohmessungen samt alter Zuordnung und alter Kalibrierung unverändert.
4. **Substrat- & Sensor-Eignung (`QS-01`, `PS-SE-007`, `PS-SE-012`):** Identischer Rohwert ergibt bei Orchidee in `OrchidBark` vs. Einblatt in `UniversalPottingMix` unterschiedliche qualitative Stufen/Eignungshinweise; manuelle Kontrolle funktioniert komplett ohne Sensor.
5. **Staleness & Ausreißer (`QS-10`, `PS-SE-008`, `PS-SE-013`):** Messwert älter als `StaleAfterMinutes` oder `availability = "offline"` → Status `Veraltet` / `Nicht erreichbar`, Empfehlung wechselt zurück auf `Feuchtigkeit prüfen`.
6. **Ingest-Sicherheit:** Ist `Sentinel:Sensors:IngestApiKey` gesetzt, werden Requests ohne/mit falschem Header mit `401` abgewiesen; fehlender Key im `LocalTrusted`-Modus funktioniert weiterhin reibungslos für lokale Entwicklung.
7. **Sensorfreier Betrieb (`QS-11`, `QS-14`):** Alle bestehenden 46 M1–M3-Tests sowie frischer Start ohne Sensor-Konfiguration bleiben unverändert grün.

---

## 11. Funktionen, die bewusst NICHT implementiert werden sollten (YAGNI / Abgrenzung)

- **Kein** eigener Sensor Data Service (Alternative D) und **keine** geteilte Datenbank.
- **Kein** geteiltes NuGet-/Schema-Repository mit der Raumklima-App (Alternative C).
- **Kein** verpflichtender MQTT-Broker oder Home Assistant in `docker-compose.yml` (optionaler MQTT-Adapter erst, wenn konkret benötigt).
- **Keine** Sensor-Autodiscovery-Engine oder direkte USB-/Zigbee-Treiber in Sentinel.
- **Keine** Verarbeitung oder Speicherung von CO₂, Licht, Heiz-/Abkühlverhalten, Schimmelrisiko oder Wetterprognosen in Sentinel.
- **Keine** vorzeitige `Room`/`Zone`-Datenbank-Normalisierung vor `PS-FU-001`.

---

## 12. Entscheidungen zur ausdrücklichen Freigabe

1. **Architektur-Strategie:** Freigabe für **Alternative E (Hybrid)** – bestehende Architektur beibehalten, etablierte lokale Sensor-Infra (Zigbee2MQTT / Home Assistant / eigener Collector) als optionale Quelle, sprachneutraler HTTP/JSON-Envelope (`POST /api/v1/sensors/readings`) als stabile Grenze?
2. **ADR-Fortschreibung:** Schärfungen direkt in `docs/adr/0002-sensor-adapter-abstraction.md` einpflegen oder als neuen `ADR 0006` (Sensor-Interoperabilität & Ingest-Envelope) dokumentieren?
3. **Ingest-API-Key vor M7:** Freigabe für optionales `Sentinel:Sensors:IngestApiKey` (Header `X-Api-Key`) bereits in Meilenstein 4?
4. **Git Push & Weiterarbeit:** Nach Freigabe zunächst die 7 offenen M3-Commits auf `origin/main` pushen, die genehmigte ADR-/Doku-Aktualisierung committen und dann mit **Meilenstein 4** starten?
