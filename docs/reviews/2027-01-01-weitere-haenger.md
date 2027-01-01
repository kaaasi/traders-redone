# Erstreview: Weitere Hänger (#558, Issues #556 und #557)

Head `2c41c5ec4cadb66f678fb0eab679cf717152d295`, Base `2e61a028342a1e2f8fc8f9c26b67cdbf70bd60de`. Reviewer: Claude (Opus 5.6), neue Sitzung ohne Anteil am PR.
Checkout geprüft (`git rev-parse HEAD` = Head, `git status --porcelain` leer), mit Originaldaten.

## 1. Merge-Empfehlung

**Ja**, für genau diesen Head. Beide Hänger sind behoben. In 400 eigenen ganzen Partien und rund 51.000 eigenen Kämpfen ändert sich nur, was vorher an einem der beiden Fehler
hing oder wo ein zulässiger Ladenplatz fehlte. Ein Befund P3 (Testlücke, der Code ist richtig). In einer der 400 Partien blieb der Kampf stehen; das ist der schon gemeldete,
andere Fehler #559, der auf der Base genauso auftritt.

## 2. Befunde

**WEH-1 (P3) – Der Schutz für Menschen und die Prüfung auf laufende Ereignisse haben keinen wirksamen Test.**
[`EndlessBattleSessionTests.cs` Zeile 235](https://github.com/kaaasi/traders-redone/blob/2c41c5ec4cadb66f678fb0eab679cf717152d295/tests/Traders.Tests/App/EndlessBattleSessionTests.cs#L235),
[`LostThreat.cs` Zeilen 50 und 64](https://github.com/kaaasi/traders-redone/blob/2c41c5ec4cadb66f678fb0eab679cf717152d295/src/Traders.Core/Ai/Combat/LostThreat.cs#L50).

- Zwei Mutationen bleiben grün (`dotnet test … --filter FullyQualifiedName~EndlessBattleSessionTests`, 4 von 4 bestanden):
  - in `Last` die Bedingung `d.U8(L.IsComputer + p) == 1` entfernt (die Behebung dürfte dann auch den Roboter eines Menschen anfassen);
  - in `StandsForEver` die Prüfungen von `BattleFlags`, `RocketsInFlight` und `FieldAnimFrames` entfernt.
- Grund beim Menschen: `A_human_last_robot_is_left_alone` macht den letzten Roboter zu dem eines Menschen, lässt aber die Roboter der anderen Computer kampfbereit. Dann ist
  das Ergebnis schon wegen `ComesBack` leer, nicht wegen des Menschen.
- Abhilfe, in einer Kopie geprüft (auf dem Head grün, mit der jeweiligen Mutation rot):
  - ab `Stand()` erst `DS:RobotFights` der Spieler 0, 2 und 3 auf 0 setzen (Ergebnis `Last`), dann `IsComputer + Last` auf 0 (Ergebnis leer);
  - ab `Stand()` je einmal `BattleFlags` = 1, `RocketsInFlight` = 1, `FieldAnimFrames` = 1 (Ergebnis jeweils leer).
- Wirkung im Spiel: keine, der Code prüft alles richtig. Kein Grund, den Merge aufzuhalten.

Keine Befunde P0, P1 oder P2.

**Bestätigt, nicht aus diesem PR: #559** (Roboter läuft an einem Hindernis im Kreis). 1 von 265 eigenen Partien mit Roboterkampf und 2 von 51.240 Kämpfen. In der Partie
(Probe 150) läuft der Roboter zwischen (17, 6) und (17, 7) mit Ziel (17, 11); die Zeile der Partie ist auf der Base gleich.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe): Ergebnis grün, `ENDE-MARKER rc=0`. CI auf dem Head: `linux`, `tests (1)` bis `tests (4)` und `tests (ohne-daten)` grün.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 2396 | 0 | 12 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 914 | 0 | 913 |
| Pflichtlauf ohne Daten (muss scheitern) | 914 | 1482 | 12 |

dotnet 10.0.402.

Alle eigenen Proben und Mutationen liefen in Kopien außerhalb des geprüften Checkouts.

**1. #556, Laden ohne zulässigen Platz**
- Bedingung gelesen und mutiert: `CanPlaceHq` lässt ein anderes Feld nur zu, wenn `AnyAllowed` auf dem ganzen Feld nichts findet, für Computer und Menschen an derselben Stelle.
- Original gelesen: `0609:074D` (Güte 3, frei, links und rechts kein Laden), `0609:069F`, `135D:04F5`. Die Güte 3 unter dem Laden setzt auch `111D:0315`–`0326` im Zweig `0264`.
- Vollständige Wegprobe für die Frage der Leitstelle zu #555: alle Anordnungen von bis zu vier Läden auf 4 × 3, 4 × 4, 4 × 5, 5 × 3 und 5 × 4, jeder Start, jedes feste
  Ziel, zusammen 6.152.213 Wege. Mit `StraightOn` kommt die Figur **immer** an. Mit der Sperre des Originals blieben 133.082 Wege mit benachbarten Läden stehen. Ein festes Ziel
  wie in #555 (`TargetLoop`) erreicht die Figur also auch mit benachbarten Läden, wenn `StraightOn` danach läuft (Reihenfolge wie im PR beschrieben).
- Ernte, Wettbewerb, Bilanz, Partie-Ende: 14 der 15 auf der Base hängenden Partien sind reine Computerpartien und laufen jetzt bis zum Ende, die 15. (mit zwei Menschen) bis zur Grenze der Probe (Woche 12).
- Bild angesehen (4 × 3, Läden auf (1, 1) und (2, 1) nebeneinander, Wochen 0 und 1): alle vier Läden richtig gezeichnet.
- Spielstand laden: nur mit dem Test des PR geprüft (`SmallFieldSessionTests`, Startwert 4824), grün.

**2. #557, letzter Computerroboter**
- Original gelesen: `150F:0CB8`–`0CE3` verzweigt nach `0C0B` und kehrt zurück, bevor der Modus der Bedrohung geprüft wird; `0EDE:0B0F`–`0B27` bricht den Raketenschuss ohne Ziel ab, ohne Vorrat
  zu verbrauchen. Die Ursache ist damit belegt. `1AAC` sucht mit Reichweite 1.000; stehen zwei Roboter im Feld, findet die Rakete also immer ein Ziel. Auf „nur noch einer“ zu prüfen reicht.
- Die Regel hat keine Zeitgrenze und hängt weder an Bildrate noch Uhr, nur am Datensegment. Das ist besser als die im Auftrag genannte Grenze: In der eigenen Probe dauerte ein normal endender Kampf bis zu 25.451 Durchläufe.
- Eigene Kampfprobe: 51.240 Kämpfe aus 30 neuen Partien, jeder mit neuem Zufall, ein Viertel mit veränderten Stärken und Raketen, einmal nur mit den Regeln des Originals und einmal mit der Behebung:

  | Ergebnis mit den Regeln des Originals | Kämpfe | mit der Behebung |
  |---|---:|---|
  | endet | 51.234 | gleich in Zahl der Durchläufe, Zufall und Datensegment |
  | Stillstand gemeldet, auch nach 25.000 weiteren Durchläufen kein Ende | 4 | endet (insgesamt höchstens 6.729 Durchläufe) |
  | endlos, nicht gemeldet | 2 | unverändert endlos, #559 |

- Der RefEmu-Vergleich im Test (3.000 Durchläufe) nimmt die Erwartung aus dem Original. Den im PR genannten Lauf über 60.004 Rückläufe habe ich nicht wiederholt.

**3. und 4. Gleichheit und Partienprobe**
- 400 ganze Partien mit eigenen Startwerten, dieselben auf Base und Head: 72 auf 4 × 3, 73 auf 4 × 4, 139 auf 8 × 6, der Rest auf allen übrigen Größen; 265 mit Roboterkampf, 131 ohne Ölverbrauch, 40 mit
  Rechenzeitmodell, 100 mit ein oder zwei Menschen (bis Woche 12, mit Tasten in Anbau, Handel, Kampf und Wettbewerb; Roboterkauf und Aufstellung übernahm der Computer).
- Verglichen alle 64 Bilder Datensegment, Zufall und Zahl der Tonbefehle, alle 1.024 Bilder das Bild, dazu Bilderzahl und längste Phasen.

  | | Base | Head |
  |---|---:|---:|
  | bis zum Ende bzw. bis Woche 12 | 384 | 399 |
  | Anbau in Woche 0 endlos (#556) | 15 | 0 |
  | Roboterkampf endlos (#559) | 1 | 1 |

- 384 Partien sind auf beiden Ständen gleich. Die 16 anderen sind die 15 hängenden und Partie 240: 4 × 3 mit zwei Menschen, in der ein Mensch auf der Base sein Öl
  verlief und ohne Laden blieb; jetzt baut er auf einem freien Feld. Das ist die gewollte Regel.
- Längste Phasen auf dem Head, die enden: Anbau 3.920, Wettbewerb 2.355, Roboterkampf 65.069 Bilder.

**5. Tests**
- Im Diff nur neue Testdateien; keine Toleranz gelockert, kein Test gestrichen, die vorhandenen Differenztests unverändert.
- 18 Mutationen: 16 rot (Laden immer überall, kein Ersatzziel, Ersatzziel immer, ohne `StraightOn`, Läden sperren immer, kein Ende ohne freies Feld, Boden bleibt; `LostThreat` ohne Wirkung, ohne Minen,
  Rückkehr, `18A0`, Schaden, Schuss und Minenziel, Stärke, Raketenvorrat, Aufträge), 2 grün (WEH-1).

**Zusatz: neuer Stand mit #555.** Während der Prüfung kam `bef95669` auf den Branch (`main` mit #555 geholt, Konflikt in `PlantingHost.ComputerTurn` gelöst, ein neuer Test).
**Die Empfehlung oben gilt nur für `2c41c5e`.** Auf `bef95669` habe ich nur das Zusammenspiel geprüft, nicht `tools/pruefen.sh`:
- 300 Partien auf 4 × 3 und 4 × 4, zur Hälfte ohne Ölverbrauch, 75 davon mit Menschen: kein Stillstand.
- 48.000 erste Wochen auf 4 × 3, 4 × 4 und 5 × 3 (Zahl der Startwerte im vorhandenen Test auf 1.000 erhöht): alle enden; wo kein Platz fehlt, gleich dem Original. In 1.990 fehlte ein Platz.
- `HqAnywhereTests` mit dem neuen Test für benachbarte Läden (Anbau und Wettbewerb) und `TargetLoopTests`: grün.
- Das Delta im Spielcode besteht nur aus #555 und der Aufrufreihenfolge `ChooseTarget`, `Chosen`, `StraightOn`.

**Akzeptierte `[APPROX]`:** A185 und A186 (Klasse E, Entscheidung des Nutzers vom 01.01.2027). Dazu gehören zwei im PR genannte Folgen:
- Ein Mensch ohne Laden auf einem ganz vollen Feld ist sofort fertig. Bauen könnte er dort ohnehin nicht.
- Hat ein Mensch den Kampf verlassen, wartet der letzte Computerroboter nicht mehr auf seine Rückkehr. Ein solcher Kampf kann deshalb anders verlaufen als im Original, wenn der Mensch zurückkommt.

**Nicht geprüft:** ein ganzer Lauf mit Menschen bis zum Partie-Ende, Roboterkampf und volle Prüfung auf `bef95669`, Windows.
