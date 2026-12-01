# Persephone's Sentinel – Anforderungskatalog

**Dokumentversion:** 1.1 (Fachlicher Scope V1.0, technische Architekturentscheidung ergänzt)  
**Stand:** 30. November 2026  
**Status:** Fachlich freigegeben; Kern-Technologiestack festgelegt, Integrationsdetails teilweise offen  
**Produkt:** Eigenständig installierbare, responsive Pflanzenpflege-Webanwendung/PWA mit optionaler Sensorunterstützung

> **Geltungsbereich:** Alle in den Anforderungsrunden V0.1–V1.1 bestätigten Funktionen sind Bestandteil des **Funktionsumfangs V1.0**, mit Ausnahme der ausdrücklich als Zukunftsfunktionen gekennzeichneten Punkte. „MVP“ bezeichnet in diesem Dokument daher den vollständigen vereinbarten V1.0-Umfang und **keinen reduzierten Prototyp**. Offene Implementierungsentscheidungen sind keine stillschweigenden Produktzusagen.

## 1. Produktziel und Abgrenzung

Persephone's Sentinel verwaltet Zimmerpflanzen und unterstützt bei deren Pflege. Die Anwendung verbindet art- und substratabhängige Pflegeprofile, manuell dokumentierte Beobachtungen und Pflegeereignisse sowie optional aktuelle und historische Feuchtigkeitssensordaten. Sie macht **Kontrollbedarf**, **Gießempfehlungen** und **Düngeempfehlungen** nachvollziehbar, ohne fehlende Messwerte oder biologisch unsichere Schlussfolgerungen als Gewissheit auszugeben.

### 1.1 Leitprinzipien

1. **Sensoren sind optional:** Pflanzen ohne Sensor bleiben vollständig verwaltbar.
2. **Empfehlungen sind vorsichtig:** Messung, manuelle Beobachtung und allgemeines Artenprofil werden unterscheidbar ausgewiesen; der Grad der Verlässlichkeit wird qualitativ kommuniziert.
3. **Dokumentation statt fiktiver Präzision:** Keine erfundenen Bodenfeuchte-Prozentwerte, Düngebedarfe oder Pflegehandlungen.
4. **Alltagstauglichkeit für viele Pflanzen:** Schnellaktionen, Raumfilter und Sammelaktionen haben hohe Bedeutung.
5. **Unabhängigkeit:** Eigenes GitHub-Repository und unabhängiger Betrieb gegenüber dem separaten Raumklima-Projekt; optionale gemeinsame Infrastruktur ohne Pflichtabhängigkeit.
6. **Datenhoheit:** Vollständiger Export, Import und Wiederherstellung einschließlich Originalfotos.

### 1.2 Prioritäten und Status

- **MUSS / V1.0:** Funktion ist für die erste vollständige Version vereinbart.
- **SOLL / V1.0:** Fachlich abgeleitete Qualitäts- oder Komfortanforderung, die zur Ausgestaltung von V1.0 gehört, soweit nicht ausdrücklich als technische Entscheidung offen markiert.
- **ZUKUNFT:** Außerhalb V1.0.
- **AUSGESCHLOSSEN:** Nicht Teil des vereinbarten Produkts.
- **OFFEN:** Konkrete technische Umsetzung noch nicht entschieden.

## 2. Funktionale Anforderungen

### 2.1 Pflanzenverwaltung und Lebenszyklus

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-PL-001 | MUSS / V1.0 | Pflanzen einzeln anlegen, bearbeiten und anzeigen | Eine Pflanze lässt sich mit ihren verfügbaren Stammdaten speichern und erneut aufrufen. |
| PS-PL-002 | MUSS / V1.0 | Optionaler individueller Spitzname zusätzlich zu Pflanzen-/Artnamen | Bei einem Spitznamen „Alfons“ und der Art „Monstera deliciosa“ erscheinen beide unterscheidbar. |
| PS-PL-003 | MUSS / V1.0 | Pflanzenart über deutschen Trivialnamen oder botanischen Namen suchen | Beide Namensformen sind als Suchbegriff nutzbar, soweit im Katalog vorhanden. |
| PS-PL-004 | MUSS / V1.0 | Unvollständige oder noch unbekannte Artprofile zulassen | Pflanze kann ohne vollständige Artbestimmung angelegt und gepflegt werden. |
| PS-PL-005 | MUSS / V1.0 | Optionale Zuordnung zu Raum/Standort | Pflanzen können nach Standort gefiltert und einem anderen Standort zugeordnet werden. |
| PS-PL-006 | MUSS / V1.0 | Standortwechsel historisieren | Alter und neuer Standort sowie Wechselzeitpunkt bleiben nachvollziehbar. |
| PS-PL-007 | MUSS / V1.0 | Pflanzen archivieren statt zwingend löschen | Archivierte Pflanzen bleiben samt Historie und Bildern sichtbar, erzeugen aber keine neuen Pflegeerinnerungen. |
| PS-PL-008 | MUSS / V1.0 | Gemeinsame Pflanzgefäße optional abbilden | Mehrere eigenständige Pflanzen können demselben Gefäß zugeordnet sein. |
| PS-PL-009 | MUSS / V1.0 | Substrat pro Pflanze bzw. gemeinsamem Gefäß erfassen | Der dokumentierte Substrattyp ist in der Detailansicht ersichtlich und wird bei Empfehlungen berücksichtigt. |
| PS-PL-010 | MUSS / V1.0 | Pflanzen- und Gefäßdaten fachlich voneinander trennen | Gemeinsame Eigenschaften (z. B. Substrat/Feuchtigkeit) werden nicht fälschlich als unabhängige Messung jeder Pflanze behandelt. |
| PS-PL-011 | SOLL / V1.0 | Konflikte bei unterschiedlichen Feuchtigkeitsansprüchen innerhalb eines gemeinsamen Gefäßes anzeigen | Das System weist auf widersprüchliche Anforderungen hin, statt einen unbegründeten Optimalwert zu errechnen. |
| PS-PL-012 | MUSS / V1.0 | Optionalen Moosstab pro Pflanze konfigurieren | Eine Pflanze kann mit oder ohne Moosstab (optional eigenes Substrat, Standard Sphagnum, und eigenes Kontrollintervall) geführt werden; Aktivieren/Deaktivieren verändert Topfsubstrat und bestehende Topf-Historie nicht. |

