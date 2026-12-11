# Review PR #432 – `rechenzeit-rest` (Rechenzeit Anbau, Warteschleife, Kampfkopf; A066 Spanne)

- **Head:** `1c1a16c043ea33ae86c2d663127c5de2a9e24516` · **Base:** `2d2c7ff` · Erstreview, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`228d7bf`,
  Hashes in `tools/pruefen.sh` geprüft). Maßstab: Nutzer 11.12.2026 (±2 Bilder; Spanne des Originals ±1, wo es selbst schwankt).

## 1. Merge-Empfehlung: **ja (Teilmerge nach Nutzerentscheidung 11.12.2026)** für genau diesen Head

- Alle drei Läufe von `tools/pruefen.sh` grün (`ENDE-MARKER rc=0`), Zahlen gleich der PR-Beschreibung. CI `Build` auf dem Head
  `success`, PR nicht Draft, `mergeable_state` `clean`.
- Spannentest A066 rechnet die Spanne wirklich im RefEmu (Momentaufnahme, 16 Phasen); alle Wochen liegen darin ±1 (Lauf unten).
- Jeder neue Kostentest wird mit gezielter Mutation rot (Tabelle P-1). Erwartungen kommen aus dem RefEmu, nicht aus dem Port.
- Mit und ohne Rechenzeit sind `DS:10D2`, der ganze DGROUP und die Tonbefehlsfolge je Woche gleich (Probe P-2).
- Keine Verschlechterung gegenüber `main` in Abläufen, die schon in Toleranz waren (Bericht §7.9 gegen §7.4/7.5; Fat Mike, Bilanz,
  Lineup- und Ladentests unverändert grün). Nur P3-Befunde.
- Erwartet offen, bestätigt: **A063-Rest** (Wochenbilanz vor `21FD:0004`, Ernte Drift 3, Katastrophen 3, Handel 2, Endbild 5,
  Kampf-Durchläufe; Restliste und §7.9), **A083**, **A084** (V). Richtig: `Teil von #429`, kein `Fixes`.

## 2. Befunde

