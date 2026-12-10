# Rechenzeit zwischen zwei Rücklaufwarten – Bildzahl je Schritt (#429)

- **Ladebild-Adresse:** `0D73:00D3` (Rücklaufwarten, Befund der Routine selbst: [0B67_0002_seiten.md](0B67_0002_seiten.md)),
  Ende `0D73:00F7` (`retf`).
- **Aufgabe:** Warum braucht das Original in manchen Bewegungen mehr Bilder je Schritt als der Port (#429, Bericht
  `docs/analyse/DOSBOX-VERGLEICH.md` §7)? Welche Regel bildet das nach?
- **Aufgerufen von / Phase:** alle Bildschleifen (`0B67:0196/01B5/028F`, `2295:00C5`, `21FD:0185`, …), jede Phase.
- **Parameter / Rückgabe:** keine.

## Ablauf (eigene Worte)
`00D3` wartet, solange Bit 3 von Port 3DAh gesetzt ist, dann bis es wieder gesetzt ist: Das Warten endet am **Beginn** des
nächsten senkrechten Rücklaufs. Rechnet das Programm nach einem Warten länger als ein Bild, verpasst es den nächsten Rücklauf
und das folgende Warten endet erst ein oder mehrere Bilder später.

**Regel (belegt):** Mit `C` = Befehle zwischen dem Ende eines Wartens (`00F7`) und dem Eintritt in das nächste (`00D3`) endet
das nächste Warten `1 + ⌊C · 1 193 182 / 3 000 000 / 17 045⌋` Bilder nach dem vorigen (RefEmu: 3 000 000 Befehle/s,
Bild = `Pit.ClockHz / 70` = 17 045 PIT-Takte, also rund 42 856 Befehle). Die Messung schließt Interrupts in `C` ein (Zeitgeber
mit 72,8 Hz, `27C6:037A`; FXDRIVER).

**Messung** (Probe `RetraceCostProbe`, RefEmu mit FXDRIVER wie `TRADERS.BAT`, Spalten je Warten: Aufruf, Rücksprung, `C`,
Bilder):

| Lauf | Warten | Regel trifft nicht | Art der Abweichung |
|---|---:|---:|---|
| Vorgabepartie, 420 s (Wochen 0–1) | 25 729 | 0 | – |
| `h2-h6-partie` (Woche 0, Woche 1, Endbilder) | 21 401 | 22 | `C` knapp unter der Grenze (z. B. 42 838) oder Endbilder |
| `roboter`, 900 s (ROBOT BATTLE, Wochen 0–3) | 55 139 | 3 | `C` = 42 775, 171 420, 19 950 |

Die Abweichungen liegen an der Grenze: Das vorige Warten endet nicht genau am Rücklaufbeginn, sondern ein paar Abfragen später,
oder ein Zeitgeber-Interrupt fällt in die Abfrageschleife; dann verschiebt sich die Grenze um so viele Befehle.

**Ursache der Fälle aus #429** (Probe mit `CALL_PROBE_LABEL`, Far-Aufrufe mit Befehlszahl je Warten):

- **Fat Mike (Aufruf 26):** Ein Schritt der großen Figur zwischen zwei Seitenwechseln kostet 60 519–60 695 Befehle: Hintergrund
  zurück `23CD:071C` 8 677, Objekte zeichnen `23CD:06E9` 51 597, Rest 250. Das sind 1,41 Bilder, also 2 statt 1 Bild je Warten;
  mit dem zweiten Warten des Seitenwechsels 3 statt 2 Bilder je Schritt. Die Grenze ist weit weg, die Regel gilt sicher.
- **Roboterkauf (Aufruf 18):** Ein Schritt kostet 39 390–44 786 Befehle: zwei Befehlslisten `0A96:06A8` (je 13 700–16 600),
  Objekte (8 648–12 948 je nach Zahl der Figuren), Steuerung `1C68` (~3 000), KI `16D6`, Tastatur `0E9E`. Das liegt **an der
  Grenze** (0,98–1,05 Bilder). Ob ein Schritt 2 oder 3 Bilder braucht, entscheiden im Original Zeitgeber-Interrupts (je
  ~190–390 Befehle) im Fenster: in Woche 0 haben 47 von 167 Schritten 3 Bilder.