### 2.2 Pflanzenprofile und lokale Wissensbasis

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-PF-001 | MUSS / V1.0 | Lokale Bibliothek mit vordefinierten Pflanzenprofilen | Vorhandene Profile sind ohne externe Anfrage abrufbar. |
| PS-PF-002 | MUSS / V1.0 | Individuelle Abweichungen pro konkreter Pflanze | Eine Anpassung an Pflanze A verändert nicht ungewollt Pflanze B derselben Art. |
| PS-PF-003 | MUSS / V1.0 | Optionaler Import externer Pflanzeninformationen | Ein Importpfad kann ergänzende Profile übernehmen; Anbieter und technisches Format sind offen. |
| PS-PF-004 | MUSS / V1.0 | Artspezifische Feuchtigkeitspräferenzen und Prüfmethoden | Profile können z. B. dauerhaft leicht feuchtes Substrat oder Trockenphasen sowie geeignete Kontrollmethoden abbilden. |
| PS-PF-005 | MUSS / V1.0 | Substrattyp zur Interpretation von Messwerten und Pflegeempfehlungen verwenden | Bei grober Orchideenrinde wird die Eignung gewöhnlicher Bodenfeuchtesensoren nicht unbegründet als hoch dargestellt. |
| PS-PF-006 | MUSS / V1.0 | Düngehinweise nach Art, Jahreszeit und Wachstumsphase | Die Empfehlung berücksichtigt bekannte Profilinformationen; unbekannte Wachstumsphasen werden als unsicher behandelt. |
| PS-PF-007 | MUSS / V1.0 | Fehlende Profildaten ohne erfundene Standardwerte behandeln | Unbekannte Informationen bleiben unbekannt; unzureichend begründete Empfehlungen entfallen. |
| PS-PF-008 | SOLL / V1.0 | Herkunft und Qualität von Pflegeinformationen ausweisen | Datenquelle sowie bei Verfügbarkeit Aktualisierungsdatum sind abrufbar. |
| PS-PF-009 | MUSS / V1.0 | Änderungen an Artvorlagen von pflanzenspezifischen Überschreibungen trennen | Individuelle Werte werden durch Profilaktualisierungen nicht unkontrolliert überschrieben. |

### 2.3 Sensoren, Feuchtigkeitsstatus und manuelle Kontrollen

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-SE-001 | MUSS / V1.0 | Sensorlose und sensorbestückte Pflanzen unterstützen | Pflegefunktionen sind unabhängig von einem Sensoreintrag nutzbar. |
| PS-SE-002 | MUSS / V1.0 | Sensoren als eigenständige Geräte verwalten | Ein Sensor kann angelegt, einer Pflanze/einem Gefäß zugeordnet und später ersetzt werden. |
| PS-SE-003 | MUSS / V1.0 | Zeitlich gültige Sensorzuordnungen historisieren | Historische Messungen behalten den ursprünglichen Sensorbezug nach einem Wechsel. |
| PS-SE-004 | MUSS / V1.0 | Sensor-Kalibrierung optional ermöglichen | Sensoren können ohne Kalibrierung betrieben werden; die geringere Aussagekraft wird erkennbar. |
| PS-SE-005 | MUSS / V1.0 | Rohwerte und auswertbare Messhistorie behalten | Kalibrierung oder Darstellungsänderungen löschen keine ursprünglichen Messungen. |
| PS-SE-006 | MUSS / V1.0 | Feuchtigkeit in qualitativen Stufen darstellen | Oberfläche zeigt beispielsweise „Trocken“, „Leicht feucht“, „Optimal“, „Feucht“, „Zu nass“ statt einer erzwungenen Prozentangabe. |
| PS-SE-007 | MUSS / V1.0 | Qualitative Einstufung vom Pflanzenprofil/Substrat abhängig machen | Derselbe Sensorwert darf bei verschiedenen Pflanzen unterschiedliche Pflegebewertungen ergeben. |
| PS-SE-008 | MUSS / V1.0 | Alter und Erreichbarkeit von Sensorwerten überwachen | „Aktuell“, „Veraltet“ oder „Nicht erreichbar“ sind unterscheidbar. |
| PS-SE-009 | MUSS / V1.0 | Manuelle Feuchtigkeitskontrolle mit pflanzenabhängigen Fragen und einfacher Statusauswahl | Beispiel Orchidee: Wurzel-/Substratzustand kann ohne Sensor protokolliert werden. |
| PS-SE-010 | MUSS / V1.0 | Messwert-, manuell beobachteten und unbekannten Zustand unterscheiden | Ohne frische Daten wird kein aktueller Feuchtigkeitszustand vorgetäuscht. |
| PS-SE-011 | MUSS / V1.0 | Sensorwechsel ohne falsche Messkurvenkontinuität | Geräte- und Kalibrierungswechsel sind bei der Interpretation historischer Daten erkennbar. |
| PS-SE-012 | MUSS / V1.0 | Unterschiedliche Substrate und Messverfahren berücksichtigen | Bei Orchideenrinde, sehr grobem Aroid-Mix, Sphagnum, Blähton/LECA oder Reservoirsystemen kann die Sensoreignung abweichen; die Software erzwingt keinen ungeeigneten Standard-Messmodus. |
| PS-SE-013 | SOLL / V1.0 | Auffällige Sensordaten zurückhaltend behandeln | Fehlende, veraltete oder offensichtlich ungültige Werte lösen keine scheinbar sichere Gießempfehlung aus. |
| PS-SE-014 | MUSS / V1.0 | Manuelle Feuchtigkeitskontrollen getrennt für Topf und Moosstab erfassen | Bei Pflanzen mit Moosstab lässt sich eine Kontrolle gezielt dem Topf oder dem Moosstab zuordnen; eine Moosstab-Kontrolle überschreibt nicht den Feuchtigkeitsstatus des Topfes. |

**Fachliche Einschränkung:** Kapazitive Sensoren messen die elektrischen Eigenschaften ihres unmittelbaren Umfelds. Kontakt, Substratstruktur und Kalibrierung beeinflussen die Aussagekraft. Eine Sensorart ist daher nicht automatisch für jede Topfkultur geeignet. Die konkrete Hardwareauswahl bleibt offen.

