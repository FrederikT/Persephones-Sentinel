# ADR 0005: Lokaler Pflanzenprofil-Katalog, Benachrichtigungskanäle und PWA-Offline-Grenze

- **Status:** Akzeptiert
- **Datum:** 2026-11-30
- **Bezug:** `PS-PF-001` bis `PS-PF-009`, `PS-NT-001` bis `PS-NT-009`, `PS-AR-009`, `PS-AR-010`, Abschnitt 10.6, 10.9 & 10.11

## Kontext

Externe Pflanzen-APIs sind lizenzrechtlich oft eingeschränkt oder erfordern Internetzugang (`PS-RU-018`). Ebenso sind konkrete Benachrichtigungskanäle (z. B. Push, Mail, Webhook) und der Umfang von PWA-Offline-Fähigkeiten offen.

## Entscheidung

1. **Lokaler Beispielkatalog (Meilenstein 2):** Es wird ein schlanker, lizenzrechtlich unbedenklicher lokaler Katalog gängiger Zimmerpflanzen (z. B. Monstera deliciosa, Phalaenopsis-Orchidee, Yucca, Efeutute, Einblatt, Bogenhanf) ausgeliefert. Jeder Eintrag trägt explizit `DataSource = "local-curated"`, einen Zeitstempel sowie ggf. Unsicherheitshinweise. Fehlende Angaben bleiben `null` statt geschätzt. Ein dokumentierter JSON-Importpfad ermöglicht spätere Erweiterungen aus eigenen oder freien Quellen.
2. **Benachrichtigungen (Meilenstein 5):** Ein serverseitiger Scheduler erzeugt die tägliche Pflegezusammenfassung und optionale kritische Sofortmeldungen. Über `INotificationChannel` werden unterstützt:
   - In-App-Benachrichtigungszentrum (immer aktiv)
   - Optionaler generischer Webhook (z. B. für ntfy, Gotify, Pushover, Home Assistant) und/oder SMTP ohne laufenden Browser-Tab (`PS-NT-009`).
3. **PWA-Scope:** Die Angular-App ist als installierbare PWA (Web App Manifest + Service Worker für App-Shell-Caching) ausgelegt. Vollständige Offline-Schreibfähigkeit mit Konfliktsynchronisation ist bewusst **nicht** Teil von V1.0; bei Verbindungsverlust zeigt die UI einen klaren Offline-/Fehlerzustand an.

## Konsequenzen

- **Positiv:** Volle Offline-Autarkie im Heimnetz ohne externe API-Abhängigkeit; keine Lizenzrisiken; realistische PWA-Qualität ohne komplexe CRDT-/Sync-Bugs.
- **Unsicherheit:** Exakte biologische Grenzwerte je Art/Substrat variieren nach Standortklima; das System kommuniziert Empfehlungen daher stets qualitativ mit Datenherkunft und erlaubt individuelle Überschreibungen pro Pflanze.
