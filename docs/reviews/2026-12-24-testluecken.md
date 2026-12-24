# Review PR #484 – zwei Testlücken vor v0.9 (#483)

Base `1aa414fa188cb24e24d3f4085db83d527cce5ffd` · Head `14f68a515fda9411f73f090e827f4eaaffe78e8a` (= PR-Head und Übergabe) · Reviewer Claude (Opus), unabhängige Sitzung. Checkout vor dem Build sauber, Originaldaten geprüft (`kaaasi/traders-referenz` `9075d57`).

## 1. Merge-Empfehlung

**Ja für `14f68a515fda9411f73f090e827f4eaaffe78e8a`.** Beide Testlücken sind geschlossen, die Gegenbeispiele werden rot.

**Sind die elf Kampfbilder ein Darstellungsfehler des Ports? Nein.** An allen elf Stellen zeigt das Original selbst genau das Portbild (alle Pixel und alle 256 Farbregister gleich), sobald sein Zeitgeber in einer anderen Phase läuft. Es bleibt die akzeptierte Phasenstreuung A066. Aus diesem Review spricht nichts gegen die Freigabe von v0.9.

## 2. Befunde

Keine P0–P2.

- **P3 · Testlücke · zusätzliches Portbild (bestand schon vorher).** Der Test sucht jedes Originalbild unter den nächsten vier Portbildern. Ein Bild, das nur der Port zeigt, fällt deshalb nicht auf. Beleg: Zwischen zwei gepaarten Portbildern im Kampf ein erfundenes Bild eingefügt (acht Stellen in Woche 1 und 7, z. B. Portbild 108997), der Test blieb jedes Mal grün. Auf diesem Head gibt es kein solches Bild: Meine eigene lückenlose Zuordnung der Kämpfe findet nur die elf 1:1-Abweichungen. [Stelle](https://github.com/kaaasi/traders-redone/blob/14f68a515fda9411f73f090e827f4eaaffe78e8a/tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs#L1451)

## 3. Ausgeführte Prüfungen

**(1) Elf Fälle gegen den RefEmu, eigene Probe.** Eigene Bildzuordnung; das Original je Stelle rund acht Bilder vorher gesichert und mit 64 Zeitgeberphasen sowie unverschoben wiederholt (65 Läufe). Register am Hook `27C6:0434` ab `2295:00CD` gezählt, Bilder über Pixel und DAC verglichen.

| RefEmu-Bilder | Läufe mit Originalbild | Läufe mit Portbild | anderes Bild |
|---|---:|---:|---:|
| 38717, 53117, 53119, 102393, 102395, 117414, 145548 | je 8 | je 57 | 0 |
| 53113, 102387, 102389, 162073 | je 58 | je 7 | 0 |

- Bestätigt: Alle elf sind Palettenstufen `2295:00C5`. Der kürzere Schnitt tritt nur mit einem Interrupt (168–170 Befehle) auf, der längere nur ohne. Bild davor und danach sind in Pixeln und allen Registern gleich, der Abstand beträgt je ein Bild.
- Genauer als in der Aufgabe: Sichtbar weichen 4–7 Register ab. Bei drei Fällen sind es vier, weil die Stufe die übrigen nicht ändert. Die Abweichung beträgt höchstens 8 von 63 Stufen je Farbanteil und dauert ein Bild.

**(2) Toleranz.** Eng genug und begründet: 170 / 26 Befehle je Register = 6–7, größter gemessener Abstand 7. An drei Stellen Schnitte 145–176 angeboten: bis Abstand 7 angenommen, ab 8 abgelehnt. Schnitte zwischen den beiden echten Lagen nimmt der Test auch an; den Rechenaufwand jeder Wartezeit prüft er getrennt.

**(3) Programm geändert: nein.** `git diff 1aa414f HEAD -- src` ist leer; geändert sind drei Dateien unter `tests/`.

**(4) Laufzeit und Stabilität.** [CI](https://github.com/kaaasi/traders-redone/actions/runs/51590967187) auf dem Head nach „Ready for review“ gestartet, `linux` grün. Teile 1–4: 11:25, 14:08, 19:11 und 18:36 min, alle unter 40 min. Der Ladetest lief sechsmal hintereinander unter Last grün (je 2/2, 11–13 s). Uhr und Tongerät sind simuliert, der Ordner je Lauf eindeutig.

**Gegenbeispiele und Mutationen** (örtliche Kopien)

| Mutation | alter Test | neuer Test |
|---|---|---|
| (a) Beliebiges anderes Portbild, ein Pixel bzw. ein Farbregister geändert, an 8 der 11 Stellen | 24 × grün | 24 × rot |
| (a) Beliebiges anderes Portbild an 12 zufälligen, sonst gleichen Stellen | 12 × grün | 12 × rot |
| (b) Laden: Geld, ein Vorrat, Woche bzw. letzter Vermögenswert nicht zurückgeschrieben | – | je rot |
| (b) Speichern schreibt Geld als 0; `DS:08FA` nach dem Laden nicht gesetzt | – | je rot |
| (b) Ton nach dem Laden: Effekte verworfen, doppelt oder 3 Ticks spät; Zeitmarken fehlen | – | je rot |

Alle Mutationen unter (b) wurden mit und ohne Rechenzeit rot. Musikbefehle nach dem Laden zu verwerfen blieb grün, ist aber wirkungslos: Bis zum Handel fällt dort keiner an. Die Mutationen unter (a) ändern die aufgezeichneten Portbilder, nicht das Programm.

**`tools/pruefen.sh --hintergrund --schnell`** auf dem Head:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1981 | 0 | 10 |

dotnet 10.0.402 · `rc=0` · Ergebnis grün.

Laut Auftrag genügt `--schnell`; die Läufe ohne Originaldaten habe ich örtlich nicht ausgeführt, die CI (`tests (ohne-daten)`) ist grün.

**Akzeptierte `[APPROX]`:** keine neuen; A066 bestätigt (Nutzerentscheidung).
**Annahmen:** Die Bildgrenze folgt dem Modell des RefEmu (3 Mio. Befehle/s), nicht echter Hardware. Der Ladetest vergleicht Port gegen Port; das Dateiformat gegen das Original prüft `SaveGameDifferentialTests`. Beim frischen Start setzt der Test `DS:10D2` selbst, weil die Datei den Zufall nicht enthält (`2336:000A`).
