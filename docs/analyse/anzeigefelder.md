# Anzeigefelder: Zahlen, Texte, Balken (#546)

Auftrag des Nutzers vom 01.01.2027: das Geldereignis korrigieren und alle Ausgaben auf Anzeigefehler prüfen. Die Korrekturen gelten immer, es gibt keinen Schalter. Baut auf
[geldbetraege-32-bit.md](geldbetraege-32-bit.md) (#541) auf. Marker `[APPROX]` „korrigierter Fehler des Originals, Nutzer 01.01.2027 (#546)“, Restliste A157 bis A169.

`2295:0001` schreibt eine Zahl in genau „Breite“ Zeichen und wirft bei einer längeren die **letzten** Ziffern weg: 1.040 erscheint als `104`, 10.500 als `1050`. Wo die Anzeige des
Originals stimmt, sind Bild, Zufall und Rechenzeit unverändert.

## 1. Vollständigkeit

Ferne Aufrufe stehen in der Relokationstabelle von `T.EXE`; nahe Aufrufe dieser Routinen gibt es nicht (Suche in den Segmenten `0A69`, `0A96`, `2295`). `sprintf` (`0000:3382`) ruft im
Spiel nur `2295:0001`. Test `NumberFieldTests.Every_number_output_of_the_original_is_in_the_table` zählt die Aufrufe:

| Routine | Aufrufe | davon Hilfen | Spielstellen |
|---|---:|---|---:|
| `2295:0001` Zahl in Text | 8 | `057A`, `05FB` | 6 |
| `0A96:057A` Zahl | 23 | `011B` (2) | 21 |
| `0A96:05FB` Zahl mit „$“ | 16 | `0164` (2) | 14 |
| `0A69:011B` Zahl mit Schatten | 6 | – | 6 |
| `0A69:0164` „$“ mit Schatten | 4 | – | 4 |

Zusammen 51 Stellen, alle in §3. Eigene Kopien im Port: `IncidentText.FormatNumber` (Ereignisse, Stationen) und `EndScreens.NumberText`, beide mit denselben Breiten.

## 2. Größte Werte im normalen Spiel

- **Vermögen und Bargeld:** Die Endprüfung beendet die Partie ab dem Ziel, höchstens 50.000. Danach kommen in der letzten Woche nur noch Beute, Preise und Gewinne dazu; 100.000
  wird praktisch nicht erreicht (Entscheidung im Issue: nicht geändert).
- **Durchschnitt des Bargelds:** unter 50.000, weil kein Spieler nach der Endprüfung das Ziel erreicht hat.
- **Vorrat:** Ernte und Roboterkampf begrenzen auf 999, im Handel kauft niemand ab 990. **Fat Mikes Geschenk `1DEF:0751` zählt ohne Grenze dazu:** 25 Stücke zu 2·`2F26`; `2F26` ist
  höchstens 28 (54 Felder, davon 4 Hauptquartiere: 50/2 + 3), ein Stück also 56, alle 25 zusammen 1.400. Größter Vorrat danach 2.399, nach dem Schwund auf 8/10 in der nächsten Woche 1.919.
  Ohne eigenes Feld der Ware begrenzt ihn auch die nächste Ernte nicht, er steht dann so im Handel. Mit einem Geschenk in jeder Woche bliebe er unter 5.600, also vierstellig.
- **Woche:** Es gibt keine Grenze. Der Wettbewerb zahlt jede dritte Woche 50·Woche an den Ersten (bis Woche 155 zusammen rund 200.000, das Vierfache des höchsten Ziels) oder gibt ein
  freies Feld, solange welche da sind. Abschätzung ohne Abflüsse: spätestens um Woche 210 hat jemand das Ziel. Dreistellige Wochen sind erreichbar, Wochen ab 339 im normalen Spiel nicht.

## 3. Zahlen

„Breite“ ohne „$“. Werte aus Tabellen oder mit fester Grenze im Code sind so genannt.

| Phase | Stelle | Anzeige | Breite | größter Wert | passt | Maßnahme |
|---|---|---|---:|---|---|---|
| Menü | `192D:0DC0` | Startgeld | 5 | 2.000 | ja | – |
| Menü | `192D:0E11` | Ziel | 5 | 50.000 | ja | – |
| Menü | `192D:1855` | Stufe, Zyklus, Spalten, Zeilen; Zeitlimit | 1; 2 | 4, 4, 9, 6; 30 | ja | – |
| Bilanz | `0825:0178` (6×) | Bargeld, Land, Waren, Edelsteine, Übriges, Summe | 5 | unter 100.000 | ja | – |
| Bilanz | `0825:0364` | Achse: Maßstab · 120 | 5 | 60.000 bei Vermögen bis 58.799; 108.000 erst ab 94.680 | ja | – |
| Bilanz | `0825:047D` | Wochen an der Achse | 2 | ab Woche 102 dreistellig (`120` als `12`) | **nein** | drei Ziffern, mittig zur Linie |
| Anbau | `0609:0204` (2×) | Kosten, Verbrauch | 2 | 30 (Grenze) | ja | – |
| Anbau | `0609:0C73` | Landpreis | 4 | 550 (Grenze) | ja | – |
| Ereignisse | `17CB:02BD` | Gewinn, ¾ des Abstands | 4 | 37.499 (Abstand 49.999), mit späterem Zugewinn etwas mehr | **nein** | fünf Ziffern (§5) |
| Ereignisse | `17CB:039D` | Verlust des Ersten, ¾ des Vorsprungs, höchstens halbes Bargeld | 4 | 24.999 | **nein** | fünf Ziffern (§5) |
| Stationen | `1B03:0D75` | verlorene Raketen | 3 | 10 je Spieler | ja | – |
| Stationen | `1B03:0EA9` | gefundenes Öl | 3 | 22 | ja | – |
| Stationen | `1B03:0EA9` | gefangene Käfer, 2·(Woche + 160) + 2 | 3 | 999 erst ab Woche 339 überschritten | ja | – (§6) |
| Stationen | `1B03:0EA9` | Belohnung, Bargeld / 7 | 5 | 7.142 | ja | – |
| Ernte | `22A3:0874` | Vorrat | 3 | 1.919 | **nein** | vier Ziffern, 3 Pixel weiter links |
| Ernte | `22A3:082F` | laufender Vorrat | 3 | 999 (Grenze) | ja | wischt die vier Ziffern davor weg |
| Roboterladen | `1C68:0EF6` | Kaufgeld | 5 | 2.720 | ja | – |
| Roboterladen | `1C68:0F41` | Vorrat der Posten | 3 | 900 (Tabelle `08A2`) | ja | – |
| Roboterladen | `1C68:129F` | Preis, bei Rückgabe mit „-“ | 5 | 3.750 | ja | – |
| Aufstellung | `0535:0A07` (3×) | Marken, Teile, Blöcke | 3 | 7, 360, 108 (Tabelle), nach dem Kampf höchstens ebenso viele | ja | – |
| Aufstellung, Kampf | `0EDE:1EA8` (2×) | Laser, Raketen | 3; 1 | 400; 4 (Tabelle) | ja | – |
| Kampf | `0EDE:141A` | erbeutete Waren, bis 70 % des Vorrats | 3 | 1.343 | **nein** | vier Ziffern, das Feld hat Platz |
| Kampf | `0EDE:141A` | erbeutetes Geld, 14 % | 5 | 7.000 | ja | – |
| Handel | `0C29:09BB` (2×) | Bargeld | 5 | unter 100.000 | ja | – |
| Handel | `0C29:09BB` (2×) | Vorrat | 3 | 1.919 | **nein** | Kasten fasst drei Zeichen: ganze Tausend, `1K` |
| Handel | `0C29:0B1F` | Grundpreis | 3 | unter 999 (Grenze in `0B9F:04FC`) | ja | – |
| Handel | `0C29:0E01` | Gebot | 3 | 999 (Grenze in `0B9F:0321`) | ja | – |
| Geschenk | `1DEF:06F8` | Gewinn je Ware | 3 | 1.400 (ab 18 Stück derselben Ware) | **nein** | vier Ziffern, das Feld hat Platz |
| Fat Mike, Wettbewerb | `1F63:01B2` | Leiter | 4 | 5.640 | ja | – |
| Fat Mike, Wettbewerb | `1F63:0EC7` | Vorrat Ware 3 | 3 | 2.399 | **nein** | vier Ziffern; beim Zahlen so breit gewischt |
| Wettbewerb | `1F63:0B03` | Preis, 50·Woche | 5 | 10.500 in Woche 210 | ja | – |
| Einkauf | `08CF:1543` | Preis Lotto, Öl | 3 | 312; 249 | ja | – |
| Einkauf | `08CF:1543` | Preis Rakete, Ø/70 + 1, verdoppelt bei Summe mod 5 = 0 | 3 | 1.430 (ab Ø 34.930: `1002` als `100`) | **nein** | vier Ziffern, der Rest der Zeile rückt nach |
| Einkauf | `08CF:1543` | Preis Edelstein | 4 | 4.621 in Woche 210 | ja | – (rückt bei Bedarf ebenso nach) |
| Einkauf | `08CF:0F4D` | Zeit bis zur Kugel | 1 | 5 | ja | – |
| Einkauf | `08CF:1348` | Edelsteinkurs | 3 | Woche + 160 | ja | – (§6) |
| Einkauf | `08CF:161F` | Lottogewinn, Ø/5 | 4 | 9.999 | ja | – |
| Einkauf | `08CF:1859` | Edelsteinkonto | 4 | 2.000 (Grenze) | ja | – |
| Einkauf | `08CF:193E` | Bargeld | 5 | unter 100.000 | ja | – |
| Einkauf | `08CF:1981` | Ölvorrat des Ladens | 3 | 108 | ja | – |
| Endbilder | `20B3:05B4` (2×) | Platz; Vermögen | 1; 5 | 4; unter 100.000 | ja | – |

`0C29:09BB` hat je Bild der Waren (A Tanks, B Anzeigen) eine eigene Stelle. Katastrophen, Programmstart und Abend zeigen keine Zahlen.

## 4. Texte, Balken, Anzeigen, Kurven

**Texte:** Alle getippten, mittigen und rechtsbündigen Texte kommen unverändert aus `ENGLISCH.TXT`; einen Wert enthalten nur die sechs Zeilen aus §3 (Ereignisse, Stationen). Spielernamen
gibt es nicht. Ihre Lage hängt nur von der festen Länge ab und stimmt mit dem Original überein. Die Zeile des Geldereignisses behält ihre Länge.

| Phase | Stelle | Länge aus | größter Wert | passt | Maßnahme |
|---|---|---|---|---|---|
| Bilanz | `0825:0560` Kurve | Vermögen / Maßstab | 120 (Grenze, §6) | ja | – |
| Bilanz | `0825:0560` Zeitachse | 40 Wochen, danach gleitend | – | ja | – |
| Bilanz | `0825:0364` Ziellinie | nur gezeichnet, wenn das Ziel in die Achse passt | 120 | ja | – |
| Anbau, Stationen, Ernte, Einkauf | `0609:1AC0`, `1B72` Ölbalken | Öl | 40 (Grenze) | ja | – |
| Anbau | `0609:0DF9` Vorratsbalken, Marke | Vorrat bzw. Bedarf / `2F26` | 31; Marke entfällt ab 31 (Grenze) | ja | – |
| Anbau, Einkauf | `0609:1978`, `08CF:172A` | Raketen, Edelsteine | 10; 10 (Grenze) | ja | – |
| Ernte | `22A3:07C2` Ertragsbalken | Ertrag / 2 | 30, genau die Feldhöhe | ja | – |
| Einkauf | `08CF:18B5` Uhr | Countdown | 30 (Grenze) | ja | – |
| Handel A | `0C29:109F`, `1108`, `1163` Tank | Vorrat / 10 | 191 Reihen bei 100 | **nein** | voller Tank |
| Handel A | `0C29:0B60` Bedarfslinie | Felder der Art · `2F26` / 10 | 140 (50 Felder zu 28; ab 37 Feldern über 100) | **nein** | höchstens am oberen Rand |
| Handel B | `0C29:134D`, `146B` Zeiger für Vorrat, Bedarf, letzten Vorrat | wie oben, Tabellen mit 101 Plätzen | 191 | **nein** | Zeiger bleibt am Ende stehen |
| Handel | `0C29:0CC1`, `0D6A` Countdown | Restzeit | 60 bzw. 57 (Grenze) | ja | – |
| Roboterladen, Kampf | `1C68:1372`, `1422`, `0EDE:1DFF` Teilebalken | Teil / 10 | 24 bzw. 12 Pixel, genau die Breite | ja | – |
| Fat Mike, Wettbewerb | `1F63:0E5C`, `0E8F` Balken | Vorrat / Einheit | 120 (Einheit wächst mit) | ja | – |
| Fat Mike | `1F63:147B` Zeiger | Preis / Einheit + 20 | 100h (Grenze) | ja | – |

**Tank und Zeiger** lesen im Original hinter ihren Tabellen: Im Bild A ragen waagerechte Striche über den Tank hinaus, im Bild B zeigen Linien quer über das Bild in fremde Felder.
Nachgestellt mit Vorräten ab 1.040 im unveränderten Original. Bis 1.009 Stück (Reihen 0 bis 99) zeichnet es den Tank richtig; erst ab 1.010 greift die
Korrektur.

## 5. Der Text des Geldereignisses

Die Zeile lautet `$ ____`. Ab 10.000 beginnt der Betrag ein Zeichen früher, an der Stelle des Leerzeichens (`$10500`). Die Zeile bleibt gleich lang und gleich ausgerichtet; kein Byte dahinter
wird geschrieben. Jeder kleinere Betrag setzt das Leerzeichen zurück, bevor die Zeile gezeigt wird. Der Textpuffer wird in einer Sitzung nur einmal geladen; eine spätere Woche, eine geladene und
eine zweite Partie zeigen deshalb nie einen Rest. Ab 100.000 stehen die ersten fünf Ziffern da, wie überall im Spiel. Gebucht wird wie bisher der ganze Betrag.

## 6. Nicht geändert, Zweifelsfälle

- **Vorrat über 999 in der Ernte:** Wird die Ware geerntet, fällt der Vorrat im Original auf 999 zurück, das Mehr ist weg. Das ist eine Regel, kein Anzeigefehler; der laufende Vorrat zeigt
  dabei 999.
- **Kurve am oberen Rand:** Der Maßstab richtet sich nach dem heutigen Ersten. War früher jemand reicher, läuft seine Kurve am oberen Rand entlang (Grenze im Original).
- **Sehr lange Partien:** Käferfang ab Woche 339 und Edelsteinkurs ab Woche 840 würden abgeschnitten. Nach §2 nicht erreichbar.
- **Positive Beträge ab 100.000:** wie im Original nur die ersten fünf Ziffern (Issue #546).

## 7. Prüfung

Vergleichsprogramm ist das Original mit genau benannten Korrekturen (`tests/Traders.Tests/Support/CorrectedOriginal.Fields.cs`): je Stelle ein Eingriff am Aufruf, der die Breite und die Lage setzt, oder
am Index von Tank und Zeiger. Ohne Treffer läuft das unveränderte Original, das melden die Tests. Je Stelle war der Test mit dem Port vor der Korrektur rot; Gegenstücke mit Werten, die passen,
waren vorher und nachher grün und brauchen keine Korrektur. Dazu laufen die Zufallsfälle der vorhandenen Differenztests (Vorräte und Preise weit über den Feldern) gegen dasselbe Vergleichsprogramm.

- `LongAmountTests`: 9.999, 10.000, 10.500, 37.499 und Verluste bis 24.999: Text wörtlich, kein anderes Byte im Textspeicher, Buchung, Ablauf und Bild; danach ein kleiner Betrag im selben Speicher.
- `NumberFieldTests`: jede andere Stelle Bild für Bild in ihrer Phase, dazu die Zählung aus §1.
