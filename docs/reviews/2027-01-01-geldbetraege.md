# Review: PR #542 – Geldbeträge mit 32 Bit und Vorzeichen (#541)

- PR: #542 · Base (Merge-Basis mit `main`, enthält #539) `46a668ab6fbe06cad5733e533430e27298272105` · Head `eb40f1763141745357bf88a251f063e0dd55592e`
- Erstreview, vollständig. Reviewer: Claude (Opus 5.6), eigene Sitzung ohne Implementierungskontext.
- Checkout: `git rev-parse HEAD` = Head, `git status --porcelain` leer. Eigene Proben und Mutationen nur in einer zweiten Arbeitskopie.

## 1. Merge-Empfehlung: **ja** für `eb40f17`

Alle fünf Punkte aus #541 sind erfüllt. Eigene Proben fanden keine weitere Geldgröße, die überläuft, und keinen Unterschied zum Original, wo dort
nichts überläuft. Kein P0 bis P2; ein P3 betrifft eine Testlücke, der Code ist an der Stelle richtig.

**Vor dem Merge nötig:** #540 kam während dieses Reviews auf `main` (`26cdcf3`). `git merge-tree origin/main eb40f17` meldet Konflikte in
`docs/analyse/restliste.md` und `docs/analyse/restliste-klassen.csv`; Code und Tests lassen sich ohne Konflikt zusammenführen. Der zusammengeführte Stand ist nicht geprüft
(`zusammenarbeit.md` §6 Nr. 2).

## 2. Befunde

### GB-1 (P3, Testlücke): Das Löschen der breiten Beute am Kampfbeginn prüft kein Test

[`Battle.cs`, `d.SetRobotLoot(P(d), 0)`](https://github.com/kaaasi/traders-redone/blob/eb40f1763141745357bf88a251f063e0dd55592e/src/Traders.Core/Robots/Combat/Battle.cs#L299)
ist die einzige Stelle, die `Dgroup.RobotLoot` zurücksetzt. Löscht man dort nur das Wort `DS:4BDA`, bleibt ein alter Betrag stehen, dessen Low-Wort 0 ist
(Vielfache von 65.536), und der nächste Kampf zahlt ihn noch einmal aus. `Wide_loot_never_outlives_its_word` nennt diesen Fall in der Beschreibung, ruft aber nur
`SetRobotLoot` selbst auf, nicht den Kampfbeginn.

Beleg: Mutation `d.Set(Word4(L.Robot4BDA, P(d)), (short)0);` statt `d.SetRobotLoot(P(d), 0);`

| Lauf | Ergebnis mit der Mutation |
|---|---|
| `MoneyLootTests`, `HighMoney…`, `NegativeMoney…`, `EndCheck…`, `WeekReportScene…`, beide Geldpartien Bild für Bild (121 Tests) | grün |
| `HostSessionTests`, `BattleDifferentialTests`, `BattleStepCost…`, `MoneyLootTests`, `ReportGameTests`, `ReportSessionTests` (48, darunter zwei eigene Bildläufe ohne Prüfung; 1 übersprungen) | grün |
| eigene Sitzungsprobe: vor der zweiten bzw. geladenen Partie Beute 65.536, 131.072, 196.608, 262.144 gesetzt | 2 von 2 rot |

Ohne die Mutation ist die Sitzungsprobe grün. Vorschlag: diese Probe oder einen Aufruf von `0EDE:0388` mit Beute 65.536 als Test aufnehmen.

### Zu den besonderen Prüfpunkten

**1. Beute: erfüllt.**
- Gelesen: `0EDE:0444` (löschen), `1652`–`1663` (addieren), `1CA0`–`1CB5` (auszahlen) sind die einzigen Zugriffe auf `4BDA` in der Disassemblierung; im Port gehen alle drei über `RobotLoot`.
- Die Tests mit 32.767, 32.768, 65.535 und 65.536 belegen das alte Verhalten am unveränderten Original (+32.767, −32.768, −1, 0) und prüfen Sieger und Opfer; mehrere Opfer
  und gegenseitige Treffer deckt `Winner_gets_exactly_what_the_losers_paid` ab.
- Eigene Partien: 60 Kämpfe in 10 Partien über je sechs Wochen, Beute eines Roboters bis 23,9 Mio.: Summe der vier Bargelder nach jedem Kampf genau die davor.
- Zurücksetzen: zweite neue Partie und geladene Partie nach einer Partie mit 6,1 Mio. Beute und künstlich stehen gebliebenen Resten (siehe GB-1) laufen Bild für Bild
  wie in einer frischen Sitzung (je über 50.000 Bilder, Zufall, Ton, Bargeld am Ende).

**2. Vollständigkeit: erfüllt.**
- Eigene Suche ohne Rückgriff auf das Inventar: `Int16Math.S`, `Int16Math.L` und `LongMath.Mul` protokollierten in der Arbeitskopie jeden Umlauf mit Aufrufstelle, in den
  10 Partien (niedrig, hoch bis 500 Mio., Schulden bis −500 Mio., gemischt; Bargeld in jeder Phase neu). Übrig bleiben nur:

| Stelle | Art |
|---|---|
| `TradeAi.cs:468`, `CombatHits.cs:587`, `ReportCost.cs:148` | nur Befehlszählung des Originals, Ergebnis daneben breit |
| `StationPhase.Yield.cs:198` | Zerlegung in Low- und High-Wort für die Ausgabe |
| `CombatAiMoves.cs:933`/`939`, `PurchaseShopScene.cs:321` | kein Geld, auch mit niedrigen Beträgen |

- Disassemblierung: alle Aufrufe von LXMUL, LDIV und LMOD und was danach vom Ergebnis bleibt, dazu alle Vergleiche ohne Vorzeichen (`jc`, `ja`, `jna`, `jnc`). Mit Geld gibt es
  genau die drei genannten (`20B3:0005`, `150F:004C`, `08CF:0AF0`); `0825:043D` vergleicht den Maßstab mit dem Ziel, beide sind nie negativ.
- Das Inventar stimmt mit beiden Suchen überein. Direkte Umwandlungen `(short)` im Port erfasst das Protokoll nicht; dafür steht die Durchsicht der Disassemblierung.
- Sechs eigene ganze Partien Bild für Bild gegen den RefEmu mit den Korrekturen aus `CorrectMoney` (Zufallsbeträge bis 400 Mio. und Schulden, vier mit Roboterkampf, zwei mit Mensch, Wochen 0 bis 3): Datensegment,
  Zufall, Bild und Ton gleich bis zum Programmende.

**3. Gleichheit und Anzeige: erfüllt.**
- `CorrectMoney` rechnet aus Registern, Stapel und Datensegment des Originals und ruft keinen Code des Ports auf. Ohne Treffer läuft das unveränderte Original;
  `HighMoneyDifferentialTests` nimmt dann sogar eine zweite Maschine ohne Eingriffe.
- Nicht negative Zahlen gehen unverändert durch `FormatNumber`. Das Ersatzzeichen aus Schrift 0 (`DrawText`) kam in meinen 10 Partien nur für `-`, `K`, `M`, `G` vor.
- Bilder von Bilanz, Handel und Einkauf mit −45.678, −1.234.567, −42, −9.999 angesehen: nichts überschrieben. Der Text ist nie länger als sein Feld (M22 unten).
- `SaveGame.cs` und `GameStateMapper.cs` sind unverändert, `4BDA` ist kein Feld des Spielstands.
- Tests: keine Toleranz weiter, keine bekannte Bildabweichung neu. Entfallen ist nur der Test, der den Beutefehler festhielt; ersetzt. Ausgelassene Befehlszählungen betreffen nur Eingaben mit
  eingesetzter Division, mit Mindestzahl verglichener Fälle.

**Hinweise (Verhalten des Originals, kein Befund):** Nur mit negativem Bargeld, das im normalen Spiel nicht mehr entsteht, bleiben Raketenpreis und Edelsteinwert negativ; ein
Treffer gegen einen verschuldeten Gegner kostet den Sieger Geld. Die Summe stimmt auch dann.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe) auf dem Head, dotnet 10.0.402, `ENDE-MARKER rc=0`, Ergebnis grün:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2352 | 0 | 12 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 901 | 0 | 899 |
| Pflichtlauf ohne Daten (muss scheitern) | 901 | 1451 | 12 |

