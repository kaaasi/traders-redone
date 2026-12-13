# Review PR #434 – `rechenzeit-folge` (Rechenzeit Wochenbilanz, Ernte, Katastrophen, Endbilder, Handel)

- **Head:** `4197d474224ea7f40b21feab9288b7add85d156e` · **Base:** `7c725bb` · Erstreview, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`228d7bf`,
  Hashes in `tools/pruefen.sh` geprüft). Maßstab: Nutzer 11./12.12.2026 (Bewegungen ±2 Bilder; Spanne des Originals ±2; Ladepausen kürzer erlaubt).

## 1. Merge-Empfehlung: **nein** für genau diesen Head

- **CI `Build` auf dem Head ist nicht grün:** Job `linux` nach 90 min abgebrochen (P2-1). Grüne CI ist Pflicht für den Merge.
- Inhaltlich sonst tragfähig: jede neue Zählung wird mit gezielter Mutation rot (P-1), Erwartungen kommen aus dem RefEmu.
  Spielablauf, Zufall und Tonfolge sind mit und ohne Rechenzeit gleich (P-2). Endbilder-Drift ist belegt Interruptlage, nicht Logik (P-3).
- Erwartet offen, bestätigt: **A084** (Kampf-Durchläufe; Roboterkampf Drift 0), **A088** (`141D:0008/0464`; Bilder gleich, Test grün),
  **Endbilder Drift 5** (Musik-Interrupts), **Roboterphase Drift 5** (Spannentest grün). Richtig: `Teil von #429`.
- Nach Behebung von P2-1 (grüne CI): Merge möglich, P3 über Issues.

## 2. Befunde

