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
Grenze liegt, ist Bild für Bild darum nicht für jeden Schritt erreichbar; dort hilft nur ein Modell der Interrupts mit der
gemessenen Verteilung (C#-Umsetzung, Fortsetzung 3) und die Prüfung der Summe über mehrere Wochen (Abschnitt Prüfung).

## Zustand
| DS-Offset | Breite | Vorzeichen | Bedeutung | gelesen/geschrieben |
|---|---|---|---|---|
| – | – | – | keiner (Port 3DAh) | – |

## Seiteneffekte in Reihenfolge
Keine; die Wirkung ist allein die Zeit (Bilder).

## C#-Umsetzung
- `src/Traders.Vga/ModeXCost.cs`: `ModeXDriver.Instructions` zählt die Befehle des Originals, die die nachgebildeten Routinen
  ausführen (`Charge`), je Routine vom Sprungstummel (`23CD:069B …`, 1 Befehl) bzw. Einsprung bis zum Rücksprung; jede Zahl
  trägt `[ORIGINAL]` am Code. Gezählt (Stand Fortsetzung 2):
  - Treiber `23CD`: Objekte `06E9/071C/3AAB/3C42`, `30D1`, Text `05DD` mit Zeichen `31FD`, Füllen `31A6`, Blits
    `32D8/3A9A/3386/3449/351E/328E`, maskiert `35DF/3CE8`, Pixel `373B/3764`, Linien `06BE/378B/38F2`, Zustand
    `05C3/05B6/05D0/311A/30E9`.
  - Befehlsliste `0A96`: `06A8` (13 + 9 je Eintrag), alle 17 Behandler (VGA und andere Karten), Eintragsroutinen
    `0030 … 0686`, `001B`, `000A`, Text `0C68` mit `strlen` `0000:42E5`, Kacheln `0884`; Hilfsroutinen `0A69:000B … 0164`.
  - Zahlen `2295:0001` mit `sprintf` (`0000:3382`, `__vprinter 0000:462E`, `__longtoa 0000:3E68`) für Breiten ≥ 0 als Formel
    (Ziffern, Divisionen mit Hochwort ≠ 0, Füllzeichen, Sonderfälle 0, Tiefwort 0, ≥ 2³¹); negative Breiten `[APPROX]` (das Spiel
    nutzt keine). `2295:0062`.
  - Seiten `0B67:0196/01B5/01D4/0206/016B/028F/0238/0299`, Seitenwechsel `21FD:051F` (auch als Schritte), Warten `21FD:0185`,
    Blende `21FD:03EB` mit `2295:00C5`/`27C6:042E`, `retf` des Wartens `0D73:00F7`.
- Ruft eine Szene eine Routine, die **innerhalb** auf den Rücklauf wartet (z. B. `GraphicsLayers.Blend` bei den Blenden der
  Szenen), endet das Bild des Hosts erst nach der Routine. Was die Routine nach dem Warten tut (DAC schreiben), zählt trotzdem
  zum nächsten Bild wie im Original: `MarkWait`/`InstructionsBeforeWait` im Treiber, Übertrag in `ComputingTime`.
- `src/Traders.App/Timing/ComputingTime.cs`: Regel oben; nach einem Rücklauf mit `C` Befehlen folgen `⌊…⌋` Bilder ohne
  Rücklauf, in denen das Bild des vorigen Rücklaufs stehen bleibt (das Original zeichnet auf die verdeckte Seite).
  `[APPROX]`: die letzte Abfrage der Warteschleife wird nicht gezählt; Tasten werden in Bildern ohne Rücklauf nicht abgefragt.
- `ProgramHost.UseComputingTime`/`Frame`: `Frame` zählt dann Anzeigebilder; `LastFrame` zählt weiter Rückläufe. Der
  Fensterhost schaltet sie ein (`HostArguments.CreateProgram`, abschaltbar mit `--ohne-rechenzeit`); die
  Bild-für-Bild-Differenztests je Rücklauf bleiben ohne.
- **Spiellogik des Roboterladens** (Fortsetzung 3): `Traders.Core.Phases.LogicCost` ist der deterministische Zähler des Kerns;
  `ProgramHost.Logic` leitet jede Ladung an `ModeXDriver.Charge` weiter (über `WeekScreenInputs.Cost` an `RobotPhaseStep`,
  `RobotPurchaseStep`, `BattleFieldStep`). Gezählt je Zweig mit `[ORIGINAL]`: Ladenschleife `1C68:00FC`, `00A5` (Rest),
  `04A9`, `0515`, `0641`, `0681`, `0812`, `099D`, `0A28`/`0AB0`, `0B02`, `0B51`, `1824`, `14B9` mit `14D7/152E/15BB/1617/16F4`;
  KI `16D6:06F6` mit `074B`, `08D6`, `0823`; Steuerung `0E9E:000E` mit `0035` (Tastatur, Computer), `0264`, `0312`; Pause
  `21FD:0245` (ohne Pause); Ton `21A7:0054` (`SoundCost`, Geräteroutinen der C-Bibliothek/des Treibers `0000:06FE/0750`,
  `218B:0153`, `27C6:041B` als gemessene Konstanten `[APPROX]`). Die Szene zählt die eigenen Befehle der Zeichenroutinen von
  `1C68` (`0D8C`, `0DEA`, `0E87`, `0EF6`, `0F41`, `0FA3`, `0FE9`, `1061`, `10A3`, `10DC`, `129F`, `1372`, `1422`), die Schichten
  `21FD:0185` (`WaitRetracesSteps`), die Blenden `0329/0353/03B4`, `04DA`, `21AF:04CD`, die Feldszene `037D` und `0665`.
  Ergebnis: Im Roboterladen ist die Arbeit vor **jedem** Warten gleich (RefEmu ohne Interrupts), außer dem Laden des Bildes
  (Ladepause) und dem Aufbau zwischen Ab- und Aufblende.
- `[APPROX]` **Aufbau des Ladens** (`RobotShop.SetUpCost`): Kaufplan `16D6:000E`, die eigenen Befehle von `0B75`, `17FE`, Palette
  als Betrag je Computer (6 291) + 7 779, gemessen mit drei und vier Computern; dieselbe Bildzahl (7).
- `[APPROX]` **Kampffeld** `1E7E:0004` (`BattleFieldStep.BuildCost`): 251 200 + 450 je Zufallszahl, angepasst an die drei
  Kampffelder des Szenarios `roboterkauf` (958–1 309 Zufallszahlen, Rest −113 bis +340 von 0,68–0,84 Mio. Befehlen). Vorher
  Port 17/19/16 statt 33/38/32 Bilder.
- `[APPROX]` **Zeitgeber-Interrupts** (`ComputingTime`): 72,8 Hz (PIT-Teiler 4000h), Phase des Ports; jeder 24. Interrupt
  2 900 Befehle, die übrigen 205 (Mittel 317). Gemessen im RefEmu mit FXDRIVER (`PcMachine.InterruptInstructions`,
  `InterruptEnded`): 65 484 Interrupts, Mittel 315,9; 70 % 150–199 Befehle, rund 4 % 1 450–15 100 (die Musikarbeit des
  Treibers). Ein Interrupt in der Arbeit eines Schritts verlängert ihn; liegt der Schritt an der Grenze (Roboterkauf: 39 390 bis
  44 786 Befehle), entscheidet im Original die Lage der langen Interrupts, ob er 2 oder 3 Bilder braucht. Bild für Bild ist
  das nicht nachbildbar (die Phase hängt an der Zeit seit dem Start, kürzere Ladepausen verschieben sie); das Muster trifft
  die Häufigkeit.
- **Noch nicht gezählt** (A063, Klasse V): die Spiellogik der übrigen Phasen (Anbau, Handel, Wettbewerb, Kampf u. a.); dort ist
  der Port schneller, nie langsamer, wo sie einen Schritt über die Bildgrenze treibt (`h2-h6-partie` §7.2: Anbau 3, Endbild 5).

## Prüfung
- `tests/Traders.Tests/Timing/DriverCostTests.cs`: Befehlszahl des Ports gleich der des Originals (RefEmu, Interrupts
  maskiert, Wartezeit abgezogen) für `23CD:06E9/071C` und die Blende `21FD:03EB` (VGA und andere Karte).
- `tests/Traders.Tests/Timing/DriverRoutineCostTests.cs`: dasselbe je Treiberroutine (Füllen, Blits, Text, maskiert, Pixel,
  Zustand, Linien) mit Zufallsargumenten wie `DriverDifferentialTests`.
- `tests/Traders.Tests/Timing/CommandListCostTests.cs`: die Zufallsfolgen von `CommandListTests` (alle Eintragstypen,
  Ausführung zweimal, VGA und andere Karte; Hilfsroutinen 0A69) mit Vergleich der Befehlszahl jedes Aufrufs.
- `tests/Traders.Tests/Timing/PageCostTests.cs`: Seitenroutinen `0B67`, `21FD:051F` (auch als Schritte), `21FD:0185`.
- `tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs`: dieselbe Partie (Probe `wochen`, Wochen 0–2) im RefEmu und im
  Port mit Rechenzeit; für **jedes** Warten von Fat Mike die Bildzahl gleich, außer Ladepausen (Port ≤). Die Wartestellen 40
  (Bildaufbau über die Befehlsliste) und 74 (Zahlen der Anzeige) sind seit Fortsetzung 2 gleich. Gegenprobe (lokal): Objekte
  ohne Zählung → rot an der ersten Bewegung.
- `tests/Traders.Tests/Timing/RobotShopCostTests.cs` (Fortsetzung 3): der Roboterladen Bild für Bild wie
  `RobotShopFrameDifferentialTests`, für jedes Warten die Arbeit davor gleich (Original ohne Hardware-Interrupts, Port: Kern,
  Szene, Schichten) – vier Robotwochen der Computer, ein einkaufender Mensch; Ausnahmen nur Ladepause (Port ≤) und Aufbau
  (gleiche Bildzahl). Gegenprobe: ohne die Zählung des Kerns weichen über 100 Warten ab.
- `tests/Traders.Tests/Timing/LogicCostTests.cs`: Befehlszahl je Routine für Zufallszustände: `0E9E:000E/0035/0264/0312`
  (Tastatur und Computer), `16D6:06F6` (mit `074B/08D6/0823`), `1C68:0A28`, `1C68:0641`.
- Messproben: `RETRACE_PROBE_OUT=<datei> [RETRACE_PROBE_SCENARIO=<szenario>] [CALL_PROBE_LABEL=w0c26|23CD|ALL]
  TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter RetraceCost`; Zeitachse je Warten RefEmu gegen Port:
  `RETRACE_PROBE_OUT=1 PROBE_WORK_OUT=<csv> [RETRACE_PROBE_SCENARIO=roboterkauf RETRACE_PROBE_CALL=18 RETRACE_PROBE_WEEKS=4]
  … --filter ComputingTimeProbe`.
