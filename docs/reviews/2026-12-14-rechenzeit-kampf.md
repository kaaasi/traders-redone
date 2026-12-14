# Review PR #439 – `rechenzeit-kampf` (Musiktick, Kampf-Durchläufe, Gebotsplanung, Fat Mike/Wettbewerb gezählt)

- **Head:** `4b90a4aeedf50e55fe756c261e006ef995273aee` · **Base:** `2edff19` (= `main`) · Erstreview, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`228d7bf`,
  Hashes in `tools/pruefen.sh` geprüft), Disassembly für `27C6:058B`. Maßstab: Nutzer 11.–14.12.2026 (siehe Aufruf).

## 1. Merge-Empfehlung: **ja** für genau diesen Head

- `tools/pruefen.sh` (alle drei Läufe) grün, gleich der PR-Beschreibung; CI `Build` auf dem Head grün, längster Teil 24 min (< 40).
- Jede geprüfte neue Zählung wird mit gezielter Mutation rot (P-1, je Teil). Erwartungen kommen aus dem RefEmu, nicht aus dem Port.
- Spielablauf, Zufall `DS:10D2` und Tonfolge sind mit und ohne Rechenzeit gleich (P-2), Werte identisch mit §7.11.
- Zeitachsen Kampf (`Battle_head…`, `Battle_passes…`) ohne Toleranz; Endbilder in der Spanne des Originals ±2 mit Assert.
- Erwartet offen, bestätigt: **A063** bleibt V (Aufrufe 9, 11, 24, 29 ungezählt; im Ablaufvergleich dort Drift ≤ 1).
  Ob `Fixes #429` bleibt, entscheidet die Leitstelle nach Nutzerantwort – nicht als Befund gewertet.
- Befunde nur P3. P3-1 (Verschlechterung gegen `main` innerhalb der Toleranz) sollte §7.11 vor dem Merge nennen; blockiert nicht.

## 2. Befunde

