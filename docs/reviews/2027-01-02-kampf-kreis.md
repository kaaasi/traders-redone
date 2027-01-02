# Erstreview: Roboterkampf ohne Ende (#560, #559)

Head `5f3d67c002f12fe57552b4f9a99353d79d9f26f9`. Geprüft ist nur das Delta zu #558 (Base `1afe9740c1109b56dfcfb4cf595996145f4cd582`; #558 ist noch nicht gemergt, Merge-Basis mit `main` `ca8527cf`).
Reviewer: Claude (Opus 5.6), neue Sitzung ohne Anteil am PR. Checkout geprüft (`git rev-parse HEAD` = Head, `git status --porcelain` leer), mit Originaldaten.

## 1. Merge-Empfehlung

**Ja**, für genau diesen Head, nach #558. Der Beweis ist richtig: In 13.328 Eingriffen gab es keinen in einen Kampf, der von selbst endet, und keinen mit einem Menschen im Kampf. Alle anderen Kämpfe laufen
bytegleich weiter. Unvollständig ist die Behebung trotzdem: Ein einfacher Stillstand, auch mit nur einem Roboter, wird nicht erkannt (**KK-1, P2**). Das ist keine Verschlechterung gegenüber dem Original,
aber vor dem Merge zu beheben oder vom Nutzer zurückzustellen (`zusammenarbeit.md` §6 Nr. 5). Dazu KK-2 (P3).

## 2. Befunde

