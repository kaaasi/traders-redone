# Arbeitspakete

Die Portierung läuft in **Runden**; je Runde arbeiten mehrere **Spuren** parallel, jede auf einem Branch `paket/<spur>` mit
einem PR, eigenen Dateien und klarer Abnahme. Regeln: [AGENTS.md](../AGENTS.md), Ablauf:
[prozess/zusammenarbeit.md](prozess/zusammenarbeit.md). Den Status pflegt jede Spur nur in ihrem eigenen Abschnitt; Plan-
abschnitte ändert die Leitstelle. Abgeschlossene Runden stehen in [archiv/](archiv/) (Paketphase AP1–AP5: [archiv/runde-0.md](archiv/runde-0.md), Runde 1: [archiv/runde-1.md](archiv/runde-1.md), Runde 2: [archiv/runde-2.md](archiv/runde-2.md), Runde 3: [archiv/runde-3.md](archiv/runde-3.md), Runde 4: [archiv/runde-4.md](archiv/runde-4.md), Runde 5: [archiv/runde-5.md](archiv/runde-5.md), Runde 6: [archiv/runde-6.md](archiv/runde-6.md), Runde 7: [archiv/runde-7.md](archiv/runde-7.md), Runde 8: [archiv/runde-8.md](archiv/runde-8.md), Runde 9: [archiv/runde-9.md](archiv/runde-9.md), Runde 10: [archiv/runde-10.md](archiv/runde-10.md)).

## Aktuelle Runde: – (Runde 10 abgeschlossen am 30.11.2026: [archiv/runde-10.md](archiv/runde-10.md))

Die nächste Leitstelle plant Runde 11 in einem neuen Chat (`vorlagen/leitstelle-start.md`, Auftrag „Runde 11 planen“).

## Vorschau: Runde 11 (Plan folgt, Go nötig)

Nach dem Fahrplan (Zeile R11): Kampf `0EDE:0009` mit Kampf-KI (`150F` ohne `012E`-Zweig und `1B56`), Rest von `1E7E`
(`0BCA`/`0C87`/`08B5`/`08D3`/`09FD`/`0E21`), Nachlauf `0535:06CE` (zusammen ≈ 15 800 Byte, 92 Routinen, 14 Aufrufstellen von `random`);
Einbindung von Aufruf 18 im Host (Ende der Überspringung, F1 = A aus R10) und Gesamtpartie mit Roboterkampf; M12. Gemeinsam genutzte
Routinen aus R10 (`0535:095C`/`0AE1`/`0B3F`/`0B8D`, `0EDE:0322`/`1826`/`1EA8`/`1F3F`, `150F:012E`/`0406`/`1B56`, `1C68:0B02`/`0E87`,
`1E7E:083F`/`088D`/`08F1`/`0DB3`) rufen. Dazu P3 #307, #313, #321, #327, #328. Erfahrungen R10 (Archiv): Namensräume je Spur, Nachschau je
Schritt. Modell je Spur nach `prozess/zusammenarbeit.md` §5.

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
| R11 | Kampf mit KI, Nachlauf `0535:06CE`, Einbindung Aufruf 18 im Host (Ende der Überspringung), Gesamtpartie mit Roboterkampf; M12 | `0EDE`, `150F` (Rest), `1E7E` (Rest), `0535:06CE` |
| R12 | Gesamtpartie v1.0; vorher Ton-Befunde #285–#287 (Tonausgabe zurückgestellt, Nutzer 28.11.2026); als letzter Schritt vor v1.0 **Aufräumen** (Nutzer 17.11.2026): Quelltext nach Thema zusammenführen, Leichen entfernen, #262 · Testdateien nach Thema bündeln · veraltete Analysen und Reviews verdichten oder archivieren, Verweise prüfen · ungenutzte Skripte entfernen | – |

Danach Erweiterungen ([PORTIERUNGSPLAN.md](PORTIERUNGSPLAN.md)).
