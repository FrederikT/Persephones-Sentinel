# ADR 0006: Sensor-Interoperabilität, versionierter HTTP-JSON-Ingest-Vertrag und Ingest-Absicherung

- **Status:** Akzeptiert
- **Datum:** 2026-11-30
- **Bezug:** `PS-SE-001` bis `PS-SE-013`, `PS-AR-001` bis `PS-AR-008`, `PS-SC-001` bis `PS-SC-006`, `PS-RU-003` bis `PS-RU-005`, `QS-01`, `QS-03`, `QS-10`
- **Ergänzt / präzisiert:** [ADR 0002](0002-sensor-adapter-abstraction.md)
- **Grundlage:** [Sensor-Interoperabilitäts-Architekturreview](../SENSOR_INTEROPERABILITY_REVIEW.md)

---

## Kontext

Persephone's Sentinel ist ein eigenständiger modularer Monolith (ASP.NET Core / .NET 10, SQLite, Angular PWA) mit optionaler Bodenfeuchtesensorik (`PS-AR-005` bis `PS-AR-007`). Perspektivisch ist eine zweite, unabhängig betriebene Anwendung zur Raumklimaanalyse vorgesehen (Temperatur, Luftfeuchtigkeit, CO₂, Licht, Lüftungsempfehlungen, Schimmelrisiko).

Die bestehende Architektur sollte überprüft werden, damit beide Systeme künftig auf einer gemeinsamen, etablierten lokalen IoT-Infrastruktur (z. B. Zigbee2MQTT, MQTT oder Home Assistant) oder einem sprachneutralen Datensammler koexistieren können, **ohne** dass Persephone's Sentinel von einem zweiten Projekt, einer gemeinsamen Codebibliothek, einer gemeinsamen Datenbank oder einem verpflichtenden MQTT-Broker abhängig wird.

---

## Abgelöste bzw. konkretisierte Festlegungen aus ADR 0002

Die Grundprinzipien von ADR 0002 (sensorfreier Betrieb als Standard, Entkopplung über ein Ingest-Modell, fachliche Bewertung ausschließlich im Backend) bleiben **vollständig erhalten**. Folgende Punkte aus ADR 0002 werden durch dieses ADR konkretisiert bzw. abgelöst:

1. **Sensoridentität (konkretisiert):** Statt einer einzelnen unqualifizierten `Geräte-ID` identifiziert Sentinel Sensoren eindeutig über das fachlich neutrale Tupel `(SourceSystem, ExternalDeviceId)` (z. B. `("zigbee2mqtt", "0x00158d0001234567")` oder `("http-push", "sensor-livingroom-01")`).
2. **Ingest-Vertrag (konkretisiert):** `POST /api/v1/sensors/readings` verwendet einen explizit versionierten, sprachneutralen JSON-Envelope (`schemaVersion: "1.0"`) mit JSON-Schema-Definition ([`sensor-ingest-v1.schema.json`](../contracts/sensor-ingest-v1.schema.json)), OpenAPI-Dokumentation und klar definierten Semantiken für Rohwerte vs. physikalische Messwerte, Datenqualität, Idempotenz sowie verspätete/doppelte/widersprüchliche Messungen.
3. **Authentifizierung ab Meilenstein 4 (verschärft gegenüber früherem Plan):** Die Absicherung des Sensor-Ingest-Endpunkts wird nicht erst in Meilenstein 7, sondern **bereits in Meilenstein 4** verpflichtend umgesetzt.

---

## Entscheidung (Alternative E – Hybridarchitektur)

### 1. Systemgrenzen und Architekturtreue
- Der vereinbarte Tech-Stack (.NET 10, ASP.NET Core, SQLite + EF Core, Angular PWA, Docker Compose) und der 4-Schichten-Monolith bleiben unverändert.
- Es werden **kein** separater Sensor Data Service, **keine** gemeinsame Sensorbibliothek, **keine** zusätzliche Datenbank und **kein** verpflichtender MQTT-Broker eingeführt.
- Etablierte lokale IoT-Infrastruktur (z. B. Zigbee2MQTT, MQTT, Home Assistant) ist ein optionaler, externer Lieferant. Beide Anwendungen bleiben vollständig unabhängige Consumer mit jeweils eigener Datenhaltung.

