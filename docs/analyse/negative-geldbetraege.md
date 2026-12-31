# Negative Geldbeträge (#537)

Auftrag des Nutzers vom 31.12.2026: Negative Geldbeträge dürfen das Spiel nicht zum Absturz bringen. Geprüft sind alle Stellen im Kern und in
`Traders.Presentation`, die mit Bargeld (`DS:3CD2`), Vermögen (`DS:2F06`, `DS:411C`) oder daraus abgeleiteten Werten rechnen.

## 1. Stellen, an denen das Original abbricht

Alle vier teilen durch 0 (LDIV `0000:4F89`, Abbruch bei `0000:5027`). Der Port rechnet dort weiter, für alle anderen Werte bleibt er
bitgleich. Marker `[APPROX]` „korrigierter Fehler des Originals, Nutzer 31.12.2026 (#537)“. `LongMath` und `Int16Math` sind unverändert und
werfen bei Teiler 0 weiterhin.

| Stelle | Teiler 0 bei | Ergebnis im Port | Begründung |
|---|---|---|---|
| `1777:02DC` Ölpreis | Ladenvorrat −80 … −83 | 1 | niedrigster Preis, wie bei den Nachbarwerten −76 … −79 |
| `0B9F:06A0` Mindestpreise | kleinstes Bargeld −7457 … −7400 | keine Anhebung | wie bei jeder kleineren Schuld |
| `141D:0029` Budget | Bargeld −2532 … −2450 | 0 | wer Schulden hat, hat nichts zu bieten |
| `0825:02D7` Maßstab (Abbruch erst in `0825:0560`) | Vermögen des Ersten −239 … −120 | 1 | kleinster Maßstab, wie bei −119 … 119 |

Dieselben Teiler ergeben sich nach einem 16-Bit-Umlauf noch einmal bei etwa −3,8 Mio. (`06A0`) und −5,4 Mio. (`0029`); auch das ist abgedeckt.
Die Rechenzeit zählt die ausgelassene Division nicht (`WarePrices.RaiseToMinimumCost`, `TradeAi.Budgets`).

## 2. Geprüft und unauffällig

- **Teiler aus Konstanten oder ohne Bezug zum Geld:** Raketen-, Lotto- und Landpreis, Edelsteinkurs `08CF:11D7`, Vermögen `0825:0813`,
  Warenbudget `141D:008C` (Summe 0 behandelt schon das Original), Geldereignis `17CB:001E`, Bonus `1B03` (10 − Rang ≥ 7), Einkauf `08CF:05F1`
  (10·Öl + 200), `0AF0`, `0DEF`, Beute `0EDE:141A`, HQ-Zins `0609:07D6`.
- **Abgeleitete Teiler:** Preisgrenze `11A3:104B` teilt durch Preis · Wochen; die Preise bleiben auch bei Schulden zwischen 3 und 300. Das
  Roboterbudget `1C68:01A8` ist mindestens 500.
- **Schleifen:** Gebote `141D:05A3` enden über Bedarf und Reserve, die je Durchgang um 10 sinken; der Stufenwechsel `0CCA` nach Stufe 3; Handel
  und Einkauf über ihren Countdown.
- **Feldzugriffe:** Kein Index wird aus einem Geldbetrag gebildet. Linien der Bilanz weit außerhalb des Bildes zeichnet der Port wie das Original.

Zwei Folgen von Schulden sind Verhalten des Originals und bleiben:

- Die Endprüfung `20B3:0005` vergleicht das Vermögen ohne Vorzeichen. Ein negatives **Vermögen** beendet die Partie sofort, als wäre das Ziel erreicht.
- Zahlen werden ohne Vorzeichen ausgegeben und auf fünf Stellen gekürzt: −1 erscheint als `$42949`.

## 3. Kann ein Spieler ins Minus geraten?

Alle Abzüge vom Bargeld:

| Abzug | Bedingung | ins Minus? |
|---|---|---|
| Handel `0C29:03B2` | `0B9F:0321` drückt je Bild jeden Käufer nach unten, dessen Bargeld unter dem Preis seiner Position liegt; steigen nur, wenn Bargeld > Preis; gebucht wird erst nach drei Bildern ohne Änderung der Positionen | nein |
| Öl `08CF:04BA`, Rakete `09F1`, Lotto `0E53` | Bargeld ≥ Preis, im selben Schritt geprüft | nein |
| Edelstein verkaufen `08CF:069F` | Wert negativ nur, wenn die Summe des Bargelds aller schon negativ ist | nein |
| Geldverlust `17CB:001E` | höchstens die Hälfte des Bargelds | nein |
| Beute im Roboterkampf `0EDE:141A`, beim Opfer | 4 bis 20 % des Bargelds je Treffer | nein |
| Beute, beim Sieger `0EDE:1C2D` | Summe in einem 16-Bit-Wort (`DS:4BDA`): ab 32 768 wird sie als negativer Betrag ausgezahlt | **ja, selten** |

Im normalen Spiel bleibt also nur ein Weg: Ein Roboter erbeutet in einem Kampf mindestens 32 768 Geld und hat selbst weniger Bargeld, als ihm
dann abgezogen wird. Das setzt sehr reiche Gegner (hohes Ziel, 40 000 oder 50 000) und viele Treffer voraus. Hergeleitet aus dem Code; der
Überlauf selbst ist gegen das Original belegt (`Loot_above_32767_is_paid_out_as_a_loss_like_in_the_original`), in einer gespielten Partie nicht beobachtet.
Sonst kommt negatives Bargeld nur aus einem veränderten Spielstand. Der Überlauf ist nicht Teil von #537 und unverändert.

## 4. Prüfung

Vergleichsprogramm ist das unveränderte Original, wo es rechnet; wo es abbricht, das Original mit dem eingesetzten Ergebnis
(`CorrectedOriginal.CorrectZeroDivisors`: Quotient 0 an den drei Divisionen, Maßstab 1). Jede andere Division durch 0 bricht dort weiter ab.

- `NegativeMoneyDifferentialTests`: 13 Routinen mit je 3051 Eingaben über den negativen Bereich (Datensegment, Ergebnis, Befehlszahl).
- `WeekReportSceneDifferentialTests`: Bilder der Wochenbilanz mit Schulden bis −2³¹ und mit Maßstab 0.
- `HostWholeGameFrameDifferentialTests.Whole_game_with_negative_cash_…`: Wochen 0 bis 3 mit einem Menschen und drei Computern, alle im Minus, Bild für
  Bild gleich (Datensegment, Zufall, Bild, Ton) bis zum Programmende; alle vier Stellen kommen vor. Das Ziel ist bis zur letzten Woche unerreichbar
  gesetzt, weil sonst die Endprüfung bei negativem Vermögen die Partie beendet.
- `NegativeMoneySessionTests`: je vier ganze Wochen mit Rechenzeit und Roboterkampf, in jeder Phase andere Schulden (−1 bis −2³¹); ohne Vergleich,
  die Partie muss durchlaufen und Bilder zeichnen.
