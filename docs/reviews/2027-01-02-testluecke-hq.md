# Erstreview: Testlücke Hauptquartiere nebeneinander (PR #568, Issue #566)

- **Reviewer:** Claude Opus 5.6, eigene Sitzung ohne Mitarbeit am PR
- **Base:** `d148cf4e3314d9e452807e486d19fb2f52d6c141` · **Head:** `fa7ebc63095fbdb73a768a22cab631d8c09ba69f`
- **Umfang:** klein, nur ein neuer Test; laut Auftrag `tools/pruefen.sh --schnell` statt aller drei Läufe

## 1. Merge-Empfehlung

**Ja**, für genau diesen Head. Der neue Test ist auf dem Head grün und wird durch die vertauschte Reihenfolge von `Chosen` und `StraightOn`
rot, und zwar aus dem Grund, den WEH-2 beschreibt. Der PR ändert nur
[`HqAnywhereTests.cs`](https://github.com/kaaasi/traders-redone/blob/fa7ebc63095fbdb73a768a22cab631d8c09ba69f/tests/Traders.Tests/Field/HqAnywhereTests.cs#L340)
(31 Zeilen neu, keine gestrichen): kein Spielcode, keine gelockerte oder entfernte Prüfung.

Vor dem Merge muss die CI (Job `linux`) auf diesem Head noch grün werden. Beim Schreiben dieses Berichts lief sie.

## 2. Befunde

Keine (P0 bis P3). WEH-2 ist behoben.

## 3. Ausgeführte Prüfungen

Checkout: `git rev-parse HEAD` = Head, `git status --porcelain` leer. Mutationen in einem getrennten Worktree, danach verworfen.

**Betroffene Testklassen** (`HqAnywhereTests`, `TargetLoopTests`, `EndlessContestSessionTests`, `SmallFieldSessionTests`, 27 Testfälle):

| Stand | Ergebnis |
|---|---|
| Head | 27 grün |
| `Chosen` und `StraightOn` vertauscht | 26 grün, 1 rot: nur der neue Test, „the round does not end“ |

**Mutationen in `PlantingHost.ComputerTurn`, nur der neue Test**
(`dotnet test tests/Traders.Tests --filter FullyQualifiedName~Held_target_goes_straight`):

| Mutation | Ergebnis |
|---|---|
| `Chosen` und `StraightOn` vertauscht | rot, „the round does not end“ |
| ohne `StraightOn` | rot, „the round does not end“ |
| ohne `Chosen` | rot, „the round does not end“ |
| ohne `ChooseTarget` | grün; erwartet, weil im Test alle Spieler schon einen Laden haben |

**Grund der roten Mutation**, mit einer Ausgabe je Computerzug am Ende von `ComputerTurn` nachgewiesen (Figur von Spieler 2):

- Head: 7 Züge. Ab dem vierten ist das Ziel (1,0) gehalten. Auf dem Laden (2,1) ändert `StraightOn` die Aktion von „links“ in „hoch“. Die Figur
  geht über (2,0) nach (1,0) und handelt dort.
- Vertauscht: Die ersten vier Züge sind gleich. Auf (2,1) bleibt es bei „links“, auf (1,1) folgt „rechts“, und die Figur pendelt zwischen
  den beiden Läden nebeneinander. Nach 334 Zügen greift die Grenze von 6.000 Durchgängen.

Die zusätzlichen Prüfungen nach dem Ende der Runde (ein Feld mehr für Spieler 2, Feldzähler stimmen) passen zu diesem Ablauf. Der Test
braucht keine Originaldaten und ist zu Recht ein `[Fact]`.

**`tools/pruefen.sh --schnell`** auf dem Head, `ENDE-MARKER rc=0`, dotnet 10.0.402:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2445 | 0 | 12 |

**Akzeptierte `[APPROX]`:** keine neuen.

**Nicht ausgeführt:** Lauf ohne Originaldaten und Pflichtlauf lokal (in der CI ist `tests (ohne-daten)` auf diesem Head grün), Windows.
