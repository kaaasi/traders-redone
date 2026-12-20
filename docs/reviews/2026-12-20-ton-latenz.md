# Review PR #449 – Fix ton-latenz: Effektton nicht später als in DOSBox (#447), Erstreview

Head `ef0460c0e08f086eebf7db850d928584a2132207`, Base `9db919f46e06eb728da32a11b0bc5ccb1f0adea4` (`main` `360ebd5` per
Merge-Commit enthalten). Reviewer: Claude (Opus 5.5, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout
nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain` leer). Originaldaten geprüft (`traders-referenz` `6015890`).
Geprüfter PR-Diff: `360ebd5..ef0460c` (14 Dateien, nur `src/Traders.App/Audio/`, `HostGame`, Tests, Doku, `tools/pruefen.sh`).

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Alle drei Läufe von `tools/pruefen.sh` grün, CI auf dem Head grün. Die Probe-Zahlen des PR
reproduzieren exakt auf Base und Head. Kern, Tonfolge und Bilder sind bitgleich zur Base. Jeder Teil der Regelung fällt bei
Mutation in mindestens einem Test rot aus. F1 (P3) ist eine Randverschlechterung bei dauerhaft > 50 ms langen Updates
(< 20 Bilder/s), kein Blocker. Offen wie erwartet: Echtzeit-Nachweis unter Windows. Den Titel „nicht später als DOSBox“ belegt erst die
Nachmessung des Nutzers.

## 2. Befunde

**F1 (P3, Beleg) – Dauerhaft > 50 ms lange Updates: mehr Aussetzer als vorher.**
[`HostAudio.cs:173`](https://github.com/kaaasi/traders-redone/blob/ef0460c0e08f086eebf7db850d928584a2132207/src/Traders.App/Audio/HostAudio.cs#L173)
zählt jedes Update > `LongestUpdate` als Stockung. Es geht weder in `Longest` ein noch erhöht es `Extra`. Laufen *alle* Updates
länger, bleibt `Fill` beim 60-Hz-Wert 1280 (29 ms). Probe (temporärer Test, nicht eingecheckt: `SimulatedSdlDevice`, 30 s feste
Updatelänge, Schreibungen je Tick):

| Update | Head, Periode 256: Unterläufe (Lücke) | Head, Periode 512 | Base (3 × 735, Periode 512) |
|---|---|---|---|
| 40 / 45 ms | 0 / 0 | 0 / 0 | – / 292 (≈ 3,4 s) |
| 55 ms | 2439 (≈ 14,2 s), `Fill` 1280, `Extra` 0 | 947 | 545 (≈ 6,3 s) |
| 70 ms | 3021 (≈ 17,5 s) | 1296 | 868 (≈ 10,1 s) |

Bewertung Celeron J3455 / NUC: Bis 50 ms je Update ist der Head besser als die Base. Die Base hat schon bei 45 ms Lücken, der Head
regelt sie aus. Erst bei dauerhaft < 20 Bildern/s ist der Head schlechter; dort hatte schon die Base hörbare Lücken. Für
seltene Spitzen greift `Extra`: 40 ms alle 5 s bei 60 Hz ergeben 3 Unterläufe in 120 s, danach `Extra` 3. Vorschlag (Fixlauf darf
es mitnehmen): Stockungen, die in einem Fenster überwiegen, als Regel werten, also `Longest` auf `LongestUpdate` setzen oder `Extra` erhöhen.

**F2 (P3) – Veraltete Kommentare zur Periode.** Die Tests laufen mit Periode 256 (`Chunk = SdlPcmOutput.RequestedDeviceSamples`).
Die Klassenbeschreibung nennt trotzdem „512-sample periods“
([`HostAudioLatencyTests.cs:10`](https://github.com/kaaasi/traders-redone/blob/ef0460c0e08f086eebf7db850d928584a2132207/tests/Traders.Tests/Audio/HostAudioLatencyTests.cs#L10)),
ebenso der Kommentar „(⌊1985/512⌋ + 2) · 512“ in Zeile 142 (richtig: (7 + 1 + 2) · 256 = 2560). Die Prüfwerte stimmen.

**Hinweis (kein Befund, gehört zu „Echtzeit offen“):** `SDL_OpenAudioDevice` ohne `ALLOW_SAMPLES_CHANGE` liefert
`obtained.samples` = 256. Unter WASAPI (Periode 10 ms) puffert SDL intern um. Ob SDL dann gleichmäßig 256 Samples je Periode aus der
Warteschlange nimmt, wie die Simulation annimmt, oder 2 × 256 in Schüben, zeigt erst `TRADERS_TON_LOG` bei der Nachmessung.
`Fill` 1280 deckt auch Schübe von 1024 Samples je Update.

## 3. Ausgeführte Prüfungen

**Gegenbeispiel Probe** `TON_LATENZ_OUT=… TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter SoundLatencyProbeRuns`
lief auf Head und Base. Die Base lief im Worktree mit den Probe-Dateien aus dem Head, mit `audio.Update()` und ohne `SetHostTime`. Das
simulierte Gerät hatte dort Periode 512 (`SdlPcmOutput.DeviceSamples`) und zusätzlich `PendingBuffers`. Je 3/3 bestanden:

| Lauf (200 s) | Tick → hörbar Base | Head | Füllstand vor/nach Update Head | Unterläufe Base / Head |
|---|---|---|---|---|
| `port` | 84,8 ms konstant | 46,2–46,9 ms | 512–768 / 1280 | 0 / 0 |
| `port-ohne` | 71,1 ms | 41,4 ms | 512–768 / 1280 | 0 / 0 |
| `port-stau` | 89–343 ms, Median 144 (ab 60 s 178) | 41–99 ms, Median 45 (ab 60 s 46) | 0–768 / 1280 | 36 × 512 / 82 × 256 |

Die Werte stimmen mit PR und TON.md §8 überein. Bild → hörbar an den Bezugsbildern wurde über den blake2b-6-Hash von `bildfolge.py`
in den Probe-Bildern nachgerechnet: `20d9b` Base 0 / +16 ms, Head −38 / −14 ms; `2754c` Base +172 / +164 ms, Head +134 / +134 ms (✓).
Abgleich mit `windows-abschluss/v0.9/README.md` §3: DOSBox erster Effekt Fat Mike 0,175 s, Port 0,245–0,295 s. Das passt zu TON.md
(+175 bzw. +260/+295). Die ZMBV- und Loopback-Werte habe ich nicht neu aus den Clips ausgewertet. Die Kette Bild → Ton (§8, Glieder 1–5)
deckt sich mit dem Code. Glied 6 (WASAPI, Anzeige) ist hier nicht messbar.

**(3) Kern/Tonfolge unberührt** (Ersatz für P-2, gleicher Lauf): `*-bilder.bin`, `*-bilder.txt` und die Spalten Tick/Modellzeit
aller Key-ons sind auf Base und Head bitgleich (`port` `c6524dce8818`, `port-ohne` `57b95eec872f`, `port-stau` `ed6a4049e035`).
Der Diff berührt weder `Traders.Core`, `Traders.Audio/Opl` noch `App/Sound`. `HostGame` ändert 2 Zeilen (Host-Zeit, Updatelänge),
`--ohne-rechenzeit` bleibt unverändert.

**(2) Mutationen** (temporärer Worktree, Filter `HostAudioLatencyTests|OplHostAudioTests|HostSoundSdlTests`, unmutiert 27/27 grün):

| Mutation | rot |
|---|---|
| `FillFor` ohne `+ 1` / ohne Reserve | 11 / 14 (u. a. Steady, Slow_host) |
| Schreibung relativ zu gerendert statt gespielt | 3 (Steady, Stalls, Write_sounds…) |
| `Extra` nie erhöht / Stockung zählt als Update | 1 (A_dry_run…) / 1 (Stalls…) |
| ohne Host-Zeit in `desired` / altes Band `now + 4·L + 0,1 s` | 3 / 2 (Ticks_ahead…, Stalls…) |
| Vorlauf ohne + 1 Periode (Konstruktor / Update) | 1 / 2 |

Unterlauf (Steady/Slow_host/Stalls) und Neuverankerung (Ticks_ahead…, Gegenprobe ohne Host-Zeit) sind damit abgedeckt.

**(4)** Keine Projekt- oder Lockdatei geändert, keine neuen Pakete. P/Invoke `SDL_GetQueuedAudioSize(uint) → uint` und
`SDL_AudioSpec.samples` (`ushort`) entsprechen SDL2. `QueuedSamples` = Bytes / 2 passt zu S16 mono.

**(5) CI** auf dem Head grün: `linux` success, `tests (1)` 11,9 min, `(2)` 14,6, `(3)` 14,9, `(4)` 12,1, `(ohne-daten)` 1,0 min. Jeder Teil
lag unter 40 min.

`tools/pruefen.sh` (alle drei Läufe, Head `ef0460c`, `ENDE-MARKER rc=0`, Ergebnis grün):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1854 | 0 | 9 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 632 | 0 | 796 |
| Pflichtlauf ohne Daten (muss scheitern) | 632 | 1222 | 9 |

**Akzeptierte `[APPROX]`:** `HostAudio.LongestUpdate` 50 ms und `HostAudio.Reserve` 8 ms sind Hostwahl ohne Originalbezug. Der
Grenzfall von `LongestUpdate` ist F1. **Annahmen, nicht belegt:** Die Echtzeit-Kette unter Windows liegt nach der Schätzung in TON.md
bei 70–100 ms oder 123–178 ms. Das klärt die Nachmessung des Nutzers.
