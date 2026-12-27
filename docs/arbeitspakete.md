# Arbeitspakete

Die Portierung läuft in **Runden**; je Runde arbeiten mehrere **Spuren** parallel, jede auf einem Branch `paket/<spur>` mit
einem PR, eigenen Dateien und klarer Abnahme. Regeln: [AGENTS.md](../AGENTS.md), Ablauf:
[prozess/zusammenarbeit.md](prozess/zusammenarbeit.md). Den Status pflegt jede Spur nur in ihrem eigenen Abschnitt; Plan-
abschnitte ändert die Leitstelle. Abgeschlossene Runden stehen in [archiv/](archiv/) (Paketphase AP1–AP5: [archiv/runde-0.md](archiv/runde-0.md), Runde 1: [archiv/runde-1.md](archiv/runde-1.md), Runde 2: [archiv/runde-2.md](archiv/runde-2.md), Runde 3: [archiv/runde-3.md](archiv/runde-3.md), Runde 4: [archiv/runde-4.md](archiv/runde-4.md), Runde 5: [archiv/runde-5.md](archiv/runde-5.md), Runde 6: [archiv/runde-6.md](archiv/runde-6.md), Runde 7: [archiv/runde-7.md](archiv/runde-7.md), Runde 8: [archiv/runde-8.md](archiv/runde-8.md), Runde 9: [archiv/runde-9.md](archiv/runde-9.md), Runde 10: [archiv/runde-10.md](archiv/runde-10.md), Runde 11: [archiv/runde-11.md](archiv/runde-11.md), Runde 12: [archiv/runde-12.md](archiv/runde-12.md)).

## Aktuelle Runde: Runde 13 – Plan offen

Noch kein Plan. Ausgangslage: v0.9 (Runde 12, [archiv/runde-12.md](archiv/runde-12.md)) ist seit 26.12.2026 als Vorabversion **veröffentlicht** (Tag `v0.9`, `54e431c`). Der Audiothread (#476)
ist gemergt, die Windows-Nachmessung 4 (#465) ausgewertet, das Gesamtreview (`docs/reviews/2026-12-23-r12-gesamt-v09.md`) sagt „ja“. Danach
kamen noch in Runde 12 der Fehlerbericht mit F12 (#486), die neue Steuerung (#490) und die ersten Testbefunde des Nutzers (#501–#503) dazu; #505 (zweite
Partie einer Sitzung) ist behoben, ebenso der Nachtest (#511, #512). Weitere Meldungen über F12-Berichte
([Auswertung](prozess/fehlerbericht-auswerten.md)) oder die Issue-Vorlage
„Testbefund v0.9“ (Label `v0.9-test`). Die Leitstelle R13 plant nach `docs/vorlagen/leitstelle-start.md`.

**Offene Issues** (alle offenen laut API, 27.12.2026):

| Issue | Prio | Worum es geht |
|---|---|---|
| #262 | P3 | Tastenklicks (`21A7:0054`) entstehen noch in den Szenen und sollen als Kern-Ereignis in `Core/Field` und `Core/Stations` (A012). |
| #411 | P3 | Aufräumen vor v1.0: Heuristiken in `abdeckung.py` und `check-architecture.py`, Kommentarstellung, feste Echtzeitschwelle in `HostSoundSdlTests`, Kleinigkeiten in `tools/dosbox/`. |
| #443 | P3 | Rechenzeit: Wortlaut von A089 und A090, zwei Testtoleranzen; Menü und Programmstart zählen keine Spiellogik. |
| #451 | P2 | Werkzeuge der Windows-Prüfung: Aufrufe je Tabellenzeile festhalten (F1), Hängerregel in `ruckler.py` (F2), Fehlerpfade in `loopback.cs` (F4); F3 ist mit #466 erledigt. Neu (24.12.2026): Zeitanker in `aufnahme.py:89` mit Farbmarken gegen die Wanduhr eichen, vorher sind Absolutwerte nicht belastbar. Betrifft nur die Messung, nicht das Spiel. |
| #517 | Testbefund | Roboterkampf abkürzen, wenn nur noch ein Roboter unterwegs ist (Wunsch des Nutzers zu v0.9). OFFEN: Entscheidung sofort beenden oder Zeitraffer. |

## Fahrplan

Nach Runde 2, je Runde 2–4 Spuren; Vorschlag nach BESTAND §3.2 (Leitstelle 11.11.2026), jede Runde mit eigenem Plan und Go:

| Runde | Themen | Segmente |
|---|---|---|
| R3 | Phasenmaschine mit Takt und Zufallsereignissen (F3 = A) · Wochenregeln ohne Bildschirm · Grafikschichten · App-Host mit Eingabe · Ton-Analyse | `1777`, Teile von `0825`/`0609`/`22A3`/`08CF`/`0B9F`; `0A96`, `0A69`, `0B67`, `21AF`, `21FD`-Paletten; `0E9E`/`27C6` |
| R4 | Menüs · neue Partie · Start/Code-Abfrage · Spielfeldschicht | `192D`, `0E31`, `0DFD`, `21FD:0687`, Teile von `0609` |
| R5 | Anbau · Anbau-KI und Wochenplanung · Wochenbilanz | `0609`, `135D`, `11A3`, `0825` |
| R6 | Produktion/Ernte/Wetter · Katastrophen · Wochenereignisse | `22A3`, `111D`, `17CB` |
| R7 | Stationen/Rakete/Piraten – in R6 vorgezogen (F1 = B); dafür jetzt Endprüfung (Aufruf 19) · Handel · Handels-KI · Zusatzphase; Roboterphase im Host übersprungen (Abweichung, Nutzer 16.11.2026) | `20B3:0005`, `0B9F`, `0C29`, `141D`, `1DEF` |
| R8 | Fat Mike und Wettbewerb · Einkauf | `1F63`, `08CF` |
| R9 | Ende/Abend (Rest `20B3`) · Ton (Steuerung, Effekte, CMF-Musik, OPL2-Synthese, Ausgabe im Host) · **Gesamtpartie ohne Roboterkampf** (Zwischenziel) | `20B3`, `218B`, `21A7`, `0000:06FE`–`131F`, `FXDRIVER` |
| R10 | Roboterphase bis vor den Kampf: Steuerung, Kauf mit KI, Kampffeld, Kampfvorbereitung der KI, Aufstellung mit KI (Plan 28.11.2026) | `1C68`, `16D6`, `1E7E:0004`, `150F:012E`, `12C8`, `0535` (ohne `06CE`) |
| R11 ✅ | Kampf mit KI, Nachlauf `0535:06CE`, Einbindung Aufruf 18 im Host (Ende der Überspringung), Gesamtpartie mit Roboterkampf; M12 | `0EDE`, `150F` (Rest), `1E7E` (Rest), `0535:06CE` |
| R12 ✅ | **v0.9 zum Test durch den Nutzer** (Nutzer 03.12.2026): alle bekannten Fehler lösen – Ton-Befunde #285–#287, Testlücke #360, offene P3 –, Abschlussprüfung mit Behebung der Befunde; Auslieferung v0.9 | – |
| R13+ | Vom Nutzer im Test von v0.9 gemeldete Fehler lösen; als letzter Schritt vor v1.0 **Aufräumen** (Nutzer 17.11.2026): Quelltext nach Thema zusammenführen, Leichen entfernen, #262 · Testdateien nach Thema bündeln · veraltete Analysen und Reviews verdichten oder archivieren, Verweise prüfen · ungenutzte Skripte entfernen; dann **v1.0** | – |

Danach Erweiterungen ([PORTIERUNGSPLAN.md](PORTIERUNGSPLAN.md)).
