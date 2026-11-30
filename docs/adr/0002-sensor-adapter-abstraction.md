# ADR 0002: Optionale Sensoranbindung über austauschbare Adapter

- **Status:** Akzeptiert (konkretisiert und teilweise abgelöst durch [ADR 0006](0006-sensor-interoperability-and-ingest-contract.md))
- **Datum:** 2026-11-30
- **Bezug:** `PS-SE-001` bis `PS-SE-013`, `PS-AR-005` bis `PS-AR-007`, Abschnitt 10.1 & 10.2
- **Siehe auch:** [ADR 0006: Sensor-Interoperabilität, versionierter HTTP-JSON-Ingest-Vertrag und Ingest-Absicherung](0006-sensor-interoperability-and-ingest-contract.md)

## Kontext

Bodenfeuchtesensoren sind optional; konkrete Hardware (z. B. kapazitive Zigbee-Sensoren), Gateway und Transportprotokoll sind bewusst offen. Zudem darf keine Pflichtabhängigkeit zu einem separaten Raumklima-Projekt entstehen.

## Entscheidung

1. **Sensorfrei als Standard:** Die Anwendung startet und funktioniert vollständig ohne konfigurierten Sensoradapter.
2. **Adapter-Schnittstelle:** Eingehende Sensordaten werden in `Application` über ein stabiles Ingest-Modell entkoppelt (Geräte-ID, UTC-Zeitstempel, Rohwert, Einheit/Metadaten). Die fachliche Interpretation (Kalibrierung, Substrat-Eignung, Alter/Veraltet-Status, qualitative Stufe) erfolgt ausschließlich in `Domain`/`Application`.
3. **Primärer V1.0-Ingest-Pfad:** Ein dokumentierter, authentifizierter HTTP-Push-Endpunkt (`/api/v1/sensors/readings`, Umsetzung in Meilenstein 4) erlaubt es beliebigen lokalen Datensammlern (z. B. Raspberry Pi, Zigbee2MQTT-Bridge, Skripten), Messwerte ohne zusätzlichen Broker einzuliefern.
4. **Optionaler MQTT-Adapter:** Ein MQTT-Consumer kann bei Bedarf als optionaler Adapter ergänzt werden, ohne einen MQTT-Broker zur Pflichtkomponente von `docker-compose.yml` zu machen.

## Konsequenzen

- **Positiv:** Keine Bindung an spezifische Sensorhardware oder ein zweites Projekt; einfache Testbarkeit mit synthetischen Messwerten.
- **Unsicherheit:** Konkrete Substrat-Kalibrierkurven und Hardware-Eignung (insbesondere bei grober Orchideenrinde, LECA oder Aroid-Mix) müssen in der Praxis je Sensortyp validiert werden; die Software erzwingt daher keine universelle Prozent-Skala.