### 2. Sprachneutraler, versionierter HTTP-JSON-Ingest-Vertrag (`v1.0`)
- Endpunkt: `POST /api/v1/sensors/readings`
- Request-Envelope:
  - `schemaVersion`: Pflichtfeld, aktuell `"1.0"`.
  - `sourceSystem`: Pflichtfeld (z. B. `"http-push"`, `"zigbee2mqtt"`, `"home-assistant"`, `"room-climate"`), max. 64 Zeichen.
  - `readings`: Nicht-leeres Array (1 bis 500 Einträge pro Request).
- Jeder Eintrag in `readings` enthält:
  - `externalDeviceId`: Stabile Hardware-/Quell-ID (max. 128 Zeichen), zusammen mit `sourceSystem` eindeutig.
  - `observedAtUtc`: Zeitstempel der Messung in UTC (ISO 8601 mit explizitem Offset/`Z`); `receivedAtUtc` wird serverseitig gesetzt.
  - `metric`: Standardisierter Messgrößenschlüssel:
    - V1.0-Kern (fachlich ausgewertet & gespeichert): `soil_moisture`, `battery`
    - Kompatibilitäts-/Raumklima-Erweiterung (im Vertrag akzeptiert, in V1.0 fachlich nicht ausgewertet und ohne Fehler ignoriert): `air_temperature`, `relative_humidity`, `illuminance`, `co2`
  - `value`: Numerischer Messwert (`double`, endlich, kein `NaN`/`Infinity`).
  - `unit`: Explizite Einheit gemäß Messgröße (z. B. `"raw"`, `"%"`, `"mV"`, `"C"`, `"lx"`, `"ppm"`).
  - `valueKind`: `"raw"` (unveränderter Sensorrohwert, z. B. ADC/kapazitiver Zähler), `"calibrated"` (bereits geräteseitig umgerechneter Wert), `"physical"` (physikalische Größe mit fester Einheit wie `%` Batterie, `°C`, `lx`).
  - `quality`: `"valid"` (Standard), `"suspect"`, `"out_of_range"`.
  - `availability` (optional): `"online"`, `"offline"`, `"unknown"`.
  - `externalReadingId` (optional): Quellseitige Nachrichten-/Lese-ID für Nachvollziehbarkeit.

### 3. Rohwerte, Kalibrierung und Datenhoheit
- `Measurement` ist **append-only**: Eingehende Rohwerte (`RawValue`, `Unit`, `ValueKind`) werden niemals durch eine Kalibrierung überschrieben (`PS-SE-006`).
- Substrat- und pflanzenspezifische Kalibrierungen (`SensorCalibration`) liegen ausschließlich in Sentinel, sind zeitlich versioniert (`ValidFromUtc`, `ValidUntilUtc`) und bleiben bei Sensor- oder Substratwechsel historisch nachvollziehbar (`QS-03`).
- `PlantCareEvaluator` interpretiert `soil_moisture` stets über den Sensortyp (`SensorKind`), das aktuelle Substrat (`PS-SE-012`), die zum Messzeitpunkt aktive Kalibrierung (falls vorhanden) und die Datenaktualität (`SensorFreshness`).

### 4. Idempotenz, verspätete, doppelte und widersprüchliche Messungen
- **Idempotenzschlüssel:** `(SensorId, ObservedAtUtc, MetricType)` (eindeutiger Datenbankindex).
- **Exakte Duplikate** (gleicher Schlüssel, identischer Wert innerhalb numerischer Toleranz `1e-6`, gleiche Einheit & `ValueKind`): werden idempotent als `duplicate` gezählt und nicht erneut gespeichert.
- **Widersprüchliche Messungen** (gleicher Schlüssel, aber abweichender Wert oder andere Einheit/`ValueKind`): überschreiben den bestehenden Rohwert **nicht** stillschweigend. Sie werden als `conflict` protokolliert, in der Antwort ausgewiesen und im Log strukturiert gemeldet.
- **Verspätete Messungen** (`ObservedAtUtc` älter als der jüngste gespeicherte Wert, aber noch innerhalb des zulässigen historischen Fensters): werden regulär historisch gespeichert, verändern aber nicht fälschlich den aktuellen Bewertungszustand, da `PlantCareEvaluator` nach dem jüngsten `ObservedAtUtc` bewertet.
- **Zukunftswerte:** Messungen mit `ObservedAtUtc > UtcNow + 5 Minuten` (Clock-Skew-Toleranz) werden als ungültig abgelehnt.
- **Unbekannte Sensoren:** Eingehende Messungen für noch nicht registrierte `(SourceSystem, ExternalDeviceId)` werden entweder abgewiesen (`unknown_sensor`) oder nicht stillschweigend einer Pflanze zugeordnet — automatische Pflanzenzuordnungen finden niemals statt.

