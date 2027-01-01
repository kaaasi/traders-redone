# Erstreview: Endloses Pendeln in Wettbewerb und Anbau (#555, #554)

Head `34a0f047efd8b810cd8c7c450c407c7861a72c6b`, Base `2e61a028342a1e2f8fc8f9c26b67cdbf70bd60de`. Reviewer: Claude (Opus 5.6), neue Sitzung ohne Anteil am PR.
Checkout geprüft (`git rev-parse HEAD` = Head, `git status --porcelain` leer), mit Originaldaten.

## 1. Merge-Empfehlung

**Ja**, für genau diesen Head. Die Ursache ist im Original belegt, auch mit dem echten Zustand aus #554. Wo das Original endet, läuft der Port genauso weiter wie vorher,
Durchgang für Durchgang. Kein Stillstand in 110 eigenen Partien mit vier Computern und 40 mit einem untätigen Menschen. Ein Befund P3: Eine notwendige Zeile der Behebung
ist durch keinen Test geschützt. Dazu ein Hinweis für die Spur `weitere-haenger` (#558).

## 2. Befunde

**WH-1 (P3) – Kein Test schützt das Vergessen nach einer Handlung.**
[`TargetLoop.cs`](https://github.com/kaaasi/traders-redone/blob/34a0f047efd8b810cd8c7c450c407c7861a72c6b/src/Traders.Core/Ai/TargetLoop.cs#L48-L52) (`Forget(p)`, sobald die
Figur handelt), [`TargetLoopTests.cs`](https://github.com/kaaasi/traders-redone/blob/34a0f047efd8b810cd8c7c450c407c7861a72c6b/tests/Traders.Tests/Ai/TargetLoopTests.cs)
(`Only_an_endless_walk_changes_and_it_ends`).

- Der Code ist richtig, nur der Schutz fehlt. Bepflanzt eine Figur ein Feld mit derselben Art wie vorher, ändert sich das Spielfeld nicht; dann muss das gemerkte Ziel hier gelöscht werden.
- Beleg: Aufruf `Forget(p)` in diesem Zweig entfernt → alle 8 neuen Testfälle bleiben grün. In meiner Probe mit erfundenen Feldern entstehen dadurch aber **neue** Stillstände:
  77 in rund 59.000 Anbauwochen ohne Ölverbrauch, alle auf Feldern, die im Original enden.
- Grund: Von den regulären Feldern spielt der Test nur rund 200 je Fall (`n % (fields / 200)`).
- Vorschlag: Stichprobe auf 5.000 erhöhen. Ausprobiert: Die Mutation wird rot („week 4020: the round does not end“), der unveränderte Head bleibt grün. Die drei Fälle brauchen dann zusammen
  rund 100 s (auf ausgelasteter Maschine). Ein einzelner gezielter Fall mit gleicher Art wäre billiger.

**H1 (Hinweis, kein Befund) – Die Behebung setzt voraus, dass nie zwei Läden links und rechts nebeneinander stehen.**

- Mit der heutigen Regel (`0609:074D`) stimmt das. Eigene Nachrechnung des Wegs `135D:04F5` zu einem festen Ziel, von jedem Startfeld zu jedem Ziel, vier Läden: auf 4 × 3, 4 × 4 und 5 × 4 alle erlaubten
  Anordnungen, auf 6 × 4, 8 × 6 und 9 × 6 zusammen rund 8.900 zufällige; kein Weg ohne Ende. Übereinander stehende Läden sind erlaubt und stören nicht.
- Stehen zwei Läden nebeneinander, gibt es in 69 bis 86 % der Anordnungen Wege ohne Ende. Erlaubt #558 das auf kleinen Feldern, kann eine Figur mit gehaltenem Ziel wieder pendeln. Dort prüfen.

Keine Befunde P0, P1 oder P2.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe), Ergebnis grün, `ENDE-MARKER rc=0`; CI auf dem Head: `linux` und alle Teiljobs grün.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 2387 | 0 | 12 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 909 | 0 | 910 |
| Pflichtlauf ohne Daten (muss scheitern) | 909 | 1478 | 12 |

dotnet 10.0.402. Alle eigenen Proben und Mutationen liefen in Kopien außerhalb des Repos.

**1. Ursache und der Fall aus #554**
- `135D:04F5` in der Disassemblierung gelesen: Reihenfolge runter, hoch, rechts, links, am Ziel, Ausweichen zur breiteren Hälfte; Ladenprüfung bei `0518` (Feld darunter) und `0545` (eigenes Feld). Stimmt mit
  Befund und Port überein.
- Echter Zustand: Partie mit Startwert 200 · 1234567h ohne Behebung bis zur zweiten Feldrunde in Woche 50 gespielt, das ganze Datensegment in den RefEmu gesetzt, dort die **unveränderte Feldschleife `0609:03E0` mit
  dem unveränderten `135D:000E`** laufen lassen (nur Zeichnen, Ton, Warten und Pausentaste ersetzt). Nach 3.000 Durchgängen kein Ende; die Figur ist nur auf (3, 3) und (4, 3), Ziele (3, 1) und (4, 5). Port ohne
  Behebung: alle 3.000 Durchgänge bytegleich.
- Mit Behebung endet dieselbe Runde nach 99 Durchgängen, erste Abweichung vom Original in Durchgang 55. Die Partie läuft danach bis zum regulären Ende (Test im PR, dazu Mutationen unten).
- Einschränkung: Der Zustand stammt aus dem Port, nicht aus einer im Original gespielten Partie.

**2. Vorher normale Abläufe bleiben gleich**
- **Original gegen Head, direkt:** 20.800 erfundene Spielfelder (Wettbewerb mit einem bis vier Siegern, Anbau, erste Woche, ein Viertel mit Ölverbrauch) als ganze Feldschleife im RefEmu und im Port. 20.799 enden
  im Original; bei allen ist das Datensegment samt Zufall nach **jedem** Durchgang gleich. Eines endet im Original nicht, im Port schon.
- **Mit gegen ohne Behebung, 60.000 weitere Felder:** Datensegment, Zufall, Ausgaben (Bild und Ton) und Rechenzeit je Durchgang gleich, wo der Ablauf ohne Behebung endet; 6 endeten nur mit Behebung.
  Längster regulärer Ablauf 924 Durchgänge, längster behobener 741.
- **Ganze Partien mit gegen ohne Behebung:** 110 mit vier Computern, dazu 6 mit Rechenzeit. Bei jedem Phasenwechsel Datensegment, Bildstichprobe, Bildnummer und Zahl der Tonbefehle verglichen: kein Unterschied.
- **Notbremse:** gibt es nicht, also auch keine Grenze zu begründen. Die Bedingung hängt nur vom Datensegment und von den besuchten Feldern ab, nicht von Bildrate oder Uhr. Den Beweis nachvollzogen: Die Wahl in den
  Modi 2, 3 und 5 liest nur Spielfeld, Läden, Standort und eigene Werte der Figur, die sich in der Runde nur durch eine Handlung ändern; gezogen wird dabei kein Zufall.
- Die Klasse hält Zustand außerhalb des Datensegments. Sitzungsprobe: zweimal dieselbe Partie mit behobenem Stillstand (Startwert 3130) in einer Sitzung; beide enden in Woche 22 mit gleich vielen Phasen, gleicher Zahl
  Tonbefehle und gleichem Schlussbild. Laden nicht eigens gespielt; gespeichert wird nur im Menü, und jede Feldrunde beginnt leer.

**3. Eigene Partienprobe** (andere Startwerte als im PR, 8 × 6, Ziele 10.000 bis 50.000, alle vier Stärken, Grenze 60.000 Bilder je Phase)

| Partien | Anzahl | Stillstand | längster Anbau | längster Wettbewerb | Ende in Woche |
|---|---:|---:|---:|---:|---|
| vier Computer, halb mit Roboterkampf, 56 ohne Ölverbrauch | 110 | 0 | 4.753 | 2.225 | 17 bis 82 |
| untätiger Mensch, ohne Roboterkampf | 20 | 0 | 4.934 | 2.084 | 16 bis 52 |
| untätiger Mensch, mit Roboterkampf | 20 | 0 | 4.732 | 1.991 | 18 bis 52 |

- „Untätig“: Platz 1 ist ab Woche 1 ein Mensch, der nur in Abständen von 40 bis 520 Bildern Feuer drückt. Drückt er gar nichts, wartet jede Phase auf ihn, wie im Original. Roboterladen und Aufstellung macht für ihn der
  Computer, und der Kampf wurde in jeder dieser 20 Partien nach 50.000 Bildern mit Esc beendet. Zum Kampf sagt diese Reihe also nichts; er gehört zu #557.
- **Kein Feld frei und weniger freie Felder als Sieger:** in der Probe mit 60.000 Feldern gezielt erzeugt (vier Sieger, null bis zwei freie Felder); alle enden. Ohne freies Feld geht die Figur zum Laden.
- **Zwei bis vier Computer mit demselben Ziel:** ebendort; nimmt einer das Feld, wählen die anderen neu.
- Nicht geprüft: ganze Partien auf anderen Feldgrößen als 8 × 6 (die erfundenen Felder reichen von 5 × 4 bis 9 × 6; 4 × 3 und 4 × 4 sind #556).

**4. Tests**
- Keine Toleranz gelockert, kein Test gestrichen oder geändert; der PR fügt nur zwei Testdateien hinzu. Der Differenztest gewinnt die Aktion aus dem RefEmu; die Suche nach endlosen Feldern hat ihre eigene Mindestzahl
  und scheitert sonst.
- Mutationen (Kopie, 8 Testfälle):

| Mutation | Ergebnis |
|---|---|
| `TargetLoop` nicht gerufen | rot (6) |
| Änderung des Spielfelds nicht beachtet | rot (2) |
| Menschen nicht beachtet | rot (1) |
| Ziel sofort gehalten, ohne Beweis | rot (3) |
| Ölverbrauch nicht beachtet | rot (1, nur über die ganze Partie) |
| nur die eigene Figur geprüft | rot (2) |
| nur im Wettbewerb, nicht im Anbau | rot (2) |
| nach einer Handlung nicht vergessen | **grün → WH-1** |
| kein Zurücksetzen zu Beginn der Feldrunde | grün; ohne Wirkung, weil jede Figur beim Ausscheiden schon vergessen wird |

**Akzeptiertes `[APPROX]`:** A175 (korrigierter Fehler des Originals, Nutzer 01.01.2027, #554). Marker, Restliste und Befund passen zum Code.

**Annahmen, nicht geprüft:** Häufigkeitsangaben des PR (1.144 Partien) habe ich nicht wiederholt.
