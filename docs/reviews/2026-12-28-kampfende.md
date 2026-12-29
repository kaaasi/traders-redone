# Erstreview: Kampf mit K beenden, wenn nur noch ein Roboter unterwegs ist (PR #520, Issue #517)

- **PR:** [#520](https://github.com/kaaasi/traders-redone/pull/520), `paket/kampfende`
- **Base:** `e38f058f00c701c6718353df047e36e43a5dc093` · **Head:** `f9eb50563966c20cb25bfd7bbc0c5f1c66bd8cd7` (Checkout nachgewiesen, Arbeitsbaum sauber)
- **Reviewer:** Claude (Opus 5.6), eigene Sitzung ohne Implementierungskontext, 28.12.2026

## 1. Merge-Empfehlung

**Ja** für genau diesen Head; gemergt wird erst nach dem Spieltest des Nutzers (F5). K beendet den Kampf an derselben Stelle der Schleife wie Esc im
RefEmu, mit gleicher Beute, gleichem Geld, Vorrat und Zufall. Ohne Druck und mit `--original-kampf` ist der Kampf in den Proben bitgleich zur Base. Die
Abnahmepunkte 1 bis 7 sind belegt.

## 2. Befunde

Keine (P0 bis P3).

**Erwartet offen, bestätigt:** Der Spieltest des Nutzers unter Windows steht aus (F5).

**Hinweis für den Spieltest, kein Befund:** Bei `--scale 1` verdeckt der Hinweis die unteren 15 von 200 Bildzeilen und damit einen Teil der beiden unteren
Startfelder. Bei der Vorgabe `--scale 3` ist er im Verhältnis kleiner und liegt zwischen ihnen. Die Übergabe nennt das Verdecken bereits.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh`, alle drei Läufe auf dem Head, Ergebnis grün (`ENDE-MARKER rc=0`, dotnet 10.0.402):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2244 | 0 | 12 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 883 | 0 | 879 |
| Pflichtlauf ohne Daten (muss scheitern) | 883 | 1361 | 12 |

CI auf dem Head: `linux`, `tests (1)`–`(4)`, `tests (ohne-daten)` und der Paketbau für Windows und Linux grün.

Eigene Proben liefen als temporäre Tests in Kopien von Head und Base und sind nicht eingecheckt.

**(1) K gegen Esc im RefEmu**

- Der Vergleich in `BattleFrameHarness` läuft Bild für Bild bis `1C68:0069`, also bis zum Ende von Aufruf 18. Verglichen werden Datensegment, `10D2`, Zahl der
  Ziehungen und Bild. Ausgenommen ist gegenüber den bisherigen Fällen nur die Tastentabelle, und nur bei `EndKey` > 0; für die übrigen Fälle ist nichts gelockert.
- Die Erwartungswerte für Geld und Vorrat kommen aus dem Datensegment des RefEmu, nicht aus dem Port.
- Zehn weitere Fälle nach demselben Verfahren, alle gleich, jeweils mit gutgeschriebener Beute:

| Probe | Druck auf K in Bild | Ergebnis |
|---|---|---|
| Roboter fährt und dreht (27 bis 45 Ziehungen) | 150, 151, 163, 208 | gleich |
| Feuertaste ab Bild 150 gehalten (ob ein Schuss flog, nicht geprüft) | 150, 151, 152, 153 | gleich |
| Druck während der Pause (P) | 210, 211 | gleich, Ende erst nach der Pause |

- Die Beute ist hier wie im PR als Orakelzustand auf beiden Seiten gesetzt, nicht erspielt.
- Fundstelle `T.EXE` `0EDE:0009`: Die Schleife prüft `3488`, `37C7` und `2C3E` (`00B4`–`00C7`), dann `3D48` (`004A`) einmal je Durchlauf. Esc springt zum
  Schlussbild (`00C9`), danach folgt je Spieler `1C2D`. Das deckt sich mit dem Nachtrag in `docs/routines/0EDE_0009_kampf.md`.

**(2) Bedingung, Tastenflanke, Reste, Sitzung**

- Die Bedingung in `EndBattleKey.OnlyOneLeft` entspricht der Festlegung im Plan. K zählt nur als neuer Druck, während der Hinweis steht.
- Reste: `3488` behält sein Bit bis zum nächsten Kampf. Der Kauf setzt aber `43B2` jedes Spielers auf `0Bh` (`1C68:02D1`), die Aufstellung ändert es
  weiter, und `0388` setzt `0Fh`. Der Wert `10h` des vorigen Kampfs kann den nächsten also nicht erreichen.
- Sitzungsprobe des PR gelesen: zwei gleiche Partien mit je zwei durch K beendeten Kämpfen, Menü, Laden, Vergleich mit einer frischen Sitzung. K wird auch im Kopf
  jedes Kampfs gedrückt.
- Kein Esc nach dem Kampf: `LoopEnded` löscht den Druck bei der Anforderung des Schlussbilds. Der Test prüft `3D48` = 0 bis in den Handel.
- `Makes` (`115D`) zählt vor dem zusätzlichen Esc, wie im Plan festgelegt.

**(3) Ohne Druck und mit `--original-kampf` gegen die Base**

`git diff e38f058 f9eb505 -- src/Traders.Core src/Traders.Presentation` ist leer. Je Lauf 5000 Anzeigebilder mit Rechenzeit, ab dem Kampf bis in Aufruf 23, mit zwei
Menschen und Zufallstasten. Verglichen wurden je Bild Datensegment, Bild, Rücklaufzähler und OPL-Schreibzugriffe:

| Head | Tasten | Startwerte | Ergebnis |
|---|---|---|---|
| Vorgabe | ohne K | 1, 2, 3 | gleich der Base |
| `--original-kampf` | ohne K | 1, 2, 3 | gleich der Base |
| `--original-kampf` | mit K | 1, 2, 3 | gleich der Base |

Bei den Startwerten 2 und 3 ohne K und 1 und 3 mit K war zeitweise nur noch ein Roboter im Feld; in den anderen beiden Läufen kam diese Lage nicht vor.

**Mutationen** (15, je Lauf `EndBattleKeyTests` und `K_ends_the_battle_where_Esc_ends_it_in_the_original`): 14 rot.

- Bedingung: `43B2`, `2EA8`, `37C7` oder `2C3E` weggelassen.
- Tasten: Esc nur ein Bild; gehaltene Taste zählt; Druck ohne Hinweis zählt; Esc vor `Makes`.
- Ende und Reste: `LoopEnded` ohne Wirkung oder nicht angeschlossen; kein Rücksetzen nach dem Kampf; `_left` weggelassen; „im Kampf“ immer wahr.
- Schalter ohne Wirkung.
- Grün blieb nur `See` erst im Rücklauf statt je Anzeigebild. Eine Probe über 400 Anzeigebilder mit stehendem Hinweis fand kein Bild ohne Rücklauf; in dieser
  Lage ist die Mutation wirkungsgleich. Kein Befund.

**Hinweis im Bild:** aus `Draw` und `Place` mit einem Kampfbild für 320 × 200 und 960 × 600 zusammengesetzt und angesehen: ganz lesbar.

**Akzeptierte `[APPROX]`:** A129 (Klasse E, Entscheidung des Nutzers).

**Nicht geprüft:** Windows, das echte Programmfenster und eine von Hand gespielte Partie. Die F12-Prüfung habe ich nur als Test des PR ausgeführt und gelesen.
