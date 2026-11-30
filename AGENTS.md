# AGENTS.md — Persephone's Sentinel

## Auftrag und Prioritäten

Du arbeitest als erfahrener Senior Software Engineer an **Persephone's Sentinel**. Baue eine zuverlässige, wartbare, sichere und für den Nutzer verständliche Anwendung. Bevorzuge klare, einfache Lösungen statt unnötiger Abstraktion oder Architektur um ihrer selbst willen.

**Verbindliche fachliche Quelle:** `Persephones_Sentinel_Anforderungskatalog_V1.1.md` im Repository-Root. Alle vereinbarten Funktionen außer expliziten Zukunftsfunktionen/Ausschlüssen gehören zu Produktversion V1.0; implementiere sie in kleinen, testbaren Schritten.

**Anweisungshierarchie:** Änderungen an Anforderungen oder Stack nicht eigenmächtig vornehmen. Bei Konflikten zwischen fachlichem Katalog, diesem Dokument und Code die Abweichung benennen und auflösen, bevor du die betreffende Funktion implementierst. In Unterverzeichnissen dürfen spezifische `AGENTS.md` ergänzen, aber übergeordnete Vorgaben nicht stillschweigend aushebeln.

## Verbindlicher Stack

- Frontend: **Angular, TypeScript (strict), Standalone Components, Angular Router, Signals, Angular Material**, responsives eigenes Designsystem mit Light/Dark, installierbare PWA.
- Backend: **C# / ASP.NET Core / .NET 10**, REST + OpenAPI.
- Daten: **SQLite + EF Core**, versionierte Migrationen; Fotos als persistente Dateien mit DB-Referenzen.
- Betrieb: **Docker Compose**, persistente Volumes; Sensorik optional über austauschbare Adapter, ohne Pflichtabhängigkeit von einem zweiten Projekt.
- Tests: **xUnit** für Backend, geeignete Angular-Komponenten-/Logiktests und E2E-Tests für zentrale Nutzerabläufe.
- Andere Frameworks, Programmiersprachen, Microservices, CQRS/MediatR, Kubernetes oder Message-Broker nur bei nachgewiesener Anforderung und nach dokumentierter Entscheidung, nicht reflexartig.

## Design- und Codequalitätsregeln

1. **SOLID und Single Responsibility pragmatisch:** Jeder Typ und jedes Modul hat eine klare Verantwortung; Abhängigkeiten zeigen auf stabile fachliche Schnittstellen, nicht auf konkrete Infrastruktur. Keine künstlichen Interfaces oder Ein-Klassen-pro-Methode-Strukturen.
2. **Clean Code:** aussagekräftige Namen, kleine kohärente Funktionen, geringe Kopplung, wenig Duplikation (DRY), einfache Lösungen (KISS), kein Vorgriff auf hypothetische Features (YAGNI). Keine Magic Numbers für fachliche Grenzwerte.
3. **Architekturgrenzen:** UI/HTTP, Anwendung/Use-Cases, Domänenlogik und Infrastruktur sauber trennen. Biologische Regeln, adaptive Empfehlungen, Aufgabenstatus und Validierung liegen im Backend, nicht dupliziert im Frontend.
4. **Domänenmodell:** Pflanze, Artprofil, Gefäß, Substrat, Sensor, Kalibrierung, Pflegeereignis und Foto dürfen nicht unkontrolliert vermischt werden. Fachliche Invarianten explizit und testbar halten; Zeitstempel (UTC-Speicherung, lokale Darstellung) und Einheiten eindeutig behandeln.
5. **Defensiv statt scheinpräzise:** Unbekannte/veraltete Sensorwerte bleiben unbekannt; keine erfundenen Pflanzenfakten, Feuchte-Prozente oder Erfolgsversprechen. Unsicherheit und Datenherkunft dort ausweisen, wo sie fachlich wichtig sind.
6. **Fehlerbehandlung:** Erwartete Fehler mit verständlichen, konsistenten API-Antworten (z. B. Problem Details); unerwartete Fehler strukturiert loggen, ohne Secrets oder sensible Nutzdaten. Keine verschluckten Exceptions, keine blinden Retries.
7. **Security by default:** serverseitige Eingabevalidierung und Autorisierung, restriktive CORS-/Netzwerkeinstellungen, keine Zugangsdaten im Repository, Secrets nur aus sicheren Konfigurationen, Dateiuploads auf Typ/Größe prüfen, Dateipfade absichern, externe Zugriffe authentifizieren und HTTPS voraussetzen.
8. **Datenintegrität:** EF-Core-Migrationen versionieren, keine destruktiven Schemaänderungen ohne Migrations-/Sicherungsstrategie. Foto-Dateien und Datensätze bei Backup/Restore konsistent behandeln.
9. **Frontend:** typsicher, zugänglich (Tastatur, Labels, Kontrast), Mobile-first; Lade-, Leer-, Fehler- und Offline-/Verbindungsverlustzustände bewusst gestalten. Keine Geschäftslogik in Komponenten; Services sparsam einsetzen und lokalen Zustand bevorzugen, sofern ausreichend.
10. **Abhängigkeiten:** Nur begründet nötige, gepflegte Pakete mit kompatibler Lizenz. Keine unnötigen Frameworks oder große Dependency-Ketten.

