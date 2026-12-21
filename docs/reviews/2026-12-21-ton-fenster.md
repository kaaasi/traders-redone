# Review PR #459 – Fix ton-fenster: Stockungsfenster, Takt-Hysterese, Testlücke (#458), Erstreview

Head `3235c3c27a8417c1b0ba08ae1131b3655b6d8d2e`, Base `90f6bf1e48fca769254bbe719798f4fd9f0abdba`. Reviewer: Claude (Opus 5.5,
geplanter Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain`
leer, vor und nach `tools/pruefen.sh`). Originaldaten geprüft (`traders-referenz` `6015890`).

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Drei Läufe `tools/pruefen.sh` und CI grün; F1–F3 des Reviews `2026-12-20-ton-stockung.md` behoben
(Zahlen der PR-Tabelle in `TON.md` §8 reproduziert); Probe bitgleich zu `90f6bf1`; in allen 30 geprobten Mustern, auch 12 eigenen,
Lücke Head ≤ `90f6bf1`. Der Preis (höherer Vorlauf bis 10 s nach der letzten Stockung) trifft nicht den Normalfall von #447 und
ist gegenüber hörbaren Lücken vertretbar (F1). Offen wie erwartet: Echtzeit NUC/Windows nicht gemessen.

## 2. Befunde

**F1 (P3, Beleg) – Preis der Hysterese: bei Hängern < 10 s Abstand dauerhaft höherer Vorlauf.**
[`HostAudio.cs:234`](https://github.com/kaaasi/traders-redone/blob/3235c3c27a8417c1b0ba08ae1131b3655b6d8d2e/src/Traders.App/Audio/HostAudio.cs#L234):
Solange je 10 s ein Update > 50 ms kommt, bleibt `Fill` oben. Eigene Muster (Tick → hörbar Median, Head / `90f6bf1`; Lücke):
60 Hz ± 4 ms mit 52 ms alle 6,6 s: 78 / 48 ms (29 / 296 ms Lücke, 120 s); 60 ms alle 9 s: 91 / 46 ms (58 / 401 ms); 144 Hz + 60 ms
alle 2 s: 90 / 38 ms; 250 ms alle 3 s: 283 / 47 ms (0,44 / 8,2 s). Normalfall (60 Hz, ≤ 1 Hänger je 10 s) unverändert 41 ms,
Probe bitgleich. Wertung zu (1): 86–91 ms Modell liegen über der ganzen DOSBox-Kette (73–84 ms) – „nicht später als DOSBox“ gilt
nach zwei Hängern in 10 s also nicht; DOSBox hätte dort selbst Aussetzer. Lücke statt Latenz wäre schlechter (Faktor 5–20 weniger
Lücke). Nach Laden 10 statt 4 s erhöht: Lauf „loading“ Median 131 ms, Spitze 223 statt 365 ms. Vorschlag: In der Windows-
Nachmessung (`TRADERS_TON_LOG=1`) zählen, wie oft > 50 ms vorkommen; liegt der Abstand typisch bei 5–10 s, die Haltezeit prüfen.

**F2 (P3, Beleg, vorbestehend seit #449) – seltene Hänger > 10 s Abstand: mehr Lücke als vor #447.**
60 ms alle 11 s, 120 s: Head 58 Unterläufe / 337 ms, `90f6bf1` gleich, Modell `9db919f` 34 / 289 ms. Gewollt (`StallsPerWindow`
= 1), nicht von diesem PR verursacht. Ebenso Unterlaufzahl „3 × 80 ms in 1 s alle 20 s“: 105 gegen 73 (Lücke aber 610 < 711 ms;
Perioden 256 gegen 512, Zahlen nicht vergleichbar).

**F3 (P3) – Fill-Wechsel bei unregelmäßigen Hängern.** Zufällige Hänger 51–201 ms, Abstand 0,5–8,5 s (5 Seeds, 120 s): `Fill`-Wechsel
21–33 (`90f6bf1` 0–8), Latenzspanne 41–223 ms (41–201), Median 127–150 (43–47); Neuverankerungen 49–82 (95–171) und Korrekturen
294–429 (595–887) aber weniger, Lücke 0,75–0,98 s statt 2,4–3,0 s (`9db919f` 2,1–2,6 s). Kein Pendeln wie F2 alt; nur Hinweis.

Zu (2) Bestandstests: `HostAudioLatencyTests` nur `DeviceSpeed` (Standard 1, unverändert). `LongUpdateTests`: zweiter Hänger auf
11 s verschoben und Rückkehr erst nach 11 s – folgt aus `StallWindow`; „Spikes…“ zusätzlich verschärft (nach 9 s noch 70 ms);
„200 ms auf 70-ms-Takt“ jetzt ein Hänger je 10,5 s statt zwei in 0,7 s – gelockert, aber begründet (zwei in 10 s gelten jetzt als
wiederkehrend, gewollt). Keine Assertion ohne Grund entfernt.

## 3. Ausgeführte Prüfungen

**Gegenbeispiele** (temporärer Test, je Muster Head und `HostAudio.cs` von `90f6bf1` im selben Harness; Base `9db919f` =
`BaseDevice`; Dauer = Summe − 1 s, daher „switch“/„300ms“ leicht abweichend von `TON.md`): F1 60/1,5 · 60/2 · 55/3 · 100/2 ·
150/4,5 · 40/5 · 60/1,2 · 150/1,4: Head 10 · 10 · 9 · 24 · 42 · 2 · 10 · 42 Unterläufe (58 · 58 · 52 · 139 · 244 · 12 · 58 · 244 ms),
alle ≤ `90f6bf1` (417 · 295 · 176 · 710 · 542 · 2 · 16 · 1625) und ≤ `9db919f`. F2 60/1,5: 1 `Fill`-Wechsel (151), 4 Neuverankerungen
(`c75b583` laut Test 131), Tick → hörbar 91 fest (Spanne 0). §3-Muster, Lücke Head / `90f6bf1` / `9db919f`: Laden 337 / 865 / 3104;
20/70 75 / 110 / 9347; 70 ± 10 35 / 87 / 8565; 300 ms 1295 / 1556 / 25000; Gerät +1 % 41 / 81 / 8856; Pause 10 s 9973 gleich
(> 9947 Base, im Test begründet); Wechsel alle 10 s 122 / 163 / 2892. Eigene (Lücke Head / `90f6bf1` / `9db919f`): Hänger 0,3 s
nach Laden 784 / 1062 / 4255; 60 ms 3 s nach Laden 726 / 1149 / 4112; 30 Hz + 120 ms/3 s 145 / 1393 / 1490.

**Mutationen** (Filter `HostAudioStallPatternTests|HostAudioLongUpdateTests`, unmutiert 38/38): F3 `Longest = longest;` ohne
Bedingung → `A_pause_keeps…` rot; Hold `else _recurring = Zero` → `…held_while_one_is_in_the_stall_window` rot; `StallsPerWindow`
2 → 2 rot; `StallWindow` 4 s → 5 rot. Hinweis: die F1-Theorie allein bleibt bei `StallsPerWindow` 2 grün.

**Probe** `TON_LATENZ_OUT=… dotnet test tests/Traders.Tests --filter SoundLatencyProbeRuns` in sauberen Worktrees Head und
`90f6bf1`: alle neun Dateien per `cmp` bitgleich.

**CI** auf `3235c3c`: `linux` success; `tests (1)` 15 min, `(2)` 14, `(3)` 10, `(4)` 12, `ohne-daten` 1 – jeder Teil < 40 min.

**`tools/pruefen.sh`** (alle drei Läufe, `ENDE-MARKER rc=0`, Ergebnis grün):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1895 | 0 | 9 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 672 | 0 | 797 |
| Pflichtlauf ohne Daten (muss scheitern) | 672 | 1223 | 9 |

**Akzeptierte `[APPROX]`:** `StallsPerWindow` = 1 (ein Hänger je 10 s bleibt Stockung, Startframe 0,25 s), `StallWindow` = 10 s
(> 4,5 s, längstes F1-Intervall; Grenze siehe F1/F2); `TON.md` §8 deckt sich mit den Messungen. **Annahmen:** gleichmäßige
256er-Perioden in `SimulatedSdlDevice`; Modell `9db919f` = `BaseDevice` (im Vorreview bestätigt); Echtzeit NUC/Windows nicht gemessen.
