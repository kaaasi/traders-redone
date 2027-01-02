# Nachprüfung: Weitere Hänger (#558, Issues #556 und #557)

Nachprüfung zu [2027-01-01-weitere-haenger.md](2027-01-01-weitere-haenger.md) (#562). Geprüfter Head bisher `2c41c5ec4cadb66f678fb0eab679cf717152d295`, jetzt
`1afe9740c1109b56dfcfb4cf595996145f4cd582`, Base `ca8527cfb7c88dcbbf6fc4ae85eeb1ec5d480b52`. Umfang: nur dieses Delta. Reviewer: Claude (Opus 5.6), neue Sitzung ohne Anteil am PR.
Checkout geprüft (`git rev-parse HEAD` = Head, `git status --porcelain` leer), mit Originaldaten.

## 1. Merge-Empfehlung

**Ja**, für genau diesen Head. WEH-1 ist behoben. Der Konflikt mit #555 ist im Code richtig gelöst, von keiner Seite ging etwas verloren. Ein neuer Befund P3 (Testlücke, der Code
ist richtig); er hält den Merge nicht auf.

## 2. Befunde

**WEH-1 (P3) – behoben.** Die Mutationen aus dem Erstreview sind jetzt rot, siehe Teil 3.

**WEH-2 (P3, neu) – Die Reihenfolge von `Chosen` und `StraightOn` ist nötig, aber kein Test schützt sie.**
[`PlantingHost.cs`, `ComputerTurn`](https://github.com/kaaasi/traders-redone/blob/1afe9740c1109b56dfcfb4cf595996145f4cd582/src/Traders.Core/Field/PlantingHost.cs#L34)

- Der Fixlauf hat offen vermerkt, dass seine Probe beim Vertauschen grün blieb. Hier ist der Fall, in dem es schadet: 4 × 5, Wettbewerb, nur Spieler 2 wählt. Mit dem Head endet die
  Runde nach 99 Durchgängen, vertauscht nie (Grenze 6.000).
- Ursache: Hält `TargetLoop` das Ziel, berechnet `WalkTo` die Aktion neu, mit der Sperre des Originals. `StraightOn` muss sie danach korrigieren. Läuft es vorher, überschreibt
  `WalkTo` die Korrektur, und die Figur pendelt zwischen den beiden Läden nebeneinander.
- Beleg: Vertauscht bleiben `HqAnywhereTests`, `TargetLoopTests`, `EndlessContestSessionTests` und `SmallFieldSessionTests` grün (26 von 26). Der folgende Test, in
  `HqAnywhereTests` eingefügt, ist auf dem Head grün und vertauscht rot („the round does not end“):

```csharp
[Fact]
public void Held_target_goes_straight_past_headquarters_side_by_side()
{
    var d = FirstWeek(4, 5, 0, 1, 4, 1);
    foreach (var (x, y) in Cells(d)) d.Set(L.FieldQuality + 6 * x + y, (byte)1);
    (short X, short Y)[] hqs = [(1, 1), (2, 1), (1, 2), (2, 3)];
    for (int p = 0; p < 4; p++)
    {
        FieldGrid.Set(d, hqs[p].X, hqs[p].Y, (short)p, 4);
        d.Set(L.FieldQuality + 6 * hqs[p].X + hqs[p].Y, (byte)3);
        d.Set(L.HqX + p, (byte)hqs[p].X);
        d.Set(L.HqY + p, (byte)hqs[p].Y);
        d.Set(Planting.Mode + p, (byte)(p == 2 ? 5 : 6));
        d.Set(Planting.Purchase + p, (byte)(p == 2 ? 1 : 0));
    }
    string[] land = ["1.21", ".HH.", "0H11", "13H2", "22.3"]; // owner, H an HQ, . free
    foreach (var (x, y) in Cells(d))
        if (char.IsDigit(land[y][x])) FieldGrid.Set(d, x, y, (short)(land[y][x] - '0'), -2);
    d.Set(Planting.NoTime, (byte)1);
    Assert.True(Play(d, bare: false).Ended, "the round does not end");
}
```

- Wirkung im Spiel: keine, solange die Reihenfolge bleibt. Issue genügt.

Keine Befunde P0, P1 oder P2.

**Erwartet offen, bestätigt: #559** ist offen und im Delta nicht berührt.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh --schnell` auf dem Head: Ergebnis grün, `ENDE-MARKER rc=0`.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 2410 | 0 | 12 |

dotnet 10.0.402. CI auf dem Head: `linux`, `tests (1)` bis `tests (4)` und `tests (ohne-daten)` grün. Eigene Proben und Mutationen liefen in Kopien außerhalb des Checkouts.

**Konflikte (`bef95669`, Eltern `2c41c5e` und `ca8527c`), jede Stelle gegen beide Seiten gelesen**
- Der Merge nachgestellt (`git merge-tree`): acht Dateien mit Konflikt, davon eine mit Code, `PlantingHost.cs`.
- `PlantingHost.cs`: `_loop`, das Zurücksetzen in `Emit` und der Aufruf `Chosen` aus #555 sind da, ebenso `ChooseTarget`, `StraightOn`, `CanPlaceHq`, `HqBlocks` und `NoPlaceForHq` aus #558.
  Die Abfrage `waits` hatten beide Seiten, sie steht einmal.
- `Ai/Planting.cs` ohne Konflikt zusammengeführt, beide Ergänzungen vollständig. `TargetLoop.cs` weicht von `main` nur im Kommentar ab. Die beiden Testdateien aus #555 sind unverändert.
- `CHANGELOG.md`, `STATUS.md`, `restliste-klassen.csv`, `restliste.md`, `arbeitspakete.md`, `0609_0004_anbau.md`, `135D_000E_computerzug.md`: Einträge beider Seiten vorhanden. Entfallen sind nur
  Sätze, die durch #556 überholt sind („offen (#556)“, „Zwei Läden stehen nie nebeneinander“). `tools/markerliste.py --write` ändert nichts, `tools/abdeckung.py --check` ist aktuell.

**WEH-1, Mutationen an `LostThreat.cs`** (`--filter FullyQualifiedName~EndlessBattleSessionTests`, ohne Mutation 5 von 5 grün)

| Mutation | Ergebnis |
|---|---|
| `IsComputer` in `Last` entfernt | rot, `A_human_last_robot_is_left_alone` |
| `BattleFlags`, `RocketsInFlight`, `FieldAnimFrames` je einzeln und alle drei entfernt | viermal rot, `A_running_event_is_waited_for` |

**Mutationen an der Konfliktstelle** (die vier Testklassen aus WEH-2, 26 Testfälle)

| Mutation in `PlantingHost.cs` | Ergebnis |
|---|---|
| ohne `Chosen` | rot (7) |
| ohne `StraightOn` | rot (7) |
| ohne `ChooseTarget` | rot (5) |
| `Chosen` und `StraightOn` vertauscht | **grün → WEH-2** |
| ohne Zurücksetzen in `Emit` | grün; schon in #561 als wirkungslos begründet |
| ohne `if (waits) return` | grün; nicht aus dem Konflikt, beide Seiten hatten die Abfrage gleich |

**Zusammenspiel, eigene Probe:** 3.000.000 erzeugte Felder von 4 × 3 bis 9 × 6, je mit zwei Läden nebeneinander, zur Hälfte Wettbewerb und Anbau ohne Ölverbrauch. Gespielt wurden alle mit einer Figur, die
im Kreis liefe, und eine Stichprobe der übrigen.

| | Wettbewerb | Anbau |
|---|---:|---:|
| gespielt: im Kreis / Stichprobe | 10 / 5.000 | 100 / 5.000 |
| endlos auf dem Head | 0 | 0 |
| endlos ohne `TargetLoop` (von den Kreisen) | 7 | 74 |
| endlos mit vertauschter Reihenfolge (von den Kreisen) | 1 | 0 |
| endlos ohne `StraightOn` (von der Stichprobe) | 392 | 1.660 |

**Nichts aus #555 verloren:** 500.400 erzeugte Felder ohne Läden nebeneinander, mit denselben Startwerten auf `main` (`ca8527c`) und auf dem Head. 1.469 davon gespielt, darunter alle 69 mit einer Figur im Kreis.
Datensegment, Zufall, Ausgaben und Rechenzeit sind in jedem Durchgang gleich.

**Akzeptierte `[APPROX]`:** A185 und A186 wie im Erstreview, A175 aus #555. Im Delta kein neues.

**Nicht geprüft:** eigene ganze Partien auf dem neuen Head (nur die Tests des Repos; 300 auf `bef95669` stehen im Erstreview, der Spielcode ist seitdem gleich), die drei vollen Läufe, Windows.
