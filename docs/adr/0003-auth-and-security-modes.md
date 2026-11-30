# ADR 0003: Sicherheits- und Authentifizierungsmodi (Einzelbenutzer & LAN/Fernzugriff)

- **Status:** Akzeptiert
- **Datum:** 2026-11-30
- **Bezug:** `PS-SC-001` bis `PS-SC-006`, Abschnitt 10.5

## Kontext

Persephone's Sentinel wird in V1.0 als Einzelbenutzer-Anwendung betrieben, darf spätere Mehrbenutzerfähigkeit nicht verbauen und muss externe Zugriffe authentifizieren und über HTTPS absichern. Im vertrauenswürdigen lokalen LAN soll der Zugriffsschutz bewusst konfigurierbar sein.

## Entscheidung

1. **Explizite Betriebsmodi (`Sentinel__Security__AuthMode`):**
   - `Required` (sicherer Standard für externe Nutzung / Produktion): Zugriff nur mit authentifizierter Sitzung (Passwort-Hash mit Argon2/PBKDF2 + HttpOnly/Secure/SameSite-Cookie) bzw. API-Key für Sensor-Ingest.
   - `LocalTrusted` (explizites Opt-in für lokale Entwicklung oder vertrauenswürdiges LAN): erlaubt direkten Zugriff ohne Login; beim Start wird ein deutlicher Warnhinweis geloggt.
2. **HTTPS via Reverse Proxy:** Für externen Zugriff wird ein TLS-terminierender Reverse Proxy (z. B. Caddy, Traefik, Nginx) mit `ForwardedHeaders` vorausgesetzt.
3. **Vorbereitung auf Mehrbenutzerbetrieb:** Benutzerbezogene Einstellungen und spätere Zuordnungen werden an eine `UserAccount`-Entität (V1.0 mit einem Default-Benutzer) gebunden statt global fest verdrahtet.
4. **Geheimnisse:** Keine Passwörter, API-Keys oder Signing-Keys im Repository oder in Logs; Konfiguration ausschließlich über Umgebungsvariablen / `.env`.

## Konsequenzen

- **Positiv:** Sicherer Standard gegen versehentlich offene Dienste; unkomplizierter lokaler Start im ersten Slice.
- **Hinweis für Slice 1:** Die Konfigurationsstruktur (`Sentinel:Security:AuthMode`) und restriktive CORS-Defaults sind ab Slice 1 vorhanden; das vollständige Login-/Session-UI und Passwort-Management werden in Meilenstein 7 umgesetzt. Bis dahin ist die Anwendung ausschließlich für den lokalen Betrieb vorgesehen.
