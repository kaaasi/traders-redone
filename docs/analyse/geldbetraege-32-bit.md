# Geldbeträge über 32.767 und unter 0 (#541)

Auftrag des Nutzers vom 31.12.2026: Geldbeträge mit 32 Bit und Vorzeichen rechnen, vergleichen und anzeigen. Die Korrekturen gelten immer, es gibt
keinen Schalter. Baut auf [negative-geldbetraege.md](negative-geldbetraege.md) (#537) auf. Marker `[APPROX]` „korrigierter Fehler des Originals, Nutzer
31.12.2026 (#541)“, Restliste A140 bis A156.

Solange im Original nichts überläuft und kein Betrag negativ ist, sind Ergebnisse, Zufall, Bilder und Rechenzeit gleich. `LongMath` und `Int16Math` sind
unverändert; die wenigen breiten Rechnungen stehen in `src/Traders.Core/Rules/MoneyMath.cs`.

## 1. Inventar

„Ab“ ist der kleinste Betrag, ab dem das Original falsch rechnet (Bargeld eines Spielers, Ø = Durchschnitt der vier). In einer Partie endet das Spiel spätestens
beim Ziel von 50.000 Vermögen; höhere Beträge kommen nur in der letzten Woche, durch Beute oder aus einem veränderten Spielstand vor. Ausgelegt und geprüft ist der
Port bis 500 Millionen je Spieler: Darüber verlässt die Summe der vier Bargelder 32 Bit.

| Größe | Stelle | Breite im Original | Überlauf ab | Maßnahme |
|---|---|---|---|---|
| Beute eines Kampfs | `DS:4BDA`, `0EDE:141A`/`1C2D` | Wort | Summe 32.768 | 32 Bit (§2) |
| Anteil je Treffer (Bargeld · 4 … 20 / 100) | `0EDE:141A` | Produkt 32 Bit | 107.374.183 bei 20 % | Produkt 64 Bit |
| Raketen · Preis (Vermögen) | `0825:096D` | Low-Wort | 15 Raketen und Basen: Ø 76.440; 5: Ø 229.320 | 32 Bit |
| Öl · Preis (Vermögen) | `0825:096D` | Low-Wort | rund 164.000 bei 40 Öl | 32 Bit |
| Edelsteinkonto · Einheit / 100 | `0825:08EB` | Produkt 32 Bit | Summe 172 Mio. | Produkt 64 Bit |
| Land (Felder · Preis) | `0825:086F` | Low-Wort | nie: höchstens 54 · 550 = 29.700 | keine |
| Waren (Vorrat / 10 · Preis) | `0825:088D` | Low-Wort | nie: höchstens 99 · 300 = 29.700 | keine |
| Raketenpreis | `1777:02DC` | Wort | Ø 1.146.810 (verdoppelt), 2.293.690 | höchstens 32.767 |
| Lottogewinn, daraus Lospreis | `1777:02DC` | Wort | Ø 163.840 / 327.680 / 655.360 je Einstellung | höchstens 32.767 |
| Landpreis | `1777:02DC` | Wort vor der Begrenzung | Ø 327.680: fiel von 550 auf 100 | Grenze 550 vor dem Kürzen |
| Ölpreis | `1777:02DC` | Wort | Ø 32,8 Mio. | höchstens 32.767 |
| Ölvorrat des Ladens (Summe · Woche mod n) | `1777:02DC` | Produkt 32 Bit | Summe · Woche 2³¹ | Produkt 64 Bit |
| Mindestpreise der Waren | `0B9F:06A0` | Teiler Wort | hohe Beträge nie (kleinstes Bargeld zählt höchstens 1 Mio.); Schulden ab 1,9 Mio. | Teiler 32 Bit |
| Warenpreise, Gebot, Startpreis | `0B9F:078A`, `0C29` | Wort | nie: 3 … 300 bzw. höchstens 999 | keine |
| Preisgrenze der Wochenplanung (Stück) | `11A3:104B` | Low-Wort | 98.310 (Preis 3, 10 Wochen) | höchstens 32.760 |
| Bedarf + Reserve, Überschuss (Stück) | `141D:021A`, `05A3` | Wort | wie Zeile davor | 32 Bit, höchstens 32.760 |
| Handelsbudget | `141D:0029` | Teiler Wort | 2.717.294 | Teiler 32 Bit |
| Warengewicht (Reserve / 30 · Preis) | `141D:008C` | Low-Wort | rund 1 Mio. | 32 Bit |
| Warenbudget (Bargeld · Prozent / 100) | `141D:008C` | Produkt 32 Bit | 21,5 Mio. bei 100 % | Produkt 64 Bit |
| Gebotsstufen | `141D:04A5` | Low-Wort | nie: das Budget bleibt mit richtigem Teiler unter 83 | keine |
| Edelsteinkurs, Einheit, Edelsteinwert | `08CF:11D7`, `069F` | 32 Bit | Summe über 1,7 Mrd. | keine |
| Einkauf Öl, Rakete, Lotto | `08CF:04BA`, `05F1`, `09F1`, `0DEF`, `0E53`, `0F4D` | Bargeld 32 Bit, Preis Wort | nie, wenn der Preis stimmt | keine |
| Geldereignis | `17CB:001E` | 32 Bit | Vermögensabstand 716 Mio. | keine |
| Bonus der Stationen | `1B03` | 32 Bit | nie | keine |
| HQ-Zins, Landverkauf | `0609:07D6`, `0FA9` | 32 Bit | nie | keine |
| Preis im Wettbewerb (Woche · 50) | `1F63:0B03` | Wort ohne Vorzeichen | Woche 1311 | keine |
| Fat Mike | `1F63` | – | rechnet nicht mit Bargeld | keine |
| Roboterkauf: Budget, Preise | `1C68:01A8`, `0A28`, `16D6` | 32 Bit bzw. Wort | nie: höchstens 2.000 (Computer 2.720), Preise aus kleinen Tabellen | keine |
| Maßstab der Bilanz | `0825:02D7`, `0364`, `0560` | Wort | Vermögen 3.924.000; Maßstab 0 (Abbruch) auch bei 7.864.200 | 32 Bit (§3) |
| Vermögen, Verlauf, Ziel | `DS:2F06`, `411C`, `08F4` | 32 Bit | nie | keine |

Die gekürzten Preise bleiben im Datensegment Wörter, weil Laden, Vermögen und Anzeige sie von dort lesen; 32.767 ist dort ein fester Höchstpreis statt eines
negativen oder kleinen Zufallswerts. Bei negativem Durchschnitt wird der Raketenpreis wie im Original negativ (kein Überlauf, unverändert).

## 2. Beute im Roboterkampf

Der breite Wert steht neben dem Datensegment im Kern: `Dgroup.RobotLoot(p)`. Neben `4BDA` ist kein Platz angenommen; die Bytes daneben gehören zu nicht gedeuteten
Feldern. `4BDA` läuft als Low-Wort weiter, damit Differenztests das Datensegment unverändert vergleichen.

- **Zurücksetzen:** Der Kampfbeginn `0EDE:0388` löscht beides für jeden Roboter. Jede Partie (neu, geladen, zweite der Sitzung) kommt nur über ihn in einen Kampf.
- **Von außen gefülltes Datensegment** (Programmstart, Fehlerbericht): Passt das Wort nicht zum breiten Wert, gilt das Wort allein.
- **Spielstand:** `4BDA` steht nicht darin; das Format ist unverändert.
- **F12-Bericht:** `zustand.json` nennt `robotLoot` mit 32 Bit; das Datensegment enthält nur das Low-Wort.
- **Erhaltung:** Außerhalb der Beute ändert der Kampf kein Bargeld. Die Summe aller vier Bargelder ist nach jedem Kampf genau die davor.

## 3. Vergleiche und Anzeige

Drei Stellen vergleichen im Original ohne Vorzeichen, jetzt mit: Endprüfung `20B3:0005`, gemeinsames Ziel der Computer im Kampf `150F:004C` (9/10 des Ziels) und
Raketenwunsch `08CF:0AF0`. Alle anderen Vergleiche mit Bargeld oder Vermögen haben schon im Original ein Vorzeichen (Suche nach `3CD2`/`3CD4` und `2F06`/`2F08`
in der Disassemblierung), auch Rangfolge und Endbilder.

**Zahlen:** Jede Ausgabe mit „$“ (`0A96:05FB`, `0A69:0164`, Endbilder) und das Bargeld im Handel (`0C29:09BB`, ohne „$“) zeigt Schulden mit Minuszeichen im
vorgesehenen Feld, rechtsbündig. Reicht der Platz nicht, steht das Minuszeichen an der Stelle des „$“, danach ganze Tausend (K), Millionen (M) oder Milliarden (G).

| Betrag | mit „$“, 5 Stellen | Handel, 5 Stellen |
|---|---|---|
| −42 | `$  -42` | `  -42` |
| −45.678 | `-45678` | ` -45K` |
| −1.234.567 | `-1234K` | `  -1M` |

Die Schrift des Handels hat nur Ziffern; Minuszeichen und Buchstaben kommen dort aus der gleich hohen Schrift 0. Andere Zahlen (`057A`: Vorräte, Wochen) sind
unverändert, ebenso nicht negative Beträge: Ab 100.000 zeigt das Spiel wie das Original nur die ersten fünf Ziffern.

**Bilanzkurve:** Der Maßstab ist mindestens 1 und hat 32 Bit; im Wort `DS:1584` steht dann 32.767, was kein gerundeter Maßstab ist. Schulden laufen auf der Grundlinie
statt quer durch die Tabelle.

## 4. Prüfung

Vergleichsprogramm ist das Original mit genau benannten Korrekturen (`tests/Traders.Tests/Support/CorrectedOriginal.Money.cs`): je Stelle ein Eingriff an dem Befehl,
der kürzt, ohne Vorzeichen vergleicht oder druckt; der Wert wird dort aus Registern, Stapel und Datensegment des Originals berechnet. Ohne Treffer läuft das
unveränderte Original, das melden die Tests.

- `HighMoneyDifferentialTests`: 13 Routinen mit je 4.230 Eingaben bis 500 Millionen, Wochenplanung und Kampfbeginn; `NegativeMoneyDifferentialTests` für Schulden.
- `MoneyLootTests`: Beute genau 32.767, 32.768, 65.535 und 65.536 (das unveränderte Original zahlt +32.767, −32.768, −1 und 0), Trefferfolgen, Erhaltung.
- `HostWholeGameFrameDifferentialTests`: Wochen 0 bis 3 mit Bargeld bis 100 Millionen, Schulden und Roboterkampf in jeder Woche sowie eine Partie im Minus mit
  gewöhnlichem Ziel; Datensegment, Zufall, Bild und Ton je Bild gleich.
- `WeekReportSceneDifferentialTests`, `EveningRulePageTests`, `EndingFrameDifferentialTests`: Bilanz und Endbilder mit Schulden und hohen Beträgen.
- `NegativeMoneySessionTests`: je vier Wochen mit Rechenzeit, Beträge von −2³¹ bis 500 Millionen in jeder Phase; ohne Vergleich.