**P3-1 – §7.11 vergleicht nur mit dem Stand vor Teil 5, nicht mit `main`; drei Abläufe in Toleranz sind gegen `main` schlechter.**
[`DOSBOX-VERGLEICH.md` §7.11](https://github.com/kaaasi/traders-redone/blob/4b90a4aeedf50e55fe756c261e006ef995273aee/docs/analyse/DOSBOX-VERGLEICH.md)
- Beleg: `DosboxProbeRuns` Lauf `roboter` (2500 s) auf Base `2edff19` und Head, `vergleich.py ablaeufe … --folgen 3 [--details 400]`.
  RefEmu-CSV beider Läufe byteweise gleich; Head-Tabelle gleich §7.11.
- `main` → Head: **Handel** größte Drift 1 → 2 (eine Bewegung, 113 Abstände, ab RefEmu-Bild 164958: Schritte 2/1 und 8/7, auf `main`
  nur der erste; Port 2 Bilder schneller). **Roboterphase** gleiche Abstände 4 644 → 4 622 (Bewegungen mit Drift > 1 dagegen 7 → 5).
  **Anbau** 2 082 → 2 080. Fat Mike 1 776 → 1 778, Roboterkampf 2 437 → 2 439 besser; Rest gleich.
- Alles im Maß (±2; Roboterphase A066 E). Die Deutung „Interruptphase“ ist plausibel, aber nicht belegt: `Trade_counts…` prüft nur
  Wochen 0–3 von `roboterkauf`, die Folge liegt später. Vorschlag: in §7.11 die Zeile „gegen `main`“ ergänzen.

**P3-2 – Toleranz `HiddenByPhase` prüft die Richtung nicht.**
[`ComputingTimeDifferentialTests.cs:757`](https://github.com/kaaasi/traders-redone/blob/4b90a4aeedf50e55fe756c261e006ef995273aee/tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs#L757)
- Ein verdeckter Rücklauf im Port (`b.Hidden > 0`) macht den Port länger, einer im Original (`PollInterrupts > RetraceLength`) das
  Original. Akzeptiert wird ±1 in beide Richtungen bei beiden Bedingungen.
- Beleg: Bedingung gerichtet (`b.Hidden > 0 && b.Frames == a.Frames + 1 || a.PollInterrupts > RetraceLength && a.Frames == b.Frames + 1`)
  → `Planting`, `Harvest`, `Fat_Mike`, `Contest` grün. Genutzt wird die Toleranz dort genau einmal (`w1c8`, 798/799); Fat Mike,
  Wettbewerb und Ernte sind Warten für Warten exakt.
- Sonst eng: gleiche Arbeit Pflicht, ≤ 2 Warten je Woche, Wochensumme ±2, Bedingung an echte Verdeckung gebunden. Begründung
  (`0D73:00E8`, Rücklauf 45 von 449 Zeilen) stimmt mit `ComputingTime.RetraceInstructions` überein. Vorschlag: gerichtet machen.

**P3-3 – Texte zur Endmusik und zu A063 nicht ganz auf dem Stand.**
- [`LIESMICH.txt:54`](https://github.com/kaaasi/traders-redone/blob/4b90a4aeedf50e55fe756c261e006ef995273aee/packaging/LIESMICH.txt#L54)
  nennt die Endmusik weiter als Ausnahme („bis 5 Bilder schneller“). Nach Teil 1 liegt sie in der Spanne des Originals (4 679 in
  4 678–4 686), wie Roboterladen und Aufstellung. Vorschlag: dort einreihen.
- Restliste A063 sagt für Fat Mike/Wettbewerb „jedes Warten mit Arbeit und Bildzahl des Originals“; `AssertWork` erlaubt seit diesem PR
  ±1 hinter verdecktem Rücklauf (P3-2). Heute ungenutzt, also nur Wortlaut.

**Geprüft ohne Befund (Besonders prüfen):**
1. `27C6:058B`: `pushf, cmp, jnz, cmp, jz` = 5, `05A7–05AD` + `2821:0000–0007` = 10 → `DosSetTimerVector = 5 + 10` richtig.
   `AdvanceTimer`: Verdeckung nur, wenn ein Interrupt vor dem Rücklauf beginnt und nach dessen Ende endet; `_exitDelay` konsistent.
2. `Battle_head…` ohne `TargetSlack`, `Battle_passes…` ohne Toleranz. `150F:012E` in `1C68:0046` wird nicht doppelt gezählt:
   `RobotBattlePreparationStep` ruft `Prepare(d)` ohne Kosten; nur der Aufruf (1) zählt in `RobotPhaseStep`, der Rumpf liegt im
   Mittel des Kampffelds (A070), wie die Restliste sagt. In `0EDE:0362` zählt er (`Battle.Flags`).
3. A088: `Trade_counts…` ohne Ausnahme der Gebotsplanung (nur noch Interruptphase ±1, ≤ 2 je Woche). A085: `0E31:0465` mit Kosten.
4. `Cost` in beiden `LoadRecorder`n (`FatMikeStep`, `ContestStep`) weitergereicht; `1C68:000B` lädt den Aufruf `0535:000A` nicht
   (`PanelValues => 0`), begründet mit der Zählung der Aufstellung.
5. B-5 (`--teil` ohne Wert → rc 64), B-6 (`pytest tests/tools` 8 grün, keine `FEHLER:`-Ausgabe), B-7 (`Traders.Tests.Disasters.` in Teil 2).

## 3. Ausgeführte Prüfungen

**`tools/pruefen.sh`** (alle drei Läufe, Hintergrund, rund 3,5 h auf 2 Kernen, `ENDE-MARKER rc=0`, „Ergebnis: grün“):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1795 | 0 | 8 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 619 | 0 | 778 |
| Pflichtlauf ohne Daten (muss scheitern) | 619 | 1176 | 8 |

Marker: 1646 `[ORIGINAL]`, 71 `[APPROX]`. **CI** Run 49326357362: Teile 1–4 und ohne Daten `success` (12–24 min), `linux` `success`.

**P-1 Gegenproben** (Worktree, Release, `dotnet test --filter`):

| Teil | Mutation | Ergebnis |
|---|---|---|
| 1 | `FxMusicDriver.Adlib` `I(2 + 3)` → `I(2 + 4)` (nach `SetSlotParameters`) | `MusicDriverCostTests` beide rot (`TRADINTR tick 0: 6307/6309`, `R01 …`) |
| 1 | `HostSound.DosSetTimerVector` `5 + 10` → `5 + 9` | `HostSoundInterruptCostTests` rot (17/18) |
| 2 | `CombatHits` `k?.Charge(11)` → `12` | `BattleStepCostTests` `Hits_…` (`0BEF case 40: 320/321`) und `Battle_step_…` rot |
| 3 | `TradeAi.PlanBids` Käufer `1 + 1` → `1 + 2` | `TradeAiCostTests.Entries_before_the_bidding…` rot (674 Fälle, `0464`) |
| 5 | `FatMikePhase.Verdicts` bezahlt `9 + 1` → `9 + 2` | `FatMikeCostTests` rot (1 533 Fälle, `0711`) |
| 5 | `FatMikeStep.LoadRecorder.Cost` → `null` | `Fat_Mike_counts…` rot (`w0c26 40: work 212060/205360` …) |

**P-2 Spielablauf** (temporäre Probe, nicht eingecheckt): `DosboxProbe.Port` mit Rechenzeit gegen `--ohne-rechenzeit`, Menütasten an den
Menüdurchläufen des ersten Laufs. Je Wochenwechsel `DS:10D2` und SHA-256 des DGROUP gleich: `roboterkauf` W0–4 (W4 `rng 8B2EB969`),
`wochen` W0–4 (W4 `3AFBCCF1`). Tonbefehle ohne Tick 5 239/5 263 bzw. 3 867/3 871, ohne Abweichung im gemeinsamen Teil (= §7.11).

**Ablaufvergleich** `roboter` Base und Head: siehe P3-1. `h2-h6-partie` nicht wiederholt (Zeit); Endbilder durch den Spannentest belegt.

**Akzeptierte `[APPROX]`:** A063 (V, offen, Nutzerentscheidung), A066 (E), A070 (K, Kampffeld mit `012E` aus `1C68:0046`).
**Annahmen:** CI-Laufzeit aus einem Lauf. Ursache der Handels-Drift 2 (P3-1) nicht belegt. Gegenproben stichprobenartig, nicht je Test.
