# Sensor-Interoperabilität & HTTP-Ingest-Leitfaden

Dieses Dokument beschreibt den sprach- und herstellerunabhängigen **Sensor-Ingest-Vertrag v1.0** von **Persephone's Sentinel** gemäß [ADR 0006](adr/0006-sensor-interoperability-and-ingest-contract.md).

Alle Beispiele in diesem Dokument sind **generisch und synthetisch**. Sie enthalten keine persönlichen Hostnamen, IP-Adressen oder Zugangsdaten.

---

## 1. Grundprinzipien

1. **Sensorik ist optional:** Persephone's Sentinel funktioniert vollständig ohne Sensoren (`Sentinel__Sensors__IngestEnabled=false`).
2. **Kein gemeinsamer Code nötig:** Externe Datensammler (Zigbee2MQTT-Bridge, Home Assistant, Raspberry-Pi-Skript oder eine künftige unabhängige Raumklimaanwendung in beliebiger Programmiersprache) kommunizieren ausschließlich über den dokumentierten HTTP-JSON-Vertrag.
3. **Eindeutige Sensoridentität:** Ein Sensor wird eindeutig über das Tupel `(sourceSystem, externalDeviceId)` identifiziert.
4. **Rohwerterhalt:** Eingehende Messwerte werden unverändert (`raw`, `calibrated` oder `physical`) gespeichert. Substrat- und pflanzenspezifische Kalibrierungen verwaltet ausschließlich Sentinel.
5. **Keine automatische Pflanzenzuordnung:** Unregistrierte Sensoren werden beim Ingest gemeldet (`unknown_sensor`), aber niemals automatisch einer Pflanze zugeordnet.

---

## 2. Endpunkt, Authentifizierung & Limits

- **Methode & Pfad:** `POST /api/v1/sensors/readings`
- **Content-Type:** `application/json`
- **Formales JSON Schema:** [`docs/contracts/sensor-ingest-v1.schema.json`](contracts/sensor-ingest-v1.schema.json)
- **OpenAPI:** Im Entwicklungsmodus (oder per `Sentinel__OpenApi__Enabled=true`) unter `/openapi/v1.json`.
- **Authentifizierung (Standard bei aktiviertem Ingest):**
  - Header: `X-Api-Key: <konfigurierter-geheimer-schlüssel>`
  - Konfiguration: `Sentinel__Sensors__IngestEnabled=true` und `Sentinel__Sensors__IngestApiKey=<mindestens 16 Zeichen>`
  - Produktivbetrieb setzt HTTPS über einen Reverse Proxy voraus.
  - Ungeschützter Entwicklungsmodus erfordert explizit `ASPNETCORE_ENVIRONMENT=Development` **und** `Sentinel__Sensors__AllowUnauthenticatedIngest=true`.
- **Schutzgrenzen:**
  - Maximale Request-Größe: `256 KiB`
  - Maximale Anzahl Messwerte pro Request: `500`
  - Maximale Zukunftstoleranz (Clock Skew): `+5 Minuten` gegenüber Server-UTC

---

## 3. Messgrößen, Einheiten & Semantik

| `metric` | Empfohlene `unit` | Typisches `valueKind` | Verarbeitung in Sentinel V1.0 |
|---|---|---|---|
| `soil_moisture` | `raw`, `%`, `mV` | `raw` oder `calibrated` | Gespeichert & für qualitative Feuchtigkeitsstufe ausgewertet |
| `battery` | `%`, `V`, `mV` | `physical` | Gespeichert (Sensordiagnose / Verfügbarkeit) |
| `air_temperature` | `C` | `physical` | Vertragsgültig; in V1.0 akzeptiert & ignoriert (`ignored`) |
| `relative_humidity` | `%` | `physical` | Vertragsgültig; in V1.0 akzeptiert & ignoriert (`ignored`) |
| `illuminance` | `lx` | `physical` | Vertragsgültig; in V1.0 akzeptiert & ignoriert (`ignored`) |
| `co2` | `ppm` | `physical` | Vertragsgültig; in V1.0 akzeptiert & ignoriert (`ignored`) |

### Idempotenz, Duplikate, Konflikte und verspätete Messungen

- **Idempotenzschlüssel:** `(sourceSystem, externalDeviceId, observedAtUtc, metric)`
- **Exaktes Duplikat:** Gleicher Schlüssel und gleicher Wert (Toleranz `1e-6`), gleiche Einheit und gleiches `valueKind` → Ergebnis `duplicate` (kein Fehler, kein doppelter Eintrag).
- **Widersprüchliche Messung:** Gleicher Schlüssel, aber abweichender Wert, abweichende Einheit oder anderes `valueKind` → Ergebnis `conflict`; bestehender Rohwert bleibt unangetastet.
- **Verspätete Messung:** Älter als der jüngste gespeicherte Wert → wird historisch gespeichert (`accepted`), überschreibt aber nicht den aktuellen Bewertungsstatus.
- **Zukunftsmessung (`observedAtUtc > UtcNow + 5 min`):** → Ergebnis `rejected`.

