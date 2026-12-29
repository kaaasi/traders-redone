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
  Rücklauf, in denen das Bild des vorigen Rücklaufs stehen bleibt (das Original zeichnet auf die verdeckte Seite). Was die
  Arbeit auf die **angezeigte** Seite zeichnet (`20B3:069A`, `0825:09C9`, `111D:0519`, `20B3:0C05`), erscheint in diesen Bildern
  bis zum Ende des Rücklaufs am Bildbeginn (#445; Schreibzugriffe über `ModeXMemory.Written`, Zeitachse mit den Interrupts),
  ebenso Farbregister und Seitenwechsel `23CD:30E9`, auch im letzten Bild der Arbeit und im einzigen einer Arbeit von einem
  Bild; das ganze Bild der Arbeit zeigt erst das Bild des nächsten Rücklaufs (#461; Messung `DOSBOX-VERGLEICH.md` §7.14).
  Fixlauf `kampfbild` (#468): Die Bilder der Roboterkämpfe (Wochen 1–9 von `roboterwochen`) liegen auf den Bildern des Originals
  oder, wo ein Zeitgeber-Interrupt des Originals einen Seitenwechsel knapp vor dem Ende des Rücklaufs über dieses Ende schiebt,
  in der Spanne des Originals über die Phase (A066; `Robot_battle_pictures_…`); jeder Pixel des Wischers `0825:09C9` kommt an der
  Stelle des Originals in der Arbeit, 21–26 Befehle nach ihm (`Report_wipe_draws_every_pixel_…`, Diagnose
  `ComputingTime.ShownWritten`).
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
  (Ladepause); seit Spur `rechenzeit-phasen` Teil 5 auch der Aufbau zwischen Ab- und Aufblende.
- **Aufbau des Ladens** (Spur `rechenzeit-phasen` Teil 5; vorher A071: 7 779 + 6 291 je Computer): der Kaufplan `16D6:000E`
  Zweig für Zweig (`RobotPurchase.Plan(d, random, cost)`: `000E`, `0067` mit `1C68:0A28`, `150F:1B56`, LDIV, `random`; `01ED`,
  `02F7`, `037C`, `0499`, `057C`, `05DB` mit `0823`; die langen Preisvergleiche nach Hoch- und Tiefwort), die eigenen Befehle
  von `1C68:0B75` (1 020) und `0E67` (34 je Spieler) in `PurchaseShopScene.DrawShop`, `17FE` mit `21AF:0412`, `21FD:026C` und die
  Befehle von `00A5` dazwischen (`RobotShop.SetUpCost`). Prüfung: `RobotPurchasePlanCostTests` (1 200 Zufallszustände, jede
  Routine), `RobotShopCostTests` und `Robot_purchase_counts_…` jetzt auch im Aufbau-Warten gleich. Gegenprobe (lokal): `0499`
  1 Befehl mehr → 750 Fälle rot.
- **Kampffeld** `1E7E:0004` (seit Spur `rechenzeit-phasen` Teil 5 Zweig für Zweig, `BattleField.Build(…, cost)`; vorher A070:
  251 200 + 450 je Zufallszahl). Unten „Kampffeld und Aufstellung ganz gezählt“.
- **Zeitgeber-Interrupts** (`ComputingTime`, Zusatz-Fortsetzung 1, A065): Je Interrupt des Modells (72,8 Hz, PIT-Teiler 4000h)
  läuft der Ton-Tick des Hosts (`HostSound.Tick`: Effektmaschine `0000:0732`, auf jedem vierten Tick der Musiktreiber), und
  seine Länge ist die Interruptlänge: `27C6:03E4` 15 Befehle `[ORIGINAL]` (bei Weitergabe 13 + vorheriger Handler), dazu der
  Rückruf – mit Effektmaschine deren **genaue** Befehlszahl des Ticks (`EffectMachine.TickInstructions`, jede Zahl mit Adressbereich
  am Code, Differenztest je Tick in `EffectsDifferentialTests`/`EffectsSequenceTests`), sonst `27C6:041A` (1). Der vorherige
  Handler `[APPROX]`: 5 Befehle ohne Musik, 1 394 im Mittel mit Musik (RefEmu mit FXDRIVER gemessen; die Befehle des
  Musiktreibers je Tick waren nicht gezählt – seit Spur `rechenzeit-kampf` Teil 1 genau, unten). Gemessen im RefEmu (Szenario `roboterkauf`, 65 483 Interrupts): ohne Effektrückruf
  16, mit ihm 15 + Tick, bei Weitergabe ohne Musik 18 + Tick – das Modell trifft jede dieser Längen.
  Effekte zählen ab ihrer Stelle in der Arbeit: Die Ladenlogik meldet den Aufruf `21A7:0054` (`LogicCost.ChargeSound`), der Host
  hält die Effektbefehle des Rücklaufs zurück (`HostSound.Defer`) und führt jeden vor dem ersten Interrupt aus, der nach seiner
  Stelle liegt (im Original liegt der Aufruf bei rund 18 000 von 42 000 Befehlen eines Schritts; ein Interrupt davor ist kurz).
  Ohne das (alle Effekte am Ende der Arbeit) war der Port in Woche 0 langsamer (510 statt 475 Bilder), mit dem alten Muster
  (jeder 24. Interrupt 2 900) schneller (445).
  `[APPROX]` **Phase**: Die Interrupts liegen in einer eigenen Phase des Ports (die des Originals hängt an der Zeit seit dem Start,
  die mit kürzeren Ladepausen abweicht). Ein Schritt an der Bildgrenze (Roboterkauf: 41 800–42 700 gezählte Befehle gegen
  42 856 je Bild) braucht darum im Port mal ein Bild mehr, mal eines weniger als im Original; über eine Woche gleicht sich das
  aus (Prüfung unten). Die Ton-Ticks laufen mit den Interrupts des Modells, auch die der Wartebilder schon beim Rücklauf; die
  Tonausgabe ordnet sie über ihre Ticknummer ein.
- **Aufstellung im Aufruf 18** (Zusatz-Fortsetzung 2): die Lineup-KI `12C8` ganz (`003B` mit `005A`, `00B5`, `015C`, `024E`,
  `02BB`, `02EA`, `030B`, `06D6`; `0539` mit `0621`, `08EA`) in `RobotLineupAi` und die Aufstellung `0535` in `Lineup`: Schleife
  `012B` (mit dem Rumpf von `21FD:0245` ohne Pause), `027A`, `02C1`, `031E`, `0360`, `041F`, `05E8`, `0995`, `0A07`, `095C`,
  `0AE1`, `0B3F`, `0CB3`, `0D04`, Aufbau `000A`, `00B4`, `0BFD`, `0C88`, `0B8D`, `063A`, dazu `21AF:0472/045E`, die eigenen
  Befehle von `21FD:060D` und die Feldhelfer `1E7E:083F/0870/088D/0DB3` (`FieldCells.*Cost`); `0E9E:000E` zählt jetzt auch in
  der Aufstellung. Der Kern zählt die eigenen Befehle der Zeichenroutinen von `0535` (Aufrufe eingeschlossen); die gerufenen
  Treiber- und Listenroutinen zählen die Ausgabeschichten. Die Objektroutinen `21AF:022B/00CA` und `21AF:0412`, `21FD:026C`
  (bis Spur `rechenzeit-phasen` Teil 5 gemessene Beträge A074, A075) zählen seitdem genau (unten). Die Toneffekte der
  Aufstellung zählen mit `SoundCost.Effect`, ohne Stelle in der Arbeit (kein `ChargeSound`: die Stopps `(n, 0)` sind keine
  Effektbefehle des Hosts).
- **Phase der Zeitgeber-Interrupts** (Spur `rechenzeit-rest` Teil 1, A066, #432): Das Programm stellt den PIT nur einmal ein
  (`27C6:03A7`–`03B2`, Teiler 4000h beim Einhängen; `27C6:03C3` stellt beim Ende zurück; `27C6:041B` setzt nur den Rückruf).
  Die Phase der Interrupts im Original ist darum die ganze Zeit seit dem Start; ein Bild Unterschied irgendwo davor verschiebt
  sie um 661 PIT-Takte (rund 1 660 Befehle, Schwebung 70 Hz gegen 72,8 Hz mit 25,8 Bildern). **Messung** (Probe
  `TR_REF_PHASE=<PIT-Takte>`: der RefEmu legt am Beginn jeder Aufstellung `0535:000A` den nächsten Interrupt so viele PIT-Takte
  hinter „jetzt“; Szenario `roboterkauf`, Bilder der Aufstellung Wochen 1/2/3): ungestört 554/551/552, um 2 000 PIT-Takte verschoben
  554/550/555, 5 000 549/550/551, 8 000 550/551/552, 11 000 550/551/552, 14 000 551/552/553. Das Original selbst schwankt also
  je Woche um bis zu 5 Bilder mit der Phase; den Ausschlag geben Durchläufe der Computer an der Bildgrenze (alle vier Warten,
  42 400–42 550 Befehle + ein Tick 230–265), die ein zweiter Tick im Fenster (Schwebung) oder ein Musik-Tick (1 650–1 830)
  über die Grenze schiebt. Der Port (eigene Phase, um 0, 7 000, …, 35 000 Befehle verschoben) liegt bei 550–551/550–551/552,
  also beim häufigsten Wert des Originals. Eine an die Zeit des Originals gebundene Phase verlangt, dass **jedes** Warten seit
  dem Start (auch Ladepausen, Menü, alle Phasen) Bild für Bild gleich ist; das ist mit kürzeren Ladepausen (A064, E) nicht
  erreichbar. ±2 Bilder je Woche gegen einen RefEmu-Lauf ist für die Aufstellung daher nicht sicher erreichbar.
  **Nutzerentscheidung 11.12.2026 (Weg a, PR #432):** Maßstab ist die Spanne des Originals über die Phase ±1 Bild je Woche;
  A066 ist damit E. Gemessen wird sie, indem der RefEmu am Beginn jedes Ladens (Aufruf 18, Stelle in `1777`) und jeder
  Aufstellung `0535:000A` eine Momentaufnahme nimmt und den Abschnitt mit N = 16 Phasen des nächsten Interrupts (0, 1/16, …,
  15/16 der Periode von 16 384 PIT-Takten) wiederholt. Mehr Phasen können die Spanne nur verbreitern, weniger prüfen also
  strenger; mit N = 32 (lokal, `TR_REF_PHASES=32`) wurde nur das Laden in Woche 0 breiter (475–478 statt 475–477).
  Szenario `roboterwochen`, Bilder je Woche Spanne des Originals / Port (Stand PR #434, Teile 1–2): Laden Wochen 0–3
  475–477/476, 453–454/454, 549–552/550, 492–494/492; Aufstellung Wochen 1–9 545–550/546, 546–550/548, 547–551/549,
  545–549/545, 545–550/544, 545–550/545, 545–550/546, 756–761/757, 545–549/547 – alle innerhalb ±1
  (`Robot_phase_takes_frames_within_the_span…`). **Nutzerentscheidung 12.12.2026 (Weg a, PR #434):** Toleranz ±2 Bilder für
  Laden und Aufstellung (`PhaseSpanTolerance`); Anlass: nach den gezählten Teilen 2–4 von `rechenzeit-folge` Aufstellung Woche 4
  Port 543 gegen 545–549.
  Dazu `[ORIGINAL] 0D73:00D3`: Läuft ein Interrupt aus der Abfrageschleife noch beim Beginn des Rücklaufs, endet das Warten erst
  nach ihm (RefEmu: Warten 236 Befehle nach dem Rücklaufbeginn hinter einem Tick von 262); `ComputingTime` verkürzt das Fenster
  der folgenden Arbeit entsprechend (ohne messbare Wirkung in den Tests oben).
- **Spiellogik des Anbaus** (Spur `rechenzeit-rest` Teil 2, PR #432): `PlantingHost` bekommt den Zähler des Kerns
  (`WeekSteps`/`WeekScreens`). Gezählt mit `[ORIGINAL]` je Zweig: Feldschleife `0609:03E0` (Durchlauf ohne die Ausgaberoutinen),
  `0E9E:037A` (mit `000E`), `21FD:0245` ohne Pause (6), `0609:047B` mit `0B8E`, `0BEA`, `0F0D`, `0F70`, `10A7`, `0EA1`, `0EDD`,
  `21BA`, `21AF:045E`, `1B72`, `215E`, `064D`, `1FE0` (Ton mit `ChargeSound`), `random` `21FD:01BA` mit `LXMUL 0000:4F4E`,
  `LXRSH 0000:5058` und `LUMOD 0000:4FA0` (Schleife Bit für Bit, `OriginalRandom.Cost`) und die Warteschleife `21FD:0004` im
  Modus 1 (mit `0609:1FCC` und `21AF:0412`). Seit Fortsetzung 1: die Computerwahl `135D:000E` ganz (`00AC`, `0240`, `0263`/`0284`,
  `02BD`, `05AF`, `06A1`, `0851`, `0480`, `04F5`, `0A59`, Feldhelfer `0609:074D`, `100F`, `1072`, `10A7`), die Behandler von
  `064D` (`069F`, `07D6`, `096A`, `0AEF`) mit `0EDD`, `10D2` (`FieldGrid.SetCost`), LDIV `0000:4F89` (`LongMath.DivCost`),
  `135D:0935`/`0AB3`; die eigenen Befehle der Zeichenroutinen des Spiels (ohne die Listeneinträge von `0A96`, die die Ausgabe
  zählt): `0C73` mit `18E5`, `193C`, `1978`, `0D02`, `1912`, `0DF9` (`FieldCursor.SelectionCost`), `1A03` mit `1A61`
  (`PanelCost`), `1854` mit `1879`, `1A97`, `1AC0`, `1C83`/`1CB1` mit `1540`, `1CF4`, `1E6B` (`FieldPictureCost`); der Feldaufbau
  `0609:00D6` mit `21FD:026C` (5 392), `11E7` mit `21FD:02C9`, Rangliste `0825:06CB` mit `0813`, `086F`, `088D`, `08EB` (LXMUL,
  LDIV), `096D` (`Ranking.Apply(d, cost)`), `0160`, `1BE5` mit `1ED9`, `1256`, `1F04`, `13C5` (mit `random(1)`) und `1C83`,
  `0204` (erste Runde), `1EA3`, `032A`, die eigenen Befehle von `21FD:060D` (5 + 3) und der Eintritt in die Feldschleife. In der
  Ausgabe zählt jetzt `0A96:0C3F` seine 14 eigenen Befehle (`CommandList.CopyGamePage`). Ergebnis (Szenario `roboterkauf`,
  Wochen 0–3): jedes Warten des Anbaus ohne Ladepause mit Arbeit und Bildzahl des Originals (4 583 Warten).
  `[APPROX]` A082 (E): das Laden `186C:0002` und `0609:1F2D` vor der Abblende (Ladepause); A083 (V): die getippte Meldung der
  zweiten Feldrunde in `0204`; A081 (K): Einheit `DS:2F26` 0 oder −1 (im Spiel nie).
- **Warteschleife in den Modi 0/2/4** (A080, PR #432 Fortsetzung 2): `WaitLoop` zählt jetzt in jedem Modus (Ereignisse,
  Wochenbilanz, Katastrophen, Zusatzphase, Fat Mike, Wettbewerb – die Hosts bekommen den Zähler aus `WeekScreens`/`WeekSteps`),
  dazu `[ORIGINAL]` der Anzeiger `1F63:113E` mit `1F63:104B` und `random(200)` (auch in den Angeboten von Fat Mike) und die
  Marke der Wochenbilanz `0825:0686` mit den eigenen Befehlen von `21FD:060D` (32 vor, 5 nach dem Seitenwechsel); die
  Listenroutinen `0A96` und der Seitenwechsel zählen in der Ausgabe.
- **Kopf des Roboterkampfs** (PR #432 Fortsetzung 3): `0EDE:0009` zählt seine eigenen Befehle (Kopf, Schleifentest, je
  Durchlauf 23 bis zum Ende des Durchlaufs ohne die Unterroutinen), `0EDE:20AC` mit den Objektroutinen `21AF:022B/00CA`
  (18 022, auf VGA fest), `150F:004C` ganz (Rangliste `0825:06CB`, LUDIV `0000:4F90` – neu `LongMath.UDivCost` –, LXMUL,
  `random`), `0388` mit `1D67`/`22CF`, `0489`, `051C` (`1DB2` mit `0535:095C`, `1DCF` und `1C68:0E87`, `1DFF`, `150F:1B56`,
  `21FD:060D`) und `150F:000B`, `1CBB` mit `21FD:026C` (5 392) und `02C9` (45 je Farbe) und `0535:0B8D`; je Durchlauf dazu
  `0E9E:000E` und `21FD:0245`. Die Zielwahl `150F:18A0` zählte als Mittelwert (A084, seit PR #439 genau, s. u.). Ergebnis (Szenario `roboterkauf`, Wochen
  1–3): jedes Warten vom Eintritt bis zum ersten Durchlauf mit Arbeit und Bildzahl des Originals; vorher waren die vier
  Panel-Warten 1 statt 2 Bilder (21 400–21 800 bzw. je 1 133 Befehle zu wenig), danach im Durchlauf je 800–1 100 statt
  1 100–1 400 Befehle zu wenig.
- **Kampf genauer** (Spur `rechenzeit-kampf` Teil 2, PR #439, erster Schritt): `150F:18A0` mit `18F1` (LMOD `0000:4F98`,
  `random(3)`), `1A8E`, `1AD8` und `1BFE` zählt Zweig für Zweig (`CombatAi.ChooseTarget(d, random, cost)`), am Kampfbeginn in
  `0388` und im Durchlauf in `150F:06E4`; A084 entfällt. Im Durchlauf zählen dazu `06E4` (eigene Befehle, ohne den Verteiler
  `07C2` mit seinen Befehlen), `0EDE:0362` mit dem Blitz `1D7E` (die Palettenstufe `21FD:03EB` zählt in der Ausgabe; ohne die
  Vorbereitung `150F:012E`), der Bewegungston `23BA` mit `21A7:0054` und die Feldanimation `1E7E:0BCA` mit `0C87` und `0DB3`
  (der Zellblit `0A96:0311` zählt in der Ausgabe).
- **Kampf ganz gezählt** (Spur `rechenzeit-kampf` Teil 2, PR #439 Fortsetzung 2): der Verteiler `150F:07C2` mit allen Befehlen
  (`0844`, `0964`, `09CA`, `0AB4`, `0BB6`/`0C0B`, `0C60`, `0C7E`, `0DCC`, `0DEC`, `0FA3`, `0FD4`, `100B`) und Hilfen (`0406`,
  `000B`, `11E9`, `12CF`, `13C6`, `140E`, `15AB`, `15E2`, `15F2`, `1629`, `1644`, `random`); die Vorbereitung `150F:012E` mit
  `02C2`, `0331`, `0406`, `0438`, `04D1`, `05BB`, `065A` in `0362` (im Schritt `1C68:0046` nach dem Kampffeld steckt sie im
  angepassten Mittel `BattleFieldStep.BuildCost`: einzeln gezählt wäre sie doppelt, `Robot_purchase_…` 37 statt 33 Bilder);
  `0EDE:00F1` mit den Zügen `016D`/`0224` (`16D2`, `0623`/`06B0`, `073E`, `091F`, `1CD1`, `0548`, `0A37`, `09EA`, `1E7E:09FD`,
  Hilfen `0489`, `09C3`, `0322`, `1826`, `1851`, `1AAC`, `1D67`, `1DB2`, `1DCF` mit `1C68:0E87`, `1DFF`, `1EA8`, `1F3F`, `1F78`,
  `1FC3`, `2284`, `225F`, `22CF`, `2333`, `2346`, `235F`, `23AA`, `21AF:0412`/`045E`, `150F:1B56`, `1E7E:08D3`, `0535:0AE1/0B3F/095C`)
  und den Treffern `0BEF` (`0C0D`, `0DC7`, `1007`, `1039` mit `150F:1774`, `11DA` mit `1E7E:083F`, `12E8` mit `1E7E:0E21`,
  `136C` mit `1E7E:08F1`, `150F:1736` und der Beute `141A` (LXMUL/LDIV), `167B`), `0FA1`, `1D26`, `189C` (`1B83`, `1E7E:088D/08B5`);
  das Ende (`2333`, `23AA`, `1C2D` je Spieler, `0535:06CE`). Ausgabe bleibt der Ausgabe: die Listenroutinen `0A96`, `0A69:0090`,
  `23CD:06DE` und der Farbzweig von `1FC3` nach dem Lesen des Bildpunkts (`CombatScene`: 5 + 1, wenn die Farbe passt),
  `21FD:0665` (eigene Befehle in `FieldScene`). Der Ton `21A7:0054` zählt mit `SoundCost` (Teile außerhalb des Spielcodes
  weiter `[APPROX]`).
- **Wochenbilanz ganz gezählt** (Spur `rechenzeit-folge` Teil 1, PR #434): `Report` zählt mit `ReportCost` die eigenen Befehle von
  `0825:000A`, des Wischers `09C9` (je Spaltenpaar bis zur Blendstufe und danach, VGA und andere Karten), `0072` mit `0609:1ED9`,
  `1256`/`1F04`, `1879` und den eigenen Befehlen von `21FD:05DB`, `0178` mit `086F`, `088D`, `08EB`, `096D`, `0813` je Spieler
  (`Wealth.*Cost`), `02D7` mit LDIV, `0364` mit LXMUL und LUDIV, `047D` mit LMOD (`LongMath.ModCost`, neu) und LXMUL, `0560` mit
  LDIV, dazu `21FD:026C` (5 392), die Rangliste `06CB` und Ein- und Austritt der Warteschleife. In der Szene liegt die Arbeit der
  Blendstufe `21FD:03EB` vor ihrem Rücklaufwarten jetzt im Bild dieses Wartens (`GraphicsLayers.BlendSteps`, vorher erst im
  nächsten Bild: Warten 2/3/10/11 wichen ab), und `21FD:0590` läuft in Schritten mit seinen zwei Warten
  (`DrawOnShownPageSteps`, mit seinen eigenen Befehlen). Ergebnis (Szenario `wochen`, Wochen 0–2): jedes Warten der Bilanz ab
  der Ladepause mit Arbeit und Bildzahl des Originals (Warteschleife wie vorher bis 13 Befehle Verschiebung zwischen Nachbarn).
- **Ernte ganz gezählt** (Spur `rechenzeit-folge` Teil 2, PR #434): `Harvest` zählt über `IHarvestHost.Cost` die eigenen Befehle
  von `22A3:02D3`, `08C1` (mit `21FD:05DB`, `0609:1F04`, `21FD:060D`), der Schreibmaschine `0A69:0288`/`0243`/`01AD` (je Zeichen,
  mit strlen `0000:42E5`, Ton `21A7:0054` mit Stelle in der Arbeit, `21FD:0245`), `0340` (mit `0609:1854`, `1AC0`, `1FCC`, `18E5`,
  `1912`, `0874`), `0426` je Durchlauf (mit `0E9E:037A`), `04B1`, `04DA`, `04F7` (mit `0806`, `0609:21BA`) und `062E` (mit `07C2`,
  `082F`, `0874`), dazu Aufbau (`0609:1BE5`, `21FD:026C`, `11E7`) wie im Anbau. Ergebnis (Szenario `roboterkauf`, Wochen 0–3):
  jedes Warten der Ernte außer der Ladepause mit Arbeit und Bildzahl des Originals (vorher 8–9 Bilder je Woche weniger).
- **Katastrophen ganz gezählt** (Spur `rechenzeit-folge` Teil 3, PR #434): `Catastrophes` zählt über `IDisasterHost.Cost` die
  eigenen Befehle von `111D:0009` ab `001E` (Auswahl mit `21FD:01BA`, Rangliste, Titelbild), die Sternvorführung `0112` (je
  Stern zwei Zufallszahlen und das Pixellesen `23CD:06DE`/`3764` mit `30D1`, 53), die Arten `0264` (Blitze, Bodengüte
  `0E31:0361`/`0379` bei Zufallsland, Feldschleifen), `03B7` (Farben, Feldwechsel mit `0609:10D2`) und `0519` (Spalten `07E2`,
  `ColumnCost`), das Meldefenster `0757` und die Schreibmaschine (gemeinsam mit der Ernte: `TypewriterCost`). In der Ausgabe
  zählen jetzt `2295:006D` (eine Farbe, `GraphicsLayers.SetColorRegister`) und in der Katastrophenszene die eigenen Befehle von
  `21FD:037D`, `0185` und `0590` (wie in der Feldszene). `[APPROX]` A085 (V): echtes Land `0E31:0465` nicht gezählt. Ergebnis
  (Szenario `roboterwochen`, Katastrophen Art 2 in Woche 6 und Art 0 in Woche 8): jedes Warten außer den Ladepausen mit Arbeit
  und Bildzahl des Originals (vorher Sternvorführung 3 statt 1 Bild, jede Spaltenfahrt 6 statt 5).
- **Zweite Feldrunde gezählt** (A083, Spur `rechenzeit-folge` Teil 4, PR #434): Der Feldwirt des Wettbewerbs
  (`ContestFieldHost`) bekommt den Zähler, damit zählt `0609:0080` wie der Anbau; `Planting.StatusFrames` zählt in der zweiten
  Runde die getippte Meldung von `0609:0204` (`0A69:0288` mit `TypewriterCost`, `21FD:05DB`, `0609:1F04`; der Tastenklick
  seit #262 mit seiner Stelle in der Arbeit). Ergebnis (Szenario `roboterkauf`, Woche 2): jedes Warten der Runde ab ihrer Ladepause
  mit Arbeit und Bildzahl des Originals. Die eigene Logik des Wettbewerbs `1F63:0B03` davor zählt noch nicht.
- **Endprüfung und Endbilder ganz gezählt** (Spur `rechenzeit-folge` Teil 4, PR #434): `EndCheck.Decide` zählt `20B3:0005` bis
  zur Entscheidung (mit `0825:06CB`), auch wo das Spiel weitergeht (`EndCheckStep`); `EndScreens` zählt über `IEndingHost.Cost`
  die eigenen Befehle aller Routinen von `20B3` ab `0053` (`008E`, `015B`, `0267`, `0304`, `034F`, `03BF`, `03E5`, `0432`,
  `047B`, `04DE`, `0525`, `05B4`, `069A` mit `random` und dem Pixellesen `23CD:06DE`, `07BA`, `0863`, `0986`, `09D4`, `0A9F`,
  `0ADC`, `0B40`, `0B7D`/`0BF0` je Winkel, `0C05`, `0D0D`, `0D65`, `0D77`), dazu `21FD:0620`/`0634`/`060D` (eigene),
  `0609:1F2D`, `11E7`, `13C5`, `1ED9`, `1256`, `1879`, `1FCC`, `1FE0`, `21BA`, `21AF:045E`, `21FD:026C`, `0825:07C4` (neu
  `WealthHistoryRecord.Apply(d, cost)`) und die Bilanz `0825:000A(0)`. Neu `ObjectRoutineCost` für `21AF:022B` und `00CA`
  (Tabellensuche des Anzeigemodus, je Modus der Zweig, `LXMUL 0000:4F4E`, `0000:5101` mit Übertrag). In der Ausgabe zählt
  `21FD:0590` der Endszene jetzt seine eigenen Befehle (`GraphicsLayers.DrawOnShownPageSteps`). Ergebnis (Szenario
  `h2-h6-partie`, Ende in Woche 1): jedes der 7 149 Warten ohne Ladepause mit der Arbeit des Originals; Bilder gleich bis auf 22
  Warten, in denen ein langer Musik-Tick des Originals (Endmusik, 6 000–22 000 Befehle in der Abfrageschleife; damals Marker
  A073, der Musiktick als Mittel 1 394; behoben in Spur `rechenzeit-kampf` Teil 1, unten) das Warten
  über den Rücklauf schiebt (Port ein Bild weniger). Vorher war jedes Aufdecken `069A` 2,8 Mio. Befehle zu kurz (8 statt 73–133
  Bilder).
- **Handel gezählt, Kern** (Spur `rechenzeit-folge` Teil 5, PR #434 Fortsetzung 2): `Trade`/`TradeRules` zählen über
  `ITradeHost.Cost` die eigenen Befehle von `0B9F` und `0C29` samt deren Zeichenroutinen (`TradeCost`), `21FD:04E5/04F9`, `LDIV`,
  `21FD:026C/02C9` und die Toneffekte; der Wirt zählt `0E9E:037A` und `21FD:0245`; der `TradeComputer` zählt `141D:0397`, `09F3`,
  `0E67`, `0CCA` (`0008`, `021A`, `0464` nicht: A087). Die Handelsszene zählt im Übergang `0B9F:080C` jetzt `21FD:03EB`
  (`BlendSteps`) und `21FD:0185(1)` (`WaitRetracesSteps`). **Stand der Zeitachse** (Probe `ComputingTimeProbe`, `roboterkauf`
  Aufruf 23, Woche 0, nicht eingecheckt): 2 184 von 4 415 Warten ohne Ladepause mit der Arbeit des Originals, Bilder bis auf 4
  Warten gleich (Ende des Übergangs ein Bild weniger, 7 900–10 200 Befehle zu wenig). Es fehlen Befehle der Ausgabe der
  Handelsszene: je Zeile des Übergangs 36 (ab Zeile 49 42), je Bild der Rollenwahl 332, in der Bietphase 1 157–1 178 je Bild
  (Marker `0E01` mit `2295:0001`/`23CD`, Listen) – noch nicht zugeordnet.
- **Handel ganz gezählt** (Spur `rechenzeit-folge` Teil 5, PR #434 Fortsetzung 3): Ursache der Fehlbeträge war nicht die Ausgabe,
  sondern der Schritt: `TradeStep.LoadRecorder` reichte `ITradeHost.Cost` nicht durch (Vorgabe `null`), im Spiel zählte darum
  keine eigene Anweisung von `0B9F`/`0C29` (Kostentests liefen mit dem Wirt direkt). Dazu zählt die Szene jetzt die
  Lagerhaufen `0C29:1163` (12 + je Spieler 21–28 + 4) und `0C29:127E` (61 Zeichnen, 52 Wiederherstellen), die Balken `146B` (27)
  und im Übergang `21FD:0590` mit seinen eigenen Befehlen (`GraphicsLayers.DrawOnShownPageSteps` statt eigener Kopie); `0B9F:080C`
  zählt seine Befehle an der Stelle im Bild (6 vor `0590`, 2 nach dessen Warten, 5 vor dem Seitenwechsel, 4 danach), der
  Computer `141D:021A` (85–103, `TradeAiCostTests.Demand_costs_…`, 2 000 Zufallszustände, Gegenprobe Computerzweig +1 → 1 000
  Fälle rot). **Zeitachse** (`Trade_counts_the_work_of_the_original`, `roboterkauf` Wochen 0–3, 15 829 Warten ohne Ladepause):
  jedes Warten mit der eigenen Arbeit des Originals, seit PR #439 Fortsetzung 2 auch das Warten der Gebotsplanung `141D:0464`
  (mit `021A`, `04A5`, `05A3`, `0E09`, `0806` mit `0ED7`, `0F01`) und die Vorbereitung `141D:0008` (mit `0029`, `008C`, LDIV,
  LXMUL; A088 entfällt; vorher fehlten dort je Aufruf 15 161–17 296 Befehle); Bilder gleich bis auf zwei Warten in Woche 3 an der Bildgrenze (gleiche Arbeit, Interruptphase), Wochensumme
  4 647 / 4 645. Gegenprobe: ohne Durchreichen des Zählers rot (Übergang je Bild 4 833 / 4 797).
- **Musiktick je Tick gezählt** (Spur `rechenzeit-kampf` Teil 1, A073, Nutzerentscheidung 13.12.2026: beheben): Der Musiktreiber
  zählt jeden Aufruf seines Takts `CS:1262` genau (`FxMusicDriver.TickInstructions`: Eingang, Muster, je Kanal die Zelle mit
  Instrument `0225` (Operatorspeicher `05DA`, Register `0711` mit `0A06`, `0831`, `075D`, `0856`, `08B8`, `090B`, `095E`, `0A5E`),
  Lautstärke `02DA`, Beugung `0359` mit Frequenz `0AA8`/`0B8D` (Oktavschritte), NoteOff `0455`, NoteOn `039B` (Trommeln), Tempo,
  Fahrt, Ende mit `1CA4` und dem Bibliotheksaufruf `0FB4`; je OPL-Schreibung `0008` 56 Befehle). Der Host rechnet je
  weitergegebenem Tick 13 + BIOS-Handler 5 (ruft `CS:1262` zuerst) + den Tick des Treibers, am Ende eines Stücks dazu den
  DOS-Filter `27C6:058B` für Funktion 25h (15). Statt des Mittels 1 394 (Marker A073, entfällt) hat jeder Tick seine Länge
  (TRADINTR/TRADMENU/TRAD_END im Mittel 1 669, bis 21 296). Neu im Warten: Läuft ein Interrupt von vor dem Rücklaufbeginn bis
  nach dessen Ende (RefEmu: 45 von 449 Zeilen), sieht die zweite Abfrageschleife `0D73:00E8` diesen Rücklauf nicht, und das
  Warten endet erst mit dem nächsten (`ComputingTime.AdvanceTimer`) – so verlängert die Endmusik im Original Warten um ein Bild.
  Welche Warten das trifft, hängt von der Interruptphase ab (A066): Das Original selbst braucht für Abend und Rangbild (Warten
  2502–7120 in `h2-h6-partie`) über 16 Phasen 4 678–4 686 Bilder, der Port 4 679 (ohne verdeckten Rücklauf 4 668).
  Prüfung: `MusicDriverCostTests` (die drei Stücke mit den Kennungen des Spiels bis zum Ende bzw. über eine Wiederholung,
  Stopp, Wechsel, Ausblenden bis zum Ende; 24 Zufallsmodule mit Schlagzeug, Beugung über 3FFFh, Tempo 1–3, Ein- und
  Ausblenden: jeder Tick gleich), `HostSoundInterruptCostTests` (DOS 25h im gebooteten Spiel: 15), `End_screens_count_…`
  (Arbeit je Warten gleich; je Abschnitt zwischen Ladepausen Port innerhalb der Spanne des Originals über 16 Phasen ±2).
- **Fat Mike und Wettbewerb ganz gezählt** (Spur `rechenzeit-kampf` Teil 5, PR #439 Fortsetzung 3): das ganze Segment `1F63`
  zählt Zweig für Zweig (`FatMikePhase`, `ContestPhase`; Einzelheiten in [1F63_000F_fatmike.md](1F63_000F_fatmike.md) und
  [1F63_0B03_wettbewerb.md](1F63_0B03_wettbewerb.md)), dazu die eigenen Befehle von `21FD:060D` (5/3), `21FD:026C`, `21FD:05DB`,
  `21AF:0412` und `0472`, die Toneffekte und die Pausenprüfung. Vorher kam keine Zählung des Segments an (die Hüllen der Schritte
  reichten `Cost` nicht weiter). Prüfung: `FatMikeCostTests`, `Fat_Mike_counts_the_work_of_the_original` (`roboterkauf` Wochen 0–3,
  `wochen` Wochen 0–2) und `Contest_counts_the_work_of_the_original` (`roboterkauf` Woche 2): jedes Warten ohne Laden mit Arbeit und
  Bildzahl des Originals.
- **Aufruf 18 um den Laden** (ebenda): die eigenen Befehle von `1C68:000B` (Bedingung, die Fernaufrufe, Rücksprung;
  `RobotPhaseStep`), der Rest von `1C68:00A5` (`21AF:0472`, `03C8`) und die Entscheidung `006B` mit `0EDE:0322`/`1826`
  (`RobotReadiness.AnyoneFights(d, cost)`). Die Warten der Abblende vor dem Kampffeld haben nun die Arbeit des Originals
  (`Robot_purchase_counts_…` prüft sie mit). Der Aufruf von `0535:000A` liegt in der Zählung der Aufstellung (gezählt hier ergibt
  sich im ersten Warten der Aufstellung 1 Befehl zu viel).
- **Stationen ganz gezählt** (Spur `rechenzeit-phasen` Teil 1, PR #441): `StationPhase.Cost` zählt Zweig für Zweig mit
  `[ORIGINAL]` das ganze Segment `1B03` (`0009`, `0079`, `148B`, `1178`, `00D4`, `0101`, `0153`, `01C3`, `0201`, `02C0`, `0413`,
  `04D4`, `0548`, `05E7`, `0632`, `1617` (mit den 6 Befehlen hinter dem Segmentende), `15D7`, `141D`, `13EE`, `0705`, `0740`,
  `0763`, `07C4`, `0849`, `08ED`, `0CCF`, `0B7A`, `0BE7`, `0A62` mit der Sprungtabelle, `0C89`, `0CAC`, `0D75`, `1454`, `0DC0`,
  `0E11`, `0EA9`, `10EA`, `12D7`, `131B`, `1345`, `1257`, `128D`, `139D`, `13C9`), dazu `random` (`OriginalRandom.Cost`),
  `0E31:023D` (`NewGame.CreateStations(d, random, cost)`), `0E9E:000E`, `0609:10D2`, LDIV, `21AF:0412` (32), `045E` (9),
  `022B`/`00CA` (`ObjectRoutineCost`), `21FD:026C`, das Pixellesen `23CD:06DE` (`PixelReadCost`), die eigenen Befehle von
  `21FD:060D` (5/3) und `21FD:0245` (6), die Schreibmaschine `0A69:0288`/`0243`/`01AD` (`TypewriterCost`, mit Endwartezeit) und
  die Toneffekte (`ChargeSound`). Die Szene (`StationScene`) zählt jetzt `21FD:037D`, `0185` (`WaitRetracesSteps`), `03EB`
  (`BlendSteps`) und `0665` (4/9) wie die Feldszene. Schleifen, deren Durchlauf wartet (Meldungen in `0763`, `0DC0`, `0EA9`),
  zählen Schleifentest vor und Inkrement nach dem Durchlauf an ihrer Stelle (vorher im Ergebnis 3 Befehle ein Warten zu früh).
  `[APPROX]` A089 (K): `random(0)` (`01C3` bei Piratenstärke 1) mit `time()` der C-Bibliothek als im RefEmu gemessener Betrag
  (427 für dessen Datum im Juni 1991; je Monat 6 Befehle in `0000:34F2–34FC` und 5 in `0000:451F`, ein anderes
  Datum verschiebt höchstens rund 75). Ergebnis (Szenario `roboterkauf`, Wochen 0–3, 4 495 Warten): jedes Warten ohne Ladepause mit Arbeit und
  Bildzahl des Originals; vorher das Sternfeld 2 statt 7 Bilder (241 622 Befehle zu wenig) und 700–1 100 Warten je Woche zu kurz.
- **Einkauf ganz gezählt** (Spur `rechenzeit-phasen` Teil 2, PR #441): `Purchase`/`PurchaseRules` zählen über
  `IPurchaseOutput.Cost` Zweig für Zweig mit `[ORIGINAL]` das Segment `08CF` (`0004`, `0082`, `00CD`, `01BD`, `029A`, `039C`,
  `03E5`, `0455`, `0492`, `04BA` mit dem Verlassen `0521`, `05F1`, `066D`, `069F` (Sprungtabelle `07FD`), `0813`, `084F`, `0886`,
  `0914`, `09C4`, `09F1`, `0AF0`, `0BE1`, `0CD5`, `0DEF`, `0E53`, `0F4D`, `115C`, `1348`, `1543`, `161F`, `178D`), die eigenen
  Befehle seiner Zeichenroutinen (`PurchaseCost.Own`: `15C6`, `15F5`, `1688`, `16B4`, `16F5`, `172A`, `1859`, `18B5`, `1935`,
  `193E`, `1981` mit den 5 Befehlen hinter dem Segmentende) und der Feldroutinen `0609:18E5`, `1879`, `1978`, `1AC0`, `1ED9`,
  `1256` mit `1F04`, `1FCC`, `21BA`, `21AF:000D`, dazu `random`, LXMUL, LDIV, `0609:1FE0`/`1B72`/`13C5` und `0825:06CB` mit
  ihren Kosten, `0E9E:037A`, `21FD:04E5`/`04F9` mit `0245`, `21FD:026C`, `0609:11E7`, die eigenen Befehle von `21FD:060D` und die
  Toneffekte. Das Laden `186C:0002` und `0609:1F2D` liegen in der Ladepause (wie A082). Ergebnis (Szenario `roboterkauf`, Wochen
  0–2 ganz, Woche 3 bis zum Ende der Aufnahme des Originals nach 900 s, 1 339 Warten): jedes Warten ohne Ladepause mit Arbeit und
  Bildzahl des Originals; vorher der Aufbau der Straße 7 statt 8 Bilder (21 661–
  23 128 Befehle zu wenig) und jeder Durchlauf der Ladenschleife 10 bis 3 000 Befehle zu kurz.
- **Zusatzphase ganz gezählt** (Spur `rechenzeit-phasen` Teil 3, PR #441): `ExtraPhase` zählt über `IExtraHost.Cost` Zweig
  für Zweig mit `[ORIGINAL]` das Segment `1DEF` (`000C`, `00DB`, `0105`, `0173`, `01AF`, `020E`, `0227`, `0308`, `03CD`, `04A9`,
  `0647`, `0651`, `06F8`, `0751`, `07AD`), dazu die Feldroutinen `0609:1912`, `1ED9`, `1256`, `13C5`, `1FCC`, `1FE0`, `215E`,
  `21BA`, `11E7`, `random`, `0E9E:037A`, die Schreibmaschine `0A69:0288` (`TypewriterCost`), `21FD:026C`, die eigenen Befehle
  von `21FD:060D` (5/3) und `0245` (6), `Planting.Move` und die Toneffekte. Das Laden `186C:0002` mit `0609:1F2D` liegt in der
  Ladepause (wie A082). Ergebnis (Szenario `roboterkauf`, Wochen 0–3): jedes Warten ohne Ladepause mit der Arbeit des
  Originals; zwei Warten enden wegen der Interruptphase ein Bild früher bzw. später (A066, verdeckter Rücklauf); vorher 435
  Warten zu kurz (bis 58 000 Befehle). Prüfung: `ExtraCostTests` (Aufbau, Hinweis, Spieler, Aufsammeln, Richtung, Gutschrift
  für die Zufallszustände der Differenztests), `Extra_phase_counts_the_work_of_the_original`. Gegenproben (lokal): `03CD` je
  Spieler 1 Befehl mehr → `ExtraCostTests` rot (300 Fälle); `04A9` je Durchlauf 1 Befehl mehr → Zeitachse rot (Woche 3).
- **Wochenereignisse ganz gezählt** (Spur `rechenzeit-phasen` Teil 4, PR #441): `WeekIncidents.Cost` zählt Zweig für Zweig
  mit `[ORIGINAL]` das Segment `17CB` (`0005`, `001E` mit den Nachbarschleifen `0042`/`0118`, `02BD`, `039D`, `047E`
  (`AmountClassCost`), `04D7`, `0736`, `0986`, `09E0` mit den 2 Befehlen bei `186C:0000`), dazu `0825:06CB`, `22A3:0750`
  (`ProductionSharesCost`), `0609:10D2`, `1ED9`, `1256`, `1879`, `random` (mit `random(0)` wie A089), LXMUL, LDIV, `21FD:026C`,
  `05DB`, die eigenen Befehle von `21FD:060D` (5/3) und `0245`, die Schreibmaschine `0A69:0288` (`TypewriterCost`), die Töne
  und die Warteschleife `21FD:0004(0)`. Die Szene (`IncidentScene`) zählt jetzt `21FD:0185` (`WaitRetracesSteps`), `037D`
  und `2295:0001` (`GraphicsLayers.FormatNumberCost`). Prüfung: `IncidentsCostTests` (alle Szenarien der Differenztests: jedes
  Bild mit der Befehlszahl des Originals; `047E` an den Klassengrenzen), `Incidents_count_the_work_of_the_original`.
  Ergebnis (Szenario `roboterkauf`, Woche 2, 916 Warten): jedes Warten mit Arbeit und Bildzahl des Originals (das erste seit
  Teil 5: es trägt den Rest von Aufruf 8 nach dessen letztem Bild – Rücksprünge von `0609:03E0`, `00D6`, `0004`, die Abrechnung
  `0609:0FA9` mit `10D2` und den Aufruf der Wochenschleife; vorher 52 Befehle zu wenig);
  vorher 518 Warten zu kurz (bis 5 700 Befehle). Gegenprobe (lokal): nach jedem Ton und am Ende von `0736` ohne Ausfall
  je 1 Befehl mehr → `IncidentsCostTests` rot (26 von 30 Szenarien), Zeitachse rot (Warten 72: 112/113).
- **Kampffeld und Aufstellung ganz gezählt** (Spur `rechenzeit-phasen` Teil 5, PR #441): `BattleField.Build(d, random, commands,
  cost)` zählt mit `[ORIGINAL]` je Zweig `1E7E:0004` (Zeilen- und Spaltenschleife mit den Randtests, Versuche der Hindernisse,
  Roboter `08F1` mit `FieldCells.DrawRobotCost`), `0132` (Füllen, Löcher mit den Grenztests je Versuch, Nachbarn und
  Diagonalen, Teilezuordnung, je Bit `07AA`), `049C` (Nachbarn, Tabellensuche, Diagonalen bei 0Fh), `06A7` je Art, `07AA`,
  `07E8`, `0812`, `09C4`, dazu `random` und `0DB3` (`FieldCells.CellCost`); die Listenroutinen `0A96` zählt die Ausgabe. Im
  Schritt danach zählen `150F:012E` (`RobotBattlePreparation.Prepare(d, cost)`, wie im Kampf), `12C8:000B` (96,
  `RobotLineupAi.ResetMarks(d, cost)`), die Stärketafeln `0535:078A` mit `07CA` (134 je Spieler) und die Werte `08ED` mit
  `0EDE:1EA8` (37/36) und `1F3F` (26); im Aufbau der Aufstellung `0BFD` mit `ObjectRoutineCost` für `21AF:022B/00CA` (174/125
  auf VGA), `0C88` mit `21AF:0412` (32), `21FD:026C` (5 392); die Befehle von `0535:000A` und `00B4` liegen jetzt im Warten, in
  dem das Original sie ausführt (vorher 12 bzw. 35 ein Warten zu früh; ausgeglichen durch die Beträge A074/A075 und den
  Spielraum `LineupSlack` 8, beide entfallen). Prüfung: `BattleFieldCostTests` (vier echte Roboterwochen und 24 veränderte
  Eingaben: Original von Einsprung bis Rücksprung = Kern + Ausgabe der Listenroutinen), `Lineup_counts_the_work_of_the_original`
  (`roboterkauf` Wochen 1–3: jedes Warten vom Kampffeld bis vor den Kampf mit der Arbeit des Originals, auch das Kampffeld
  1 391 853 / 1 621 135 / 1 340 937 Befehle und das Warten der Werte, vorher 655 zu wenig). Gegenprobe (lokal): `07AA` 1 Befehl
  mehr → alle 28 Fälle rot, Zeitachse rot (Woche 1 Kampffeld 1 391 853 / 1 391 991); `08ED` je Spieler 1 mehr → Warten der Werte
  102 751 / 102 755.
- **Stand nach Spur `rechenzeit-phasen`** (PR #441, Teil 7): jedes Warten aller Wochenaufrufe in `roboterkauf`, `wochen` und
  `h2-h6-partie` hat außer den Ladepausen die Arbeit des Originals, bis auf 7 Warten je Woche in der Wochenbilanz (unten); A063
  (V) ist durch A090 (K) ersetzt. Menü und Programmstart gehören nicht dazu: dort zählen nur die Zeichenroutinen (#443). Bewegungen: [DOSBOX-VERGLEICH.md](../analyse/DOSBOX-VERGLEICH.md) §7.12 (größte Drift 2).
- **Früher noch nicht gezählt** (A063, Klasse V, Stand PR #439 Fortsetzung 3, Messung `roboterkauf` Wochen 0–3, Arbeit je Warten ohne
  Interrupts; Aufrufe 9, 11, 24 und 29 seit PR #441 gezählt, oben): in der Wochenbilanz (Aufruf 3) liegen
  7 Warten je Woche um höchstens 13 Befehle verschoben (Summe über den Aufruf hinaus gleich: innerhalb von Aufruf 3 bleiben −13,
  das erste Warten danach gleicht sie aus; `Report_wait_…`). Die [APPROX]-Mittel von Ladenaufbau,
  Kampffeld, Kampfvorbereitung und Stärketafeln sind seit Teil 5 gezählt (oben). Der Port ist nie langsamer; die
  Bilder der Bewegungen liegen nach `DOSBOX-VERGLEICH.md` §7.11 überall innerhalb des Maßstabs.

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
- `ComputingTimeDifferentialTests.Robot_phase_takes_frames_within_the_span_of_the_original_over_the_timer_phase` (PR #432
  Fortsetzung 2, A066): Bilder des Ladens (Wochen 0–3) und der Aufstellung (Wochen 1–9) je Woche innerhalb der Spanne des
  Originals über 16 Interruptphasen ±1 (oben), seit der Nutzerentscheidung vom 12.12.2026 (PR #434) ±2 (`PhaseSpanTolerance`);
  ersetzt die feste Toleranz `ShopShort`/`ShopSlack` von `Robot_purchase_counts…`.
- `tests/Traders.Tests/Timing/TradeCostTests.cs` (Spur `rechenzeit-folge` Teil 5): der ganze Handel `0B9F:0002` der Wochen 0–3
  einer echten Partie (je 0, 2 und 4 Menschen, geskriptete Aktionen) im RefEmu mit `TradeFlowHarness` im Kostenmodus (Ausgabe,
  Steuerung, Pause, Computer `141D` als `retf`; die Zeichenroutinen von `0C29` und `0B9F:080C` laufen): zwischen je zwei
  aufgezeichneten Aufrufen gleich viele Befehle wie der Port (195 351 Strecken). `TradeAiCostTests`: `141D:0397`, `09F3` (mit
  `0A1D`, `0BFD`, `0ED7`, `random`), `0E67` (mit `0F01`, `0ED7`) und `0CCA` (mit `0E09`) für je 2 000 Zufallszustände, dazu
  Aktion, Datensegment und Zufallszustand. Gegenproben (lokal): Farbschleife von `0C29:04BD` 2 Befehle mehr je Farbe → 24
  Strecken rot; `141D:0B19` 4 statt 5 Befehle → 11 Fälle rot (beide Fehler zuerst so geschrieben, vom Test gefunden).
- `tests/Traders.Tests/Timing/WaitLoopCostTests.cs` (A080): `1F63:113E` für 3 000 Zustände (Zähler, Startwert), `0825:0686` je
  Spieler; Listenroutinen und Seitenwechsel als `retf`, deren eine Anweisung abgezogen. Gegenprobe (lokal): `1F63:104B` ein
  Befehl zu wenig → rot.
- `ComputingTimeDifferentialTests.Robot_phase_and_the_other_calls_show_no_picture_only_the_port_has` (#489, #494): Wochen 0–10 von
  `roboterwochen` Bild für Bild, zusätzliche Portbilder und fehlende Originalbilder sind Fehler. Zwei Originalbilder von einem Bild Dauer
  fehlen im Port, beide A066 (RefEmu mit 64 Phasen wiederholt): 51977 (Woche 3, Aufruf 18, Abblende; ein Interrupt schneidet die Stufe
  `2295:00C5` früher) fehlt im Original in 58 von 64 Phasen, 80007 (Woche 5, Aufruf 11, Seitenkopie `0A96:0C3F` vor der Aufblende) in 23
  von 64. Die Kopie beginnt 260 315 eigene Befehle nach dem Warteende (`23CD:06B9`), die Bildgrenze liegt bei 261 436: Mit sechs
  Interrupts davor (1 024 Befehle) steht sie noch im Bild, mit sieben (1 192, im Port 1 194) kommt sie erst mit dem nächsten.
- `ComputingTimeDifferentialTests.Report_wait_loop_takes_the_frames…` (A080, seit `rechenzeit-folge` Teil 1 die ganze Bilanz):
  Wochenbilanz (Aufruf 3, Szenario `wochen`, Wochen 0–2) jedes Warten ab der Ladepause mit der Bildzahl und der Arbeit des
  Originals (je 352 Warten; vorher erst ab der Warteschleife, Warten 2/3/10/11 wichen ab). `tests/Traders.Tests/Timing/ReportCostTests.cs`:
  `0825:0072`, `0178`, `02D7`, `0364`, `047D`, `0560` für 600 Zufallszustände (Rang, Vermögen, Woche −1…299, Verlauf, Maßstab
  negativ bis 32 000, Ziel, Vermögensquellen), `000A` (Argument 0 und 1) und `09C9` (Karten 1, 0, 2), Ausgaberoutinen als `retf`.
  `ComputingTimeTests` (Review-P3-1 zu #432): ein Interrupt über den Rücklaufbeginn verschiebt das Ende des Wartens und damit
  die folgende Arbeit (`_exitDelay`); ohne die Nachbildung rot.
  `Fat_Mike_takes_the_frames…` (Anzeiger in den Angeboten) bleibt mit gezählter Warteschleife grün. Gegenprobe (Fortsetzung 3):
  ohne Zählung der Warteschleife (Zähler `null` in `ReportStep`) blieben die Bilder gleich; der Test vergleicht darum jetzt auch
  die Arbeit je Warten (bis 16 Befehle Verschiebung zwischen Nachbarwarten, Summe ebenso) – ohne Zählung rot (306 Warten, z. B.
  980/426).
- `ComputingTimeDifferentialTests.Robot_purchase_counts…` (Zusatz-Fortsetzung 1, Bildgrenze bis Fortsetzung 2): Laden je Woche im Port mindestens so viele
  Bilder wie im Original und höchstens 2 mehr (Wochen 0–3: 477/475, 453/453, 550/550, 492/492); einzelne Schritte an der Grenze
  ±1 (Interruptphase). Seit Zusatz-Fortsetzung 2 darf eine Woche 1 Bild weniger haben (`ShopShort`, A066): Mit der gezählten
  Aufstellung in Woche 1 verschiebt sich die Interruptphase des Ports, Woche 2 hat dann 549 statt 550 Bilder (ein Schritt an
  der Grenze); die Arbeit je Warten bleibt gleich.
- `tests/Traders.Tests/Timing/LineupCostTests.cs` (Zusatz-Fortsetzung 2): Befehlszahl je Routine für die Zufallszustände der
  Differenztests: `12C8:003B`, `030B` (Grenzen), `0539`, `06D6` (`LineupCostTests`); `0535:0CB3`, `0D04`, `05E8`, `0360`, `027A`,
  `031E`, `0A07`, `095C`, `02C1`, `0AE1`, `0B3F`, `041F` mit den Feldhelfern (`LineupLogicCostTests`, Ausgaberoutinen wie in
  `LineupHarness` als `retf`, deren eine Anweisung abgezogen).
- `ComputingTimeDifferentialTests.Lineup_counts_the_work_of_the_original`: Szenario `roboterkauf`, Wochen 1–3, jedes Warten der
  Aufstellung (ab dem dritten nach dem Kampffeld bis vor den Kampf `0EDE`) mit der Arbeit des Originals ohne Interrupts gleich
  (Toleranz 8 Befehle im ersten Durchlauf nach der Aufblende: dort fehlen dem Port 2). Bilder der Aufstellung RefEmu / Port:
  554/550, 551/551, 552/552.
- `tests/Traders.Tests/Timing/LogicCostTests.cs`: Befehlszahl je Routine für Zufallszustände: `0E9E:000E/0035/0264/0312/037A`
  (Tastatur und Computer), `16D6:06F6` (mit `074B/08D6/0823`), `1C68:0A28`, `1C68:0641`, `21FD:01BA` (6 000 Zustände,
  Argumente 1 … 7FFFh und negative), `135D:000E` mit laufender Bewegungspause.
- `tests/Traders.Tests/Field/PlantingDifferentialTests.cs` (`*_costs_*`): `0609:047B` (mit allen Unterroutinen außer
  `135D:000E`), `064D` (Behandler als Stummel), `1FE0` je 1 500–3 000 Zufallszustände, Ausgaberoutinen als `retf` (je eine
  Anweisung abgezogen), `21A7:0054` als Stummel (`SoundCost.Effect` abgezogen).
- `ComputingTimeDifferentialTests.Harvest_counts_the_work_of_the_original` (`rechenzeit-folge` Teil 2): Ernte (Aufruf 16),
  Szenario `roboterkauf`, Wochen 0–3, jedes Warten ohne Ladepause mit Arbeit und Bildzahl des Originals.
  `tests/Traders.Tests/Timing/HarvestCostTests.cs`: `22A3:04F7`, `062E`, `04B1` je 3 000 Zufallszustände und `0A69:0288` (300,
  Zeilenzahl −1…3, Wartezeit −1…6, Nullzeiger) mit dem Harness von `HarvestDifferentialTests` (Ausgaben als `retf`).
- `ComputingTimeDifferentialTests.Catastrophes_count_the_work_of_the_original` (`rechenzeit-folge` Teil 3): Aufruf 4, Szenario
  `roboterwochen`, Wochen 0–12 (zwei Katastrophen), jedes Warten ohne Ladepause mit Arbeit und Bildzahl des Originals.
  `tests/Traders.Tests/Timing/CatastropheCostTests.cs`: `111D:07E2` für alle Spalten an/aus, `0E31:0361` (Zufallsland, 300
  Zustände), die Arten `0264`, `03B7`, `0519` je 24 Zustände (Felder, Ränge, Zufall wie `CatastropheDifferentialTests`;
  Ausgaben und die vom Port selbst gezählten Aufrufe als `retf`, deren Zählung auf der Port-Seite abgezogen).
- `ComputingTimeDifferentialTests.Second_field_round_counts_the_work_of_the_original` (A083): Wettbewerb Woche 2 (`roboterkauf`),
  jedes Warten der zweiten Feldrunde ab ihrer Ladepause mit Arbeit und Bildzahl des Originals.
- `tests/Traders.Tests/Timing/EndCheckCostTests.cs` (Review-P3-4 zu PR #434): `20B3:0005` bis zur Entscheidung im RefEmu
  (Interrupts maskiert, Endbilder `0053` durch `pop bp`/`retf` ersetzt) gegen `EndCheck.Decide(d, cost)`: gleiche Befehlszahl für
  die Fälle von `EndCheckDifferentialTests` und 200 Zufallszustände, das Spiel geht weiter (mit `0825:06CB` und Rückkehr) wie
  endet. Gegenprobe: `c?.Charge(2 + 2 + 500)` vor der Rückkehr → rot (1 295 / 1 795).
- `tests/Traders.Tests/Timing/EndScreensCostTests.cs` (Teil 4): das ganze `20B3:0005` im RefEmu wie
  `EndScreensDifferentialTests` (Ausgaben, Seiten, Ton, Bilanz und Taste als `retf`; die vom Kern gezählten Zeichenroutinen
  `0609:1ED9/1256/1879`, `21FD:060D/026C/02C9` und `21AF:022B/00CA` laufen im Original), Port mit `LogicCost`: zwischen je zwei
  aufgezeichneten Aufrufen gleich viele Befehle (Stummel und die Toneffekte des Ports abgezogen, das Pixellesen mit
  `Catastrophes.PixelReadCost`). Zustände: echte Partie Woche 0 und 3 (F10), gesetzte (Gleichstand, alle gleich, Modus 2,
  Zähler der Rangfolge an den Grenzen, Wochen 0–120 für `0825:07C4`). Gegenprobe (lokal): `0986` 8 statt 7, `21AF:00CA` 37
  statt 36 → 2 269 Strecken abweichend.
- `ComputingTimeDifferentialTests.End_screens_count_the_work_of_the_original` (Teil 4): `h2-h6-partie`, die Endbilder ab
  `20B3:008E` bis zum Ende der Bilanz, jedes Warten ohne Ladepause mit der Arbeit des Originals und seiner Bildzahl (Ausnahme
  oben: langer Musik-Tick, ein Bild weniger).
- `ComputingTimeDifferentialTests.Planting_counts_the_work_of_the_original`: Anbau (Aufruf 8), Szenario `roboterkauf`, Wochen
  0–3: jedes Warten ohne Ladepause mit der Arbeit des Originals (ohne Interrupts) und seiner Bildzahl (seit PR #432
  Fortsetzung 1). Gegenprobe (lokal, Teil 2): je eine Zahl in `037A`, `1FE0` und `064D` (ein Lauf) bzw. in `0B8E`, `10A7` und
  `21FD:01BA` (zweiter Lauf) um 1 erhöht → die Kostentests von `037A`, `1FE0`, `064D`, `047B` und `01BA` werden rot.
- `tests/Traders.Tests/Ai/PlantingDifferentialTests.cs`: `ComputerTurn_costs…` (`135D:000E` mit allen Unterroutinen, 3 000
  Zufallszustände, Modi 2–5), `Field_helpers_cost…` (`0609:074D`, `100F`), `Candidate_and_wanted_kind_cost…` (`135D:0935`,
  `0AB3`); `tests/Traders.Tests/Field/PlantingDifferentialTests.cs`: `Field_action_costs…` (`064D` mit den Behandlern, 4 000
  Zustände; Zeichenroutinen, `21A7:0054` und `135D` als Stummel, deren Ladungen abgezogen), `Field_pictures_cost…` (`0C73`,
  `1A03`, `1540`, `1CF4`, `1C83`, `1CB1`, `1854`, `1A97` mit den Listeneinträgen als `retf`), `Set_up_routines_cost…`
  (`0825:06CB`, `0160`, `032A`, `11E7`, `21FD:026C`, `1AC0`, `1BE5`). Erste Fehler beim Schreiben: `000E` Tabellensprung (16
  statt 15), `1540` Gelände 3 (+2) – beide vom Test gefunden.
- `tests/Traders.Tests/Robots/Combat/BattleCostTests.cs` (Fortsetzung 3): `0EDE:20AC` (sechs Zustände), `1CBB` (Wetter 0–6,
  Zufallspalette), `0388` für 60 Zustände (Sitze, Teile, Munition, Ränge, Treffer-Blitz zufällig) **zwischen den
  Seitenwechseln** gleich, `18A0` getrennt gemessen (Mittel und Spanne in der Ausgabe); `150F:004C` für 1 500 Zustände wie
  `StartBattle_matches_the_original` (Kanten des Vergleichs, beide Zufallszweige). Ausgaberoutinen `0A96` und `21FD:051F` als
  `retf`, deren eine Anweisung abgezogen. Beim Schreiben vom Test gefunden: `21FD:02C9` in `0B8D` (Wetter 3/5) fehlte.
- `BattleCostTests` (PR #439): `Target_choice_…` (`18A0` für 1 500 Zustände wie `ChooseTarget_matches_the_original`, 30–2 548
  Befehle; Gegenprobe Indextest 5 → 4: rot), `Move_choice_…` (`06E4` für 2 000 Zustände, `07C2` vom Eintritt bis zur Rückkehr
  gemessen und abgezogen; Gegenprobe 6 → 5: rot), `Flags_…` (`0362` mit `1D7E`, `21FD:03EB` und `150F:012E` als `retf`),
  `Move_sound_…` (`23BA` mit `21A7:0054`, Ton an/aus), `Field_animation_…` (`1E7E:0BCA` mit `0C87`/`0DB3`, `0A96:0311` als
  `retf`); `Start_costs_…` vergleicht `0388` jetzt mit `18A0`.
- `BattleCostTests.Move_choice_…` (PR #439 Fortsetzung 2): `06E4` mit `07C2` und allen Befehlen für 4 000 Zustände ohne Abzug,
  jeder Befehl mindestens 20-mal erreicht (Gegenprobe 41 → 40 je Versuch von `0844` bzw. 12 → 11 im Steigungstest von `12CF`:
  rot); `Battle_preparation_…` (`012E` für 200 Pläne, 12 759–162 291 Befehle; Gegenprobe 22 → 21 in `0331`: rot);
  `Flags_…` ohne Stub für `012E`. `BattleStepCostTests`: `Moves_…` (`016D`/`0224`, 1 200 Zustände, jede Routine mindestens 10-mal;
  Gegenprobe 59 → 58 in `073E` bzw. 17 → 16 in `1FC3`: rot), `Hits_…` (`0BEF`, `0FA1`, `1D26`, `189C`, 2 400 Zustände mit gezielten
  Treffern und Minenuhr; Gegenprobe 52 → 51 in `1039` bzw. 21 → 20 in `150F:1774`: rot), `Battle_step_…` (`00F1` für alle vier
  Spieler, 600 Zustände; Gegenprobe 7 → 6: rot), `Battle_end_…` (`1C2D`, `0535:06CE`; Gegenprobe 13 → 12: rot); Ausgaberoutinen und
  `21A7:0054` als Stub, der Tonrumpf (`SoundCost`) je Aufruf abgezogen. `TradeAiCostTests.Entries_before_the_bidding_…`
  (`141D:0008`, `0464`, 1 600 Zustände; Gegenprobe 39 → 38 in `05A3` bzw. 38 → 37 in `0806`: rot).
- `ComputingTimeDifferentialTests.Battle_passes_count_the_work_of_the_original` (PR #439 Fortsetzung 2): Szenario `roboterkauf`,
  Wochen 1–3, jedes Warten nach dem Kopf bis zum Kampfende mit Arbeit und Bildzahl des Originals (Woche 1: 6 471 Warten; vor dem
  Zählen der Einsprung-Instruktion von `21FD:0665` fehlte genau 1 Befehl im letzten Warten).
- `ComputingTimeDifferentialTests.Battle_head_counts_the_work_of_the_original` (Fortsetzung 3): Szenario `roboterkauf`,
  Wochen 1–3, die 48 Warten nach dem Eintritt in `0EDE:0009` (Abblende, vier Panels, Palette, Aufblende, erster Durchlauf)
  mit Arbeit und Bildzahl des Originals, seit PR #439 ohne Toleranz (vorher durfte das Warten nach dem letzten Panel um die
  Spanne von `18A0` abweichen, A084). Gegenprobe: der Stand vor der Zählung (Probe zu `f770b86`) hatte in diesen Warten 21 369–21 840, je 1 133 und
  6 212–6 273 Befehle und vier Bilder je Kampf weniger.
- `tests/Traders.Tests/Timing/StationsCostTests.cs` (Spur `rechenzeit-phasen` Teil 1): jede Routine von `1B03` außer den
  Pixelroutinen (`1178`, `08ED`, `0BE7`) für die Zufallszustände von `StationsDifferentialTests` (`StationsHarness(cost: true)`:
  Interrupts maskiert, Aufrufaufwand gemessen; Ausgaben als `retf`, deren eine Anweisung abgezogen, die vom Port selbst gezählten
  Stummel – Schreibmaschine, `060D`/`0245` eigene, Ton, Objektroutinen, `026C` – auf der Port-Seite abgezogen
  (`StationPhase.StubInstructions`)): gleiche Befehlszahl vom Einsprung bis zum Rücksprung, `0E31:023D`, `0E9E:000E`, `0609:10D2`,
  LDIV, `random` und `21AF:0412/045E` laufen im Original. Beim Schreiben vom Test gefunden: `random(0)` ohne `time()` (427).
  `ComputingTimeDifferentialTests.Stations_count_the_work_of_the_original`: Aufruf 11, Szenario `roboterkauf`, Wochen 0–3, jedes
  Warten ohne Ladepause mit Arbeit und Bildzahl des Originals.
- `tests/Traders.Tests/Timing/PurchaseCostTests.cs` (Spur `rechenzeit-phasen` Teil 2): jede Routine von `08CF` für die
  Zufallszustände von `PurchaseRulesDifferentialTests` (`PurchaseHarness(cost: true)`: nur Ausgabe `0A96`/`0A69` und Ton
  `21A7:0054` als `retf`, deren eine Anweisung abgezogen – auch die nicht aufgezeichneten in `0609:13C5` –, die Tonrümpfe auf der
  Port-Seite abgezogen; die Zeichenroutinen von `08CF` und `0609` laufen im Original): gleiche Befehlszahl vom Einsprung bis zum
  Rücksprung. Beim Schreiben vom Test gefunden: `0609:1256` ohne `1F04` (18). `ComputingTimeDifferentialTests.Purchase_counts_the_work_of_the_original`:
  Aufruf 29, Szenario `roboterkauf`, Wochen 0–3, jedes Warten ohne Ladepause mit Arbeit und Bildzahl des Originals.
- `tests/Traders.Tests/Timing/BattleFieldCostTests.cs` (Spur `rechenzeit-phasen` Teil 5): `1E7E:0004` für die vier echten
  Roboterwochen von `RobotFieldStates` und 24 veränderte Eingaben: Befehle des Originals vom Einsprung bis zum Rücksprung (ohne
  Interrupts, Aufrufrahmen gemessen) = Kern (`BattleField.Build(…, cost)`) + Ausgabe (`ModeXDriver.Instructions` beim Abspielen
  der Befehle). `ComputingTimeDifferentialTests.Lineup_counts_the_work_of_the_original` prüft seitdem jedes Warten ab dem Kampffeld.
- Messproben: `RETRACE_PROBE_OUT=<datei> [RETRACE_PROBE_SCENARIO=<szenario>] [CALL_PROBE_LABEL=w0c26|23CD|ALL]
  TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter RetraceCost`; Zeitachse je Warten RefEmu gegen Port:
  `RETRACE_PROBE_OUT=1 PROBE_WORK_OUT=<csv> [RETRACE_PROBE_SCENARIO=roboterkauf RETRACE_PROBE_CALL=18 RETRACE_PROBE_WEEKS=4]
  … --filter ComputingTimeProbe`.
