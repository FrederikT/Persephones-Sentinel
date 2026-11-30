# ADR 0001: Modularer Monolith, SQLite-Konfiguration und In-Process-Hintergrunddienste

- **Status:** Akzeptiert
- **Datum:** 2026-11-30
- **Bezug:** `PS-AR-003`, `PS-AR-008`, Anforderungskatalog Abschnitt 10.3 & 10.4

## Kontext

Der Stack ist verbindlich auf ASP.NET Core (.NET 10), SQLite + EF Core und Docker Compose festgelegt. Offen war, ob Hintergrundaufgaben (z. B. geplante Backups, tägliche Pflegezusammenfassungen, Sensor-Aktualitätsprüfung) in eigene Worker-Container/Services ausgelagert oder im selben Backend-Prozess betrieben werden.

## Entscheidung

1. **Modularer Monolith:** Das Backend wird als ein ASP.NET-Core-Prozess mit klar getrennten Schichten (`Domain`, `Application`, `Infrastructure`, `Api`) betrieben.
2. **In-Process `IHostedService`:** Zeitgesteuerte Aufgaben (Backup-Scheduler, Benachrichtigungsauswertung, Sensor-Staleness-Prüfung) laufen als registrierte .NET-Hosted-Services im selben Container.
3. **SQLite-Betrieb:** SQLite wird mit aktiviertem `PRAGMA foreign_keys = ON;` und `PRAGMA journal_mode = WAL;` (für Datei-Datenbanken) betrieben, um gleichzeitige Lesezugriffe bei laufenden Schreiboperationen oder Backups sauber zu unterstützen.
4. **Migrationen:** Datenbankänderungen werden ausschließlich als versionierte EF-Core-Migrationen verwaltet.

## Konsequenzen

- **Positiv:** Geringer Betriebsaufwand, ein einzelnes Backend-Image in Docker Compose, kein Message-Broker oder Redis notwendig, konsistente Transaktionen.
- **Negativ / Grenzen:** Keine horizontale Multi-Instanz-Skalierung mit SQLite; für den vorgesehenen Self-Hosted-/Einzelhaushaltsbetrieb ist dies bewusst ausreichend. Spätere PostgreSQL-Unterstützung bleibt über EF Core möglich.