### 2.4 Pflegeereignisse, Gieß- und Düngeprotokoll

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-CA-001 | MUSS / V1.0 | Gießen mit Zeitpunkt protokollieren | Gießereignis lässt sich in einer Schnellaktion speichern. |
| PS-CA-002 | MUSS / V1.0 | Gießmenge optional erfassen | Ein Gießereignis ist auch ohne Milliliterangabe gültig. |
| PS-CA-003 | MUSS / V1.0 | Düngung protokollieren | Zeitpunkt und gegebenenfalls verwendeter Dünger werden gespeichert. |
| PS-CA-004 | MUSS / V1.0 | Wiederverwendbare Düngerbibliothek | Name und Typ sind erfassbar, NPK-Werte optional. |
| PS-CA-005 | MUSS / V1.0 | Düngerwirkung unterscheiden | Flüssig-/Langzeitdünger sind unterscheidbar, optionale Wirkungsdauer wird bei Vorschlägen berücksichtigt. |
| PS-CA-006 | MUSS / V1.0 | Düngekonzentration/-dosierung optional erfassen | Düngung funktioniert auch ohne Mengenangabe; innerhalb von Sammelaktionen sind individuelle Werte möglich. |
| PS-CA-007 | MUSS / V1.0 | Umtopfen, Rückschnitt und weitere Pflegeereignisse dokumentieren | Standardereignisse und freie Ereignistypen/Notizen sind möglich. |
| PS-CA-008 | MUSS / V1.0 | Pflegeereignisse rückwirkend erfassen und korrigieren | Zeitstempel kann abweichend vom Erfassungszeitpunkt gewählt werden. |
| PS-CA-009 | MUSS / V1.0 | Vorgedüngtes Substrat beim Umtopfen dokumentieren | Relevante Informationen können die nächste Düngeempfehlung beeinflussen. |
| PS-CA-010 | MUSS / V1.0 | Mehrfachauswahl für Gießen, Düngen und Kontrollen | Mehrere Pflanzen lassen sich nach Auswahl gemeinsam bearbeiten. |
| PS-CA-011 | MUSS / V1.0 | Betroffene Pflanzen vor Sammelaktion anzeigen | Vor dem Bestätigen ist ersichtlich, für welche Pflanzen Einträge entstehen. |
| PS-CA-012 | MUSS / V1.0 | Individuelle Abweichungen bei Sammelaktionen erhalten | Eine Sammeldüngung erzwingt keine identische Dosierung für alle Pflanzen. |
| PS-CA-013 | SOLL / V1.0 | Fehlbedienungen korrigierbar machen | Falsch erfasste Aktionen lassen sich bearbeiten oder rückgängig machen, ohne bestehende Historie unkontrolliert zu beschädigen. |
| PS-CA-014 | MUSS / V1.0 | Gießen getrennt für Topf und Moosstab protokollieren (inkl. optionaler Menge, Rückdatierung und Sammelaktionen) | Ein Moosstab-Gießereignis wird mit Ziel „Moosstab“ gespeichert und verändert weder das letzte Topf-Gießdatum noch den Topf-Gießzyklus – und umgekehrt. |

### 2.5 Empfehlungssystem und Lernlogik

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-RE-001 | MUSS / V1.0 | „Kontrollieren“ und „Gießen“ fachlich unterscheiden | Bei fehlender aktueller Feuchtigkeitsgrundlage lautet die Empfehlung primär „Feuchtigkeit prüfen“. |
| PS-RE-002 | MUSS / V1.0 | Gießhinweise anhand geeigneter Messung, Profil und Substrat ableiten | Empfehlungen berücksichtigen aktuelle Daten und arttypische Präferenzen. |
| PS-RE-003 | MUSS / V1.0 | Bei sensorlosen Pflanzen Kontrollen und Historie berücksichtigen | Fehlt eine aktuelle Kontrolle, erscheint kein erfundener Echtzeit-Messwert. |
| PS-RE-004 | MUSS / V1.0 | Vorsichtig adaptive Kontrollintervalle | Wiederholte Kontrollen und Pflegehistorie dürfen Kontrollzeitfenster verändern. |
| PS-RE-005 | MUSS / V1.0 | Biologische Schutzgrenzen nicht blind lernen | Wiederholt falsches Gießen darf keine unbeschränkte Automatik-Anpassung erzwingen. |
| PS-RE-006 | MUSS / V1.0 | Lernanpassungen nachvollziehbar und deaktivierbar | Nutzer kann erkennen, warum ein Kontrollzeitfenster verändert wurde, und die Anpassung abschalten. |
| PS-RE-007 | MUSS / V1.0 | Düngeempfehlungen nach Dünger, Historie, Art und Wachstumsphase | Es wird kein vermeintlich gemessener Nährstoffmangel behauptet. |
| PS-RE-008 | MUSS / V1.0 | Umgetopfte Pflanzen und vorgedüngtes Substrat berücksichtigen | Relevante Umstände können die Düngung verschieben oder eine Warnung ausgeben. |
| PS-RE-009 | MUSS / V1.0 | Herkunft und Unsicherheit qualitativ darstellen | „Messwertgestützt“, „Verlaufsgestützt“, „Profilgestützt“ bzw. „Daten unzureichend“ sind unterscheidbar. |
| PS-RE-010 | MUSS / V1.0 | Empfehlungen bei widersprüchlichen Gefäßanforderungen begrenzen | Pflegekonflikt wird sichtbar, statt scheinbar optimale gemeinsame Zielwerte auszugeben. |
| PS-RE-011 | MUSS / V1.0 | Fehlende/alte Messungen und unvollständige Profile berücksichtigen | Automatische Empfehlungen werden abgeschwächt oder durch Kontrollhinweise ersetzt. |
| PS-RE-012 | SOLL / V1.0 | Individuelle Pflegepräferenzen und Intervalle manuell überschreibbar | Nutzer kann vom Vorschlag abweichen, ohne den allgemeinen Artenkatalog zu verändern. |
| PS-RE-013 | MUSS / V1.0 | Eigenständiger Feuchtigkeitsstatus, Kontrollzyklus und Aufgaben für den Moosstab | Bei aktivem Moosstab werden Status, Empfehlung, Aufgaben und Wiedervorlagen (Snooze) unabhängig vom Topf berechnet und erledigt; archivierte Pflanzen erzeugen auch für den Moosstab keine neuen Aufgaben. |