**P2-1 – CI überschreitet das Limit von 90 min.** [`build.yml:44`](https://github.com/kaaasi/traders-redone/blob/4197d474224ea7f40b21feab9288b7add85d156e/.github/workflows/build.yml#L44)
- Beleg: `gh api repos/kaaasi/traders-redone/actions/runs/49144905971/jobs` → `linux` `cancelled`, 18:08:42–19:38:57 UTC.
  Letzter Lauf auf `main` (`5ee33a3`) brauchte schon 77 min.
- Lokal (2 Kerne): Lauf mit Daten 71 min, Summe der Testzeiten 142 min. Die neuen Zeitachsentests und Kostentests kosten 15,1 min Testzeit.
  Größte Einzeltests: Spannentest 12,2 min, Katastrophen 5,1 min, Ernte 3,4 min, Handel 2,5 min.
- **Vorschlag der PR-Beschreibung:**
  - Gemeinsamer Zwischenspeicher je Szenario: richtig und ohne Prüfverlust. `Original`/`Port` sind deterministisch, die Tests einer Klasse laufen nacheinander.
    `roboterkauf` läuft heute für Anbau, Ernte, Handel und die zweite Feldrunde je neu.
  - Spannentest im CI mit 8 statt 16 Phasen: nicht empfohlen. 8 Phasen sind eine Teilmenge, die Spanne wird nur enger.
    W4 Aufstellung (543 gegen 545–549) liegt schon heute an der Toleranzgrenze, der Test kann rot werden.
  - Reicht der Zwischenspeicher nicht, Timeout anheben (Workflow-Änderung, braucht volles Review).

**P3-1 – Wochenbilanz: weniger gleiche Abstände als auf `main`, im Maß.** [`DOSBOX-VERGLEICH.md:573`](https://github.com/kaaasi/traders-redone/blob/4197d474224ea7f40b21feab9288b7add85d156e/docs/analyse/DOSBOX-VERGLEICH.md#L573)
- Beleg: `DosboxProbeRuns` (`h2-h6-partie`, `roboter` 2500 s) auf Base und Head, dann `vergleich.py ablaeufe … --folgen 3 --details 400`.
  Die Tabellen gleichen §7.9 und §7.10.
- Wochenbilanz, beide Läufe zusammen: Abstände gleich 200 → 180 von 240, Bewegungen gleich 125 → 114, Pausen ≠ 16 → 25. Drift bleibt 0.
- Neu auf dem Head ist in jeder Woche ein Schritt RefEmu 3 / Port 2 (11×) und eine Pause 16/15 (8×). Die erste Pause ist 24/23 statt 24/25.
- `Report_wait_loop…` gegen den RefEmu mit dessen Interruptphase ist grün. Ursache ist also vermutlich die Interruptphase (A066), das ist nicht belegt.
- §7.10 nennt nur „Wochenbilanz 0“, der Rückgang steht unkommentiert in der Tabelle. Vorschlag: Ursache nennen oder beheben.
- Daneben, durch A066 (E) gedeckt: Roboterphase hat 7 statt 5 Bewegungen mit Drift > 1, zweimal 5 (215).

**P3-2 – Handel: Ausnahme der Gebotsplanung ohne Obergrenze.** [`ComputingTimeDifferentialTests.cs:536`](https://github.com/kaaasi/traders-redone/blob/4197d474224ea7f40b21feab9288b7add85d156e/tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs#L536)
- `a[i].BidPlan && a[i].OwnWork > b[i].Work` lässt in diesem Warten jeden Fehlbetrag zu. Dokumentiert sind 15 000–17 300 Befehle.
- Beleg: Mutation `Trade.cs` `C(host, 1)` → `C(host, 0)` vor `ai.StartBidding`. Ergebnis: `Trade_counts_the_work_of_the_original` grün,
  nur `TradeCostTests` rot. Vorschlag: Fehlbetrag auf die gemessene Spanne von A088 begrenzen.
- Zweite Ausnahme `TradePhaseWaits` = 2 (Z. 553): ±1 Bild bei gleicher Arbeit, Wochensumme ±2. Sie ist begründet (Interruptphase) und tritt nur in Woche 3 auf (2 Warten).
  Damit hat der Test aber mehr als „nur `141D:0464`“ als Ausnahme.
- `PhaseSpanTolerance` = 2 (Z. 693) ist mit der Nutzerentscheidung 12.12.2026 begründet, in Ordnung.

**P3-3 – Endbilder-Drift wird der entfallenen ID A065 zugeschrieben.** [`restliste.md:130`](https://github.com/kaaasi/traders-redone/blob/4197d474224ea7f40b21feab9288b7add85d156e/docs/analyse/restliste.md#L130)
- A065 ist „Wortlaut geändert oder entfernt“, schon auf `main`. Trotzdem nennen §7.10 (Z. 581), der Testkommentar (Z. 462)
  und der Befund `0D73_00D3_rechenzeit.md` (Z. 225) A065 als Ursache.
- Der lebende Marker ist A073 (`HostSound.cs:190`, Musiktick als Mittel 1 394) mit Klasse **K**. Drift 5 liegt über dem Maß ±2.
  Vorschlag: Klasse V, oder Nutzerentscheidung E wie A066.

**P3-4 – Zählung von `20B3:0005`, wenn das Spiel weitergeht, hält kein geprüfter Test.** [`EndCheck.cs:51`](https://github.com/kaaasi/traders-redone/blob/4197d474224ea7f40b21feab9288b7add85d156e/src/Traders.Core/Ending/EndCheck.cs#L51)
- Beleg: Mutation `c?.Charge(2 + 2)` → `2 + 2 + 500`. Grün bleiben `EndCheck*`, `Report_wait_loop…`, `Fat_Mike…`, `Trade_counts…` und `Planting_counts…`.
- Die Arbeit fällt in das Warten 0 des Folgeaufrufs, und das prüft kein Zeitachsentest. Wirkung gering (≈ 20 Befehle), Kommentar `[ORIGINAL]` ohne Differenztest.

**P3-5 (vorbestehend) – Wettlauf `RobotShopCallProbe` gegen `RobotShopCostTests` über das statische `RobotShopFrameHarness.Probe`.**
[`RobotShopCostTests.cs:132`](https://github.com/kaaasi/traders-redone/blob/4197d474224ea7f40b21feab9288b7add85d156e/tests/Traders.Tests/Timing/RobotShopCostTests.cs#L132)
- Beleg: Im Lauf mit Daten von `tools/pruefen.sh` scheitert `Probe_calls` mit „Collection was modified“.
- Beide Klassen zusammen gefiltert: 2 rot (auch `Without_the_core_count_the_frames_are_short`). Jede Klasse allein: grün.
- Die Dateien sind im PR unverändert. Vorschlag: gemeinsame xUnit-Collection, oder die Probe nur mit Umgebungsvariable ausführen.

## 3. Ausgeführte Prüfungen

**`tools/pruefen.sh`** (alle drei Läufe, Hintergrund, 18:12–19:39 UTC, `ENDE-MARKER rc=1`, Ursache allein P3-5). Hashes, Architektur, Abdeckung, Restore und Build grün:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1774 | 1 (`RobotShopCallProbe`, P3-5) | 8 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 618 | 0 | 759 |
| Pflichtlauf ohne Daten (muss scheitern) | 618 | 1157 | 8 |

Marker: 1506 `[ORIGINAL]`, 75 `[APPROX]`. Ohne die Probe gleich der PR-Beschreibung (1775/0/8).

**P-1 Gegenproben** (Worktree, `dotnet test … --filter`):

| Mutation | Ergebnis |
|---|---|
| `ReportCost.Scale0364` `+4` → `+5` | `ReportCostTests.Drawing_routines…` rot |
| `Harvest.Collect` (`062E`) `53` → `54` | `HarvestCostTests.Collection_routines…` rot |
| `Catastrophes.FieldsCleared` `Effect` `5` → `6` | `CatastropheCostTests.Kinds…(kind: 612)` rot |
| `EndScreens` `C(host, 1 + 4)` → `1 + 5` | `EndScreensCostTests`: 8 Fälle rot (echte Partie und gesetzte Zustände) |
| `TradeCost.Panel` (`0C29:0BD9`) `55` → `56` | `TradeCostTests.Trade_costs…` rot |
| `TradeAi.Demand` (`141D:021A`) Computer `47` → `48` | `TradeAiCostTests.Demand_costs…` rot |
| `TradeStep.LoadRecorder.Cost` entfernt | `Trade_counts…` rot (`2: work 134/100; 3: 4833/4797 …`, 2191 von 4415 Warten gleich) |
| `TradeScene.HeapLine` (`0C29:127E`) `61` → `62` | `Trade_counts…` rot (`112: work 128711/128731` …) |
| `Planting.StatusFrames` 2. Runde `AfterDelay + 1` | `Second_field_round…` rot (`873: work 1834/1835` …) |
| vor `StartBidding` `C(host, 1)` → `0` / `EndCheck` `+500` | `Trade_counts…` grün (P3-2) / grün (P3-4) |

**P-2 Spielablauf** (temporäre Probe, nicht eingecheckt): `DosboxProbe.Port` mit Gates aus dem RefEmu, Standard gegen `--ohne-rechenzeit`.
- Je Wochenwechsel verglichen: `DS:10D2` und SHA-256 des DGROUP. Dazu die Folge der Tonbefehle ohne Tick.
- `roboterkauf` Wochen 0–4: gleich (w3 `rng 4AC7C44C` wie in den Vorreviews). Tonfolge 5 136/5 146 ohne Abweichung im gemeinsamen Teil.
- `wochen` Wochen 0–4: gleich. Tonfolge 2 288/2 314 ohne Abweichung.

**P-3 Endbilder** (Diagnosezeile in `End_screens_count…`, sonst unverändert): alle 7 149 Warten mit gleicher eigener Arbeit.
- Bildzahl weicht in 22 Warten ab, immer Port **1 Bild schneller**, nie langsamer.
- In jedem dieser Warten hat das Original 6 487–28 130 Interruptbefehle mehr. Beispiele: Aufdecken `1165` 73/72 bei 3 042 611 Befehlen; `1965` 133/132; sonst 2/1 bei 11–2 221 Befehlen.
- Damit liegt die Drift in der Interruptlage (Musik), nicht in ungezählter Logik.

**Zeitachse Handel** (Ausgabe `Trade_counts…`): Wochen 0–3 mit 4415/3080/3712/4622 Warten, alle gleich.
- Bilder je Woche: 4436/4436, 3092/3092, 3730/3730, 4647/4645. Nur in Woche 3 enden 2 Warten an der Bildgrenze anders.

**Ablaufvergleich:** Tabellen von §7.10 auf dem Head nachgerechnet und auf Base wiederholt (gleich §7.9). Gegen §7.9:
- Ernte 3 → 1, Katastrophen 3 → 1, Handel 2 → 1, Rest gleich.
- Ausnahme: Wochenbilanz (P3-1).

**Dokumente:**
- `LIESMICH.txt` passt zu §7.10: höchstens 1 Bild, außer Endmusik (5) und Roboterladen/-aufstellung.
- Restliste: A088 (V), A085 (V) und A086 (K) neu, A083/A087 entfallen. Abweichung zu A065/A073: P3-3.

**Akzeptierte `[APPROX]`:** A088 und A085 (V, offen, Bilder gleich), A086 (K, nicht erreichbarer Zweig), A066 (E).
**Annahmen:** CI-Laufzeit aus einem einzigen Lauf. Ursache P3-1 nicht belegt.
