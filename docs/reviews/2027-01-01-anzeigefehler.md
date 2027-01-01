# Erstreview: Anzeigefehler (#548, #546)

Head `8497f56a2e31cf5ff6ab19bc475172385210b263`, Base `c150c2964203b9a80ee89231f647e726a80d1e9e`. Reviewer: Claude (Opus 5.6), neue Sitzung ohne Anteil am PR.
Checkout geprüft (`git rev-parse HEAD` = Head, `git status --porcelain` leer), mit Originaldaten.

## 1. Merge-Empfehlung

**Ja**, für genau diesen Head. Das Geldereignis stimmt in Text, Bild, Buchung und Textspeicher; die Liste der Zahlenausgaben ist vollständig; wo die Werte in die
Felder passen, sind Zustand, Bild und Takt ganzer Partien gleich der Base. Ein Befund P3 (eine Pixelreihe im Tank). Dazu ein Hinweis auf einen **schon vorher vorhandenen**
Stillstand im Wettbewerb (§2, H1), der nicht aus diesem PR stammt, aber ein eigenes Issue braucht.

## 2. Befunde

**A1 (P3) – Der volle Tank hat 100 Reihen, nicht 99.**
[`TradeScene.cs`](https://github.com/kaaasi/traders-redone/blob/8497f56a2e31cf5ff6ab19bc475172385210b263/src/Traders.Presentation/Trade/TradeScene.cs) (`HeapRows = 99`),
`TradeCost.Stock` (99) und die Eingriffe `0C29:10E2` und `0C29:1171` in
[`CorrectedOriginal.Fields.cs`](https://github.com/kaaasi/traders-redone/blob/8497f56a2e31cf5ff6ab19bc475172385210b263/tests/Traders.Tests/Support/CorrectedOriginal.Fields.cs).

- Das unveränderte Original zeichnet bei 1.000 bis 1.009 Stück die Reihe 99 (y = 37) richtig: Sie schließt die Wölbung aller vier Tanks, kein Strich ragt hinaus. Erst ab 1.010
  (Reihe 100) laufen Striche über den Tank. Auch die Tabellen sind für 100 Reihen angelegt (Spieler 1: 100 Einträge, Index 63h − Reihe).
- Beleg: Original allein, Woche 2, Einsprung `0B9F:0002`, alle Vorräte (`DS:3CF4`) auf 999, 1.000, 1.009, 1.010, 1.040, Bild nach 300 Bildrückläufen. Zwischen 999 und 1.000 unterscheiden
  sich nur y = 37 (oberste Tankreihe, je Tank 10 bis 20 Pixel) und die Zahlenkästen (y 140 bis 144).
- Der Port lässt die Reihe ab 1.000 weg, und das Vergleichsprogramm lässt sie an derselben Stelle weg; deshalb meldet der Test nichts. Das ist die einzige gefundene Stelle, an der ein
  Eingriff einen Unterschied zu einer richtigen Anzeige verdeckt (Issue #546, „Fertig, wenn“ Nr. 4).
- Abhilfe geprüft: 100 statt 99 in Port und Rechenzeit, im Vergleichsprogramm 100 bzw. Reihe 99 zulassen: `NumberFieldTests.Trade_…` grün. Passend dazu die Texte
  in `anzeigefelder.md` §4, `0B9F_0002_handel.md` und den Kommentaren („99 Zeilen“, „990 units and more“).
- Wirkung: eine Pixelreihe, nur bei Vorräten ab 1.000 (in 50 eigenen Partien nie erreicht). Kein Grund, den Merge aufzuhalten.

**H1 (Hinweis, nicht aus diesem PR; Vorschlag P2, eigenes Issue) – Der Wettbewerb kann endlos laufen.**

- In einer Partie mit vier Computern steht das Spiel in Woche 50 in Aufruf 30 (`1F63:0B03`): In der zweiten Feldrunde (`0609:0080`, Preis „freies Feld“) pendelt die Figur des
  dritten Spielers zwischen Laden und Nachbarfeld und wählt nie. Nach 300.000 Bildern noch in derselben Phase.
- Ablauf: `HostSession(robots: true)`, `ToMenu(1)`, `Keys(F6, F1, Enter)`, `Start(unchecked((uint)(200L * 0x1234567)), false, Enter)`, danach `DS:08F4` = 50.000, dann nur `Frame()`.
- **Base `c150c29`: genau dasselbe** (gleiche Bytes im Datensegment an allen Messpunkten). Kein Rückschritt durch #548.
- **Auch das Original:** denselben Zustand (13.872 Bytes, ohne Lade- und Zeigerbytes) am Einsprung `1F63:0B03` in den RefEmu gesetzt (`FatMikeFrameHarness`, unverändertes
  Original, ohne `CorrectFields`): 30.000 Bilder lang Zustand, Zufall und Bild gleich dem Port, kein Ende. Einschränkung: der Zustand kommt aus dem Port, nicht aus einer im Original gespielten Partie.
- Häufigkeit: 1 von 50 Partien. Codesuche nach einem Ausweg oder einem bekannten Befund (`docs/`, Issues) ohne Treffer. Ob ein Mensch die Phase verlassen kann, ist nicht geprüft.

Keine Befunde P0, P1 oder P2 an diesem PR.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe), Ergebnis grün, `ENDE-MARKER rc=0`; CI auf dem Head: `linux` und alle Teiljobs grün.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 2375 | 0 | 12 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 904 | 0 | 904 |
| Pflichtlauf ohne Daten (muss scheitern) | 904 | 1471 | 12 |

dotnet 10.0.402. Alle eigenen Proben und Mutationen liefen in Kopien außerhalb des Repos.

**1. Geldereignis**
- Eigene Zusatzfälle in `LongAmountTests`, grün gegen das korrigierte Original: Gewinn und Verlust 99.999 (`$99999`, Text, Textspeicher, Buchung, Bild) und Gewinn 100.002 (`$10000`).
  Vorhanden und grün: 9.999, 10.000, 10.500, 37.499, 24.999.
- Alle zehn Zeilen in `ENGLISCH.TXT` lauten `$ ____` oder `$ ____.`; das überschriebene Zeichen ist immer das Leerzeichen.
- Eigene Partie (Startwert 126): `$14818` in Woche 48 und `$10834` in Woche 53 im Bild angesehen, Folgezeile und Ausrichtung richtig.
- Kein Rest: jeder Betrag setzt das Leerzeichen vor dem Schreiben zurück; Mutation ohne Zurücksetzen wird rot. Der Spielstand enthält nur das Datensegment, nicht den Text. Eine
  ganze Sitzung mit Laden habe ich nicht eigens gespielt, nur Code und Test geprüft.

**2. Vollständigkeit und Höchstwerte**
- Relokationstabelle von `T.EXE` mit eigenem Skript: 8, 23, 16, 6 und 4 Aufrufe, zusammen 51 Spielstellen; keine nahen Aufrufe, keine Zeiger auf die fünf Routinen. `sprintf` nur aus `2295:0001`.
  Die Suche nach Zahlenausgaben in `src/` (Präsentation, Kern, Grafik) ergab keine Stelle, die in der Tabelle fehlt.
- Nachgerechnet: nur Geldpreise ergeben 200.000 in Woche 155 (wie im Dokument); werden zuerst 50 freie Felder vergeben, in Woche 215 statt „rund 210“. Die Abschätzung trägt,
  bleibt aber eine Abschätzung; 999 (Käferfang) ab Woche 339 und die übrigen Folgerungen ändern sich nicht.
- **50 eigene Partien** mit Ziel 50.000 (vier Computer, 32 ohne und 18 mit Roboterkampf): 49 enden in Woche 35 bis 75, eine bleibt stehen (H1). Höchster Vorrat 967, Raketenpreis höchstens 804,
  Geldereignisse bis 16.374. Fünfstellige Beträge sind also der Fehler, den man wirklich sieht; die Korrekturen für vierstellige Vorräte und dreistellige Wochen greifen nur selten.
- Nicht gemessen: Partien mit untätigen Menschen (der Aufbau kam nicht über den ersten Wochenbericht hinaus).

**3. Bilder angesehen**
- **Geschenk** mit vier Ziffern (`1016`, `1270`) und **Beute im Kampf** (`1144`, `1143`, `1142`, im Host gespielt, Vorräte auf 1.919 gesetzt): Zahlen ganz im Feld, kein Nachbar berührt.
- `1K` lesbar und im Kasten (beide Handelsbilder), Zeiger am Ende der Skala, Bedarfslinie am oberen Tankrand, Tank ohne überstehende Striche (bis auf A1).
- Ernte, Fat Mike und Einkauf (`ROCKETS:$1430`, die Zeile bleibt im Rahmen) ebenfalls richtig. Bei Fat Mike verdeckt der Zeigerstab zeitweise die erste Ziffer; er steht dort auch im Original.

**4. Gleichheit**
- Base gegen Head, drei ganze Partien mit Rechenzeit, je Bild Datensegment, Bild und Phase verglichen: Startwerte 104 (630.039 Bilder) und 205 mit Roboterkampf (924.538): **kein Unterschied**.
  126 (803.696): Unterschiede nur in den Wochen 48 und 53 bei den beiden fünfstelligen Beträgen (Aufruf 9 und Ausblenden in Aufruf 11), danach wieder gleich; Takt überall gleich.
- `CorrectedOriginal.Fields.cs` Eingriff für Eingriff gelesen: Werte nur aus Stapel, Registern und Datensegment des Originals; ohne zu langen Wert keine Änderung. Ausnahme ist A1.
- Beträge ab 100.000 im Ereignis zeigen fünf statt vier erster Ziffern; im PR offen genannt, sonst unverändert.
- Keine Toleranz gelockert, kein Test gestrichen, keine Erwartungswerte aus dem Port (Testdiff vollständig gelesen).

**Mutationen** (je eine Änderung am Port, 13 von 13 rot): Ereignis immer vier Ziffern; Leerzeichen nicht zurückgesetzt; fünf Ziffern ab Zeichen 3; Ernte ohne Wischen; Geschenk, Beute und Preiszeile
mit alter Breite; Fat Mikes Kasten ohne die vorige Zahl; Woche ohne Versatz; Bedarfslinie, Zeiger und Tank ohne Grenze; falscher Buchstabe im Kasten.

**Akzeptierte `[APPROX]`:** A157 bis A169 (Klasse E, Auftrag des Nutzers, #546); für den Tank mit der Anmerkung A1.

**Annahme:** Die Obergrenze der Wochenzahl ist geschätzt, nicht bewiesen.