### 2.6 Dashboard und Interaktion

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-UI-001 | MUSS / V1.0 | Responsive Browseroberfläche für PC und Smartphone | Pflanzenverwaltung und Pflegehandlungen sind auf beiden Formfaktoren nutzbar. |
| PS-UI-002 | MUSS / V1.0 | Pflanzenübersicht mit Foto, Spitznamen und Art | „Alfons“ kann prominent und „Yucca-Palme“ darunter erscheinen. |
| PS-UI-003 | MUSS / V1.0 | Kompakte Statusdaten je Pflanze | Unter anderem letztes Gießdatum und qualitativer Feuchtigkeits-/Kontrollzustand sind sichtbar. |
| PS-UI-004 | MUSS / V1.0 | Detailseite mit Profil, Historie, Sensorwerten und Aktionen | Jede Pflanze kann aufgerufen und bearbeitet werden. |
| PS-UI-005 | MUSS / V1.0 | Dashboard nach Handlungsbedarf priorisieren | Kritische Fälle und fällige Handlungen stehen vor unauffälligen Pflanzen. |
| PS-UI-006 | MUSS / V1.0 | Filter nach Raum und Suche nach Namen | Übersicht kann auf „Wohnzimmer“ oder eine bestimmte Pflanze eingegrenzt werden. |
| PS-UI-007 | MUSS / V1.0 | Sammelaktionen auch aus gefilterten Ansichten | Beispielsweise alle ausgewählten Pflanzen in einem Raum gießen. |
| PS-UI-008 | SOLL / V1.0 | Unbekannte Zustände nicht als grün/gesund missverständlich ausweisen | „Unbekannt“ bleibt sichtbar und ist nicht mit „kein Handlungsbedarf“ identisch. |

### 2.7 Aufgaben und Benachrichtigungen

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-NT-001 | MUSS / V1.0 | Meldungstypen/Prioritäten unterscheiden | „Kritisch“, „Pflege empfohlen“, „Kontrolle“ und „Information“ sind unterscheidbar. |
| PS-NT-002 | MUSS / V1.0 | Tägliche Pflegezusammenfassung | Anstehende Aufgaben können einmal täglich gebündelt angezeigt/zugestellt werden. |
| PS-NT-003 | MUSS / V1.0 | Kritische Sofortmeldungen optional konfigurieren | Sofortmeldungen sind nicht zwangsweise aktiv. |
| PS-NT-004 | MUSS / V1.0 | Benachrichtigungen benutzerseitig konfigurieren | Meldungsarten/Zustellung können angepasst werden. |
| PS-NT-005 | MUSS / V1.0 | Aufgaben verschieben mit Wiedervorlage | Verschieben erzeugt kein erfundenes Gieß- oder Pflegeereignis. |
| PS-NT-006 | MUSS / V1.0 | Aufgaben durch passende dokumentierte Handlung erledigen | „Kontrolle erforderlich“ verschwindet nicht allein durch eine nicht einschlägige Düngung. |
| PS-NT-007 | MUSS / V1.0 | Zustandswarnungen bei neuen Daten neu bewerten | Eine Warnung „Zu nass“ wird nicht allein durch irgendeinen Pflegeeintrag beseitigt. |
| PS-NT-008 | MUSS / V1.0 | Wiederholte identische Meldungen begrenzen | Eine unveränderte Warnlage führt nicht zu unnötigen Benachrichtigungsschleifen. |
| PS-NT-009 | MUSS / V1.0 | Benachrichtigungen ohne ständig offene Browserseite ermöglichen | Die Zustellung kann serverseitig initiiert werden; konkreter Kanal bleibt offen. |

### 2.8 Fotos und Entwicklungsdokumentation

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-IM-001 | MUSS / V1.0 | Mehrere Fotos pro Pflanze speichern | Pflanze kann eine zeitliche Bildhistorie enthalten. |
| PS-IM-002 | MUSS / V1.0 | Chronologische Galerie | Bilder werden nach tatsächlichem Aufnahmezeitpunkt eingeordnet. |
| PS-IM-003 | MUSS / V1.0 | Zwei frei wählbare Aufnahmen vergleichen | Zwei Bilder derselben Pflanze sind nebeneinander sichtbar. |
| PS-IM-004 | MUSS / V1.0 | Optionale Fotonotizen | Beispielsweise „neues Blatt“ kann zu einem Foto notiert werden. |
| PS-IM-005 | MUSS / V1.0 | Aufnahme- und Hochladezeit getrennt verwalten | Ältere, später importierte Aufnahmen können korrekt historisch sortiert werden. |
| PS-IM-006 | MUSS / V1.0 | Originalbilder erhalten und Vorschaubilder erzeugen | Die Originaldatei bleibt abrufbar; Galerie kann auf optimierte Vorschaubilder zurückgreifen. |
| PS-IM-007 | MUSS / V1.0 | Bilder optional Pflegeereignissen zuordnen | Rückschnitt oder Umtopfen kann mit einer Fotoaufnahme verknüpft werden. |
| PS-IM-008 | SOLL / V1.0 | Speicherbedarf transparent und Uploadlimits konfigurierbar | Große Fotoarchive können kontrolliert verwaltet werden. |
| PS-IM-009 | AUSGESCHLOSSEN | Automatische inhaltliche Fotoanalyse | Keine KI-Diagnose, keine automatische Wachstums- oder Schadbilderkennung. |

## 3. Backup, Datenportabilität und Betrieb

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-DA-001 | MUSS / V1.0 | Automatische Backups | Sicherungen können ohne manuelle Einzelaktion ausgeführt werden. |
| PS-DA-002 | MUSS / V1.0 | Manuell auslösbare Backups | Benutzer kann bei Bedarf eine vollständige Sicherung starten. |
| PS-DA-003 | MUSS / V1.0 | Vollständige Sicherung einschließlich Fotos | Datenbankdaten, Konfiguration soweit relevant, Fotometadaten und Originalbilder gehören zusammen. |
| PS-DA-004 | MUSS / V1.0 | Vollständiger Export und Import/Wiederherstellung | Eine andere oder neu aufgesetzte Installation kann den exportierten Zustand reproduzieren. |
| PS-DA-005 | MUSS / V1.0 | Backups auf Konsistenz und Wiederherstellbarkeit auslegen | Keine Sicherung, in der Datensätze und Bilddateien unbemerkt auseinanderlaufen. |
| PS-DA-006 | SOLL / V1.0 | Prüfbarkeit und Aufbewahrungsregeln | Vollständigkeit/Integrität können geprüft und die Zahl bzw. Aufbewahrungsdauer alter Backups begrenzt werden. |
| PS-DA-007 | SOLL / V1.0 | Portables, versioniertes Exportformat | Ein strukturiertes Archiv (z. B. JSON + Mediendateien + Manifest) erlaubt spätere Formatmigration; exaktes Format offen. |
| PS-DA-008 | SOLL / V1.0 | Separater CSV/JSON-Export ausgewählter Pflegehistorien | Daten können zusätzlich in gängigen Analysewerkzeugen verwendet werden, ohne die vollständige Restore-Datei zu ersetzen. |

