# Review PR #466 – Fix ton-wasapi: Schübe im Abruf, Ton-Log je Ereignis (#465), Erstreview

Head `cb674860bd2ff2cb92b8a3e23b8225582f6fee34`, Base `9aefd1a961269a6a555e18c37942cbfe1f2ade2d` (eingemergt `main` `d14e84e`).
Reviewer: Claude (Opus 5.5, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` =
Head, `git status --porcelain` leer vor und nach `tools/pruefen.sh`). Originaldaten geprüft (`traders-referenz` `f9c2ca6`).

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Drei Läufe `tools/pruefen.sh` und CI grün (jeder Teil ≤ 13 min). Gegenbeispiel reproduziert: mit
`src/Traders.App/Audio` von `9aefd1a` scheitern 4 von 5 `HostAudioBurstTests`, der Port auf dem Schub-Gerät mit **66**
Neuverankerungen (Head: 1–6, grün). Gleichmäßiges Gerät unverändert: Probe `SoundLatencyProbeRuns` alle neun Dateien bitgleich zu
`d14e84e`, `HostAudioStallPatternTests` alle 22 Messwerte identisch. Schub-Modell passt zur Nachmessung. Kern und Tonfolge sind
unberührt (Diff nur `src/Traders.App/Audio`, Tests, Werkzeuge, `TON.md`). Offen wie erwartet: Echtzeit unter Windows nicht
gemessen (Nutzer misst nach). F1/F2 blockieren nicht.

## 2. Befunde

**F1 (P3, Beleg) – Band und Haltezeit des Schubs ohne Test.**
[`HostAudio.cs:149`](https://github.com/kaaasi/traders-redone/blob/cb674860bd2ff2cb92b8a3e23b8225582f6fee34/src/Traders.App/Audio/HostAudio.cs#L149)
`SlackFor` → alte `SlackChunks * chunk` und
[`HostAudio.cs:184`](https://github.com/kaaasi/traders-redone/blob/cb674860bd2ff2cb92b8a3e23b8225582f6fee34/src/Traders.App/Audio/HostAudio.cs#L184)
`BurstHold` → 0: `dotnet test … --filter FullyQualifiedName~Traders.Tests.Audio` jeweils 181 grün / 0 rot. Die anderen
Gegenproben werden rot: `burstRun = false` (2 Tests), Ton-Log-Ereignisse aus (1), Vorlauf `Fill + DeviceSamples` (Port-Test),
`Fill` ohne `Burst` (3). Das breitere Band (TON.md §8 „Band p + Burst“) und die Hysterese sind also nicht festgenagelt.
`Calm_play…` ist mit `9aefd1a` nur knapp rot (3 Neuverankerungen, Grenze 2). Vorschlag: je ein Test für Band und Halten.

**F2 (P3, Beleg) – Einzelne Updates von 30–36 ms in den 120-Hz-Menüs heben `Extra` weiter.**
[`TON.md` §8](https://github.com/kaaasi/traders-redone/blob/cb674860bd2ff2cb92b8a3e23b8225582f6fee34/docs/analyse/TON.md#L345)
schreibt `Extra` bis +4 den Schüben zu. Laut Ton-Log der Nachmessung (`port-latenz-2-tonlog.txt`) kamen +1 → +3 (40 s) und
+3 → +4 (70 s) in Fenstern mit längstem Update 30,1 bzw. 35,7 ms. Nur +1 bei 240 s kam mit 14,8 ms. Solche Updates liegen unter
`LongestUpdate`, sind also keine Stockung. Sie gelten weiter als „Unterlauf bei bemessener Updatelänge“ und heben `Extra`. Probe:
`Loop` mit 120 Hz ± 0,5 ms und alle 10 s ein langes Update, 60 s (`HostAudioLatencyTests.Loop`, Testcode in einer temporären
Kopie). Gemessen Tick → hörbar max., dazu `Extra` max.:

| langes Update | `9aefd1a` gleichmäßig | `9aefd1a` Schübe 3 ms | Head Schübe 3 ms |
|---|---|---|---|
| 15 ms | 43 ms, 0 | 52 ms, 1 (19 Neuverank.) | 65 ms, 0 (2) |
| 30 ms | 75 ms, 2 | 74 ms, 2 | **81 ms**, 1 |
| 36 ms | 85 ms, 3 | 94 ms, 4 | **98 ms**, 2 |

30 ms liegt in der DOSBox-Spanne 73–84 ms, 36 ms lag schon vorher darüber; Leerläufe und Neuverankerungen nehmen ab. Der PR
verschlechtert das nicht wesentlich (+3–8 ms durch `Burst`), „Extra bis +4 kommt aus Schüben“ stimmt aber nur teilweise. Vorschlag: In der Nachmessung mit dem Ton-Log je Ereignis die Leerläufe bei 30–36 ms zählen. Kommen sie im Spiel
vor (Laden in Menüs), bleibt der Maßstab „nicht später als DOSBox“ dort verfehlt. Das wäre ein eigener Fix.

**Zu den Prüfpunkten:**
(1) Das Modell passt zur Messung. Bei 60 Hz und `Fill` 1280 Füllstand 256–1280, also 0–4 Perioden je Update (Modelltest:
1–4 Perioden, bei 120 Hz auch 0). Bei 120 Hz und `Fill` 1024 512–1024. Rate der Neuverankerungen `9aefd1a` 66/200 s gegen
gemessen 194/530 s. Die Leerläufe nach der Startphase liegen alle unter 50 ms, also keine Stockung (siehe F2).
(2) `Burst` steigt sofort und fällt erst nach 30 s um mindestens eine Periode. Untergrenze ist eine Periode, Obergrenze 0,1 s.
Keine Rückkopplung: `excess` misst die Entnahme gegen die Host-Zeit, nicht den Füllstand. Beim Leerlauf ist es eine untere
Schranke. Steigt `Burst`, bleibt der Versatz bis zur nächsten Neuverankerung. Fällt er, kommt höchstens eine „über dem
Band“-Neuverankerung. Latenz +9–17 ms gegen Base und ≤ 73 ms bestätigt (Tests grün, Gegenprobe Vorlauf rot).
(3) Die geänderte Erwartung in `HostAudioLongUpdateTests` ist begründet. Statt `Extra` +1 (256) steigt `Burst` auf ≥ 753, und der
Test prüft, dass `Fill` größer ist als mit `Extra` +1. Die Reaktion wird also stärker, nicht schwächer. Preis: Ein einmaliger
Sprung der Host-Uhr hebt den Vorlauf für 30 s um bis zu 17 ms (wie `ExtraHold`).
(4) Ton-Log: Die Zeilen je Ereignis stimmen (Test mit festem Text, Gegenprobe rot). Sie entstehen nur mit `TRADERS_TON_LOG`.
Die neue Rechnung in `HostAudio.Update` ist O(Updates in 50 ms + 10 s) und ändert den Ton nur über `Burst` (Probe bitgleich).
(5) #465 Punkt 3 ist belegt. Modell −85 ms und DOSBox-ZMBV −93/−94 ms stehen in `TON.md` (Tabelle Z. 256), die Messwerte
−79/−13/−33 ms in der README der Nachmessung. Die Erklärung von Lauf 1 ist als Vermutung gekennzeichnet („prüfen kann es nur eine
Nachmessung“).
(6) `aufnahme.py port` leitet `stdout`/`stderr` binär nach `<name>-port.txt`; `ton_pruefen.py` schreibt `fenster_epoche` und
`start_epoche` ins JSON. `pytest tests/tools/test_dosbox_werkzeuge.py`: 3 grün. Unter Windows nicht ausgeführt.

## 3. Ausgeführte Prüfungen

- `tools/pruefen.sh` (alle drei Läufe, `ENDE-MARKER rc=0`): Hashes, Architektur, Abdeckung, Python, Restore, Build, Marker grün.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1904 | 0 | 9 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 677 | 0 | 801 |
| Pflichtlauf ohne Daten (muss scheitern) | 677 | 1227 | 9 |

- Gegenbeispiel: Head mit `src/Traders.App/Audio` von `d14e84e` (= `9aefd1a`) und den Base-Fassungen von
  `HostAudioLongUpdateTests`/`OplHostAudioTests`, `--filter HostAudioBurstTests`: 4 rot (Port 66 Neuverankerungen, Grenze 1–6).
- `TON_LATENZ_OUT=… TR_REQUIRE_GAMEDATA=1 dotnet test … --filter SoundLatencyProbeRuns` auf `d14e84e` und Head, `cmp` 9/9 gleich.
- `HostAudioStallPatternTests` auf `d14e84e` und Head, Messwerte je Muster in eine Datei geschrieben: `diff` leer (22 Zeilen).
- Sechs Gegenproben (F1) und die Probe zu F2 in temporären Worktrees, nicht committet. CI auf dem Head: `linux` success.
- Akzeptierte `[APPROX]`: `MaxBurst` 0,1 s, `BurstHold` 30 s, `RiseWindow` 50 ms (Host-Wahl). Annahme, nicht geprüft: SDL2 über
  WASAPI holt zwei Perioden je 10 ms – belegt nur durch Modell und Messung, nicht durch den SDL-Quelltext.