**KK-1 (P2) – Ein Kampf bleibt stehen, weil eine Ziehung ohne Wirkung als Entscheidung zählt.**
[`CombatAiMoves.cs`](https://github.com/kaaasi/traders-redone/blob/5f3d67c002f12fe57552b4f9a99353d79d9f26f9/src/Traders.Core/Ai/Combat/CombatAiMoves.cs#L853-L855) (`Step`, `150F:11E9`),
[`BattleCycle.cs`](https://github.com/kaaasi/traders-redone/blob/5f3d67c002f12fe57552b4f9a99353d79d9f26f9/src/Traders.Core/Robots/Combat/BattleCycle.cs#L81).

- **Ablauf:** Der Roboter will über eine Lücke im Plan, hat aber keine Brückenteile mehr (`377C` = 0). Er hält Feuer, lässt los, nichts geschieht, und alle 53 Durchläufe beginnt er von vorn. Dabei zieht `11E9`
  `random(4)` und manchmal `random(2)` für einen Umweg. Beide Nachbarrichtungen sind gesperrt, das Ergebnis ist also immer dasselbe. `Next` zählt die Ziehung trotzdem als Entscheidung, und der Beweis beginnt jedes Mal neu.
- **Nachstellen** (reguläre Partie, roter Test): `HostSession(robots: true)`, `ToMenu(1)`, `Keys(F6, F1, Enter)`; `DS:08FC`/`5330` = 6, `08FE`/`5332` = 3; `LandType` 0, `ComputerIq` 1, `OilConsumption` 1, `RobotBattle` 1,
  `GemTrading` 0, `Catastrophes` 0, `PiratePresence` 2; `Start(581783169, false, Enter)`, `Target` = 80.000, Regelwerte noch einmal. Das Datensegment im letzten Bild der Aufstellung von Woche 96 ist der Anfang. Dann
  `Battle.Run` mit Zufallsstand 1087404362 (ein Roboter übrig, `3488` = 02) bzw. 2654949861 (zwei, `3488` = 0A).
  Ergebnis: kein Ende in 400.000 Rückläufen, in beiden Fällen.
- **Wirklich endlos:** Ab Rücklauf 60.000 je sechs Zufallsfolgen zu 1.000.000 Durchläufen: rund 22.600 Ziehungen je Folge, kein Ort, kein Teil, kein Schuss ändert sich. Im RefEmu ab demselben Zustand 3.000 Durchläufe
  (`06E4`, `000E`, `00F1`) bytegleich mit dem Port; auch dort steht der Roboter.
- **Häufigkeit:** In 540.528 einzeln nachgespielten Kämpfen aus echten Partien 28 erkannte und 3 nicht erkannte Stillstände, alle 3 aus diesem einen Anfang. Von dort bleiben 130 von 1.500 Kämpfen stehen, erkannt wird keiner.
  In meinen ganzen Partien kam der Fall nicht vor.
- **Nicht #563:** Dort ändert der Zufallswert den Weg. Hier ist er wirkungslos, der Beweis ist also möglich. Die Aussagen „gilt … für jede Ursache“ und „Nicht erfasst (#563): 1 Fall in rund 3 Millionen“ im Befund
  `0EDE_0009_kampf.md` stimmen deshalb nicht. Sind noch zwei Roboter unterwegs, hilft auch K nicht, nur Esc.
- **Vorschlag, ausprobiert:** In `Step` beide Ziehungen mit `NextUndecided`, dazu `Decide()`, sobald eine der beiden Nachbarrichtungen offen ist (im Feld und Plan ≠ 0), unabhängig vom gezogenen Wert. Danach werden alle 130
  erkannt, die anderen 1.370 bleiben gleich, kein falscher Eingriff; der Test oben, `BattleCycleTests`, `RepeatingBattleSessionTests`, `EndlessBattleSessionTests` und alle `CombatAi…`-Tests sind grün (64).

**KK-2 (P3) – Mit drei oder vier Robotern in getrennten Kreisen dauert der Beweis zu lange.**
[`BattleForecast.cs`](https://github.com/kaaasi/traders-redone/blob/5f3d67c002f12fe57552b4f9a99353d79d9f26f9/src/Traders.Core/Robots/Combat/BattleForecast.cs#L19).

- Drei Kreise mit 379, 217 und 166 Durchläufen haben eine gemeinsame Runde von rund 13,7 Millionen. Mit 256 Durchläufen Vorsprung je Durchlauf dauert schon eine davon rund 25 Minuten, der Beweis bis zum Dreifachen.
- Beleg: 47 von 105.682 Kämpfen auf **künstlich veränderten** Spielfeldern (bis zu 40 zusätzliche Hindernisse, andere Teile und Munition) liefen nach 400.000 Rückläufen noch. In 43 davon kreisen mindestens drei Roboter, und
  kein Zufallswert entscheidet. Auf Feldern aus echten Partien kam das nicht vor.
- Kein Handlungsbedarf vor dem Merge. Es gehört als Restlücke in den Befund.

Keine Befunde P0 oder P1.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe) auf dem Head: Ergebnis grün, `ENDE-MARKER rc=0`, dotnet 10.0.402. CI auf dem Head: `linux` und alle Teiljobs grün.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 2440 | 0 | 12 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 942 | 0 | 928 |
| Pflichtlauf ohne Daten (muss scheitern) | 942 | 1498 | 12 |

Eigene Proben und Mutationen liefen in Kopien außerhalb des Repos, zum Teil auf `f97aaa8` bzw. `588098d`. Der Kampfcode (`Robots/`, `Ai/Combat/`, `OriginalRandom.cs`) ist dort bytegleich mit dem Head.

**1. Beweis: fehlt ein Feld?** Nein.
- Ausnahmen von `BattleCycle` einzeln gegen alle Lesestellen in `Traders.Core` geprüft: `3D1A` wird nur modulo 6 (`16D2`, `0FA1`) und modulo 50 (`06E4`) gelesen, `157A` und `33E4` nur für das Bild, `3D47` nur für Menschen und die
  Pause. Die Bereiche überdecken keine Nachbarfelder (`33DC`, `3424`, `3D42`, `3DC7`). Außerhalb des Datensegments gibt es nur die obere Hälfte der Geldbeute; sie ändert sich nur durch Treffer, und kein Zug liest sie.
- Ein Schuss, der im selben Durchlauf beginnt und endet, entgeht `Quiet`, aber nicht dem Vergleich (Munition). `18F1` prüft immer alle vier Spieler; ob es ein Ziel findet, hängt nicht vom Anfang ab.
- **Gegenprobe:** Nach jedem der 13.328 Eingriffe in Einzelkämpfen ohne Absicherung weitergespielt, 400.000 Durchläufe mit dem echten und zweimal 60.000 mit anderem Zufall. Keiner endete, kein Zufallswert entschied, keine Beute kam dazu.

**2. Mensch, Ergebnis wie mit K, `--original-kampf`**
- 3.763 Kämpfe mit ein bis drei Menschen (keine, zufällige oder gehaltene Tasten): 162 Eingriffe, keiner mit einem Menschen im Kampf oder im Feld; die 3.601 anderen sind mit und ohne Absicherung bytegleich.
- 150 beendete Kämpfe gegen Esc im selben Durchlauf: ganzes Datensegment, Zufall, Ausgaben, Zahl der Rückläufe und Rechenzeit gleich. Die Schleife wird an derselben Stelle verlassen, der Rest (`1C2D`, `06CE`) ist derselbe Code.
- `--original-kampf` schaltet nur Hinweis und K ab; die Begründung im Befund trägt.
- Zur Kenntnis: Ein Mensch, der den Kampf verlassen hat, kann nach einem Eingriff nicht mehr zurückkommen. Das ist so beschrieben und gewollt.

**3. Gleichheit bei normalem Ende, Zusammenspiel mit #557**
- 540.497 Kämpfe aus echten Anfängen und 92.335 auf veränderten Feldern mit gegen ohne Absicherung: Datensegment, Zufallsstand, Zahl der Ziehungen und Rückläufe gleich; bei rund einem Viertel zusätzlich alle Ausgaben (Bild und
  Ton) und die Rechenzeit. Kein Unterschied.
- `LostThreat` läuft in der Kopie mit, der Beweis gilt also für den behobenen Ablauf. Die Tests zu #557 sind grün.
- Differenztests zu `150F:0844`/`0AB4` gelesen: Der Anfangszustand kommt aus dem Port, der Vergleichswert je Durchlauf aus dem RefEmu. Die Zahl der Durchläufe ist fest, es gibt also kein endloses Warten.

**4. Eigene Partienprobe** (vier Computer, mit Roboterkampf, andere Startwerte, Felder 4 × 3 bis 9 × 6, Ziele 20.000 bis 80.000, alle Stärken und Regeln gemischt)

| Partien | Anzahl | Kämpfe | Eingriffe | Stillstand im Kampf |
|---|---:|---:|---:|---:|
| Stand `f97aaa8` (noch ohne #555) | 420 | 26.317 | 1 | 0 |
| Stand `588098d` | 320 | 20.022 | 0 | 0 |

- Eine Partie der ersten Reihe blieb im Anbau ohne Ölverbrauch stehen (#554); mit #555 läuft sie bis zum Ende in Woche 36.
- Einzelkämpfe aus diesen Anfängen: 540.528, dazu 105.682 auf veränderten Feldern; Ergebnis siehe KK-1 und KK-2.

**5. Tests**
- Keine Toleranz gelockert, kein Test gestrichen; das Delta fügt zwei Testdateien und einen Test hinzu. Die Erwartungen kommen aus dem RefEmu oder aus dem Weiterspielen ohne Absicherung, nicht aus festgehaltenen Werten des Ports.
- Mutationen (Kopie, 29 Testfälle aus `BattleCycleTests` und `RepeatingBattleSessionTests`):

| Mutation | Ergebnis |
|---|---|
| Richtung nicht verglichen | rot (1) |
| Mensch im Kampf erlaubt / Taste „runter“ nicht beachtet | rot (3) / rot (1) |
| Uhr der Zielsuche ignoriert / nur im letzten Zustand geprüft | rot (2) / rot (2) |
| Minenuhren ignoriert | rot (3) |
| Ende, bevor die übrigen zu Hause sind | rot (2) |
| Entscheidungen im Beweis ignoriert / gefundenes Ziel zählt nicht | rot (1) / rot (1) |
| Schuss gilt als ruhig / Funken zählen als Entscheidung | rot (2) / rot |
| Vorausschau nicht gerufen | rot (11) |
| Tasten in der Kopie nicht gelöscht | hängt (Abbruch nach 15 min) |
| Kopie läuft nach einem entscheidenden Zufallswert weiter | grün; ohne falsche Wirkung, weil sie denselben Zufallsstand hat |

**Akzeptiertes `[APPROX]`:** A190 (korrigierter Fehler des Originals, Nutzer 01.01.2027, #559).

**Nicht geprüft:** #563 selbst und die Häufigkeitsangaben des PR; ganze Partien mit Menschen.