## 4. Benutzer und Sicherheit

| ID | Priorität | Anforderung | Akzeptanzkriterium |
|---|---|---|---|
| PS-SC-001 | MUSS / V1.0 | Einzelbenutzerbetrieb | System kann mit einem Benutzer vollständig genutzt werden. |
| PS-SC-002 | MUSS / V1.0 | Spätere Mehrbenutzerfähigkeit nicht strukturell verbauen | Benutzerbezogene Einstellungen und Datenmodell sind erweiterbar; keine vollständige Mehrbenutzerverwaltung in V1.0 erforderlich. |
| PS-SC-003 | MUSS / V1.0 | Externe Zugriffe authentifizieren | Anwendung ist aus einem nicht vertrauenswürdigen Netz nicht ohne Zugangskontrolle nutzbar. |
| PS-SC-004 | MUSS / V1.0 | Lokalen Zugriffsschutz konfigurierbar halten | Für vertrauenswürdige lokale Umgebungen kann die Authentifizierung nach bewusster Konfiguration angepasst werden. |
| PS-SC-005 | MUSS / V1.0 | Verschlüsselung bei externem Zugriff | Externes Login und Anwendungsdaten werden über eine verschlüsselte Verbindung übertragen. |
| PS-SC-006 | SOLL / V1.0 | Gesicherter Umgang mit Backups, Zugangsdaten und API-Schlüsseln | Geheimnisse nicht ungeschützt exportieren oder in Logs schreiben; Backups angemessen vor Fremdzugriff schützen. |

## 5. Architekturgrundsätze und technische Unabhängigkeit

| ID | Status | Architekturvorgabe |
|---|---|---|
| PS-AR-001 | MUSS / V1.0 | Eigenständiges GitHub-Repository für Persephone's Sentinel, getrennt vom Raumklima-Projekt. |
| PS-AR-002 | MUSS / V1.0 | Beide Anwendungen können unabhängig installiert, aktualisiert und betrieben werden. |
| PS-AR-003 | MUSS / V1.0 | Eigenständiges Backend und Datenhaltung für Pflanzenverwaltung und Empfehlungslogik. |
| PS-AR-004 | MUSS / V1.0 | Responsive Angular-Weboberfläche als installierbare Progressive Web App (PWA) für PC und Smartphone; keine separate native App verpflichtend. |
| PS-AR-005 | MUSS / V1.0 | Sensoranbindung ist optional und vom fachlichen Backend entkoppelt. |
| PS-AR-006 | MUSS / V1.0 | Vorhandene oder gemeinsam betriebene lokale Sensorinfrastruktur darf optional integriert werden, ohne Abhängigkeit zur anderen Anwendung. |
| PS-AR-007 | LEITLINIE / V1.0 | Soweit passend Architekturprinzipien des Raumklima-Projekts übernehmen: schlanker lokaler Datensammler (z. B. Raspberry Pi), Backend/UI separat betreibbar, lokale Sensordatenerfassung und austauschbare Schnittstelle. Keine stillschweigende Bindung an dessen finale technische Entscheidungen. |
| PS-AR-008 | TEILWEISE FESTGELEGT | Docker Compose als Standard-Deployment; SQLite als Standarddatenbank; konkrete Hosting-Umgebung, Sensorprotokolle, Gateway und Sensorhardware noch offen. |
| PS-AR-009 | OFFEN | Umfang echter Offline-PWA-Nutzung und Synchronisation; PWA-Installierbarkeit und responsive Bedienbarkeit gehören zu V1.0, vollständig offline schreibfähige Synchronisation ist **nicht** zugesagt. |
| PS-AR-010 | OFFEN | Externe Datenquellen für Pflanzenprofile und technischer Kanal für Benachrichtigungen. |

### 5.1 Verbindlicher Technologie-Stack für V1.0

Die folgende Auswahl ist **beschlossen**, nicht mehr als offene Technologieabwägung zu behandeln:

| Ebene | Entscheidung | Leitlinie |
|---|---|---|
| Frontend | **Angular (aktuelle stabile, kompatible Version bei Projektstart) + TypeScript** | Standalone Components, Angular Router, Signals für lokalen/reaktiven Zustand; Feature-orientierte Struktur. |
| UI | **Angular Material** als Komponentenbasis; eigenes visuelles Designsystem | Responsive Oberfläche, zugängliche Formulare, klare Light-/Dark-Styles über CSS Custom Properties/SCSS; keine unveränderte Standard-Dashboard-Optik. |
| Formulare | Angular Reactive Forms, sofern stabil verfügbare Form-Technik nicht klaren Vorteil bietet | Typisierte Formulare, explizite Validierung; keine experimentelle API als Pflicht. |
| Backend | **C# / ASP.NET Core auf .NET 10** | REST-API mit OpenAPI, serverseitige Validierung, fachliche Regeln und Empfehlungserzeugung im Backend. |
| Persistenz | **SQLite + Entity Framework Core** | Migrationen, referenzielle Integrität, kontrollierte Zugriffe; spätere PostgreSQL-Unterstützung möglich, für V1.0 nicht verpflichtend. |
| Smartphone/Desktop | **Angular PWA** | Ein gemeinsames Web-Frontend; native Windows-, Android- oder iOS-Clients sind nicht Bestandteil V1.0. |
| Deployment | **Docker Compose** als bevorzugtes Standardverfahren | Reproduzierbar und lokal/self-hosted, Daten und Fotos in persistenten Volumes; keine Kubernetes-Pflicht. |
| Sensorik | Austauschbare Adapter, konkrete Protokolle offen | MQTT und HTTP/API als naheliegende Optionen, aber **nicht** als gleichzeitig zu implementierende Pflichtintegrationen festgelegt. |
| Tests | Backend: xUnit; Frontend: Angular-kompatibler Test-Runner; E2E-Tests für Kernabläufe | Automatisierte Tests prüfen insbesondere Empfehlungen, Datenintegrität, Bulk-Aktionen und Backups. Konkreter Frontend-/E2E-Runner bleibt frei. |

**Architekturregeln:**