- **Übrige Abläufe** (Bilanz, Stationen, Ernte, Anbau, Handel, Wettbewerb, Kampf, Katastrophen, Ereignisse, Einkauf, Zusatzphase):
  die Schritte, deren Arbeit über ein Bild reicht. Die Arbeit liegt in der ganzen Partie (`h2-h6-partie`, Fenster ≥ 0,5 Bild) zu
  48 % in der Palettenblende `21FD:03EB`, 16 % `23CD:06E9`, 10 % Text `23CD:05DD`, 8 % Linien `23CD:06BE` (Bilanzbalken), 5 %
  Blit `23CD:32D8`, Rest Blits, Zahlen `2295:0001`, Befehlsliste und Spiellogik.

**Grenze der Nachbildung.** Der Port kann die Befehlszahl seiner nachgebildeten Routinen genau zählen, nicht aber die
Interrupts des Originals: Wann der Zeitgeber feuert, hängt an der Zeit seit dem Start, und die darf sich im Port verschieben
(kürzere Ladepausen sind erlaubt, Nutzer zu #426). Wo ein Schritt wie im Roboterkauf auf wenige hundert Befehle an der
Grenze liegt, ist Bild für Bild darum nicht für jeden Schritt erreichbar; dort hilft nur eine Mittelung (Zeitgeber-Interrupts
des Ports mit mittlerer Länge zählen) – **offen**, siehe Übergabe in PR #430.

## Zustand
| DS-Offset | Breite | Vorzeichen | Bedeutung | gelesen/geschrieben |
|---|---|---|---|---|
| – | – | – | keiner (Port 3DAh) | – |

## Seiteneffekte in Reihenfolge
Keine; die Wirkung ist allein die Zeit (Bilder).

## C#-Umsetzung
- `src/Traders.Vga/ModeXCost.cs`: `ModeXDriver.Instructions` zählt die Befehle des Originals, die die nachgebildeten Routinen
  ausführen (`Charge`); Routinen ohne Zählung tragen 0 bei, der Port ist also nie langsamer als das Original. Gezählt (je
  `[ORIGINAL]` am Code): `23CD:06E9/071C/3AAB/3C42` (Objekte), `23CD:30D1`, `21FD:03EB` (Blende), `2295:00C5` mit `27C6:042E`
  (DAC), `0D73:00F7` (`retf` nach dem Warten).
- `src/Traders.App/Timing/ComputingTime.cs`: Regel oben; nach einem Rücklauf mit `C` Befehlen folgen `⌊…⌋` Bilder ohne
  Rücklauf, in denen das Bild des vorigen Rücklaufs stehen bleibt (das Original zeichnet auf die verdeckte Seite).
  `[APPROX]`: die letzte Abfrage der Warteschleife wird nicht gezählt; Tasten werden in Bildern ohne Rücklauf nicht abgefragt.
- `ProgramHost.UseComputingTime`/`Frame`: `Frame` zählt dann Anzeigebilder; `LastFrame` zählt weiter Rückläufe. Der
  Fensterhost schaltet sie ein (`HostArguments.CreateProgram`, abschaltbar mit `--ohne-rechenzeit`); die
  Bild-für-Bild-Differenztests je Rücklauf bleiben ohne.

## Prüfung
- `tests/Traders.Tests/Timing/DriverCostTests.cs`: Befehlszahl des Ports gleich der des Originals (RefEmu, Interrupts
  maskiert, Wartezeit abgezogen) für `23CD:06E9/071C` (40 Runden, acht Objekte, zufällige Lage, Höhe, Maske, Aktivität) und
  `21FD:03EB` (VGA und andere Karte, zufällige Basispalette, Farbe und Stufe).
- `tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs`: dieselbe Partie (Probe `wochen`, Wochen 0–2) im RefEmu und im
  Port mit Rechenzeit; für jedes Warten von Fat Mike die Bildzahl gleich, außer Ladepausen (Port ≤) und den noch nicht gezählten
  Wartestellen 40 (Bildaufbau über die Befehlsliste) und 74 (Zahlen der Anzeige), dort Port ≤. Gegenprobe (lokal): Objekte
  ohne Zählung → rot an der ersten Bewegung.
- Messprobe: `RETRACE_PROBE_OUT=<datei> [RETRACE_PROBE_SCENARIO=<szenario>] [CALL_PROBE_LABEL=w0c26|23CD|ALL]
  TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter RetraceCost`.