CI auf dem Head: `linux`, `tests (1)` bis `tests (4)` und `tests (ohne-daten)` grün.

Mutationen (je eine Änderung, `dotnet test --filter` auf die betroffenen Klassen). Die vier im PR als „nicht einzeln zurückgenommen“ genannten sind dabei (M04 bis M09):

| Mutation | rot |
|---|---:|
| M01 Kampfbeginn löscht nur das Wort | **0** (GB-1) |
| M02 Auszahlung mit Low-Wort / M03 Anteil mit 32-Bit-Produkt | 6 / 1 |
| M04 `150F:004C` ohne Vorzeichen / M05 Wochenplanung Low-Wort | 1 / 2 |
| M06 Teiler `0B9F` / M07 Teiler `141D:0029` mit 16 Bit | 2 / 3 |
| M08 Maßstab 16 Bit / M09 ohne breite Lesung / M10 Kurve ohne Untergrenze | 7 / 6 / 5 |
| M11 Endprüfung / M12 Raketenwunsch ohne Vorzeichen | 7 / 2 |
| M13 Raketen / M14 Öl im Vermögen als Low-Wort | 5 / 5 |
| M15 Landpreis / M16 Warengewicht / M17 Bedarf + Reserve mit 16 Bit | 3 / 1 / 1 |
| M18 Warenbudget / M21 Ladenvorrat mit 32-Bit-Produkt | 2 / 3 |
| M19 Handel ohne Minuszeichen / M20 Schrift 2 ohne Ersatzzeichen | 1 / 1 |
| M22 Schuldentext ein Zeichen zu lang | 15 |

**Akzeptierte `[APPROX]`:** A140 bis A156 (Klasse E, korrigierte Fehler des Originals im Auftrag des Nutzers, #541); A134 angepasst.

**Nicht ausgeführt / Annahmen:** Beträge über 500 Mio. je Spieler (außerhalb der Auslegung); ein echter Spielstand aus dem DOS-Original wurde nicht eigens geladen, nur die
vorhandenen Tests dazu; die 10 Partien ohne RefEmu belegen nur Umläufe, Erhaltung und Durchlauf. Das Zusammenspiel mit #540 (`nur-tasten`) ist nicht geprüft (Abschnitt 1).