---

## 4. Generische Beispiel-Payloads

### 4.1 Kapazitiver Bodenfeuchtesensor (Rohwert + Batterie)

```json
{
  "schemaVersion": "1.0",
  "sourceSystem": "http-push",
  "readings": [
    {
      "externalDeviceId": "soil-sensor-example-01",
      "observedAtUtc": "2026-11-30T15:30:00Z",
      "metric": "soil_moisture",
      "value": 642,
      "unit": "raw",
      "valueKind": "raw",
      "quality": "valid",
      "availability": "online",
      "externalReadingId": "msg-20261130-0001"
    },
    {
      "externalDeviceId": "soil-sensor-example-01",
      "observedAtUtc": "2026-11-30T15:30:00Z",
      "metric": "battery",
      "value": 92,
      "unit": "%",
      "valueKind": "physical",
      "quality": "valid",
      "availability": "online"
    }
  ]
}
```

### 4.2 Kombisensor (z. B. Zigbee2MQTT / Home Assistant Bridge)

Ein Kombisensor liefert Bodenfeuchte gemeinsam mit Temperatur und Licht. Sentinel verarbeitet `soil_moisture` und `battery` und ignoriert die Raumklimawerte sauber ohne Fehler:

```json
{
  "schemaVersion": "1.0",
  "sourceSystem": "zigbee2mqtt",
  "readings": [
    {
      "externalDeviceId": "0x00158d0000000001",
      "observedAtUtc": "2026-11-30T15:35:00Z",
      "metric": "soil_moisture",
      "value": 41.5,
      "unit": "%",
      "valueKind": "calibrated",
      "quality": "valid",
      "availability": "online"
    },
    {
      "externalDeviceId": "0x00158d0000000001",
      "observedAtUtc": "2026-11-30T15:35:00Z",
      "metric": "air_temperature",
      "value": 21.4,
      "unit": "C",
      "valueKind": "physical",
      "quality": "valid"
    },
    {
      "externalDeviceId": "0x00158d0000000001",
      "observedAtUtc": "2026-11-30T15:35:00Z",
      "metric": "illuminance",
      "value": 420,
      "unit": "lx",
      "valueKind": "physical",
      "quality": "valid"
    }
  ]
}
```

### 4.3 Beispielaufruf mit `curl`

```bash
curl -X POST https://sentinel.example.local/api/v1/sensors/readings \
  -H "Content-Type: application/json" \
  -H "X-Api-Key: REPLACE_WITH_YOUR_SECRET_KEY" \
  -d @payload.json
```

### 4.4 Beispielantwort (`200 OK`)

Beispielantwort für Payload 4.2 (1 `soil_moisture` akzeptiert, 2 Raumklima-Werte ignoriert):

```json
{
  "accepted": 1,
  "duplicates": 0,
  "ignored": 2,
  "conflicts": 0,
  "rejected": 0,
  "unknownSensors": 0,
  "results": [
    {
      "index": 0,
      "externalDeviceId": "0x00158d0000000001",
      "metric": "soil_moisture",
      "outcome": "accepted",
      "reason": null
    },
    {
      "index": 1,
      "externalDeviceId": "0x00158d0000000001",
      "metric": "air_temperature",
      "outcome": "ignored",
      "reason": "Messgröße 'air_temperature' ist für zukünftige Raumklima-Interoperabilität reserviert und wird in V1.0 nicht gespeichert."
    },
    {
      "index": 2,
      "externalDeviceId": "0x00158d0000000001",
      "metric": "illuminance",
      "outcome": "ignored",
      "reason": "Messgröße 'illuminance' ist für zukünftige Raumklima-Interoperabilität reserviert und wird in V1.0 nicht gespeichert."
    }
  ]
}
```

---

## 5. Entwicklung einer unabhängigen Raumklimaanwendung

Eine separate Raumklimaanwendung kann in einer beliebigen Programmiersprache (z. B. Python, Go, Rust, TypeScript oder C#) und mit eigener Datenbank entwickelt werden:

- **Gemeinsame Hardware-Schicht (optional):** Beide Anwendungen können unabhängig voneinander denselben MQTT-Broker, Zigbee2MQTT oder Home Assistant konsumieren.
- **Unabhängige Datenmodelle:** Raumkomfort, Lüftungsempfehlungen, CO₂-Verläufe und Schimmelrisiko gehören ausschließlich in die Raumklimaanwendung.
- **Optionale Kopplung über HTTP-JSON:** Falls die Raumklimaanwendung künftig Umgebungsdaten (`air_temperature`, `relative_humidity`, `illuminance`) an Sentinel weiterleiten soll, genügt ein einfacher HTTP-Client gegen `POST /api/v1/sensors/readings` gemäß [`sensor-ingest-v1.schema.json`](contracts/sensor-ingest-v1.schema.json). Es ist keine Code-, Paket- oder Datenbankkopplung erforderlich.
