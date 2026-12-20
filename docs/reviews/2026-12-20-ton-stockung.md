# Review PR #455 – Fix ton-stockung: dauerhaft lange Updates (#454 F1, F2), Erstreview

Head `56a97b3c6a06a0820adbd4a57c24a8654288f95c`, Base `c75b583c0a488bfdbeebe214efbf9bc50c52ed34`. Reviewer: Claude (Opus 5.5,
geplanter Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain`
leer). Originaldaten geprüft (`traders-referenz` `6015890`). Diff: `HostAudio.cs`, zwei Testdateien, `TON.md`, `tools/pruefen.sh`.

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Drei Läufe `tools/pruefen.sh` und CI grün; das Gegenbeispiel F1 (#454) ist behoben (Zahlen exakt
reproduziert); Probe bitgleich zu `c75b583`; in allen 30 geprobten Mustern Head ≤ `c75b583`. Nicht erfüllt: „Head ≤ Base in
allen Fällen“ – häufige Einzelstockungen (≤ 2 je 4 s) laufen länger leer als vor #447 (F1). Das ist Verhalten seit #449,
unverändert gegenüber `c75b583`, daher kein Merge-Hindernis für diesen PR. Offen wie erwartet: Echtzeit auf NUC/Celeron nicht gemessen.

## 2. Befunde

**F1 (P3, Beleg, vorbestehend seit #449) – 50–150-ms-Stockungen alle 1,4–4,5 s: mehr Lücke als vor #447.**
[`HostAudio.cs:57`](https://github.com/kaaasi/traders-redone/blob/56a97b3c6a06a0820adbd4a57c24a8654288f95c/src/Traders.App/Audio/HostAudio.cs#L57):
Bis zwei lange Updates je 4 s bleiben Stockungen, `Fill` bleibt 1280 (29 ms). Jede Stockung leert die Queue um etwa die
Updatelänge minus 29 ms. Vorher waren es 3 × 735 = 50 ms. Probe: temporärer Test, 60 Hz mit einer Spitze je Intervall, 120 s.
`GapSamples` war ein temporärer Zähler in `SimulatedSdlDevice`. Base ist das Modell `BaseUnderruns` (Periode 512).

| Spitze / Intervall | Head: Unterläufe (Lücke) | `c75b583` | Base `9db919f` |
|---|---|---|---|
| 60 ms / 1,2 s (Takt erkannt) | 16 (0,09 s) | 517 (3,0 s) | 121 (1,1 s) |
| 60 ms / 1,5 s | 417 (2,4 s) | 417 (2,4 s) | 108 (1,1 s) |
| 60 ms / 2 s | 295 (1,7 s) | gleich | 59 (0,6 s) |
| 55 ms / 3 s | 176 (1,0 s) | gleich | 41 (0,4 s) |
| 100 ms / 2 s | 710 (4,1 s) | gleich | 280 (3,1 s) |
| 40 ms / 5 s (Auftrag) | 2 | 2 | 8 |

Im Muster 1,4–4,5 s ist der Head um den Faktor 1,1–2,9 schlechter als die Base. Die Ursache ist bewusst gewählt (Kommentar
`StallsPerWindow`: „two longer ones per 4 s may run the device dry“). Sie geht zulasten des Celeron-Falls „meist 60 Hz, regelmäßig ein Hänger“.
Vorschlag für einen späteren Lauf: Stockungen in einem längeren Fenster zählen (z. B. ≥ 2 in 10 s → `Fill` deckt sie). Die
Nachmessung mit `TRADERS_TON_LOG=1` zeigt, ob das Muster auf dem NUC auftritt.

**F2 (P3, Beleg, neu) – Wechsel des Takts alle 1,4–1,7 s: `Fill` pendelt ohne Nutzen.**
[`HostAudio.cs:207`](https://github.com/kaaasi/traders-redone/blob/56a97b3c6a06a0820adbd4a57c24a8654288f95c/src/Traders.App/Audio/HostAudio.cs#L207):
Bei diesem Abstand liegen abwechselnd zwei oder drei Spitzen im Fenster, und `Longest` springt zwischen 16,7 und 60 ms.
Die nächste Spitze fällt immer in die kleine Füllung. Ergebnis bei 60 ms / 1,5 s: 152 `Fill`-Wechsel (`c75b583`: 1),
230 Neuverankerungen (131) und 1773 Korrekturen (490). Die Unterläufe sind gleich (417). Die Spanne Tick → hörbar ist 41–93 ms (41–81).
Es ist keine Endlosschleife, aber ein Latenzzittern. Eine Haltezeit des erkannten Takts (z. B. `Window`) würde es beheben.

**F3 (P3) – Testlücke:** Mutation [`HostAudio.cs:214`](https://github.com/kaaasi/traders-redone/blob/56a97b3c6a06a0820adbd4a57c24a8654288f95c/src/Traders.App/Audio/HostAudio.cs#L214)
`if (longest > TimeSpan.Zero) Longest = longest;` → `Longest = longest > Zero ? longest : DefaultUpdate;` (ein Fenster nur aus
Stockungen setzt zurück): Audio-Filter 42/42 grün. Kein Test deckt „Fenster nur aus Stockungen“ (z. B. Pause > 4 s) ab.

## 3. Ausgeführte Prüfungen

**Gegenbeispiel F1 (#454):** temporärer Test, 30 s feste Updatelänge. Werte für Periode 256 und 512, Unterläufe ohne die
künstlichen Unterläufe aus `Delays()`. Für Head und `c75b583` war es dieselbe Testumgebung, nur `HostAudio.cs` getauscht.

| Update | Head 256: Unterläufe / `Fill` / Tick → hörbar | Head 512 | `c75b583` 256 / 512 | Base `9db919f` |
|---|---|---:|---|---:|
| 40 ms | 0 / 2304 / 65 ms | 0 | 0 / 0 | 252 |
| 45 ms | 0 / 2560 / 73 ms | 0 | 0 / 0 | 292 |
| 55 ms | 9 (alle ≤ 1 s) / 3072 / 75–84 ms | 4 | 2439 / 947 | 545 |
| 70 ms | 14 (alle ≤ 1 s) / 3840 / 101 ms | 6 | 3021 / 1296 | 868 |

Seltene Spitzen 40 ms alle 5 s: 2 Unterläufe (wie `c75b583`). Weitere Muster mit Head ≤ `c75b583`: Wechsel 60 Hz ↔ 70 ms alle
10 s 128 (`c75b583` 6058, Base 1746). Laden (0,25 s + 1,7 s mit 100 ms) 531 (1557, 628). 20/70 ms abwechselnd 19 (4046, 2022).
70 ± 10 ms 13 (6040). Takt 300 ms 266 (4621, 2162; `Extra` 4, wie dokumentiert). Leerlauf im Takt 70 ms (Gerät 1 % schneller): 14 Unterläufe,
alle ≤ 1 s, `Extra` wieder 0, keine Schleife. Pause 10 s: 1718 = 9,97 s Lücke, gleich `c75b583` und gleich der Base (in Zeit).

**Probe** `TON_LATENZ_OUT=<ordner> TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter SoundLatencyProbeRuns`
auf Head und `c75b583`: alle neun Dateien (`port`, `port-ohne`, `port-stau`, je `-bilder.bin`, `-bilder.txt`, `-latenz.txt`) per `cmp`
bitgleich. Kern, Tonfolge, Bilder sowie Tick und Modellzeit der Key-ons sind unverändert.

**Regressionstests gegen alten Code:** `HostAudioLongUpdateTests` mit `HostAudio.cs` von `c75b583`: 9 von 14 rot (PR nennt 8 von 13).
**Mutationen** (Filter `Traders.Tests.Audio.HostAudio|OplHostAudio|HostSoundSdl`, unmutiert 42/42):

| Mutation | rot |
|---|---:|
| `StallsPerWindow` 1000 (= #449) / 3 | 9 / 1 |
| `FillFor` wieder bei `LongestUpdate` gedeckelt | 4 |
| Stockung wieder `> LongestUpdate` / nie Stockung | 1 / 6 |
| Takt = längstes Update | 1 |
| Fenster nur aus Stockungen setzt zurück (F3) | **0** |

**F2-Kommentare (#454):** Z. 10 nennt 256 (`RequestedDeviceSamples` = 256). Z. 144 rechnet (7 + 1 + 2) · 256 = 2560, das stimmt.
Neue Zeile 0,3 s/512 = (21 + 1 + 1) · 512 = 11776 stimmt. `TON.md` §8: Tabelle und Aussagen decken sich mit der Probe.
`MaxUpdate` = `HostGame.MaxStep` (0,25 s) stimmt. `HostGame` übergibt `ElapsedGameTime` ungedeckelt, `FillFor` deckelt.

**CI** auf `56a97b3`: `linux` success. Teile: `tests (1)` 20 min, `(2)` 11, `(3)` 18, `(4)` 24, `ohne-daten` 1,5 – jeder Teil < 40 min.

**`tools/pruefen.sh`** (alle drei Läufe, `ENDE-MARKER rc=0`, Ergebnis grün):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1871 | 0 | 9 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 648 | 0 | 797 |
| Pflichtlauf ohne Daten (muss scheitern) | 648 | 1223 | 9 |

**Akzeptierte `[APPROX]`:** `StallsPerWindow` = 2 (Host-Wahl; Grenze siehe F1/F2), `MaxUpdate` = 0,25 s (= `MaxStep`).
**Annahmen:** `SimulatedSdlDevice` nimmt gleichmäßig 256er-Perioden. Echtzeit auf NUC/Celeron ist nicht gemessen (erwartet offen).
