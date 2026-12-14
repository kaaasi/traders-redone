# Nachprüfung Review PR #434 – `rechenzeit-folge` (Befunde P2-1, P3-1 bis P3-5)

- **Head:** `b10a41478246bbd708d9c6e46e359745e9b88267` · **Base:** `7c725bb` · bisher geprüft `4197d47`, Delta `4197d47..b10a414`
  (Fixlauf `329121c`, `STATUS.md` `d19ee8f`, Merge von `main` `4d3567f`). Geplanter Lauf, frische Sitzung ohne Mitarbeit am PR.
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`228d7bf`,
  Hashes in `tools/pruefen.sh` geprüft). Gegenproben und Messungen in einem zweiten Worktree auf demselben Head.

## 1. Merge-Empfehlung: **ja** für genau diesen Head

- **P2-1 behoben:** CI `Build` auf dem Head grün. Jeder Teiljob liegt weit unter 90 min (längster 22 min).
  Der Zwischenspeicher je Szenario liefert nachweislich dieselben Warten wie eigene Läufe. Es gibt also keinen Prüfverlust.
- **P3-2 und P3-4 behoben:** Beide Gegenbeispiele sind jetzt rot. **P3-5 behoben:** gefilterter Lauf 3× grün, die Probe läuft wirklich.
- **P3-1 und P3-3:** Ursache belegt bzw. Klasse V gesetzt. Den P3-1-Beleg habe ich nachgemessen, er stimmt.
- Merge von `main` konfliktfrei. Teil-Zuordnung vollständig, jeder Test genau einmal. `tools/pruefen.sh` (alle drei Läufe) grün.
- Erwartet offen, bestätigt: **A084** (V, Teil 6), **A088** (V, Gebotsplanung jetzt exakt eingegrenzt), **A073** (V; Behebung in
  Spur `rechenzeit-kampf`), **A066** (E). Einziger neuer Befund: P3-1 (Doku-Stand, kein Merge-Hindernis).

## 2. Befunde

