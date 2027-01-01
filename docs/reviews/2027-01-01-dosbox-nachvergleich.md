# Review: PR #550 – Nachvergleich mit den DOSBox-Aufnahmen (#547)

- PR: #550 · Base (Merge-Basis mit `main`) `c150c2964203b9a80ee89231f647e726a80d1e9e` · Head `1d97a4882f72f48bd31d344dbb84c8184d701016`
- Erstreview, vollständig. Reviewer: Claude (Opus 5.6), eigene Sitzung ohne Kontext der Umsetzung.
- Checkout: `git rev-parse HEAD` = Head, `git status --porcelain` leer. Eigene Proben nur in getrennten Arbeitskopien von `7c000ed` und `c150c29`.

## 1. Merge-Empfehlung: **ja** für `1d97a488`

Ton, Bildtakt und Abläufe sind mit eigener Probe auf beiden Ständen neu gemessen. Alle nachgerechneten Ergebnisse stimmen mit §8 überein
(eine Zählweise weicht um 1 ab, siehe Punkt 1). Die Aussage „kommt allein von der Handelskorrektur“ ist belegt. Kein P0 bis P2; drei P3
betreffen nur den Text des Berichts.

## 2. Befunde

### DN-1 (P3): „Größte Drift“ zählt nur eine Richtung

