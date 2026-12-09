# Review R12: DOSBox-Vergleich (PR #425)

PR [#425](https://github.com/kaaasi/traders-redone/pull/425) · Base `84bfa7b` · Head `8642aa5426145d506695d7553f5fdf433214b5e5` ·
Reviewer: Claude (geplanter Lauf, Opus) – nicht an der Spur beteiligt. Checkout: `git rev-parse HEAD` = Head,
`git status --porcelain` leer. Referenz-Repo `7dbede0` (Teile original, audio, videos).

## 1. Merge-Empfehlung

**Ja** für genau `8642aa5`. Die Werkzeuge lesen alle DRO-Dateien richtig. Die Kernzahlen des Berichts ließen sich mit den
Werkzeugen und der Probe aus dem PR-Kommentar nachstellen: H1, H2, H6, H7, Woche 0 und Bildtakt. Abweichungen gibt es nur in der
Fensterwahl. Die Erklärung der Port-Blöcke in der Menümusik (Blockwerte aus dem verkürzten Vorspann der Probe) bestätigt eine
eigene Gegenprobe. A059 → E ist für die Frage aus A032/P2-1 (R12-Abschluss) belegt: Die Wartestellen haben in Bildern
dieselben Abstände wie im RefEmu (dieselbe Partie). Der Unterschied liegt in der Gesamtlänge (#426). Die Restliste ist neu erzeugt
und konsistent. Dateigrenzen laut Startaufruf eingehalten. Es gibt nur Befunde P3, keiner blockiert.
Erwartet offen bestätigt: #426 (offen, P3, Entscheidung des Nutzers), #427 (offen, P3, Leitstelle: A031 ergänzen).

## 2. Befunde

**P3-1 – A059 E, aber Marker und Routinendoku sagen weiter „Messung offen“.**
- [`src/Traders.Core/Phases/StepHandling.cs:75`](https://github.com/kaaasi/traders-redone/blob/8642aa5426145d506695d7553f5fdf433214b5e5/src/Traders.Core/Phases/StepHandling.cs#L75): „a separate measurement of the wait loops against the frame change is still open“;
  [`docs/routines/1777_01F8_wochenschleife.md:88`](https://github.com/kaaasi/traders-redone/blob/8642aa5426145d506695d7553f5fdf433214b5e5/docs/routines/1777_01F8_wochenschleife.md#L88): „eine eigene Messung … steht aus“.
- Beleg: `git grep -n "still open" 8642aa5 -- src/Traders.Core/Phases/StepHandling.cs` und
  `git grep -n "steht aus" 8642aa5 -- docs/routines/1777_01F8_wochenschleife.md` finden je eine Zeile. Der Abhilfeweg aus dem
  Review R12-Abschluss (P2-1: „Messung belegen und Routinendoku wie Marker angleichen“) ist damit nur zur Hälfte gegangen.
- Beide Dateien liegen außerhalb der Spurgrenzen. Deshalb kein Fehler der Spur, sondern Nacharbeit der Leitstelle (Fixlauf mit A031/#427).
  Hinweis: Eine Änderung des Marker-Wortlauts ändert den Schlüssel in `markerliste.py`. Die ID A059 muss dabei erhalten bleiben.

**P3-2 – Ein Satz in Bericht und CSV ist stärker als der Beleg: „RefEmu gleich DOSBox“ an den 5er-Warteschleifen.**
- [`docs/analyse/DOSBOX-VERGLEICH.md` §3](https://github.com/kaaasi/traders-redone/blob/8642aa5426145d506695d7553f5fdf433214b5e5/docs/analyse/DOSBOX-VERGLEICH.md#3-bildtakt-an-festen-wartestellen-a059)
  und `restliste-klassen.csv` A059 („gleich dem RefEmu und der DOSBox-Aufnahme“).
- Probe: `vergleich.py bildtakt <ref>/videos/dosbox-0.74-3/a059-bildtakt-2-bildwechsel.csv <p>/refemu-a059-bildtakt-bildwechsel.csv --bis 47 --folgen 3`
  → DOSBox `5565555655556555565555655` (5:20, 6:5), RefEmu 29 × 5. DOSBox hat insgesamt 38 von 367 Abständen = 6.
- Der Bericht erklärt die 6er mit der Rechengeschwindigkeit. Das ist plausibel, aber nicht nachgestellt. Meine Gegenprobe (RefEmu
  mit 2,0 bzw. 2,6 Mio. Befehlen/s über `MachineOptions.InstructionsPerSecond`) kam nicht über die Code-Abfrage hinaus: 19 Bildwechsel,
  kein Hauptmenü. Sie ist also nicht ausgeführt.
- Für A059 genügt Port = RefEmu (dieselbe Partie). Vorschlag: „DOSBox-Aufnahme: dieselben Abstände bis auf +1 Bild bei
  langsamerer Rechnung (Deutung)“. Das ändert die Klasse nicht.

**P3-3 – Woche-0-Zahlen der Anschläge nicht genau nachstellbar.**
- [§2.5](https://github.com/kaaasi/traders-redone/blob/8642aa5426145d506695d7553f5fdf433214b5e5/docs/analyse/DOSBOX-VERGLEICH.md#25-h4h5-effekte-der-woche-0): „Anschläge 1205 / 1202, davon 1196 in gleicher Folge“.
  §6 nennt dafür keinen Befehl. `vergleich.py anschlaege` hat kein Zeitfenster.
- Mein Nachbau (`vergleich.key_ons` auf `refemu-/port-h2-menue-opl.txt`, ENTER bis Bilanz Woche 1, `difflib`) ergibt
  **1204 / 1202, 1190 gleich**, Unterschied je Kanal: nur Kanal 2 (−2). Die Snare ist der Zahl nach gleich.
- Die Aussage von #427 bleibt bestätigt: Effekt 07 kommt im RefEmu bei 49,7276 s und 49,7296 s, im Port beide im Tick 2057.
  Abhilfe: Fenster und Befehl in §6 nennen oder `anschlaege --ab/--bis`.

**P3-4 – Die sechs Bibliotheks-Partien sind nicht benannt** (§2.5 „6 weitere Port-Partien“). Mit selbst gewählten Uhrwerten
`2847C48B + 7919·i`, i = 1…6, ergibt `anschlaege` ebenfalls „unbekannt 0“ für alle fünf DRO (18 240 Anschläge). Die Aussage ist also
belegt, nur die Nachstellung ist unvollständig. Abhilfe: Uhrwerte in §6.

Kein P0–P2.

## 3. Ausgeführte Prüfungen

| Prüfung | Befehl / Probe | Ergebnis |
|---|---|---|
| DRO lesen, Paare | `python3 -I tools/dosbox/dro.py <je DRO>` | h1 19 415, h2-menue 16 902, h2-h6 39 380, h7 2629, a059 11 866 = `audio/README.md`/`videos/README.md` |
| DRO ohne wertgleiche Schreibung, ohne 02h–04h | `vergleich.redundant_in_dro` je DRO | 0 in allen fünf, kein Zeitgeberregister |
| Marker im WAV | erster Pegel > 200 in `h1-vorspann.wav`/`h2-menue.wav`, WAV-Beginn 1,435 s vor `START` (Protokoll) | 2,060 / 2,033 s nach `START` = Bericht |
| Probe `DosboxProbe` | Quelltext aus dem PR-Kommentar in Worktree-Kopie, `--filter "DosboxProbe&Both"` | 4/4, Uhrwert `2847C48B` in allen RefEmu-Läufen |
| H1 | `ToneProbeRuns` 230 s; `folge h1-vorspann.dro {refemu,port}-opl.txt` | 15 783/15 783, 100 %, Median −0,6/−1,3 ms, max 3,8/9,7 ms; letzte Schreibung 210,91 s, danach ≥ 19 s still |
| H2 Vorspann | `folge h2-menue.dro refemu… --bis 27.9`; `folge h2-h6-partie.dro port… --bis 12.8` | 1941 = 100 % der Spur, −14 ms; 730/730, max 2,6 ms |
| H2 Menümusik | `folge h2-menue.dro … --dro-ab 200.7 --ab 200.9/161.6 --bis 63` | RefEmu 99,91 %, +356 ms; Port 97,98 %, 13 Blöcke (Fenster etwas anders als im Bericht) |
| Gegenprobe Blockwerte | Probe mit Port-ENTER zur DOSBox-Zeit (28,0 s, ohne Menüdurchlauf-Bindung) | Blöcke 13 → 7; die bei 14,05/14,27/42,17 s entfallen, Rest in den ersten 0,8 s → Erklärung §2.2 bestätigt |
| H3 Stopp | `BD=00` nach ENTER | RefEmu +0,10 s, Port +0,12 s |
| H6 | `folge h2-h6-partie.dro … --dro-ab 286 --ab 263.82/216.79 --bis 145` | RefEmu 14 146/14 147, −6,8 ms; Port 14 063 (99,41 %), 32 Blöcke, −62 ms |
| H7 | `folge h7-ton-aus.dro refemu…`; letzte Schreibung nach F7 | 2081 gleich (99,38 %); RefEmu +0,14 s, Port +0,15 s, danach keine |
| Woche 0 | Effektfolge `21A7:0054` aus den Ereignissen | 660/660, gleiche Folge; OPL `folge refemu… port… --dro-ab 29.88 --ab 12.99`: 18 183/18 259, 17 887 (98,4 %) |
| Anschläge | `anschlaege <5 DRO> --bibliothek <Probe> <6 Port-Partien> <ToneProbe>` | 18 240, unbekannt 0 (nur die vier Probe-Läufe als Bibliothek: 1146) |
| Bildtakt | `bildtakt` DOSBox/RefEmu/Port | DOSBox 367 (4:16 5:313 6:38); RefEmu 1218, 248 (4:14 5:226 6:8); Port 1380, 280 (4:35 5:244 6:1), 725 gleich; 151 × 5 in beiden |
| §4 Nr. 3 | Ereignisse h2-h6 | RefEmu F10 200,52 s, Endprüfung 247,06 s, `TRAD_END` 263,82 s; Port F10 161,56 s, Endmusik 216,80 s |
| §4 Nr. 4 | `DosboxProbeLibrary.Week0`, 10 Partien | kein Partieende in Woche 0, Vermögen 744–880 (Bericht: 60 Partien, 729–948) |
| Restliste | `python3 -I tools/markerliste.py --write` in sauberer Kopie | kein Diff; V 0, E 33 = CSV |
| Nur Standardbibliothek | Importe `dro.py`, `vergleich.py` | argparse, struct, sys, dataclasses, bisect, difflib, statistics, pathlib, csv |
| Keine abgeleiteten Daten, Dateigrenzen | `git diff --stat 84bfa7b 8642aa5`; Startaufruf der Spur | 5 Dateien, alle in den Grenzen; keine DRO/WAV/CSV-Daten, nur Zahlen |
| CI | Check-Runs des Head | `linux` success |

`tools/pruefen.sh --schnell` (Head `8642aa5`, mit Originaldaten):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1685 | 0 | 2 |

Hashes, Architektur, Abdeckung, Restore `--locked-mode`, Build mit Warnungen als Fehler: grün, `ENDE-MARKER rc=0`, dotnet 10.0.402.

**Akzeptierte `[APPROX]`:** keine neuen. A059 bleibt `[APPROX]` (Klasse E, Plattformersatz Host-Takt).
**Annahmen (nicht geprüft):** Die Hinweise auf `TON.md` §6 und `1777:013B` in §4 Nr. 1 habe ich nicht in `T.EXE` nachgelesen. Das
Verhalten (keine Schreibung nach 210,9 s) ist in RefEmu und Port belegt. Die Deutung „Rechenzeit“ für die 6er bei DOSBox ist nicht
nachgestellt (P3-2). Die Probe ist nicht eingecheckt; ob sie eingecheckt wird, entscheidet die Leitstelle.
