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
- **Noch nicht gezählt** (A061, Klasse V; der Port ist dort schneller, nie langsamer): Spiellogik des Kerns und
  Zeitgeber-Interrupts. Messung Roboterkauf (Probe `ComputingTimeProbe`, Szenario `roboterkauf`, Wochen 0–3): Je Schritt fehlen
  dem Port nach Fortsetzung 2 zweigipflig rund 1 440 oder 3 350 Befehle (Ladenschleife `1C68:0681` 37–1 761, `1C68:0B51` 62–1 485,
  `1C68:14B9/1824/04A9/0641`, KI `16D6:06F6` 160–320, Tasten `0E9E:000E` ~320, Pause `21FD:0245` 6); damit braucht der Port
  bei 2er-Schritten des Originals oft 1 Bild. Vor dem Roboterkampf baut `1E7E:0004` das Feld (1 155 000 Befehle, darin je
  Zelle `21FD:01BA` Zufall ~440, `1E7E:07AA`, `1E7E:0DB3`): Original 33 Bilder, Port 17 (eine Rechenpause, keine Bewegung).
  Weg (Fortsetzung): Befehlszahl im Kern zählen (deterministisch, eigener Zähler, vom Host zur Treiberzahl addiert) und die
  Interrupts als `[APPROX]` (Zeitgeber 72,8 Hz, Phase aus der Zeit des Ports, mittlere Länge aus der Probe).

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
- Messproben: `RETRACE_PROBE_OUT=<datei> [RETRACE_PROBE_SCENARIO=<szenario>] [CALL_PROBE_LABEL=w0c26|23CD|ALL]
  TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter RetraceCost`; Zeitachse je Warten RefEmu gegen Port:
  `RETRACE_PROBE_OUT=1 PROBE_WORK_OUT=<csv> [RETRACE_PROBE_SCENARIO=roboterkauf RETRACE_PROBE_CALL=18 RETRACE_PROBE_WEEKS=4]
  … --filter ComputingTimeProbe`.
