# Review PR #441 – Spur `rechenzeit-phasen` (Erstreview)

Head `2e95b9a046c87c11c09d28b35aefe367348e9e3b`, Base `0885132`. Reviewer: Claude (Opus, geplanter Lauf, frische Sitzung ohne
Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain` leer), Originaldaten geprüft
(`traders-referenz` `228d7bf`).

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Alle drei Läufe von `tools/pruefen.sh` grün, CI auf dem Head grün (Zählprüfung „jeder Test genau
einmal“), jede Zählung mit Gegenprobe rot, Zeitachse und Spielablauf selbst nachgemessen. **A090 als K ist tragfähig, kein
verdecktes V:** der Rest ist keine ungezählte Logik, sondern die Lage der Abfrage in der Warteschleife `0D73:00D3` (wie A060, K):
Verschiebung 4/7/10/13 Befehle, Bildzahl in allen gemessenen Wochen gleich, Wirkung höchstens ±1 Bild an einem Warten ohne Drift.
`Fixes #429` ist berechtigt: Restliste ohne V, größte Drift überall ≤ 2. Die Befunde sind nur P3 (Wortlaut, eine Lücke außerhalb der
Wochenaufrufe); keiner blockiert.

## 2. Befunde

**P3-1 – Menü und Programmstart: Spiellogik zählt nichts, ohne Marker (Verdacht, außerhalb von #429).**
[`ModeXCost.cs:10`](https://github.com/kaaasi/traders-redone/blob/2e95b9a046c87c11c09d28b35aefe367348e9e3b/src/Traders.Vga/ModeXCost.cs#L10), [`restliste-klassen.csv:69`](https://github.com/kaaasi/traders-redone/blob/2e95b9a046c87c11c09d28b35aefe367348e9e3b/docs/analyse/restliste-klassen.csv#L69)
- Codesuche: `grep -rn "Charge(" src/Traders.Core/Menus src/Traders.Core/Startup` → 0 Treffer. A090 und der Marker nennen nur „die
  Spiellogik aller Wochenaufrufe“; `AuditAll` lässt Menü und Spielstart aus (`DOSBOX-VERGLEICH.md` §7.12).
- Wirkung nicht belegt (Menüblende laut §3 gleich). Vorschlag: in A090 ausdrücklich nennen (Menü/Start zählen nur die
  Zeichenroutinen) oder in einer Folgespur messen. #429 betrifft nur Abläufe der Partie, darum kein Hindernis für `Fixes #429`.

**P3-2 – A090 „Summe gleich“ gilt erst über die Grenze von Aufruf 3 hinaus; Test erlaubt 16 statt 13.**
[`ComputingTimeDifferentialTests.cs:281`](https://github.com/kaaasi/traders-redone/blob/2e95b9a046c87c11c09d28b35aefe367348e9e3b/tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs#L281)
- Beleg: `RETRACE_PROBE_OUT=… PROBE_WORK_OUT=work.csv RETRACE_PROBE_CALL=3 RETRACE_PROBE_WEEKS=4 dotnet test … ComputingTimeProbe`
  (`roboterkauf`): je Woche 352 Warten, Bilder alle gleich, 7 Warten mit anderer Arbeit (Original − Port: −4/+4, −7/+7, −10/+10,
  −13 an Warten 350); innerhalb von Aufruf 3 also Summe −13 je Woche, der Ausgleich liegt im ersten Warten danach.
- `PollShift = 16` lässt 3 Befehle mehr zu als gemessen (vorbestehend). Vorschlag: Wortlaut „Summe über den Aufruf hinaus gleich“,
  `PollShift = 13`.

**P3-3 – Kampffeld in `Robot_purchase_counts_…` weiter ±1 Bild ungerichtet.**
[`ComputingTimeDifferentialTests.cs:327`](https://github.com/kaaasi/traders-redone/blob/2e95b9a046c87c11c09d28b35aefe367348e9e3b/tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs#L327)
- Die Arbeit des Felds ist jetzt exakt (`Lineup_counts_…` ab dem Feld); die Bildtoleranz könnte wie `HiddenByPhase` gerichtet sein.
  Grün, nur Schärfung.

**P3-4 – A089 (K): Betrag 427 aus einem RefEmu-Datum.** [`StationPhase.cs:90`](https://github.com/kaaasi/traders-redone/blob/2e95b9a046c87c11c09d28b35aefe367348e9e3b/src/Traders.Core/Stations/StationPhase.cs#L90)
- `time()` `0000:3405` → `0000:3477`: Monatsschleife (`34F2–34FC`, 5 Befehle je Monat, bis 11) und Schaltjahrzweige, also
  datumsabhängig um einige Dutzend Befehle; Uhrwert ist im Kern explizite Eingabe, exakt zählbar wäre möglich. Folgen: ein
  Warten je Stationsphase mit Piratenstärke 1 bzw. Wochenereignis mit `random(0)` um < 0,2 % eines Bildes; kein Zufall, kein
  Ablauf betroffen. **K tragfähig.**

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe, Hintergrund, `ENDE-MARKER rc=0`, Head `2e95b9a`):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1841 | 0 | 8 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 619 | 0 | 795 |
| Pflichtlauf ohne Daten (muss scheitern) | 619 | 1222 | 8 |

Hashes, Architektur, Abdeckung, Restore `--locked-mode`, Build mit Warnungen als Fehler grün; Marker 1759 `[ORIGINAL]` / 68 `[APPROX]`.

**CI Head:** `tests (1)`–`(4)` 11:36 / 13:08 / 10:06 / 14:33 min (je < 40), mit Originaldaten 182 + 241 + 211 + 1207 = 1841, 8
übersprungen; `tests (ohne-daten)` grün; `linux` grün mit „ok: jeder Test genau einmal“.

**Gegenproben (1)** in temporärer Kopie, Erwartungswerte aus dem RefEmu (`CallWithBudget`/`LogicCostTests.Count`), je Zählung +n
mit eindeutigem n, danach zurückgesetzt – alle rot:
- Aufruf 11: `1B03:0E11` +1 → `StationsCostTests.End_routines` rot (300 Fälle); `1B03:1178` +2 → `Stations_count_…` rot (w0c11 Warten 40).
- Aufruf 29: `08CF:1348` +1 → `PurchaseCostTests.Setup` rot (400), `Purchase_counts_…` rot (w0c29 Warten 40).
- Aufruf 24: `1DEF:0227` +1 → `ExtraCostTests.Set_up` rot (300), `Extra_phase_counts_…` rot (w3c24 Warten 538).
- Aufruf 9: `17CB:001E` +1 → `IncidentsCostTests` 30 Szenarien rot; `0609:0FA9` +3 → `Incidents_count_…` Warten 0 rot.
- `1E7E:0132` +1 und getrennt `1E7E:049C` (freie Zelle 1 → 2) → `BattleFieldCostTests` je 28/28 rot; `150F:012E` +16 →
  `BattleCostTests.Battle_preparation`/`Flags` rot; `12C8:000B` +8, `0535:078A` +2 → Feldwarten +27 (= 1 + 16 + 8 + 2), `08ED` +4 →
  Wertewarten 102 751/102 755, beides `Lineup_counts_…` rot.
- `16D6` Preisvergleich: Hochwort größer 1 → 2 rot (214 Fälle), gleich/Tiefwort 3 → 4 rot (401 Fälle) in
  `RobotPurchasePlanCostTests`; `Robot_purchase_counts_…` bleibt dabei grün (Zweig in `roboterkauf` nicht erreicht, Kostentest deckt ihn).
- Verschiebung `0535:00B4`: die 31 Befehle nach dem Seitenwechsel davor gebucht (Summe gleich) → `Lineup_counts_…` rot (Warten 4
  +31, Warten 12 −31). Disassemblierung `16D6:0338–0341` (jl/jg/cmp/jna) stimmt mit `Compare` 0/1/3 überein.

**(2) Zeitachse:** `SetUpWait`-Ausnahme und `LineupSlack` entfallen; verbleibend nur Ladepausen (A064) und `HiddenByPhase` gerichtet,
≤ 2 je Woche (A066). Einkauf Wochen 0–2 begründet: Probe `RETRACE_PROBE_CALL=29` → w0–w2 je 1 682 Warten, w3 1 340 gemeinsame Warten,
alle ohne Ladepause mit gleicher Arbeit und Bildzahl.
**(4)** P3-1/2/3 aus #440 erledigt (§7.11 gegen `main`, `HiddenByPhase` gerichtet, LIESMICH/A063). Stichprobe §7.12:
`DosboxProbeRuns.Both` `h2-h6-partie` auf dem Head, `vergleich.py ablaeufe … --folgen 3` → Stationen 274/261, 248 von 258, Drift 1;
Einkauf 40 von 41, Drift 0; Endprüfung 1423 von 1495, Drift 1 – gleich §7.12. Gegen `main` weniger gleiche Abstände bei kleinerer Drift
(Roboterphase 4622 → 4607, Endprüfung 1430 → 1423, laut §7.12): Interruptphase bei exakter Arbeit, kein Befund.
**(5) Probe P-2** (temporärer Test, nicht eingecheckt): `DosboxProbe.Port` Uhrwert `2847C48B` mit Rechenzeit, dann
`--ohne-rechenzeit` mit den Menüdurchläufen des ersten Laufs: `roboterkauf` und `wochen` je Wochenwechsel 0–4 `DS:10D2` und
SHA-256 des DGROUP gleich (Woche 4: `13E587CA`/`1400B97A` bzw. `DAFA583A`/`A6B46235`), Tonbefehle ohne Tick im gemeinsamen Teil
gleich (3 365/3 622 bzw. 4 455/4 495, Läufe enden verschieden weit).

**Akzeptierte `[APPROX]`:** A089 (K), A090 (K, siehe 1 und P3-2). **Annahmen:** `AuditAll` (`wochen`, `h2-h6-partie`) nicht
wiederholt, nur Aufruf 3 und 29 in `roboterkauf` nachgemessen; `roboter` (2 500 s) nicht wiederholt.