**P3-1 – `[ORIGINAL] 0D73:00D3` (Ende des Wartens hinter einem Interrupt) hat keinen Test, der ihn hält.**
[`ComputingTime.cs:106`](https://github.com/kaaasi/traders-redone/blob/1c1a16c043ea33ae86c2d663127c5de2a9e24516/src/Traders.App/Timing/ComputingTime.cs#L106)
- Beleg: Mutation `_exitDelay = 0;` in einer Kopie → `ComputingTimeDifferentialTests` (alle 7, auch der Spannentest),
  `RobotShopCostTests`, `LogicCostTests`, `HostArgumentsTests` grün. Die Bildzahlen des Spannentests sind mit und ohne die
  Mutation in allen 13 Abschnitten gleich.
- Die Nachbildung ist also in den geprüften Szenarien ohne messbare Wirkung. Vorschlag: kleiner Test mit einer
  Interruptlage über den Rücklaufbeginn (wie die Probe „236 Befehle hinter einem Tick von 262“), oder Marker auf `[APPROX]`.

**P3-2 – Tabelle `DOSBOX-VERGLEICH.md` §7.8: die Port-Spalte entspricht nicht dem Head.**
[`DOSBOX-VERGLEICH.md:471-472`](https://github.com/kaaasi/traders-redone/blob/1c1a16c043ea33ae86c2d663127c5de2a9e24516/docs/analyse/DOSBOX-VERGLEICH.md#L471-L472)
- Beleg: Lauf des Spannentests auf dem Head (Befehl in §3). Port Laden Woche 3: 493 (Tabelle 492). Aufstellung Wochen 2, 5, 6, 7, 8:
  550, 550, 549, 547, 758 (Tabelle 546, 546, 545, 547, 757). Die Spannen des Originals stimmen alle mit der Tabelle überein.
- Alle Werte liegen weiter in der Spanne ±1; die Tabelle stammt wohl aus Fortsetzung 2, vor der Zählung des Kampfkopfs.
- Dazu §7.7, Zeile 459: „Toleranz … auf +3 gesetzt“ und „Entscheidung Nutzer offen“ sind durch §7.8 überholt (Hinweis fehlt).

**P3-3 – `LIESMICH.txt` zählt nicht ganz die offenen Abläufe auf.**
[`LIESMICH.txt:54`](https://github.com/kaaasi/traders-redone/blob/1c1a16c043ea33ae86c2d663127c5de2a9e24516/packaging/LIESMICH.txt#L54)
- Genannt sind „Anbau“ (laut §7.9 Drift 1, in Toleranz) und „Roboteraufstellung“ (durch Entscheidung A066 gedeckt).
  Es fehlen Katastrophen (Drift 3) und Wochenbilanz (Bildaufbau vor der Warteschleife, A063). Nur Wortlaut, kein Fehlverhalten.

Review-P3 aus `2026-12-11-fix-ladepausen.md`: **P3-1 erledigt**, der Kommentar in `ComputingTime.cs:54-63` passt zum Code: `RunSound` steht vor jedem
`NextInterrupt`. **P3-2 erledigt** (Rest siehe P3-3). **P3-3 widerlegt**: `Robot_purchase…` prüft `Clicks > 0 && ClicksWithPoints == 0` (Z. 287), grün.

## 3. Ausgeführte Prüfungen

**`tools/pruefen.sh`** (alle drei Läufe, Hintergrund, `ENDE-MARKER rc=0`; Hashes, Architektur, Abdeckung, Restore, Build grün):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1749 | 0 | 8 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 617 | 0 | 742 |
| Pflichtlauf ohne Daten (muss scheitern) | 617 | 1132 | 8 |

Marker: 1352 `[ORIGINAL]`, 73 `[APPROX]`.

**P-1 Gegenproben** (Kopie per `git worktree`, je Mutation `dotnet test … --filter`, alle rot):

| Mutation | roter Test (Meldung) |
|---|---|
| `Battle.cs:287` `93` → `94` (nach `051C`) | `BattleCostTests.Start_costs…` (`case 0: original 1038 1133 1133 1133 211, port 1038 1134 …`), `Battle_head_counts…` |
| `Planting.cs:151` Feldaufbau `+1` | `Planting_counts_the_work_of_the_original` |
| `WaitLoop.Indicator` `Charge(4)` → `5` | `WaitLoopCostTests.Indicator…` (`countdown 1 …: original 62, port 63`) |
| `WaitLoop.Confirm` Modus 2 `4 + 1` → `4 + 2` | `Report_wait_loop…` (`350: 4974/4988`, Summe über `PollShift`) |
| `Ai/Planting.cs:155` `+1` (`135D:000E`) | `Ai.PlantingDifferentialTests.ComputerTurn_costs…` (`case 12 mode 2: original 1229, port 1230`) |

- Stummel-Abzug in `Start_costs…` nachgerechnet: `lastStubs = s0 + 1` zieht den `retf` des ersten Seitenwechsels erst im
  nächsten Abschnitt ab; der Rest geht über die Summe. Die Zielwahl `18A0` wird im RefEmu getrennt gemessen (Hook `18A0`/`047C`).
- **Spannentest** (`--filter …Robot_phase_takes_frames_within… --logger "console;verbosity=detailed"`, 6 min 50 s): die Spannen
  sind alle gleich der Tabelle §7.8. Port: Laden 478/454/550/493, Aufstellung 547/550/547/545/550/549/547/758/548, alle in Spanne ±1.
  N = 16 ist begründet: Die 16 Phasen sind eine Teilmenge der 32. Mehr Phasen können die Spanne nur breiter machen, 16 prüft also strenger.
  Laden und Aufstellung werden je getrennt aus eigener Momentaufnahme wiederholt; der eigene Lauf des Originals zählt mit.
  Szenariotasten liegen nur bei 30–39 s, daher braucht die Wiederholung keine Eingabe.
- **P-2** (temporäre Probe, nicht eingecheckt): `DosboxProbe.Port` mit Gates aus dem RefEmu, Standard gegen `--ohne-rechenzeit`.
  Je Wochenwechsel `DS:10D2` und SHA-256 des DGROUP, dazu die Folge der Tonbefehle ohne Tick. `wochen` und `roboterkauf`: Wochen 0–4
  gleich (z. B. `roboterkauf` w3 `rng 4AC7C44C`, wie im Vorreview). Tonfolge ohne Abweichung (2 290 bzw. 5 136 Befehle verglichen).
- **Fundstellen `T.EXE`** (`tools/segmap.py`): `1F63:113E` Befehl für Befehl gegen den Kommentar `WaitLoop.Indicator` (4 / 5 + 1 + 2 /
  6 + `104B` + 2 + 1 + 2 / 3 + `01BA` + 3, 2) – stimmt. `0D73:00D3`: zwei Schleifen auf `3DAh` Bit 3, `retf` bei `00F7`.
- Zeitachsentests Fat Mike, Bilanz, Roboterkauf, Aufstellung, Anbau, Kampfkopf im Lauf mit Daten grün.
- Nicht ausgeführt: `vergleich.py ablaeufe` (§7.9), weil die Probe nicht eingecheckt ist (§7). §7.9 wurde nur gegen §7.4/7.5 gelesen.

**Akzeptierte `[APPROX]`:** A084 `150F:18A0` als Mittelwert. Er fällt in ein Warten von etwa 51 000 Befehlen; Toleranz `TargetSlack` 4 000 nur in diesem Warten.
A081 (K) ist im Spiel nie gesetzt. A082 (E) ist eine Ladepause nach A064. A066 → E nach Nutzerentscheidung.
**Annahmen:** `PollShift` = 16 ist aus der RefEmu-Spanne 4–13 abgeleitet. Auf dem Head weicht Warten 350 schon ohne Mutation um 10 Befehle ab.
Die Toleranz wirkt nur zwischen Nachbarwarten; die Summe bleibt gebunden.