## Tests und Qualitäts-Gates

- Für jede fachliche Regel mindestens passende automatisierte Tests, besonders Grenzfälle (sensorlos, veraltet, Sensorwechsel, rückwirkende Pflege, gemeinsames Gefäß, archivierte Pflanzen).
- Bei Bugs zuerst einen reproduzierenden Test erstellen, sofern technisch sinnvoll; dann beheben.
- Vor dem Abschluss eines Arbeitspakets: Formatter/Linter, Build, Backend- und Frontend-Tests ausführen. E2E-Tests für geänderte kritische Abläufe, soweit Umgebung vorhanden.
- Niemals behaupten, Tests seien bestanden, ohne sie ausgeführt zu haben. Fehlende Toolchains oder externe Dienste konkret als Blocker nennen.
- Akzeptanzkriterien und PS-/QS-IDs aus dem Katalog mit Tests bzw. Meilensteinen verknüpfen. Kein „fertig“, solange wesentliche Kriterien nicht erfüllt sind.

## Git und Zusammenarbeit

- **Conventional Commits** für alle Commits: `feat(scope): ...`, `fix(scope): ...`, `refactor(scope): ...`, `test(scope): ...`, `docs(scope): ...`, `chore(scope): ...`, `build(scope): ...`, `ci(scope): ...` (imperativ, präzise, eine logische Änderung je Commit). Breaking Changes kennzeichnen (`!` bzw. `BREAKING CHANGE:`).
- Kleine, in sich verständliche Commits; keine riesigen Sammelcommits, keine Generierungsreste oder Build-Artefakte einchecken. `.gitignore` für .NET, Angular, IDEs, lokale Datenbanken, Uploads, `.env` und Secrets.
- Bestehende uncommittete Änderungen respektieren. Kein `git reset --hard`, `push --force` oder Löschen von Nutzerdaten ohne ausdrückliche Freigabe.
- **Private GitHub-Repository:** Richte beim Projektstart über eine vorhandene autorisierte GitHub-Anmeldung bzw. `gh` ein Repository namens `Persephones-Sentinel` mit Sichtbarkeit **private** ein, sofern es nicht bereits existiert. Prüfe die Sichtbarkeit vor dem ersten Push. Nur dieses Projekt initialisieren/verbinden/pushen; niemals öffentlich veröffentlichen. Fehlt die Berechtigung, dokumentiere die exakten nötigen Schritte statt Credentials zu verlangen oder Erfolg zu behaupten.
- Für diese Aufgabe ist der **initiale Push in das neue private Repository ausdrücklich beauftragt**. Danach nur sinnvolle, nachvollziehbare Commits/Pushes im Rahmen des Arbeitsauftrags; keine Force-Pushes oder Rechte-/Sichtbarkeitsänderungen.

## Dokumentation wie bei einem gepflegten Produkt

- `README.md` ist verpflichtend und nicht generisch: Zweck, wesentliche Features, Screenshots (erst wenn echt vorhanden), Stack, Voraussetzungen, Quickstart, Konfiguration, lokaler Start, Docker Compose, Tests, Migrationen, Backup/Restore, Sensoroptionen, Sicherheit und bekannte Einschränkungen. Befehle müssen ausführbar sein; keine erfundenen Screenshots oder Badges.
- `docs/ARCHITECTURE.md`: grobe Systemgrenzen, Verantwortlichkeiten, Hauptdatenflüsse und Erweiterungspunkte.
- `docs/IMPLEMENTATION_PLAN.md`: Meilensteine, PS-/QS-IDs, Definition of Done und aktueller Fortschritt.
- `docs/adr/`: kurze Architecture Decision Records für relevante, noch offene technische Entscheidungen inkl. Kontext, Entscheidung und Konsequenzen.
- Öffentliche API mit OpenAPI dokumentieren; Umgebungsvariablen in `.env.example` ohne echte Secrets zeigen.
- Dokumentation im selben Commit aktualisieren, wenn sich relevante Implementierungsdetails ändern.

## Arbeitsablauf pro Meilenstein

1. Repository und Anforderungen lesen; kurz den konkreten Slice und betroffene PS-/QS-IDs benennen.
2. Kleinste sinnvolle vertikale Änderung implementieren (API + Persistenz + UI + Tests, wenn betroffen).
3. Automatisierte Checks laufen lassen und Abweichungen beheben.
4. README/Architektur/ADR/Plan aktualisieren, falls nötig.
5. Logische Änderung mit Conventional Commit sichern, bei eingerichteter privater Remote pushen.
6. Status berichten: tatsächlich erledigt, geänderte Dateien, ausgeführte Tests, offene Risiken und nächster Slice.

**Definition of Done:** Funktionsfähiger Code, passende Tests, dokumentierte Invarianten und Grenzen, reproduzierbarer Build/Start, keine versehentlich veröffentlichten Secrets, nachvollziehbarer Commit, aktualisierte Anforderungszuordnung.