1. **Fachliche Autorität im Backend:** Angular zeigt Zustände und Empfehlungen an und erfasst Aktionen; Grenzwertlogik, adaptive Kontrollintervalle, Warnungen, Fälligkeiten und Task-Abschluss werden serverseitig berechnet. Duplizierte Businesslogik im Frontend ist zu vermeiden.
2. **Schichten trennen:** HTTP/API, Anwendungsfälle, Domänenregeln, Infrastruktur/Persistenz und externe Adapter sind logisch getrennt. Keine direkte Bindung der Fachlogik an EF-Core-Entitäten, HTTP-Controller oder MQTT-Datentypen.
3. **Schema und API nachvollziehbar:** Datenbankmigrationen versionieren; API-Verträge mit OpenAPI dokumentieren. DTOs ausdrücklich von Persistenzmodellen trennen.
4. **Sensorfreie Nutzung als Normalfall:** Das System ist vollständig startbar und für die Pflegeverwaltung nutzbar, wenn keinerlei Sensoradapter konfiguriert ist. Ein externer Raumklima-Dienst wird niemals vorausgesetzt.
5. **Persistente Originaldateien:** Originalfotos und Vorschauen sind getrennt; Bildmetadaten liegen in der Datenbank. Backups umfassen Datenbank und Dateispeicher konsistent.
6. **Zeit- und Datumssemantik:** Mess- und Pflegezeitpunkte zuverlässig mit Zeitzonenbezug speichern; lokal für Nutzer darstellen; rückdatierte Ereignisse und Tageszusammenfassungen konsistent verarbeiten.
7. **Sichere Defaults:** Externer Zugriff nur mit Authentifizierung und HTTPS (typischerweise via Reverse Proxy). Bewusst ungeschützter LAN-Betrieb nur nach expliziter lokaler Konfiguration. Keine Secrets in Versionsverwaltung.
8. **Deployment ohne Infrastrukturballast:** Docker Compose und dokumentierte Konfiguration reichen; keine Microservices, kein Message-Broker und kein Redis allein aus Architekturgründen.
9. **Responsive/PWA-Abgrenzung:** Offline-Anzeige statischer Ressourcen ist optional möglich. Vollständiges Offline-Schreiben und konfliktfähige Synchronisation nur nach separatem Design, nicht stillschweigend voraussetzen.
10. **Repository-Grenze:** Ein eigenständiges GitHub-Repository für Persephone's Sentinel; keine Quellcode- oder Laufzeitabhängigkeit zum Raumklima-Projekt. Gemeinsame Protokolle/Datensammler bleiben optionale Integration.

### 5.2 Konzeptionelle Komponenten

```text
Angular PWA (Browser auf Windows / Android / iOS)
           | REST / HTTPS
           v
ASP.NET Core (.NET 10) – Persephone's Sentinel Backend
  |          |             |
  v          v             v
Profile &   Pflege-/       Empfehlungs- &
Historie     Bilddaten      Aufgabenlogik
           ^
           |
   Optionaler austauschbarer Sensoradapter
           |
     Zigbee-Gateway / MQTT / API / eigener Datensammler
           |
     Bodenfeuchtigkeitssensoren
```

Das Raumklima-Projekt darf denselben Datensammler oder Sensor-Transport nutzen, ist jedoch keine erforderliche Komponente dieses Systems.

## 6. Fachliches Datenmodell (konzeptionell)

**Pflanze (`Plant`)**: ID, Spitzname (optional), Art-/Profilreferenz (optional), Aktiv-/Archivstatus, Standortreferenz, Gefäßreferenz (optional), optionale Moosstab-Konfiguration (aktiv, Substrattyp z. B. Sphagnum, eigenes Kontrollintervall), Datum der Anlage und Historie.

**Artprofil (`SpeciesProfile`)**: botanischer und ggf. deutscher Name, Feuchtigkeitspräferenz, Kontrollmethoden, Düngehinweise, mögliche Wachstumsphasen, geeignete Substrate, Datenherkunft, Unsicherheiten.

**Pflanzenbezogene Profilanpassung (`PlantProfileOverride`)**: eigene Grenzwerte/Intervalle und weitere individuelle Abweichungen vom Artenprofil.

**Standort (`Location`) und Standortwechsel (`LocationHistory`)**: frei benennbarer Raum/Standort; Wechselzeitpunkt und alter/neuer Bezug.

**Pflanzgefäß (`Container`)**: optionale Gruppierung mehrerer Pflanzen, gemeinsames Substrat, ggf. Feuchtigkeitsmessung und gemeinsame Gießereignisse. Individuelle pflanzliche Ansprüche bleiben getrennt.

**Substrat (`Substrate`)**: Typ, Struktur/Eignung für Messverfahren, bekannte vorgedüngte Eigenschaften und gegebenenfalls zeitliche Änderungen.

**Sensor (`Sensor`)**: Geräteidentität, Sensortyp, Kalibrierungsinformationen, Verfügbarkeit und Datenqualitätsstatus.

**Sensorzuordnung (`SensorAssignment`)**: Sensor, Pflanze oder Gefäß, Beginn/Ende der Zuordnung.

**Messung (`Measurement`)**: Sensoridentität, Zeitpunkt, Rohwert, ggf. abgeleiteter Status, Qualität/Alter/Kalibrierungsbezug.

**Manuelle Kontrolle (`ManualCheck`)**: Pflanze/Gefäß, Pflegeziel (Topf oder Moosstab), Zeitpunkt, verwendete Kontrollmethode, Antworten/qualitativer Zustand und optionale Notiz.

**Pflegeereignis (`CareEvent`)**: Typ (Gießen, Düngen, Umtopfen, Schnitt, Sonstiges), Pflegeziel (Topf oder Moosstab), Zeitpunkt, betroffene Pflanzen/Gefäß, optionale Menge/Dosierung, Freitext und ggf. zugeordnete Bilder.

**Dünger (`Fertilizer`)**: Name, Typ, optionales NPK, optionale Wirkungsdauer und Dosierungsinformation.

**Empfehlung/Aufgabe (`Recommendation` / `CareTask`)**: Kategorie, Auslöser, Priorität, Begründung, Datenbasis, Unsicherheit, Fälligkeit/Wiedervorlage und erledigende Ereignisart bzw. Neubewertungsregel.

**Foto (`PlantPhoto`)**: Pflanzenreferenz, Originaldatei, Vorschau, Aufnahmezeit, Uploadzeit, Notiz und optional verknüpftes Pflegeereignis.