**P3-1 (neu, Doku) – A073: „Nutzerentscheidung offen“ ist überholt.** [`restliste-klassen.csv:68`](https://github.com/kaaasi/traders-redone/blob/b10a41478246bbd708d9c6e46e359745e9b88267/docs/analyse/restliste-klassen.csv#L68),
gleicher Wortlaut in `restliste.md:54` und [`DOSBOX-VERGLEICH.md:602`](https://github.com/kaaasi/traders-redone/blob/b10a41478246bbd708d9c6e46e359745e9b88267/docs/analyse/DOSBOX-VERGLEICH.md#L602).
- Laut Kurzaufruf hat der Nutzer am 13.12.2026 entschieden: Behebung in der Folgespur `rechenzeit-kampf`. Die Texte nennen die
  Entscheidung „V beheben oder E wie A066“ weiter „offen“. Klasse V und die Folgespur sind richtig.
- Daneben (vorbestehend, im PR unverändert): Der Marker A073 selbst nennt weiter die entfallene ID.
  Siehe [`HostSound.cs:192`](https://github.com/kaaasi/traders-redone/blob/b10a41478246bbd708d9c6e46e359745e9b88267/src/Traders.App/Sound/HostSound.cs#L192)
  „… not counted per tick, A065“. Beleg: `grep -rn A065 src` gibt diese Stelle und `ComputingTime.cs:56` aus.
  Die Treffer in §7.3/§7.4 und in den Befundabschnitten zur Zusatz-Fortsetzung 1 sind historisch.
- Vorschlag: bei nächster Gelegenheit „Nutzerentscheidung 13.12.2026: beheben“ eintragen. Im Code die Verweise auf A065
  durch A073 ersetzen (Wortlaut-Schlüssel ändert sich, `tools/markerliste.py`). Beides passt z. B. in Spur `rechenzeit-kampf`.

**Nachprüfung der bisherigen Befunde**

| ID | Stand | Beleg |
|---|---|---|
| P2-1 | behoben | CI-Lauf `49179778938` (Head): `tests (1)` 14:43, `(2)` 11:18, `(3)` 22:23, `(4)` 14:14, `(ohne-daten)` 1:02 min, `linux` grün mit „ok: jeder Test genau einmal“. Lokal (2 Kerne, neben `pruefen.sh`): `ComputingTimeDifferentialTests` allein 14,4 min (Spannentest 9:06, Ernte 2:28, Wochenbilanz 1:45, Endbilder 1:01, Rest < 1 s aus dem Zwischenspeicher). |
| P3-1 | belegt, in Ordnung | `ComputingTimeProbe` Aufruf 3 mit `PROBE_WORK_OUT` neu gemessen: `h2-h6-partie` Wochen 0–1, 702 Warten ohne Ladepause, alle Bilder gleich. `roboterwochen` Wochen 0–10, 3 861 Warten, Bilder gleich bis auf `w9c3` Warten 12 (13/14, Arbeit 554 200 beide, Port-Interrupts 3 362). Arbeit: Abweichungen nur 4/7/10/13 Befehle (max. 13), wie in §7.10. Je Woche sind es +13 im Port; der Ausgleich liegt in der Ladepause. |
| P3-2 | behoben | Mutation `Trade.cs:125` `C(host, 1)` → `C(host, 0)` vor `ai.StartBidding`: `Trade_counts…` **rot** (`w0c23: 771: work 38871/23709 …`). Unverändert grün mit 9 Gebotsplanungen von je 15 161–17 296 Befehlen. Die Grenzen 15 000–17 300 (Z. 593) halten. Die Ausnahme verlangt jetzt Gleichheit `OwnWork − BidPlanWork`. |
| P3-3 | behoben | A073 jetzt **V** in Restliste, §7.10, Befund und Testkommentar. Die drei genannten Stellen nennen statt A065 jetzt A073. Im Code bleibt A065 stehen, siehe P3-1 neu. |
| P3-4 | behoben | Neuer `EndCheckCostTests`. Mutation `EndCheck.cs:51` `c?.Charge(2 + 2)` → `2 + 2 + 500`: **rot** (`original 1295 instructions, port 1795`). Zusätzlich `EndCheck.cs:49` `Charge(2)` → `3`: rot (1295/1296). |
| P3-5 | behoben | `AsyncLocal` je Schalter in `RobotShopFrameHarness.cs:267`. `--filter "FullyQualifiedName~Timing.RobotShop"`: 3× 8/8 grün. `Probe_calls` greift auf `tr!` zu und würde ohne Aufruf der Probe scheitern. Der Wert fließt also in den Lauf. Im vollen `pruefen.sh` kein Fehler mehr. |

**Zwischenspeicher je Szenario** ([`ComputingTimeDifferentialTests.cs:36`](https://github.com/kaaasi/traders-redone/blob/b10a41478246bbd708d9c6e46e359745e9b88267/tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs#L36)):
- Temporärer Test, nicht eingecheckt: `Run(sc)` gegen eigene Läufe `Original(sc)`/`Port(sc, run)`, verglichen mit `SequenceEqual`
  über die Records. Ergebnis grün für `roboterwochen` (155 483/170 970 Warten, 19 Snapshots) und `roboterkauf` (55 138/60 724).
  `Clicks` und `ClicksWithPoints` sind ebenfalls gleich. Damit ändern auch die Snapshot-Haken des Spannentests die Warten der Katastrophen nicht.
  Diese nutzten vorher `roboterwochen` ohne Haken.
- Die Listen sind schreibgeschützt. `Lazy` sorgt für einen Lauf je Szenario. Die statischen Zähler werden direkt nach `Port` übernommen.
  Die Klasse läuft seriell. In CI teilen sich Teil 1 und 2 `roboterkauf`; das kostet nur Zeit, keine Prüfung.

**Merge von `main` und Teile:**
- `git merge-tree --write-tree d19ee8f 4d3567f` = `6dea8e0` = Baum von `b10a414`, also ohne Handauflösung.
- Alle 12 Methoden von `ComputingTimeDifferentialTests` stehen namentlich in `TEIL_MUSTER_1` oder `TEIL_MUSTER_2`.
  Neue Klassen (`EndCheckCostTests`, `*CostTests` in `Timing`) fallen in den Rest, Teil 4.
- Summe der Teile 181 + 154 + 278 + 1 163 = 1 776 bestanden, 8 übersprungen. Das ist gleich dem lokalen Gesamtlauf.

## 3. Ausgeführte Prüfungen

**`tools/pruefen.sh`** (alle drei Läufe, Hintergrund, 23:47–01:10 UTC parallel zu den Gegenproben, `ENDE-MARKER rc=0`, „Ergebnis: grün“).
Hashes, Selbsttest, Architektur, Abdeckung, Python-Tests, Restore und Build grün:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1776 | 0 | 8 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 618 | 0 | 760 |
| Pflichtlauf ohne Daten (muss scheitern) | 618 | 1158 | 8 |

Marker: 1506 `[ORIGINAL]`, 75 `[APPROX]`. Gegenüber dem Erstreview +1 Test (`EndCheckCostTests`), `RobotShopCallProbe` jetzt grün.

**Befehle** (Worktree, `dotnet test tests/Traders.Tests -c Release`):
- `--filter "FullyQualifiedName~ComputingTimeDifferentialTests.Trade_counts"`: mit Mutation P3-2 rot, ohne grün.
- `--filter "FullyQualifiedName~EndCheckCostTests"`: mit Mutation P3-4 rot; Zusatzmutation in Z. 49 ebenfalls rot.
- `--filter "FullyQualifiedName~Timing.RobotShop"`: 3× grün.
- `--filter "FullyQualifiedName~Timing.ComputingTimeDifferentialTests"`: 12/12 grün, 14,4 min.
- `RETRACE_PROBE_OUT=1 RETRACE_PROBE_SCENARIO=<h2-h6-partie|roboterwochen> RETRACE_PROBE_CALL=3 RETRACE_PROBE_WEEKS=<2|11> PROBE_WORK_OUT=… --filter ComputingTimeProbe`
  Die CSV wurde mit Python ausgewertet (siehe P3-1 in der Tabelle).
- `gh api repos/kaaasi/traders-redone/actions/runs/49179778938/jobs` sowie die Job-Logs mit den Tabellen je Teil und der Zählprüfung.

**Akzeptierte `[APPROX]`:** A088 (V, Fehlbetrag jetzt exakt gemessen), A084 (V, Teil 6), A073 (V, Folgespur), A066 (E).
**Annahmen:** CI-Laufzeiten stammen aus einem einzigen Lauf. Lokale Zeiten liefen parallel zu `pruefen.sh` und sind daher eher zu hoch.