[Zeile 19](https://github.com/kaaasi/traders-redone/blob/1d97a4882f72f48bd31d344dbb84c8184d701016/docs/analyse/DOSBOX-VERGLEICH.md#L19) und
[Zeile 1035](https://github.com/kaaasi/traders-redone/blob/1d97a4882f72f48bd31d344dbb84c8184d701016/docs/analyse/DOSBOX-VERGLEICH.md#L1035)
nennen die Drift 3 als einzige Stelle über ±2. `vergleich_ablaeufe.py` merkt sich aber nur den größten **positiven** Wert
(`worst = max(worst, drift)`, Original langsamer). Ist der Port langsamer, steht in der Tabelle 0. Das war schon in §7 so.

Beleg: dieselben CSV mit vertauschten Dateien, z. B. `vergleich.py ablaeufe port-roboter-bildwechsel.csv refemu-roboter-bildwechsel.csv --folgen 5`:

| Folge (RefEmu-Bild, Abstände) | alt gegen O | neu gegen K | Tabelle §8.4 |
|---|---:|---:|---|
| `roboter` Woche 0, Kauf (7343, 180) | −4 | −4 | nicht genannt |
| `roboter` Woche 4, Kauf (68214, 379) | −4 | −4 | nicht genannt |
| `roboter` Woche 9, Kauf (160591, 407) | −2 | −4 | nur als „höchstens 2 neben der Spanne“ |
| `h2-h6-partie`, Endbilder (21511, 468) | −3 | −3 | nicht genannt |

Kein Fehler des Ports und keine Folge von #539, #540 oder #542: Die Werte liegen in der Spanne des Originals über 16 Interruptphasen.
`Robot_phase_takes_frames_within_the_span…` prüft das Laden nur für die Wochen 0 bis 3; lokal auf alle Wochen erweitert
(`start.Week > 9` statt `> 3`) ist er grün: Woche 0 475–477, Port 477; Woche 4 829–833, Port 833; Woche 9 865–869, Port 869.
Die Endbilder prüft `End_screens_count_the_work_of_the_original` (grün im Gesamtlauf).

Vorschlag: im Bericht die Richtung nennen und die vier Stellen ergänzen; im Werkzeug später beide Richtungen ausgeben.

### DN-2 (P3): Kurzfassung verschweigt Woche 10

[Zeile 17–18](https://github.com/kaaasi/traders-redone/blob/1d97a4882f72f48bd31d344dbb84c8184d701016/docs/analyse/DOSBOX-VERGLEICH.md#L17)
und die PR-Beschreibung sagen „nur 53 Bilder“ und „alle neuen zeigt auch der RefEmu“. Es sind 58; die 5 aus Woche 10 von `roboter` waren nicht
geprüft, wie Zeile 967 selbst sagt. Der Satz stimmt trotzdem.

Beleg: O und K mit `DOSBOX_PROBE_LANG=2700` statt `2500` reichen bis Woche 11. Woche 10: 5 Bilder nur alt, davon 5 in O und 0 in K;
5 Bilder nur neu, davon 5 in K und 0 in O. Damit sind alle 58 entfallenen und alle 51 neuen Bilder zugeordnet.

### DN-3 (P3): §8.5 ist nach §8.7 nicht nachstellbar

[§8.7](https://github.com/kaaasi/traders-redone/blob/1d97a4882f72f48bd31d344dbb84c8184d701016/docs/analyse/DOSBOX-VERGLEICH.md#L1077)
zählt die lokalen Änderungen der Probe auf, nennt aber den zweiten Bildhash nicht. Die Probe schreibt SHA-1 über das ganze Bild, `bildfolge.py`
BLAKE2b (6 Byte) ohne 4 Bildpunkte Rand.

Beleg: gemeinsame Hashes mit `dosbox-1-2` und `dosbox-2-2`: mit der Probe aus dem Repo 0 (K und Port), mit ergänztem BLAKE2b-Hash 998 (K) und
989 (Port). Mit diesem Hash kommen die Zahlen aus §8.5 heraus. Ein Satz in §8.7 genügt.

### Zu den besonderen Prüfpunkten

**1. Stichproben selbst gemessen: gleich.** Eigene Erweiterung der Probe, O und K neu gerechnet, Uhrwert und Menüdurchläufe wie im Bericht.

| Messung | Ergebnis |
|---|---|
| H1 | DRO gegen O und Port 15 783 / 15 783, größte Abweichung 3,8 bzw. 9,7 ms, alt und neu byteweise gleich |
| H2 | Vorspann 743 / 743; Menümusik O und K 3424 gleich, Port 3427 / 3413, gleich 3362 (alt = neu) |
| H3, H7 | Stopp nach ENTER 0,10 s (O, K) und 0,11 s (Port); nach F7 letzte Schreibung nach 0,14 s, dann still |
| H4/H5 | Effekte O 659 = alt 659, K 655 = neu 655, je gleiche Folge; OPL 12 107 / 12 180 gleich 11 938, 12 051 / 12 124 gleich 11 883 |
| H6 | 14 147 / 14 156, gleich 14 144, größte Abweichung 8,6 ms (alt = neu) |
| Bildtakt `a059` | 367, 248, 248 Wechsel mit Mittel 5,06, 4,98, 4,98; gleich DOSBox 498 (O, K) und 479 (alt, neu); 1176, 1175, 1174 |
| Abläufe `h2-h6-partie`, `roboter` | jede Zelle beider Tabellen in §8.4, alle drei Vergleiche |
| DOSBox-Folgen §8.5 | alle fünf Zeilen; keine gemeinsame Kampffolge ab 5 Abständen, auch nicht über den ganzen Lauf bis Woche 11 |

Anschläge in H4/H5 zähle ich je Lauf einen weniger (1204/1210, 1198/1204); das liegt an der Fenstergrenze, der Unterschied alt/neu ist derselbe.
Alle 18 240 Anschläge der fünf DRO haben ein bekanntes Instrument.

**2. Ursache: gezeigt, nicht nur behauptet.**
- `141D:0397` in `T.EXE` gelesen: Nur der Zweig „Countdown > 4, beide `random(3)` ≠ 0“ lässt `[bp-2]` ungesetzt. Er kommt in O 21-mal
  (5-mal Rest ≠ −1) und 179-mal (74-mal) vor, wie im Bericht.
- Zusätzlicher Lauf K1 **nur** mit `CorrectSideChoice`: OPL-Folge und Bilder byteweise gleich K in `h2-h6-partie` und `roboter`.
  `CorrectZeroDivisors` und `CorrectMoney` greifen in keinem Lauf.
- O ist auf beiden Ständen byteweise gleich (alle fünf Folgen). Alt und neu unterscheiden sich außerhalb des Handels in keinem Bild, keinem
  Abstand und keiner Zeilenzahl (2 833 Wechsel in `h2-h6-partie`, 21 541 in `roboter`).
- **Über den Bericht hinaus** das ganze Datensegment verglichen: alt gegen neu an allen Aufrufstellen gleich (16 und 102). O gegen K
  unterscheiden sich an 49 bzw. 338 Stellen nur in Stapelresten, im Tickzähler `117E`/`1180` und an wenigen Bytes bei `15DE`–`1624`, die nur
  in den Aufrufen 24 bis 26 abweichen und nach dem Inhalt eine liegen gebliebene Zeichenliste sind (Deutung, nicht im Code verfolgt).
  Der Verlauf der Partie ist also gleich.
- Drift 3 (Woche 9 ab 161469): O und K weichen um 0 bis 3 Bilder voneinander ab, der Port liegt an keinem Bild außerhalb. Die zwei anderen
  Folgen: höchstens 2 bzw. 1 Bild daneben, wie angegeben.

**3. Vollständigkeit: erfüllt.** H1 bis H7, Bildtakt und alle Abläufe aus §7.14 sind da. Nicht mehr Vergleichbares und der Verzicht auf eine neue
Aufnahme sind begründet (§8.6), Grenzen benannt (§8.7). Der Maßstab ±2 und ±2 um die Spanne ist der aus §7.10, nicht gelockert.

**4. Diff: erfüllt.** Nur `docs/analyse/DOSBOX-VERGLEICH.md` und die eigene Statuszeile in `docs/arbeitspakete.md`. Kein Spielcode, keine
Testerwartung, keine Originaldaten (nur Zahlen, Adressen und Bildnummern).

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe) am Head `1d97a48`, `ENDE-MARKER rc=0`:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2349 | 0 | 12 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 904 | 0 | 893 |
| Pflichtlauf ohne Daten (muss scheitern) | 904 | 1445 | 12 |

- Probe (`DosboxProbe`, Tasten und Dauer wie §8.7): O und Port auf `7c000ed`; O, K, K1 und Port auf `c150c29`, dazu Port mit den Vorgaben
  (OPL und Bilder gleich dem Port mit `--original-…`). `ToneProbe` 230 s auf beiden Ständen.
- Auswertung: `vergleich.py folge`, `bildtakt`, `ablaeufe`, `anschlaege` und eigene Skripte; Referenz-Repo `e2b970d`.
- Keine neuen Tests im PR, daher keine Mutationen. CI startet nicht (nur `*.md`).

**Akzeptierte `[APPROX]`:** keine neuen. **Annahmen und Grenzen:** zwei Partien mit einem Uhrwert, ohne Fenster und Tongerät; Hören und Sehen
am echten Gerät gehörte nicht zum Auftrag.