**Benachrichtigungseinstellung (`NotificationPreference`)**: tägliche Zusammenfassung, kritische Sofortmeldungen und gegebenenfalls Zustellkanal.

**Backup/Export-Metadaten**: Formatversion, Erstellungszeit, Prüfsummen/Manifest (konkrete Umsetzung offen).

Die Bezeichnungen sind fachliche Entitäten, **keine verbindlichen Datenbanktabellen oder API-Klassen**.

## 7. Zentrale Geschäftsregeln und Sonderfälle

| ID | Regel/Sonderfall | Erwartetes Verhalten |
|---|---|---|
| PS-RU-001 | Pflanze ohne Sensor | Qualitative manuelle Kontrollen und profilgestützte Prüfintervalle statt Echtzeit-Feuchte. |
| PS-RU-002 | Kein vollständiges Artprofil | Speichern und Pflege dokumentieren möglich; ungesicherte Spezialempfehlungen entfallen. |
| PS-RU-003 | Messwert zu alt oder Sensor offline | Status als veraltet/unbekannt ausweisen; keine vermeintlich aktuelle Gießfreigabe. |
| PS-RU-004 | Sensor ausgetauscht | Historische Werte samt Gerätezuordnung/Kalibrierung unverändert erhalten. |
| PS-RU-005 | Sensor ungeeignet für Substrat | Deutlich eingeschränkte Aussagekraft, gegebenenfalls primär manuelle Kontrolle empfehlen. |
| PS-RU-006 | Gemeinsam bepflanzter Topf | Gemeinsamen Feuchtezustand nutzen, individuelle Pflegeansprüche prüfen, Konflikte anzeigen. |
| PS-RU-007 | Gießereignis ohne Menge | Gültiger Eintrag; keine Wassermenge erfinden. |
| PS-RU-008 | Düngung ohne Dosierung | Gültiger Eintrag, aber keine exakte zugeführte Nährstoffmenge behaupten. |
| PS-RU-009 | Umtopfen mit vorgedüngtem Substrat | Düngeempfehlung unter Berücksichtigung bekannter Dauer/Unsicherheit neu bewerten. |
| PS-RU-010 | Wiederholt frühes Gießen | Lernlogik interpretiert dies nicht automatisch als optimale Wasserversorgung. |
| PS-RU-011 | Pflegeaufgabe verschoben | Wiedervorlage ändert sich, aber keine Pflegehandlung wird als erfolgt protokolliert. |
| PS-RU-012 | Düngen bei fälliger Feuchtigkeitskontrolle | Kontrollaufgabe bleibt bestehen, sofern die dokumentierte Aktion den Auslöser nicht behebt. |
| PS-RU-013 | Warnung „zu nass“ nach Pflegeeintrag | Warnung bleibt bis zu relevanter Neubewertung bestehen. |
| PS-RU-014 | Archivierung | Historie/Fotos bleiben; neue Erinnerungen für archivierte Pflanze entfallen. |
| PS-RU-015 | Rückwirkender Eintrag | Chronologie und eventuell betroffene Empfehlungen werden anhand des tatsächlichen Ereignisdatums nachvollziehbar behandelt. |
| PS-RU-016 | Später importiertes altes Foto | Sortierung nach Aufnahmedatum, Uploadzeit separat erhalten. |
| PS-RU-017 | Backup-Restore mit Bildern | Datensätze und Originaldateien dürfen nicht voneinander getrennt wiederhergestellt werden. |
| PS-RU-018 | Keine Internetverbindung, lokaler Server erreichbar | Lokal verfügbare Kernfunktionen dürfen nicht allein durch externe Profile/API-Dienste blockieren. |
| PS-RU-019 | Getrenntes Gießen/Kontrollieren von Topf und Moosstab | Ereignisse und Kontrollen am Moosstab verändern Topf-Status, Topf-Gießdatum und Topf-Aufgaben nicht (und umgekehrt). Ohne aktiven Moosstab sind neue Moosstab-Aktionen unzulässig; bestehende Historie bleibt bei Deaktivierung erhalten. |

## 8. Außerhalb V1.0: Zukunftsfunktionen

| ID | Funktion | Abgrenzung |
|---|---|---|
| PS-FU-001 | Raumklimadaten (Temperatur/Luftfeuchtigkeit) aus dem Raumklima-Projekt oder anderen Quellen einlesen | Geplante optionale fachliche Erweiterung. Gemeinsamer Sensortransport ist dagegen bereits im Architekturkonzept möglich. |
| PS-FU-002 | Pflanzenbezogene Empfehlungen zur Raumtemperatur und relativen Luftfeuchtigkeit | Beispiele: zu warmer Standort oder zu trockene Raumluft; erst mit geeigneter Datengrundlage. |
| PS-FU-003 | Vollständige Mehrbenutzerverwaltung mit Rechten und Rollen | Das V1.0-Datenmodell soll spätere Erweiterung nicht verhindern; konkrete Umsetzung erfolgt später. |

## 9. Explizit ausgeschlossene Funktionen

| ID | Ausschluss | Grund / Interpretation |
|---|---|---|
| PS-EX-001 | Automatische Pflanzenidentifikation mittels Foto | Auswahl über Namen/Artensuche genügt. |
| PS-EX-002 | KI-gestützte Bilddiagnose oder automatischer Vorher-Nachher-Bildvergleich | Bilder dienen allein dem manuellen Vergleich durch den Nutzer. |
| PS-EX-003 | Automatische Bewässerungssteuerung / Gießaktorik | Anwendung empfiehlt und protokolliert, gießt aber nicht selbst. |
| PS-EX-004 | Erfundene Feuchtigkeitsprozente bei sensorlosen Pflanzen | Qualitative Status- und Kontrollanzeigen statt Scheingenauigkeit. |

## 10. Technische Detailentscheidungen – bewusst offen

Die folgenden Punkte müssen vor oder während der Implementierungsplanung entschieden werden, **ohne dass dadurch der vorliegende fachliche Katalog unvollständig wäre**:

1. Konkrete Bodenfeuchte-Hardware, Zigbee-Gateway, erforderliche Messgenauigkeit und praktische Eignungsprüfung nach Substrat.
2. Wahl des Sensordatentransports (z. B. MQTT oder HTTP/API), Adaptervertrag und der Umfang gemeinsamer Datensammler.
3. **Festgelegt:** Angular/TypeScript, Angular Material, ASP.NET Core/.NET 10, SQLite/EF Core und Datenbankmigrationen. **Offen:** physische Aufteilung von Hintergrunddiensten und ggf. spätere PostgreSQL-Unterstützung.
4. **Festgelegt:** Docker Compose als Standard. **Offen:** zusätzliche native Installation, konkrete Hostumgebungen und Updateverfahren.
5. Sicherheitskonfiguration für lokales LAN, Fernzugriff, HTTPS, Sitzungsverwaltung und Geheimnisse.
6. Konkrete Benachrichtigungskanäle und Zeitplanung der täglichen Zusammenfassung.
7. Strategie für Bildgrößenlimits, Vorschaubildformate und Speicherkontingente.
8. Physisches Backupziel, Aufbewahrungsfristen, Verschlüsselung und Wiederherstellungstests.
9. Externe Pflanzendatenquelle(n), Lizenzbedingungen, Katalogumfang und Qualitätssicherung.
10. Exakte Pflegegrenzwerte, Kalibrierungsabläufe und Algorithmusparameter für adaptive Intervalle.
11. **Festgelegt:** installierbare Angular-PWA. **Offen:** ob und in welchem Umfang sie auch ohne Verbindung zum eigenen Server schreibfähig sein soll; keine implizite Offline-Synchronisation.

## 11. Qualitäts- und Abnahmeszenarien

**QS-01 – Sensorlose Orchidee:** Eine Orchidee in grober Rinde wird ohne Sensor angelegt; artspezifische Kontrollfragen sind nutzbar, ein nicht gemessener Feuchtezustand wird nicht als aktuell angezeigt.

**QS-02 – Individuelle Monstera:** Zwei Monsteras teilen sich dasselbe Artprofil, stehen aber in unterschiedlichen Räumen/Substraten; individuelle Anpassungen ändern nicht ungewollt die jeweils andere Pflanze.

**QS-03 – Sensortausch:** Alte Messungen bleiben trotz neuer Sensoridentität nachvollziehbar; eventuelle Kalibrierungsunterschiede sind erkennbar.

**QS-04 – Sammelgießen:** Drei ausgewählte Pflanzen werden in einem Schritt als gegossen markiert; optional erhält jede eine andere Wassermenge; eine vierte Pflanze bleibt unberührt.

**QS-05 – Düngen und Kontrolle:** Eine fällige Feuchtigkeitskontrolle wird nicht allein durch einen Düngelog-Eintrag erledigt.

**QS-06 – Archivierung:** Archivierte Pflanze zeigt alle Fotos und Pflegeereignisse, taucht aber nicht mehr als neu fällige Pflegeaufgabe auf.

**QS-07 – Gemeinsam genutztes Gefäß:** Zwei Pflanzen mit widersprüchlichen Feuchtigkeitspräferenzen teilen sich ein Gefäß; die Anwendung weist auf den Konflikt hin.

**QS-08 – Fotovergleich:** Zwei beliebige Aufnahmen derselben Pflanze werden nebeneinander angezeigt; Aufnahme- und Uploaddatum bleiben getrennt.

**QS-09 – Vollständige Wiederherstellung:** Nach Export/Backup und Restore auf einer frischen Instanz stimmen Pflanzen, Profile, Pflegehistorien, Messzuordnungen, Notizen und Originalfotos überein.

**QS-10 – Unbekannte Daten:** Unvollständige Artprofile, fehlende Messwerte oder ein unerreichbarer Sensor führen nicht zu vorgetäuschter Sicherheit.

**QS-11 – Eigenständiger Betrieb:** Persephone's Sentinel funktioniert ohne laufendes Raumklima-Projekt; gemeinsame Sensorinfrastruktur kann optional genutzt werden.

**QS-12 – Adaptive Empfehlung:** Historische Kontrollen können einen Prüfzeitraum verändern, ohne dass daraus ungeprüft ein fixer Gießzwang oder veränderter biologischer Grenzwert entsteht.

**QS-13 – Frontend-Backend-Verantwortung:** Dieselbe Pflegeempfehlung wird nach Neuladen oder von einem anderen Client identisch aus der Backend-API geliefert; der Client errechnet keine eigenen biologischen Regeln.

**QS-14 – Frische Installation:** Docker Compose startet API, Angular-Weboberfläche und persistente SQLite-/Fotospeicherung ohne konfigurierte Sensorhardware; Pflanzen können angelegt und Pflegeereignisse dokumentiert werden.

**QS-15 – PWA auf Mobilgeräten:** Die Oberfläche ist auf einem üblichen Smartphone-Viewport voll bedienbar und kann in einem unterstützten Browser als PWA installiert werden. Vollständige Offline-Synchronisation wird dabei nicht vorausgesetzt.

**QS-16 – Migration und Restart:** Ein Update auf eine neue Datenbankschemaversion erhält vorhandene Pflanzen, Pflegeereignisse und Fotos; Neustart der Container löscht keine persistenten Daten.

**QS-17 – Getrennte Moosstab-Bewässerung:** Eine Monstera mit aktiviertem Moosstab (z. B. Sphagnum, eigenes Intervall) wird am Moosstab gegossen; das letzte Topf-Gießdatum und offene Topf-Aufgaben bleiben unverändert, während der Moosstab-Zyklus aktualisiert wird. Eine manuelle Kontrolle „Trocken“ am Moosstab erzeugt eine eigenständige Moosstab-Gießempfehlung, ohne den Topf als trocken auszuweisen.

## 12. Abschlussstatus und weiterer Ablauf

- **Fachlicher Anforderungskatalog:** Abgeschlossen und bereit für Architektur-/Implementierungsplanung.
- **Scope V1.0:** Alle bestätigten Funktionen, sofern nicht explizit in Abschnitt 8 oder 9 ausgenommen.
- **Technische Festlegungen:** Kernstack ist beschlossen: Angular/TypeScript + Angular Material, ASP.NET Core/.NET 10, SQLite/EF Core und Docker Compose. Nicht entschiedene Integrations- und Betriebsdetails sind klar als offen markiert.
- **Softwarevergleich:** Der separate Sinnhaftigkeitsvergleich mit bestehender Software ist bereits erfolgt und ändert den verbindlich gewählten V1.0-Umfang nicht.
- **Nächster technischer Arbeitsschritt:** Repository-Grundgerüst, Architekturentscheidungsprotokoll (ADRs), iterativer Implementierungsplan und priorisierte Abnahmetests.
- **Keine Implementierung und kein Softwarevergleich** sind Gegenstand dieses Dokuments.
