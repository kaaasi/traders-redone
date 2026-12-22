# Review PR #473 – Fix ton-schub-stockung: Arbeit im Update zählt nicht als Schub (#465), Erstreview

Head `f9436332d02e28ba221d79cba98a56e2838b8e7f`, Base `e57f6945e060e0377c95f92fdd6bc8ceea8f4ebf`. Reviewer: Claude (Opus 5.6, geplanter
Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain` leer).
Originaldaten geprüft (`traders-referenz` `410ea42`). „Merge“ = lokal `main` `a03f23e` + #472 `6b148cf` + #473, konfliktfrei, nicht gepusht.

## 1. Merge-Empfehlung

**Ja** für genau diesen Head, nach #472. Die Ursache stimmt, der Fix wirkt in Simulation, im echten Host und unter Windows
(Nachmessung 3). Der Normalfall ist nicht schlechter; Kern, Tonfolge und `HostAudio.cs` sind unberührt.
**Vorher muss der Nutzer F1 kennen (zurückstellen oder Grenze anheben):** Auf 60-Hz-Anzeigen beginnen die häufigeren Lücken schon bei
≈ 35 ms Arbeit, nicht bei ≈ 45 ms. Die angenommene Preis-Tabelle und Nachmessung 3 gelten für 120 Hz.

## 2. Befunde

**F1 (P2, Beleg) – Die Grenze „≈ 45 ms“ gilt nur bei 120 Hz.** Der Abstand der Füllungen ist Bildabstand + Arbeit − vorige Arbeit
([`HostGame.cs:141`](https://github.com/kaaasi/traders-redone/blob/f9436332d02e28ba221d79cba98a56e2838b8e7f/src/Traders.App/HostGame.cs#L141)).
Er überschreitet `LongestUpdate` (50 ms) bei 120 Hz ab ≈ 43 ms, bei 60 Hz ab ≈ 34 ms Arbeit. Probe wie die Preis-Tabelle (alle 10 s,
5 × 90 s, Wecken bis 1 ms später, Updates ± 0,5 ms), Unterläufe und Lücke zusammen, auf dem Merge:

| Arbeit | 120 Hz vorher → Timer | 60 Hz vorher → Timer | 60 Hz Timer, `LongestUpdate` 67 ms |
|---|---|---|---|
| 30 ms | 9, 52 → 14, 81 ms | 6, 35 → 11, 64 ms | 11, 64 ms |
| 36 ms | 20, 116 → 27, 157 ms | 9, 52 → **78, 453 ms** | 17, 99 ms (96 / 80 ms) |
| 40 ms | 24, 139 → 37, 215 ms | 20, 116 → **117, 679 ms** | 32, 186 ms (104 / 83 ms) |
| 45 ms | 35, 203 → 165, 958 ms | 28, 163 → 146, 848 ms | 45, 261 ms (105 / 84 ms) |

In Klammern Tick → hörbar höchstens / Mittel. Die Abstände 42,2–46,5 ms aus Nachmessung 3 (120 Hz) wären bei 60 Hz gerechnet ≈ 50–55 ms,
also Stockungen (Rechnung, nicht gemessen). Je Szenenwechsel sind das 10–17 ms Lücke. Beheben: `LongestUpdate` auf 67 ms, wie im
Entscheid des Nutzers als Rückfall genannt (dabei werden zwei Tests rot: `One_stall_in_the_stall_window_is_a_stall_two_recur`,
`Recurring_stalls_are_held_while_one_is_in_the_stall_window`), oder zurückstellen bis #475. In jedem Fall TON.md ergänzen (F3).

**F2 (P3, Beleg) – Die Verdrahtung ist nicht festgenagelt.** `HostGame.Update` wieder mit `gameTime.ElapsedGameTime`:
`HostAudioWorkTests` bleibt 3/3 grün. Bis #475 vertretbar; Ersatzbeleg unter Prüfpunkt 1.

**F3 (P3, Beleg) – Nach beiden Merges sind Texte falsch.** TON.md: Ersatztexte unter Prüfpunkt 3. Im Code: `SoundLog.cs`
(Klassenkommentar „an update's length is taken when it starts … differ by the work“), `HostAudio.Update` („with its length“) und der
Kommentar von `Work_within_an_update_still_counts_as_a_burst` (#472: „a fix of that turns this test around“). Der Test bleibt grün, weil er
`HostAudio` direkt mit der Fensterlänge füttert; er zeigt nur noch, was ohne `TopUpTimer` geschähe.

**Zu den Prüfpunkten:**
(1) **Verdrahtung richtig.** `Next` steht nach aller Arbeit direkt vor `HostAudio.Update`, das sofort die Warteschlange liest; `Update` hat
keinen früheren Ausstieg. Der erste Aufruf liefert wie bisher die Fensterlänge. Spieluhr und `SetHostTime` nutzen weiter die Fensterzeit.
Echter Host (Merge, Xvfb, SDL `dummy`, `--frames 5600`, `TRADERS_TON_LOG=1`): `Burst` ≤ 545; mit alter Verdrahtung 1700 bis zur
40-s-Zeile und `Fill` dort 2560–2816 statt 1536–2048 (20 bis 40 s). Pause und Laden laufen über dasselbe `Update`. Steht die Schleife (0,3 s bis 1 h), liefert der Timer die volle
Zeit statt höchstens 0,5 s (Annahme: Kappung durch MonoGame): Unterläufe gleich, Neuverankerungen 17–19 statt 22–23 (5 Läufe).
(2) **Zusammenspiel richtig.** `Rhythm` und `Single` bekommen jetzt den Abstand, also den wirklichen Bedarf: Unterläufe mit und ohne #472
gleich, Verzug mit #472 kleiner (36 ms, 120 Hz: 115 / 80 → 88 / 69 ms). Bei ≤ 50 ms Abstand ist der Grund „einzeln“, darüber „Stockung“.
„Abstand“ und „Update“ messen dasselbe, nur nach bzw. vor dem Auffüllen (Nachmessung 3: höchstens 3,8 ms Unterschied, sonst ≈ 0,3 ms).
(3) **Ersatztexte für TON.md §8** (nach beiden Merges):
- Abschnitt „Offen: Arbeitszeit im Update zählt als Schub (#465)“: Überschrift → „**Erledigt mit #473: Arbeitszeit im Update zählte als
  Schub (#465).**“; „Belegt ist das …“ bis „… Abstand der Füllungen zeigt.“ → „Nachmessung 3 (`windows-abschluss/v0.9/nachmessung-3/`,
  #472 + #473) stützt das: `Burst` ab 40 s 539–644, `Fill` 1280–2304 (10-s-Zeilen), Laden −39 / −47 / −25 ms (DOSBox −20 / −10).“ Der Absatz nach der
  Tabelle → „Eingebaut ist der Abstand der Füllungen (`TopUpTimer`, oben), die Stockungsgrenze blieb bei 50 ms. Preis: 3 / 4 / 2 Leerläufe im
  Spiel, im Hörtest nicht zu hören. Bei 60 Hz ist die Grenze schon ab ≈ 34 ms Arbeit erreicht (120 Hz: ≈ 43 ms). Endgültige Lösung: #475.
  `Work_within_an_update_still_counts_as_a_burst` hält fest, was `HostAudio` mit der Fensterlänge täte.“
- „Ton-Log seit #471“, ab „der Wandzeit“ → „der Wandzeit zwischen zwei Füllungen. Seit #473 ist auch ‚Update‘ diese Zeit (gemessen vor statt
  nach dem Auffüllen); beide Werte sind fast gleich und zeigen die Arbeitszeit nicht mehr. Ob Arbeit als Schub zählt, zeigt nur `Schub`.“
- Abschnitt aus #473, letzter Satz „In Echtzeit unter Windows nicht nachgemessen.“ → „Windows: Nachmessung 3, siehe unten.“; „Bei 45 ms“ →
  „Bei 120 Hz ab ≈ 43 ms, bei 60 Hz ab ≈ 34 ms Arbeit“.
(4) **Normalfall nicht schlechter.** `SoundLatencyProbeRuns` Base = Head = Merge (`cmp` 9/9; die Probe umgeht `HostGame`). Eigene Probe, Arbeit
0,5–6,5 ms: 0 Unterläufe, Verzug im Mittel −1 bis +6 ms. Stockungen 50–150 ms alle 1,4–4,5 s: 2 Unterläufe je Lauf mehr, Verzug im Mittel 56–168 ms
kleiner. Seltene Stockungen (60 ms alle 20 s): 52 → 114 Unterläufe, gleiche Ursache wie F1.
**Erwartet offen, bestätigt:** mehr Lücken ab ≈ 45 ms (120 Hz), siehe F1. Windows-Werte im Ton-Log nachgelesen, Aufnahmen nicht neu ausgewertet.

## 3. Ausgeführte Prüfungen

- `tools/pruefen.sh`, alle drei Läufe auf dem Head, `ENDE-MARKER rc=0`. CI auf dem Head: `linux` success, längster Teil 20 min.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1907 | 0 | 9 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 680 | 0 | 801 |
| Pflichtlauf ohne Daten (muss scheitern) | 680 | 1227 | 9 |

- Merge: Tontests mit Originaldaten 205 grün, 1 übersprungen. Gegenbeispiel `Next` = `first`: 2 von 3 rot. Weitere Mutationen rot: `_last` nur
  einmal gesetzt (2), erster Aufruf 0 (1).
- Preis-Tabelle nachgerechnet (Head, eigener Nachbau, 120 Hz; PR in Klammern): 30 ms 9, 52 → 14, 81 ms (8, 46 → 12, 70), 45 ms 35, 203 → 165,
  958 ms (31, 180 → 151, 877). Verzug 45 ms 166 / 133 → 86 / 51 ms (155 / 143 → 88 / 53). Größenordnung und Richtung bestätigt.
- Neue `[APPROX]`: keine. Annahme: Das simulierte Schub-Gerät steht für WASAPI. Proben nur in temporären Worktrees, nicht committet.
