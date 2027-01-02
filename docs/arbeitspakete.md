# Arbeitspakete

Die Portierung läuft in **Runden**; je Runde arbeiten mehrere **Spuren** parallel, jede auf einem Branch `paket/<spur>` mit
einem PR, eigenen Dateien und klarer Abnahme. Regeln: [AGENTS.md](../AGENTS.md), Ablauf:
[prozess/zusammenarbeit.md](prozess/zusammenarbeit.md). Den Status pflegt jede Spur nur in ihrem eigenen Abschnitt; Plan-
abschnitte ändert die Leitstelle. Abgeschlossene Runden stehen in [archiv/](archiv/) (Paketphase AP1–AP5: [archiv/runde-0.md](archiv/runde-0.md), Runde 1: [archiv/runde-1.md](archiv/runde-1.md), Runde 2: [archiv/runde-2.md](archiv/runde-2.md), Runde 3: [archiv/runde-3.md](archiv/runde-3.md), Runde 4: [archiv/runde-4.md](archiv/runde-4.md), Runde 5: [archiv/runde-5.md](archiv/runde-5.md), Runde 6: [archiv/runde-6.md](archiv/runde-6.md), Runde 7: [archiv/runde-7.md](archiv/runde-7.md), Runde 8: [archiv/runde-8.md](archiv/runde-8.md), Runde 9: [archiv/runde-9.md](archiv/runde-9.md), Runde 10: [archiv/runde-10.md](archiv/runde-10.md), Runde 11: [archiv/runde-11.md](archiv/runde-11.md), Runde 12: [archiv/runde-12.md](archiv/runde-12.md), Runde 13: [archiv/runde-13.md](archiv/runde-13.md)).

## Aktuelle Runde: keine

Runde 13 ist abgeschlossen ([archiv/runde-13.md](archiv/runde-13.md)). Als Nächstes Runde 14 = Aufräumen vor v1.0 (F6 = A), Plan durch eine neue Leitstelle, sobald der Nutzer
den Test von v0.9/v0.91 für abgeschlossen hält. Bis dahin gemeldete Fehler (F12) gehen vor.

### Nachtrag vor Runde 14 (Auftrag des Nutzers im Chat, 31.12.2026)

Zwei unabhängige Spuren (Claude Opus 5.6), je eigener PR und Erstreview. Auftrag und Abnahme stehen im Issue.

| Spur | Issue | Dateien |
|---|---|---|
| `nur-tasten` | #536 | `src/Traders.Core/Input/`, `src/Traders.Core/Menus/`, Geräte-Parameter in den Hosts der Phasen, `src/Traders.App/` (Steuerung, Schalter), `src/Traders.Presentation/Menus/`, Tests dazu, `packaging/LIESMICH.txt` |
| `originalfehler` | #537 | `src/Traders.Core/Trade/`, `src/Traders.Core/Ai/TradeAi.cs`, `src/Traders.Core/Rules/`, `src/Traders.Core/Week/` und weitere geldabhängige Rechnungen, Tests dazu |

Beide ändern `TradeHost.cs`/`TradeRules.cs` höchstens an verschiedenen Stellen; die zweite Spur holt `main` nach dem Merge der ersten.
Gemeinsame Dateien (`CHANGELOG.md`, `STATUS.md`, Restliste) nur mit den eigenen Zeilen.

**Status `nur-tasten`:** fertig (Claude), PR #540, Erstreview „ja“ ([Review](reviews/2027-01-01-nur-tasten.md)), T-1 (P3) behoben, Delta-Prüfung offen.

**Status `originalfehler`** (Claude, 31.12.2026): beide Teile fertig, PR #539, wartet auf Erstreview. Befund: [negative-geldbetraege.md](analyse/negative-geldbetraege.md).

**Status `geldbetraege`** (Issue #541, Claude, 31.12.2026): fertig, Erstreview #545 mit Empfehlung ja, Befund GB-1 (P3) behoben, wartet auf Delta-Prüfung. Befund: [geldbetraege-32-bit.md](analyse/geldbetraege-32-bit.md).

**Status `anzeigefehler`** (Issue #546, Claude, 01.01.2027): fertig, PR #548, Erstreview #553 mit Empfehlung ja, Befund A1 (P3) behoben, wartet auf Delta-Prüfung. Befund: [anzeigefelder.md](analyse/anzeigefelder.md).

**Status `dosbox-nachvergleich`** (Issue #547, Claude, 01.01.2027): fertig, PR #550, Erstreview #552 mit Empfehlung ja, Befunde DN-1 bis DN-3 (P3) behoben, wartet auf Delta-Prüfung. Außerhalb des Handels alles wie vor #539; im Handel zeigt der Port die Bilder des korrigierten Originals. Kein neuer Befund, keine neue Aufnahme nötig. Ergebnis: [DOSBOX-VERGLEICH.md](analyse/DOSBOX-VERGLEICH.md) §8.

**Offene Issues:** #534 (Testlücke, P3) – in Runde 14 mit dem Ordnen der Testdateien.

**Status `testluecke-k`** (Issue #534, Claude, 01.01.2027; vom Nutzer vorgezogen): fertig, PR #549, wartet auf Prüfung. Nur ein Test, kein Spielcode.

**Status `wettbewerb-haenger`** (Issue #554, Claude, 01.01.2027): fertig, PR #555, Erstreview #561: ja; WH-1 (P3) behoben. Befund: [135D_000E_computerzug.md](routines/135D_000E_computerzug.md), „Endloses Pendeln“.

**Status `weitere-haenger`** (Issues #556 und #557, Claude, 01.01.2027): fertig, PR #558, Erstreview ja (#562), WEH-1 (P3, Tests) behoben, wartet auf die Prüfung des Deltas. Laden auf jedem freien Feld, wenn kein zulässiger Platz bleibt; der letzte Computerroboter gibt ein fortgegangenes Ziel auf. Partienprobe (1.036 Partien mit der Behebung aus #555): ein weiterer Hänger mit anderer Ursache, Issue #559.

**Status `kampf-kreis`** (Issue #559, Claude, 01.01.2027): fertig, PR #560, baut auf #558 auf, Erstreview #564 (ja), KK-1 (P2) behoben, KK-2 (P3) als Restlücke im Befund; wartet auf die Delta-Prüfung. Wiederholt sich ein Roboterkampf unter Computern nachweislich für immer, endet er von selbst wie mit K; der Beweis hängt nicht von der Ursache ab und gilt auch für mehrere Roboter. Befund: [0EDE_0009_kampf.md](routines/0EDE_0009_kampf.md), „Kampf ohne Ende“.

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
| R13 ✅ | Offene Issues nach v0.9: Roboterkampf abkürzen (#517), Tastenklicks in den Kern (#262), Rechenzeit, Prüf- und Messwerkzeuge; Testversion 0.91 | – |
| R14+ | Vom Nutzer im Test von v0.9 gemeldete Fehler lösen; als letzter Schritt vor v1.0 **Aufräumen** (Nutzer 17.11.2026): Quelltext nach Thema zusammenführen, Leichen entfernen · Testdateien nach Thema bündeln · veraltete Analysen und Reviews verdichten oder archivieren, Verweise prüfen · ungenutzte Skripte entfernen; dann **v1.0** | – |

Danach Erweiterungen ([PORTIERUNGSPLAN.md](PORTIERUNGSPLAN.md)).
