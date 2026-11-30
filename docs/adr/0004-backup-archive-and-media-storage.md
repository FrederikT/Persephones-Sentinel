# ADR 0004: Konsistentes Backup-Format und Fotospeicherung

- **Status:** Akzeptiert
- **Datum:** 2026-11-30
- **Bezug:** `PS-IM-001` bis `PS-IM-008`, `PS-DA-001` bis `PS-DA-008`, `PS-RU-017`, Abschnitt 10.7 & 10.8

## Kontext

Originalfotos dürfen nicht verloren gehen oder von ihren Datenbank-Metadaten getrennt werden. Gleichzeitig soll die Galerie performant laden, Upload-Größen sollen kontrollierbar sein, und Backups müssen auf einer frischen Instanz vollständig wiederherstellbar sein.

## Entscheidung

1. **Dateispeicher-Layout (persistentes Volume):**
   - `/data/db/sentinel.db` – SQLite-Datenbank
   - `/data/photos/originals/{plantId}/{photoId}.{ext}` – unveränderte Originaldateien
   - `/data/photos/thumbnails/{plantId}/{photoId}.webp` – generierte Vorschaubilder (rekonstruierbar)
   - `/data/backups/` – lokale Sicherungsarchive
2. **Sicherheit beim Upload:** Dateityp-Validierung (Allowlist + Magic-Bytes-Prüfung für JPEG, PNG, WebP), konfigurierbares Größenlimit (Default: 15 MB je Datei), serverseitig generierte GUID-Dateinamen gegen Path-Traversal.
3. **Portables Backup-Archiv (Meilenstein 7):** Versioniertes `.zip`-Archiv bestehend aus:
   - `manifest.json` (Formatversion, UTC-Erstellungszeit, App-Version, Schema-Migration, SHA-256-Prüfsummen aller Dateien)
   - `database.sqlite` (konsistenter Snapshot via SQLite `VACUUM INTO`)
   - `export.json` (portabler JSON-Export der Fachdaten)
   - `photos/originals/...` (alle referenzierten Originaldateien)
   - Geheimnisse (Passwort-Hashes, API-Keys) werden standardmäßig nicht im portablen Export offengelegt bzw. klar getrennt behandelt.

## Konsequenzen

- **Positiv:** Atomare Konsistenz zwischen Datenbank und Originalfotos; Integrität prüfbar über SHA-256; kein Verlust von Originalauflösung.
- **Negativ:** Größere Backup-Archive bei umfangreichen Fotosammlungen; wird durch konfigurierbare Aufbewahrungsregeln (Retention) begrenzt.