### 5. Absicherung des Ingest-Endpunkts (verbindlich ab Meilenstein 4)
- **Optionaler Betrieb:** `Sentinel:Sensors:IngestEnabled` ist standardmäßig `false`. Ohne Aktivierung antwortet der Ingest-Endpunkt defensiv mit `503 Service Unavailable` (sensorfreier Betrieb bleibt unangetastet).
- **Pflicht-Authentifizierung als Standard:** Ist `IngestEnabled=true`, prüft der Endpunkt zwingend den Header `X-Api-Key` gegen `Sentinel:Sensors:IngestApiKey` mit zeitkonstantem Vergleich (`CryptographicOperations.FixedTimeEquals`). Ist kein ausreichend langer Key konfiguriert (`>= 16` Zeichen), schlägt der Ingest fail-closed fehl (`503`), niemals offen.
- **Expliziter Entwicklungsmodus:** Ein ungeschützter Ingest ist nur zulässig, wenn `Sentinel:Sensors:AllowUnauthenticatedIngest=true` **und** `ASPNETCORE_ENVIRONMENT=Development` aktiv sind; beim Start wird eine deutliche Warnung geloggt.
- **Transport & Eingabeschutz:** Produktionsbetrieb setzt HTTPS über Reverse Proxy voraus; Request-Body ist hart begrenzt (`256 KiB`), Batchgröße auf max. `500` Messwerte, strenge Feldlängen- und Wertebereichsvalidierung; API-Keys werden niemals geloggt oder in Responses/Logs reflektiert.

### 6. Aufbewahrung und Wachstumsschutz historischer Messdaten
- Um unbegrenztes SQLite-Wachstum bei hochfrequenten Sensoren zu verhindern, unterstützt Sentinel eine konfigurierbare Aufbewahrungsfrist für rohe Sensormesswerte (`Sentinel:Sensors:RetentionDays`, Standard: `365` Tage, `0` = unbegrenzt).
- Die Bereinigung entfernt ausschließlich veraltete Rohmessungen oberhalb der konfigurierten Frist und behält dabei mindestens die letzte gültige Messung je aktivem Sensor, alle `ManualCheck`-Einträge, alle `CareEvent`-Einträge sowie alle `SensorAssignment`- und `SensorCalibration`-Historien vollständig bei.

### 7. Offenheit für die zukünftige Raumklimaanwendung
- Die Raumklimaanwendung kann vollständig unabhängig von Sprache, Framework und Source Code von Sentinel entwickelt werden.
- Sie kann optional Messwerte im beschriebenen JSON-v1-Format an Sentinel liefern (z. B. `air_temperature`, `relative_humidity`, `illuminance`), ohne dass Sentinel diese in V1.0 fachlich verarbeiten muss.
- Eine spätere Auswertung von Raumklimadaten in Sentinel erfolgt erst in einer künftigen Produktversion über neue, rückwärtskompatible Erweiterungen (oder `schemaVersion: "1.1"`/`"2.0"`).

---

## Konsequenzen

- **Positiv:**
  - Klare Trennung zwischen transportneutralem Ingest-Vertrag und pflanzenfachlicher Domänenlogik.
  - Sofortige Sicherheit für produktive Sensor-Bridges ab Meilenstein 4.
  - Vollständige Unabhängigkeit einer künftigen Raumklimaanwendung (beliebige Programmiersprache).
  - Kein zusätzlicher Betriebsaufwand (kein Pflicht-Broker, kein zweiter Dienst).
- **Trade-offs / bewusst akzeptierte Grenzen:**
  - Externe IoT-Quellen (z. B. Zigbee2MQTT) benötigen bei Nutzung von HTTP-Push ein kleines Mapping-Skript oder einen späteren optionalen MQTT-Adapter innerhalb von `Infrastructure`.
  - Raumklimamessgrößen werden in V1.0 im Ingest-Vertrag akzeptiert, aber noch nicht in der Sentinel-Datenbank ausgewertet oder visualisiert.
