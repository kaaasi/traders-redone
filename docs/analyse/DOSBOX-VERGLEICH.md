# DOSBox-Vergleich (Spur `dosbox-vergleich`, #424)

Stand 09.12.2026, Code-Stand `main` `84bfa7b`. Vergleich der DOSBox-0.74-3-Aufnahmen aus `kaaasi/traders-referenz`
(`audio/dosbox-0.74-3/`, `videos/dosbox-0.74-3/`, Referenz-Repo `7dbede0`; Aufnahme nach `docs/vorlagen/dosbox-aufnahme.md`,
`cycles=fixed 3000`) mit dem RefEmu (Original mit residentem FXDRIVER) und dem Port (`ProgramHost`, wie `HostGame` ihn
treibt: Roboterphase im Kern, nach dem Ende zurück ins Menü). Nur Belege, keine Behebung; Abweichungen des Ports als Issues.

**Ergebnis kurz:** Die OPL-Schreibfolge der Musik ist an allen Hörstellen Schreibung für Schreibung gleich (H1 100 %,
Menü- und Endmusik ≥ 99,9 % gegen den RefEmu; Rest erklärt). Alle 18 240 Anschläge der DOSBox-Aufnahmen haben ein Instrument,
das RefEmu bzw. Port auch spielen. Der Bildtakt an den festen Wartestellen ist gleich (A059 bestätigt, Klasse E). Zwei
Abweichungen des Ports sind belegt: fehlende Rechen- und Ladezeit des Originals (#426) und Effekt-Doppelaufrufe in einem
Tick (#427). Die vier Auffälligkeiten aus #424 verhalten sich im Port wie im Original.
Nachtrag `fix/ladepausen` (§7): Nicht nur Ladepausen sind kürzer. Auch einzelne Bewegungen sind im Original langsamer, am deutlichsten
Fat Mike mit 3 statt 2 Bildern je Schritt. Befund #429 (P2). Nachtrag Fortsetzung 3 (§7.3): E-Eintrag nur für die Ladepausen
(A064, Nutzerentscheidung zu #426); die Rechenzeit ist #429.

**Nachvergleich 01.01.2027 (§8, #547, `main` `c150c29` nach #539, #540, #542):** Ton H1 bis H7, Bildtakt und Abläufe sind außerhalb des
Handels gleich dem Stand davor (`7c000ed`). Im Handel entfallen in zwei Partien 58 Bilder, 51 kommen neu dazu; alle neuen zeigt auch der
RefEmu mit der Korrektur aus #537, keines das unveränderte Original. Über ±2 Bilder Drift liegen gegen das korrigierte Original fünf
Folgen: In einer (Roboterphase) ist der Port 3 Bilder schneller, in vier (dreimal Roboterkauf, einmal Endbilder) 3 bis 4 Bilder
langsamer. Alle liegen im Maßstab für Stellen, an denen das Original selbst schwankt (A066, §8.4). Kein neuer Befund, keine neue
Aufnahme nötig.

## 1. Verfahren

| Schritt | Werkzeug | Bemerkung |
|---|---|---|
| DRO lesen | `tools/dosbox/dro.py` (DRO 2.0, nur Standardbibliothek) | Zeit in ms ab dem ersten Key-on |
| Schreibfolge vergleichen | `tools/dosbox/vergleich.py folge` | Ausrichtung am ersten Key-on (Marker), Folge über `difflib`, Zeit der gleichen Schreibungen |
| Anschläge und Instrumente | `vergleich.py anschlaege` | Key-on je Kanal, Instrument = C0h und beide Operatoren (20h, 40h nur TL, 60h, 80h, E0h) |
| Bildtakt | `vergleich.py bildtakt` | Bildwechsel-CSV im Format von `bildwechsel.py`, Ausrichtung über (Abstand, geänderte Zeilen) |
| Läufe RefEmu/Port | lokale Probe `DosboxProbe` (nicht eingecheckt, s. §5) | spielt die Tastenfolgen aus `tools/dosbox/folgen/` nach |

**Eigenheiten der DRO (DOSBox 0.74-3), am Material geprüft:**

- Der Mitschnitt beginnt erst mit dem ersten Key-on; davor steht der Registerspeicher (alle Register ≠ 0 außer B0h–B8h) als
  Block bei 0 ms. `vergleich.py` behandelt ihn als Registerstand am Marker.
- DOSBox lässt **jede Schreibung weg, die den Registerwert nicht ändert**: Keine der fünf DRO enthält eine solche Schreibung,
  die RefEmu-Folge hat in H1 27 819 Schreibungen, ohne die wertgleichen genau die 15 783 der DRO. Gegen eine DRO werden die
  Spuren darum ebenso verkürzt (ändert am Chip nichts). Zeitgeberregister 02h–04h stehen nie in einer DRO.
- Zeitbasis: DRO in ms. Der Marker liegt in den WAV-Aufnahmen 2,033–2,062 s nach `START` (erster Ton im WAV, WAV-Beginn laut
  Protokoll 1,435 s vor `START`); die Probe nimmt 2,05 s und verschiebt alle Tastenzeiten der Folgen um Marker(Lauf) − 2,05 s.

**Nachspielen (Probe):** RefEmu: `OriginalProgram.Start(runFxDriver: true)`, Code-Abfrage mit den Standardziffern bei 14 s,
Tasten als Scancodes, Bild für Bild (`FrameNumber`) mit `WARTEFARBE` auf dem gerenderten Bild (Toleranz 24 je Kanal wie
`steuern.py`). Port: Uhrwert des RefEmu-Laufs (`time()` an `21FD:01CE`, hier `2847C48B`) und Menütasten nach gleich vielen
Menüdurchläufen (`random(1)` an `192D:0345`/`1AAD`) – dann ist es **dieselbe Partie** wie im RefEmu (gleiche 660 Effektaufrufe
in Woche 0, s. §2.5). DOSBox spielt eine andere Partie (Zufall aus der Uhr): gegen DOSBox nur feste Abläufe Schreibung für
Schreibung, sonst Struktur.

## 2. Ton (Hörstellen)

### 2.1 H1 Vorspann `TRADINTR` (`h1-vorspann`)

| Vergleich ab Marker | Schreibungen | gleich in Folge | Zeit DRO − Spur | Registerstand am Marker |
|---|---|---|---|---|
| DRO gegen RefEmu (`ToneProbe`, 230 s nach dem Menü) | 15 783 / 15 783 (210,912 s) | 100,00 % | Median −0,6 ms, max 3,8 ms | gleich |
| DRO gegen Port | 15 783 / 15 783 (210,914 s) | 100,00 % | Median −1,3 ms, max 9,7 ms | gleich |

Nach dem Stück (210,9 s ab Marker) schreiben alle drei nichts mehr: DOSBox bis zum Mitschnittende (≈ 37 s), RefEmu und Port bis
Laufende (≥ 19 s). → Auffälligkeit 1, §4.

### 2.2 H2 Menümusik `TRADMENU` nach Rücktaste (`h2-menue`)

| Abschnitt | Vergleich | Schreibungen | gleich | Zeit | Bemerkung |
|---|---|---|---|---|---|
| Vorspann bis ENTER (27,9 s) | DRO – RefEmu | 1948 / 1941 | 1941 (100 % der Spur) | −14 ms (konstant) | RefEmu-ENTER 0,1 s früher |
| Vorspann bis zum ENTER des Ports (12,8 s) | DRO (`h2-h6-partie`) – Port | 730 / 730 | 100 % | max 2,6 ms | |
| Menümusik ab Bilanz Woche 1, 63 s | DRO – RefEmu | 3427 / 3426 | 3424 (99,91 %) | +356 ms (konstant, Marker) | 3 Blöcke in den ersten 0,8 s |
| dasselbe | DRO – Port | 3427 / 3417 | 3359 (98,02 %) | +330 ms (konstant) | s. u. |

Port gegen DRO: 13 Blöcke, alle in den ersten 0,45 s sowie bei 14,05 s, 14,27 s (Kanal 2, 1) und 42,17 s (Kanal 6). Port gegen
RefEmu (dieselbe Partie) zeigt dieselben Stellen. **Erklärt, keine Abweichung:** Der Treiber schreibt beim ersten Ton eines
Kanals dessen gespeicherten Blockwert zurück (`BlockShadow`). Im Original und im RefEmu stammt er vom Vorspann, der bis zum
ENTER bei 28 s lief (Kanal 2: `A2=42 B2=0E`); im Port drückte die Probe ENTER schon bei 12,9 s (gleiche Menüdurchläufe), dort
hatten Kanal 1 und 2 noch nicht gespielt (`B2=00` → Grundwert `57/FD`). Die Abweichung kommt aus der Probe, nicht aus dem Port.

### 2.3 H3 erster Effekt beendet die Musik

Stoppfolge (Key-off aller Kanäle, `BD=00`, TL 3Fh auf alle Operatoren) nach dem ENTER: DOSBox 0,30 s (`h2-menue`) bzw. 0,29 s
(`h2-h6-partie`) nach der gesendeten Taste, RefEmu 0,10 s, Port 0,12 s. Gleiche Schreibungen nach dem Weglassen der wertgleichen.
Die 0,2 s mehr bei DOSBox sind Eingabeverzug (dieselbe Größe bei H7: 0,29 s gegen 0,14 s) plus Unsicherheit des Markers
(±0,03 s); kein Befund.

### 2.4 H6 Endmusik `TRAD_END` (`h2-h6-partie`, F10 ab der Bilanz Woche 1)

| Vergleich (145 s ab dem ersten Key-on der Endmusik) | Schreibungen | gleich | Zeit |
|---|---|---|---|
| DRO – RefEmu | 14 147 / 14 147 | 14 146 (99,99 %) | Median −6,8 ms, max 7,8 ms |
| DRO – Port | 14 147 / 14 155 | 14 063 (99,41 %) | −62 ms (konstant) |

Port-Blöcke: 30 von 32 in den ersten 2,2 s, je einer bei 14,0 s und am Ende – dieselbe Ursache wie in §2.2 (Blockwerte aus
dem kürzeren Vorspann des Probelaufs). Die Kennfolge `A=57 B=FD B=DD` steht in allen drei Folgen gleich oft (7).

### 2.5 H4/H5 Effekte der Woche 0

DOSBox spielt eine andere Partie; Struktur:

| Größe | DOSBox | RefEmu | Port |
|---|---|---|---|
| Anschläge (alle Aufnahmen) | 18 240, davon unbekanntes Instrument: **0** | Bibliothek: alle RefEmu-/Port-Läufe, 6 weitere Port-Partien | – |
| Instrumente je Aufnahme | H1 37, H2 71, H2–H6 125, H7 15, A059 51 | – | – |
| ENTER → Bilanz Woche 1 (s) | 172,6 · 191,5 · 180,1 (drei Partien) | 170,7 (h2) · 174,0 (h7) | 148,7 · 151,7 (dieselben Partien wie RefEmu) |

**Port gegen RefEmu, dieselbe Partie (Woche 0 von `h2-menue`):** 660 Effektaufrufe `21A7:0054`, Folge der Effektnummern
gleich (660/660). OPL-Schreibungen 18 183 / 18 259, gleich in Folge 17 887 (98,4 %). Anschläge 1205 / 1202, davon 1196 in
gleicher Folge. Unterschiede:

- **Zeit (#426):** Der Port ist am Ende der Woche 22,1 s voraus. Der Abstand wächst in Sprüngen von 1,7–2,5 s an 13 Stellen
  (Szenenwechsel), dazwischen bleibt er gleich. Beispiel neue Partie: RefEmu ändert das Bild 2,0 s nach dem ENTER, der Port nach
  0,03 s; erster Effekt danach RefEmu +5,71 s, Port +3,20 s. Das ist die Rechen- und Ladezeit des Originals (Entpacken, Bildaufbau),
  die der Port nicht hat. DOSBox (andere Partien) liegt mit 173–192 s im Bereich des RefEmu.
- **Doppelaufruf in einem Bild (#427):** Effekt 07 wird zweimal kurz nacheinander angefordert (RefEmu 49,7276 s und 49,7296 s).
  Im Original fällt ein Zeitgebertick dazwischen: zwei Anschläge 13,7 ms auseinander. Der Port führt beide Anforderungen im selben
  Tick aus: ein Anschlag. Zweimal in der Woche (Kanal 2), dazu ein Snare-Anschlag; die übrigen Blöcke sind dieselben Töne mit einem
  Tick Versatz. Widerspricht A031 („nichts im selben Bild hängt davon ab“) für die Tonausgabe.

### 2.6 H7 Ton aus

DRO gegen RefEmu: 2094 / 2082 Schreibungen, 2081 gleich (99,4 % der DRO; der Rest ist die Musik in den 0,16 s, die DOSBox die
Taste später sieht). Letzte Schreibung nach F7: DOSBox 0,29 s nach der gesendeten Taste (30,248 s ab Marker), RefEmu 0,14 s,
Port 0,15 s (Effekt 02 und Stopp); danach in allen drei **keine Schreibung** bis zur Bilanz Woche 1 (DOSBox 180 s, RefEmu und
Port je ≥ 170 s). H7 gleich.

## 3. Bildtakt an festen Wartestellen (A059)

Quelle: `a059-bildtakt-2-bildwechsel.csv` (DOSBox, 70,086 Hz) gegen die Bildwechsel derselben Folge im RefEmu (jedes Bild
an der Bildgrenze, 70 Hz) und im Port (je Host-Bild), gleiche Zählung wie `bildwechsel.py` (RGB, Paletten zählen).

| Abschnitt | DOSBox | RefEmu | Port |
|---|---|---|---|
| Ladebild, Blende beim Start | 6 Wechsel im Abstand 2 | 6 im Abstand 2 | – (kein Ladebild in diesem Ablauf) |
| Code-Abfrage einblenden | 4 im Abstand 3, Text 5 im Abstand 4 | gleich | – (R4 F1 = B) |
| Hauptmenü, Blende | Abstand 3 bzw. 4, gleich | gleich | gleich RefEmu |
| Wartefolgen mit Abstand 4–6 (≥ 8 Wechsel) | 367 Wechsel: 4:16, 5:313, 6:38 (Mittel 5,06) | 248: 4:14, 5:226, 6:8 (4,98) | 280: 4:35, 5:244, 6:1 (4,88) |
| 5-Bild-Warteschleife Woche 0 (≈ 15 s nach ENTER) | 5, jedes 5. bis 6. Mal 6 | 151 × 5 | 151 × 5 |
| Blenden Wochenschritte (8 × Abstand 4) | 44444444 | 44444444 | 54444444 (erster Abstand hängt am Bild davor) |
| Wechsel insgesamt (RefEmu–Port, 135 s, dieselbe Partie) | – | 1218 | 1380; 725 gleich in Abstand und Zeilen |

**Ergebnis:** An den festen Wartestellen (Blenden, Warteschleifen, Schreibmaschinentext, Wochenschritte) sind die Abstände
in Bildern im Port gleich dem RefEmu. Die DOSBox-Aufnahme zeigt dieselben Abstände bis auf +1 Bild an einzelnen Stellen
(Deutung: langsamere Rechnung, nicht nachgestellt; Review R12 P3-2). Die 6er bei DOSBox (≈ 10 %) und die 6/4-Paare im RefEmu entstehen,
wenn die Arbeit einer Schleife über einen Rücklauf hinausreicht – das hängt an der Rechengeschwindigkeit (DOSBox mit
`cycles=fixed 3000` ist etwas langsamer als der RefEmu mit 3 000 000 Befehlen/s: lange Wartestellen beim Start 17/15, 19/16,
29/24, 866/851 Bilder). **A059 bestätigt:** Ein Tick als 70-Hz-Bild ergibt dieselben Abstände; Klasse E in
`restliste-klassen.csv` mit Verweis hierher.

Nicht zu A059 gehörende Unterschiede Port – RefEmu (dieselbe Partie), alle aus der fehlenden Rechenzeit (#426):

- Lange Wartestellen kürzer: z. B. Szenenwechsel 145 Bilder (RefEmu) gegen 8 (Port), neue Partie 2,0 s gegen 0,03 s.
- Bildaufbau über mehrere Bilder im Original (z. B. neue Partie: 101, 151, 187, 196 Zeilen in vier aufeinanderfolgenden Bildern),
  im Port in einem Bild.
- Bei Palettenblenden mit Abstand 3 zeigt der RefEmu ein Zwischenbild ein Bild nach jedem Schritt, der Port nicht.

## 4. Auffälligkeiten aus #424

| Nr. | Auffälligkeit | Original (DOSBox/RefEmu) | Port | Ergebnis |
|---|---|---|---|---|
| 1 | Keine Menümusik nach dem Vorspann ohne Taste | DOSBox still ab 210,9 s nach Marker (≈ 226 s nach `START`) bis Ende; RefEmu ebenso | keine Schreibung nach 210,914 s bis Laufende | **gleich.** `1777:013B` startet Stück 1 nur beim nächsten Durchlauf von `main` (nach einer Partie bzw. dem Abbruch); das Hauptmenü `192D:0007` fragt den Treiber nicht (`TON.md` §6). Die Nutzeraufnahme vom 28.11. mit Menümusik war ein anderer Ablauf; das frühere Hörurteil H1 (#285) bezog sich auf ihn. |
| 2 | Ton-Beginn ≈ 2,0 s nach Spielstart | DOSBox 2,033–2,062 s nach `START`; RefEmu 1,827 s nach Programmstart (FXDRIVER + `T.EXE`; Fn 01 bei 1,784 s) | erster Key-on 0,014–0,055 s (erster Tick) | Differenz DOSBox – RefEmu ≈ 0,2 s = Start über `TRADERS.BAT`. **Port 1,77 s früher:** Rechenzeit des Programmstarts fehlt (#426). |
| 3 | F10 wirkt erst nach der Roboterphase | RefEmu: F10 gehalten ab der Bilanz (200,5 s), Endprüfung `20B3:0005` bei 247,1 s, Endmusik 263,8 s | F10 ab 161,6 s, Endmusik 216,8 s; `EndCheck` liest die gehaltene Taste 44h nur im Aufruf 19 | **gleich.** Ein kurzer Druck vor Aufruf 19 geht in beiden verloren. |
| 4 | „Bye Bye“ vor 190 s | Wege zum Abbau `1777:018C` mit Meldung `DS:093E` („Bye Bye“): Hauptmenü mit Q (Rückgabe 0) oder Endprüfung mit Rückgabe 1 (F10 gehalten oder ein Vermögen ≥ Ziel bzw. negativ); jeder davon nach dem Endbild nur mit einer Taste | gleiche Wege: `MainMenu` Q, `EndCheck` | **Nicht reproduziert.** Endprüfung der Woche 0 liegt ≈ 55 s nach ENTER; in 60 Port-Partien (Uhrwerte `2847C48B` + 7919·i) Vermögen nach Woche 0 zwischen 729 und 948, nie Partieende, Ziel ≥ 10 000: Ende in Woche 0 nicht erreicht. Ohne Aufnahme des Laufs bleibt die Ursache offen (Vermutung: andere Folge im Probelauf). |

## 5. Grenzen

- **Probe nicht eingecheckt:** Die Läufe von RefEmu und Port mit den Tastenfolgen macht ein lokaler Test (`DosboxProbe`,
  Umgebungsvariable `DOSBOX_PROBE_OUT`); `tests/` liegt außerhalb der Dateigrenzen der Spur und `Traders.Tools` darf weder
  `Traders.App` noch `Traders.RefEmu` referenzieren (`check-architecture.py`, Blätter). Quelltext im PR #425 (Kommentar), zum
  Einchecken durch die Leitstelle. Die Werkzeuge in `tools/dosbox/` laufen auf jeder Spur im Format von `ToneProbe`.
- Eine DOSBox-Aufnahme ist eine andere Partie als RefEmu und Port; Schreibung für Schreibung nur für feste Abläufe (Vorspann,
  Menü- und Endmusik, Ton aus). Effekte der Woche nur als Struktur (Instrumente, Anschläge, Dauer).
- Effektnummern lassen sich aus der DRO nicht eindeutig ablesen (viele Effekte teilen Instrumente); die Prüfung „kein unbekanntes
  Instrument“ ist darum notwendig, nicht hinreichend.
- Zeitbezug DOSBox: Marker aus dem WAV ±0,03 s, Eingabeverzug von DOSBox ≈ 0,15–0,2 s; DRO in ms. `cycles=fixed 3000` ist nicht
  genau die Rechengeschwindigkeit des RefEmu.
- Der Port lief ohne Tongerät (Schreibungen wie `HostSound.Written` sie liefert); Synthese und Host-Takt sind nicht Teil dieses
  Vergleichs (`TON.md` §6).
- Werkzeug-Folgearbeiten aus #424 (`bildwechsel.py`, `steuern.py`) liegen außerhalb der Dateigrenzen dieser Spur.

- **Seit #537 (31.12.2026)** korrigiert der Port die Seitenwahl der Computer im Handel (`141D:0397`). Aufnahmen und Messwerte vom Handel an
  (ab Woche 0 der Vorgabepartie) stammen vom unveränderten Original; ein neuer Lauf des Ports nimmt dort einen anderen Verlauf. Gemessen in §8.

## 6. Nachstellen

```bash
python3 -I tools/dosbox/dro.py <ref>/audio/dosbox-0.74-3/h1-vorspann.dro
TON_PROBE_OUT=<o> TON_PROBE_SECONDS=230 TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter ToneProbeRuns
python3 -I tools/dosbox/vergleich.py folge <ref>/audio/dosbox-0.74-3/h1-vorspann.dro <o>/refemu-opl.txt
python3 -I tools/dosbox/vergleich.py folge <ref>/audio/dosbox-0.74-3/h1-vorspann.dro <o>/port-opl.txt
# mit der Probe (PR #425): DOSBOX_PROBE_OUT=<p> … --filter DosboxProbeRuns, dann z. B.
python3 -I tools/dosbox/vergleich.py folge <ref>/audio/dosbox-0.74-3/h2-h6-partie.dro <p>/refemu-h2-h6-partie-opl.txt --dro-ab 286 --ab 263.82 --bis 145
python3 -I tools/dosbox/vergleich.py folge <p>/refemu-h2-menue-opl.txt <p>/port-h2-menue-opl.txt --dro-ab 29.88 --ab 12.99
python3 -I tools/dosbox/vergleich.py anschlaege <ref>/audio/dosbox-0.74-3/*.dro --bibliothek <p>/*-opl.txt
python3 -I tools/dosbox/vergleich.py bildtakt <ref>/videos/dosbox-0.74-3/a059-bildtakt-2-bildwechsel.csv <p>/refemu-a059-bildtakt-bildwechsel.csv --bis 47
```

## 7. Bewegte Abläufe: Bildabstände RefEmu gegen Port (#426, Fixlauf `fix/ladepausen`)

Frage aus der Nutzerentscheidung zu #426: Fehlt dem Port nur Zeit an Szenenwechseln (Ladepausen), oder sind auch Bewegungen
schneller als im Original? Bezug „Original“ ist der RefEmu mit 3 000 000 Befehlen/s; DOSBox dient nur als Gegenprobe.

**Verfahren.** Dieselbe Partie in RefEmu und Port (Uhrwert `2847C48B`, Menütasten nach gleich vielen Menüdurchläufen wie §1):
`h2-h6-partie` (Woche 0, Woche 1 bis zur Endprüfung, Endbilder und Rang nach F10) und `roboter` (Stufe 3 über F6, F1: ROBOT
BATTLE an, Piratenstärke 3, Roboterrhythmus 1; 2500 s, Wochen 0–12 im RefEmu, Roboterphase mit Kampf in den Wochen 1–9, sieben
Piratenangriffe auf Raketen, Effekt (2, 15h)). Die erweiterte Probe (Quelltext im PR) schreibt je Bildwechsel den laufenden
Wochenaufruf (`1777`-Aufrufstellen; Roboterkampf ab `0EDE:0009`, Endbild ab `20B3:008E`) und einen Hash des gezeigten Bilds
(6-Bit-RGB). `vergleich.py ablaeufe` paart je Wochenaufruf die Bilder über den Inhalt (`difflib`; gleich lange ersetzte Blöcke
der Reihe nach) und vergleicht die Bildabstände (70-Hz-Bilder) zwischen aufeinanderfolgenden Paaren. Eine **Bewegung** ist eine
Folge von ≥ 4 Abständen mit höchstens 8 Bildern in beiden Läufen; ihre **Drift** ist die laufende Summe der Unterschiede
RefEmu − Port ab dem ersten Bild der Bewegung. Drift ≤ 1: gleich schnell (ein Bild Versatz, z. B. 6/4 statt 5/5). Alle übrigen
Unterschiede sind **Pausen** (Szenenwechsel, Laden, Bildaufbau).

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 526 / 267 | 253 (253) | 129 von 240 | 26 (149, 77) | 10 | 13: 10 (7), 10 (7), 10 (7) | 39 (+18) |
| Katastrophen | 576 / 543 | 543 (543) | 522 von 541 | 28 (437, 433) | 3 | 4: 3 (8), 3 (8), 3 (7) | 15 (+137) |
| Anbau (Feld) | 2597 / 2531 | 2531 (2531) | 2341 von 2518 | 52 (2377, 2251) | 4 | 11: 4 (196), 4 (98), 3 (115) | 51 (+12) |
| Wochenereignisse | 161 / 147 | 147 (147) | 143 von 145 | 14 (98, 96) | 3 | 2: 3 (14), 3 (14) | 0 (+0) |
| Stationen, Rakete, Piraten | 2384 / 2251 | 2242 (2242) | 2072 von 2229 | 81 (1853, 1724) | 4 | 9: 4 (17), 4 (16), 3 (13) | 28 (+6) |
| Ernte | 1814 / 1911 | 1723 (1723) | 1627 von 1710 | 64 (1563, 1506) | 4 | 11: 4 (40), 4 (30), 4 (14) | 26 (+11) |
| Roboterphase (Kauf, Feld) | 5142 / 4915 | 4915 (4915) | 4564 von 4905 | 38 (4839, 4535) | 48 | 22: 48 (175), 29 (230), 17 (304) | 37 (+46) |
| Roboterkampf | 2606 / 2508 | 2508 (2508) | 2414 von 2508 | 85 (1277, 1235) | 5 | 8: 5 (21), 5 (19), 4 (19) | 52 (+1) |
| Handel | 11411 / 10608 | 9289 (6281) | 9125 von 9278 | 196 (7605, 7538) | 4 | 40: 4 (119), 4 (119), 4 (119) | 86 (+114) |
| Zusatzphase | 242 / 235 | 235 (235) | 229 von 234 | 6 (196, 194) | 2 | 1: 2 (18) | 3 (+8) |
| Fat Mike | 2090 / 1996 | 1995 (1995) | 1345 von 1984 | 54 (1725, 1195) | 40 | 29: 40 (41), 38 (39), 38 (39) | 109 (+136) |
| Einkauf | 1383 / 1283 | 1283 (1283) | 1228 von 1272 | 36 (965, 947) | 2 | 3: 2 (13), 2 (13), 2 (12) | 26 (+8) |
| Wettbewerb | 623 / 584 | 584 (584) | 522 von 581 | 25 (501, 460) | 5 | 3: 5 (106), 5 (100), 5 (94) | 18 (+137) |
| Endprüfung, Endbilder, Rang | 1740 / 1496 | 1496 (1496) | 1434 von 1495 | 14 (1250, 1222) | 24 | 2: 24 (8), 5 (468) | 33 (+152) |

Spalten: Wechsel je Lauf (Port am Laufende ohne Gegenstück, weil er schneller in spätere Wochen kommt); gepaart (davon mit gleichem
Bild; im Handel zeichnet das Original beim Zuziehen der Blende die untere Zeile ein Bild später, gleiche Zahl und Abstände);
Bewegungen (Abstände in Bewegungen, davon gleich); größte Drift; Zahl der Bewegungen mit Drift > 1 und die drei größten
(Drift, Abstände); Pausen mit Unterschied (größter in Bildern).

**Ergebnis: nicht nur Ladepausen.** Gleich sind die Palettenblenden in Schritten von 4 und die Warteschleifen mit Abstand 5/10
(A059). Gleich ist auch der 2er-Takt des Schreibmaschinentexts außerhalb der unten genannten Folgen. Die Pausen sind höchstens
152 Bilder (2,2 s) länger, das ist #426. Daneben ist das Original **in Bewegungen langsamer**, wo die Rechenzeit eines Schritts über einen
Rücklauf hinausreicht:

- **Fat Mike:** In jeder Woche gibt es eine Folge von 39–41 Wechseln (Zeilen 10–199): RefEmu 3 Bilder je Schritt, Port 2. Die Drift
  beträgt 38–40 Bilder (≈ 0,55 s). Beispiel Woche 0: RefEmu-Bild 11407 → 11506, Port 9035 → 9101, je 33 Schritte.
- **Roboterphase, Kauf (Laden mit laufenden Figuren):** Woche 0 hat 47 Schritte 3 statt 2 neben 120 gleichen. Die Drift beträgt bis
  48 Bilder in 175 Abständen.
- **Wochenbilanz:** Den Bildaufbau in fünf Schritten zeigt der Port in Schritten von 1 Bild. Der RefEmu braucht 3 Bilder je Schritt
  und zeigt dabei Zwischenbilder (Drift 10).
- **Endbild:** Drift 24 in 8 Abständen. Klein (2–5, oft nur beim Einstieg in eine Bewegung): Anbau, Stationen/Rakete/Piraten,
  Ernte, Handel, Wettbewerb, Roboterkampf, Katastrophen, Wochenereignisse, Einkauf, Zusatzphase.

Nach der Nutzerentscheidung ist #426 darum **nicht** als Klasse E einzutragen. Befund: #429 (P2), Entscheidung Nutzer/Leitstelle.
**Gegenprobe DOSBox:** Die Aufnahme `a059-bildtakt-2` reicht nur bis in Woche 0 und ist eine andere Partie. An den
5er-Warteschleifen braucht DOSBox an 38 von 367 Abständen 1 Bild mehr (Review R12 P3-2). Das ist Rechengeschwindigkeit:
`cycles=fixed 3000` ist etwas langsamer als der RefEmu. Die Bildzahl in solchen Bewegungen hängt also am Rechner. Der Port
entspricht einem schnellen Rechner.

Nachstellen (Probe aus dem PR in `tests/Traders.Tests/Sound/DosboxProbe.cs`, nicht eingecheckt, s. §5):

```bash
DOSBOX_PROBE_OUT=<p> DOSBOX_PROBE_ONLY=h2-h6-partie TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter DosboxProbeRuns
DOSBOX_PROBE_OUT=<p> DOSBOX_PROBE_ONLY=roboter DOSBOX_PROBE_KEYS=30:40,33:3B,36:1C,39:1C DOSBOX_PROBE_LANG=2500 \
  TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter DosboxProbeRuns
python3 -I tools/dosbox/vergleich.py ablaeufe <p>/refemu-h2-h6-partie-bildwechsel.csv <p>/port-h2-h6-partie-bildwechsel.csv \
  <p>/refemu-roboter-bildwechsel.csv <p>/port-roboter-bildwechsel.csv --folgen 3   # --details N: abweichende Abstände
```

### 7.1 Stand nach Fixlauf #429, Fortsetzung 1 (Rechenzeit im Host)

Ursache belegt ([docs/routines/0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md)): Ein Rücklaufwarten endet
`1 + ⌊Befehle seit dem vorigen / Bild⌋` Bilder nach dem vorigen (102 269 Warten in drei Läufen, Abweichungen nur an der Grenze).
Der Host bildet das nach (`ComputingTime`, Standard im Fenster, `--ohne-rechenzeit` schaltet ab); die Befehle zählen bisher die
Objekte `23CD:06E9/071C`, die Palettenblende `21FD:03EB` mit `2295:00C5` und `23CD:30D1` (je Differenztest gleich dem Original).
Routinen ohne Zählung tragen nichts bei (A061, Klasse V): Dort ist der Port weiter schneller, nie langsamer.

`h2-h6-partie` nach der Änderung (Werkzeug und Spalten wie oben):

| Ablauf | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 |
|---|---|---|---|
| Wochenbilanz | 4 (21, 12) | 10 | 2: 10 (7), 5 (4) |
| Anbau (Feld) | 8 (297, 271) | 4 | 3: 4 (98), 2 (151), 2 (7) |
| Stationen, Rakete, Piraten | 9 (213, 206) | 2 | 1: 2 (10) |
| Ernte | 10 (132, 123) | 4 | 2: 4 (40), 3 (19) |
| Handel | 17 (740, 737) | 3 | 3: 3 (120), 2 (120), 2 (120) |
| **Fat Mike** | 4 (138, 133) | **4** (vorher 38–40) | 1: 4 (101) |
| Einkauf | 2 (16, 15) | 1 | 0 |
| Endprüfung, Endbilder, Rang | 14 (1250, 1222) | 24 | 2: 24 (8), 5 (468) |

`roboter` (2500 s) nach der Änderung: Fat Mike größte Drift 4 (vorher 40; 10 Bewegungen > 1, je an denselben zwei
Wartestellen), Roboterphase unverändert 48 (Befehlsliste und Steuerung noch ohne Zählung, Schritte an der Grenze), Wochenbilanz
10, Wettbewerb und Roboterkampf 5, übrige 2–4 wie vorher.

Fat Mike: Die Folge mit 3 statt 2 Bildern je Schritt läuft jetzt Bild für Bild wie im RefEmu (Differenztest
`ComputingTimeDifferentialTests`, Wochen 0–2). Die Drift 4 stammt aus zwei Wartestellen davor, die der Port noch nicht zählt:
Bildaufbau über die Befehlsliste (5 statt 2 Bilder) und die Zahlen der Anzeige (2 statt 1). **Offen** (Fortsetzung): Befehlsliste
`0A96:06A8` mit Blits, Text `23CD:05DD`, Linien `23CD:06BE` (Wochenbilanz), Zahlen `2295:0001`, Spiellogik; Roboterkauf an der
Grenze (siehe Befund).

### 7.2 Stand nach Fixlauf #429, Fortsetzung 2 (Zeichenroutinen gezählt)

Gezählt sind jetzt alle Zeichenroutinen: Treiber `23CD` (Text, Blits, Füllen, maskiert, Linien, Pixel, Zustand), Befehlsliste
`0A96` mit Ausführenden und Eintragsroutinen, Hilfen `0A69`, Zahlen `2295:0001` (mit `sprintf`), Seiten `0B67`, Seitenwechsel
und Warten `21FD:051F/0185` – je mit Differenztest der Befehlszahl (Befund
[0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md)). Arbeit nach einem Rücklaufwarten innerhalb einer Routine
(DAC nach der Blende) zählt wie im Original zum nächsten Bild.

`h2-h6-partie` nach der Änderung (Werkzeug und Spalten wie oben):

| Ablauf | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 |
|---|---|---|---|
| Wochenbilanz | 4 (21, 18) | **0** (vorher 10) | 0 |
| Anbau (Feld) | 8 (297, 274) | 3 | 2: 3 (98), 2 (151) |
| Stationen, Rakete, Piraten | 9 (213, 207) | 1 | 0 |
| Ernte | 10 (132, 125) | 1 | 0 |
| Handel | 17 (740, 740) | **0** | 0 |
| Fat Mike | 4 (138, 135) | **0** (vorher 4) | 0 |
| Einkauf | 2 (16, 16) | 0 | 0 |
| Endprüfung, Endbilder, Rang | 14 (1250, 1227) | 5 (vorher 24) | 1: 5 (468) |

Fat Mike läuft in den Wochen 0–2 Warten für Warten wie im RefEmu, auch Bildaufbau und Anzeige (Differenztest ohne Ausnahmen).
**Offen** (Fortsetzung): Spiellogik des Kerns und Zeitgeber-Interrupts. Roboterkauf (Szenario `roboterkauf`, Probe
`ComputingTimeProbe`, Wochen 0–3): dem Port fehlen je Schritt rund 1 440 oder 3 350 Befehle der Ladenschleife `1C68`, KI
`16D6:06F6` und Tasten `0E9E:000E`, daher noch viele 2er-Schritte des Originals mit 1 Bild; vor dem Roboterkampf rechnet
`1E7E:0004` das Feld (Original 33 Bilder, Port 17). Restdrift Anbau 3 und Endbild 5 ebenfalls Spiellogik (nicht einzeln
belegt). Der Lauf `roboter` (2500 s) ist in dieser Fortsetzung nicht wiederholt.

### 7.3 Stand nach Fixlauf #429, Fortsetzung 3 (Spiellogik Roboterladen, Kampffeld, Interrupts)

Gezählt ist jetzt auch die Spiellogik des Roboterladens (Kern: `1C68`-Ladenschleife mit allen Unterroutinen, KI `16D6:06F6`,
Steuerung `0E9E:000E`, Ton `21A7:0054`; Szene: die eigenen Befehle der Zeichenroutinen von `1C68`; Blendenschleifen `21FD:0185`,
`037D/0329/03B4`), der Aufbau des Kampffelds `1E7E:0004` und der Ladenaufbau als `[APPROX]`-Beträge, die Zeitgeber-Interrupts
als `[APPROX]`-Muster im Host (Befund [0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md)).

Roboterkauf, Szenario `roboterkauf` (FXDRIVER, Probe `ComputingTimeProbe`, Wochen 0–3), Bilder der Wochenaufrufe 18 ohne die
Ladepause am Anfang:

| Woche | Laden (Warten 1 bis zum letzten Seitenwechsel) RefEmu / Port | Ladenaufbau | Kampffeld `1E7E:0004` | Arbeit je Warten im Laden (ohne Interrupts) |
|---|---|---|---|---|
| 0 | 475 / 445 | 7 / 7 | – (kein Kampf) | gleich (421 Warten) |
| 1 | 453 / 453 | 7 / 7 | 33 / 33 (vorher 17) | gleich (433) |
| 2 | 550 / 547 | 7 / 7 | 38 / 39 (vorher 19) | gleich (531) |
| 3 | 492 / 490 | 7 / 7 | 32 / 32 (vorher 16) | gleich (471) |

Nicht gezählt zwischen Laden und Kampffeld: die Übernahme `1C68:03C8`, `21AF:0472`, `006B` und `1C68:000B` selbst (842 Befehle
in der ersten Stufe der Abblende, ohne Wirkung auf die Bildzahl).

Vorher (Fortsetzung 2): Woche 0 im Laden 475 / 430, Kampffelder 33/17, 38/19, 32/16. Belegt ist: Im Laden ist die gezählte
Arbeit jedes Schritts gleich der des Originals ohne Interrupts (Differenztest Wochen 0–3 im Spiel, Bild für Bild in
`RobotShopCostTests`). Der Rest (Woche 0: 30 Bilder, rund jeder vierte Doppelschritt; Wochen 2–3: 3 und 2) kommt von der Länge der
FXDRIVER-Interrupts: Solange Effekte klingen (Laufgeräusch, Kaufgeräusche), ist der Interrupt rund 2 100 Befehle lang und schiebt
Schritte mit 42 200–42 700 gezählten Befehlen über die Bildgrenze. Das Muster des Ports (jeder 24. Interrupt lang) trifft das
nur im Mittel; in Woche 0 ist der Port damit an dieser Stelle **noch schneller** (A065, Klasse V). Weg: die Befehle der
Effektmaschine des Ports (`Traders.Audio.Effects.EffectMachine`, `0000:0732`) je Tick zählen und als Interruptlänge nehmen.

`h2-h6-partie` und der Lauf `roboter` (`vergleich.py ablaeufe`) sind in Fortsetzung 3 nicht wiederholt (Zeit); die Werte aus
§7.2 gelten für alle Abläufe außer dem Roboterkauf, dessen Spiellogik erst jetzt zählt.

### 7.4 Stand nach Fixlauf #429, Zusatz-Fortsetzung 1 (Interrupts mit der Effektmaschine, A065)

Die Zeitgeber-Interrupts des Modells führen jetzt den Ton-Tick des Hosts aus; ihre Länge ist `27C6:03E4` mit der **gezählten**
Befehlszahl der Effektmaschine je Tick (`0000:0732`, Differenztest je Tick), und ein Effekt wirkt ab seiner Stelle in der Arbeit
(Befund [0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md)). Roboterkauf (Szenario `roboterkauf`, Laden je Woche,
RefEmu / Port): Woche 0 **475 / 477** (vorher 445), Woche 1 453 / 453, Woche 2 550 / 550 (vorher 547), Woche 3 492 / 492 (vorher
490). Einzelne Schritte an der Bildgrenze liegen ±1 Bild (eigene Interruptphase des Ports, A066); in keiner Woche ist der Port
im Laden schneller.

`h2-h6-partie` (Werkzeug und Spalten wie oben; dieser Ablauf enthält keine Roboterphase, Werte wie §7.2):

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 79 / 39 | 37 (37) | 29 von 35 | 4 (21, 18) | 0 | 0 | 3 (+1) |
| Anbau (Feld) | 328 / 322 | 322 (322) | 289 von 320 | 8 (297, 274) | 3 | 2: 3 (98), 2 (151) | 8 (+2) |
| Stationen, Rakete, Piraten | 274 / 261 | 260 (260) | 248 von 258 | 9 (213, 207) | 1 | 0 | 4 (+4) |
| Ernte | 170 / 156 | 156 (156) | 143 von 154 | 10 (132, 125) | 1 | 0 | 4 (+1) |
| Handel | 1058 / 982 | 882 (590) | 872 von 881 | 17 (740, 740) | 0 | 0 | 9 (+114) |
| Fat Mike | 166 / 158 | 158 (158) | 153 von 157 | 4 (138, 135) | 0 | 0 | 1 (+1) |
| Einkauf | 50 / 42 | 42 (42) | 39 von 41 | 2 (16, 16) | 0 | 0 | 2 (+1) |
| Endprüfung, Endbilder, Rang | 1740 / 1496 | 1496 (1496) | 1441 von 1495 | 14 (1250, 1227) | 5 | 1: 5 (468) | 31 (+140) |

`roboter` (2500 s, Wochen 0–12):

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 447 / 228 | 216 (216) | 171 von 205 | 22 (128, 107) | 0 | 0 | 13 (+1) |
| Katastrophen | 576 / 543 | 543 (543) | 524 von 541 | 28 (437, 433) | 3 | 2: 3 (8), 3 (8) | 13 (+137) |
| Anbau (Feld) | 2269 / 2209 | 2209 (2209) | 2071 von 2198 | 44 (2080, 1996) | 3 | 4: 3 (90), 2 (196), 2 (75) | 43 (+2) |
| Wochenereignisse | 161 / 147 | 147 (147) | 143 von 145 | 14 (98, 96) | 0 | 0 | 0 (+0) |
| Stationen, Rakete, Piraten | 2110 / 1990 | 1982 (1982) | 1831 von 1971 | 72 (1640, 1531) | 1 | 0 | 31 (+5) |
| Ernte | 1644 / 1755 | 1567 (1567) | 1493 von 1556 | 54 (1431, 1389) | 3 | 3: 3 (90), 2 (154), 2 (73) | 21 (+1) |
| Roboterphase (Kauf, Feld) | 5142 / 4915 | 4915 (4915) | 4610 von 4905 | 38 (4839, 4559) | 12 | 14: 12 (293), 11 (215), 10 (215) | 15 (+1) |
| Roboterkampf | 2606 / 2508 | 2508 (2508) | 2421 von 2508 | 85 (1277, 1242) | 4 | 4: 4 (21), 4 (19), 3 (19) | 52 (+1) |
| Handel | 10353 / 9626 | 8407 (5691) | 8282 von 8397 | 179 (6865, 6827) | 2 | 5: 2 (113), 2 (113), 2 (113) | 77 (+114) |
| Zusatzphase | 242 / 235 | 235 (235) | 229 von 234 | 6 (196, 194) | 1 | 0 | 3 (+2) |
| Fat Mike | 1924 / 1838 | 1837 (1837) | 1776 von 1827 | 50 (1587, 1549) | 1 | 0 | 13 (+136) |
| Einkauf | 1333 / 1241 | 1241 (1241) | 1216 von 1231 | 34 (949, 949) | 0 | 0 | 15 (+2) |
| Wettbewerb | 623 / 584 | 584 (584) | 525 von 581 | 25 (501, 463) | 1 | 0 | 18 (+137) |

**Rückstand des Originals in Bewegungen (Drift > 1), Ursache je Ablauf** (Probe `ComputingTimeProbe`/`RetraceCostScenarioProbe`
mit `CALL_PROBE_LABEL`, Arbeit je Warten RefEmu ohne Interrupts gegen Port):

- **Roboterphase** (Drift 12, vorher 48): Der Laden ist ausgeglichen; die Drift kommt aus dem Roboterkampf danach, der noch im
  Wochenaufruf 18 läuft (`0535:000A`): je Schritt `12C8:003B` (31 700–37 100 Befehle), `12C8:0539` (bis 33 800), `0535:041F`
  (1 904 je Roboter), `0535:031E` (2 126–2 388) ungezählt – dort braucht das Original 2 Bilder, der Port 1.
- **Anbau** (Drift 3): je Schritt `0E9E:037A` (370), `0609:047B` (Cursor, mit dem Zug des Computers `135D:000E` bis 13 500),
  `0609:064D` (bis 2 900), `0609:1FE0` (128) ungezählt; Bildaufbau (Warten 40) 27 000 Befehle zu wenig.
- **Ernte** (Drift 3 in `roboter`, 1 in `h2-h6-partie`), **Katastrophen** (3), **Roboterkampf** (4), **Handel** (2 in `roboter`),
  **Endbilder/Rang** (5): Spiellogik der Phasen (nicht einzeln belegt); die Endmusik ist es nicht (Gegenprobe lokal: Länge der
  Musik-Interrupts 5 statt 1 394 ändert die Drift nicht).

Gleich schnell (Drift ≤ 1 in beiden Läufen): Wochenbilanz, Stationen, Fat Mike, Einkauf, Wettbewerb, Wochenereignisse,
Zusatzphase. Offen bleibt A063 (Spiellogik der übrigen Phasen); `Fixes #429` daher noch nicht.

### 7.5 Stand nach Fixlauf #429, Zusatz-Fortsetzung 2 (Aufstellung im Aufruf 18)

Gezählt ist jetzt die Aufstellung des Roboterkampfs im Aufruf 18 (`0535:000A`): die Lineup-KI `12C8` (Planung `003B` je
Computer, 31 000–37 000 Befehle; Steuerung `0539` je Durchlauf, bis 34 000 mit der Zielsuche `06D6`), die Schleife `0535:012B`
mit allen Routinen, der Aufbau und die Feldhelfer `1E7E` (Befund [0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md),
Differenztest je Routine). Im ganzen Spiel (Probe `ComputingTimeProbe`, Szenario `roboter`, Wochen 1–9) ist die Arbeit jedes
Wartens der Aufstellung gleich der des Originals ohne Interrupts (Ausnahmen: einmal 2 und einmal 6 Befehle je Woche, einmal 180 in
Woche 9); vorher fehlten je Durchlauf 279–983 Befehle, je Computerplanung bis 37 000.

`roboter` (2500 s, Wochen 0–12; `h2-h6-partie` unverändert wie §7.4, dieser Ablauf enthält keine Roboterphase):

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Roboterphase (Kauf, Feld) | 5142 / 4915 | 4915 (4915) | 4640 von 4905 | 38 (4839, 4588) | 5 (vorher 12) | 5: 5 (293), 4 (215), 3 (215) | 14 (+1) |
| Roboterkampf | 2606 / 2508 | 2508 (2508) | 2424 von 2508 | 85 (1277, 1242) | 4 | 4: 4 (21), 4 (19), 3 (19) | 49 (+1) |

Alle anderen Abläufe wie §7.4 (Anbau 3, Ernte 3, Katastrophen 3, Handel 2).

**Rest in der Roboterphase (Drift 5): Interruptphase, nicht Spiellogik.** Die Bewegungen mit Drift > 1 liegen in der Aufstellung
(Wochen 1, 2, 5, 6, 8; nach der Rechenpause des Kampffelds). Ihre gezählte Arbeit ist Warten für Warten gleich, die Bildzahl der
Aufstellung je Woche RefEmu / Port: 553/549, 549/550, 550/551, 550/550, 553/550, 549/548, 549/548, 553/548, 550/550. Ein
Durchlauf mit Computern kostet 42 400–43 500 Befehle, also genau an der Bildgrenze (42 856); ob er 1 oder 2 Bilder braucht,
entscheiden die Zeitgeber-Interrupts in seinem Fenster. Deren Summe weicht je Woche um −35 % bis +37 % ab (Port eigene Phase,
A066; vorheriger Handler mit Musik als Mittelwert, A073), in Woche 8 hat der Port 44 050 statt 67 279 Interruptbefehle in der
Aufstellung. Weg, falls die Drift weg soll: die Interruptphase des Ports an die Zeit des Originals binden (Ladepausen des
Originals als Zeit mitzählen) und die Musik-Ticks des Treibers zählen – Entscheidung Nutzer (A066 ist Klasse K).

Offen bleibt A063 für Anbau (`0609:03E0` mit `0E9E:037A`, `047B`/`135D:000E`, `064D`, `1FE0`, `0EA1`, `215E`; Bildaufbau
Warten 40: 27 000–31 000 Befehle zu wenig; Probe Szenario `roboterkauf`, Aufruf 8: je Durchlauf ohne Zug 546–554 Befehle zu
wenig), Ernte, Katastrophen, Roboterkampf `0EDE` (nach der Aufstellung zuerst 21 400–21 800 Befehle zu wenig, dann je
Durchlauf 1 133), Handel, Endbilder; `Fixes #429` daher noch nicht.

### 7.6 Spur `rechenzeit-rest`, Teil 1: Phase der Zeitgeber-Interrupts in der Aufstellung (A066, PR #432)

Aufstellung im Aufruf 18, Szenario `roboterwochen` (wie `roboter`, 2 500 s; Probe `ComputingTimeProbe` mit
`RETRACE_PROBE_SCENARIO=roboterwochen RETRACE_PROBE_WEEKS=10`), Bilder je Woche RefEmu / Port (Stand Base `2d2c7ff`): 554/550,
551/551, 552/552, 551/551, 554/551, 550/549, 550/549, 765/760, 551/551. Die gezählte Arbeit ist Warten für Warten gleich.

**Befund:** Die Abweichung ist keine fehlende Arbeit, sondern die Phase der Interrupts, und die des Originals schwankt selbst.
Der PIT wird nur beim Start eingestellt (`27C6:03A7`); seine Phase ist die Zeit seit dem Start. Mit verschobener Phase am
Beginn der Aufstellung (Probe `TR_REF_PHASE`, Befund [0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md)) braucht
das Original in Woche 1 549–554 und in Woche 3 551–555 Bilder; der Port liegt bei jeder Phase bei 550–551 bzw. 552, dem
häufigsten Wert des Originals. Die Phase des Originals nachzubilden hieße, jedes Warten seit dem Start Bild für Bild gleich zu
haben (ein Bild verschiebt sie um 661 PIT-Takte), auch die Ladepausen, die nach A064 kürzer sein dürfen. ±2 Bilder je Woche
gegen einen RefEmu-Lauf ist für die Aufstellung damit nicht sicher erreichbar: **Entscheidung Nutzer** (PR #432).

### 7.7 Spur `rechenzeit-rest`, Teil 2: Anbau ganz gezählt (A063, PR #432 Fortsetzung 1)

Anbau (Aufruf 8), Szenario `roboterkauf`, Wochen 0–3 (Probe `ComputingTimeProbe` mit `RETRACE_PROBE_CALL=8`): gezählt sind
jetzt auch die Computerwahl `135D:000E` (mit `00AC`, `02BD`, `05AF`, `06A1`, `0851`, `0480`, `04F5`, `0A59`), die Behandler von
`064D` (`069F`, `07D6`, `096A`, `0AEF` mit `0EDD`, `10D2`, LDIV, `135D:0935`/`0AB3`), die eigenen Befehle der Zeichenroutinen
des Spiels (`0C73`, `1854`, `1A03`, `1A97`, `1AC0`, `1C83`/`1CB1` mit `1540`/`1CF4`) und der Feldaufbau `0609:00D6` (`21FD:026C`,
`11E7`, Rangliste `0825:06CB`, `0160`, `1BE5` mit `1256`/`13C5`, `0204`, `1EA3`, `032A`), dazu `0A96:0C3F` in der Ausgabe.
Ergebnis: alle 4 583 Warten ohne Ladepause mit derselben Arbeit und Bildzahl wie das Original (vorher 94–97 % gleich, Warten
40 und 3–4 Computerwahlen je Woche ein Bild kürzer).

Folge für den Roboterkauf (Aufruf 18) derselben Partie: Die Phase der Zeitgeber-Interrupts des Ports am Laden verschiebt sich
(der Anbau davor ist jetzt so lang wie im Original); Woche 0 hat 478 statt 475 Bilder (vorher 477), jede abweichende Stelle
mit gleicher Arbeit an der Bildgrenze (sechsmal +1, dreimal −1). Das ist A066 (Entscheidung Nutzer offen); die Toleranz des
Tests `Robot_purchase_counts…` ist dafür auf +3 gesetzt. *Überholt durch §7.8:* Die Nutzerentscheidung vom 11.12.2026 (Spanne
des Originals ±1) ersetzt diese Toleranz; A066 ist E.

### 7.8 Spur `rechenzeit-rest`, Teil 1 erledigt: Spanne des Originals über die Interruptphase (A066 E, PR #432 Fortsetzung 2)

Nutzerentscheidung 11.12.2026 (Weg a): Der Port muss je Woche innerhalb der Spanne liegen, die das Original selbst über die
Interruptphase zeigt, ±1 Bild. Der Test `ComputingTimeDifferentialTests.Robot_phase_takes_frames_within_the_span…` wiederholt
das Original (Szenario `roboterwochen`) ab einer Momentaufnahme am Beginn jedes Ladens und jeder Aufstellung mit 16 Phasen des
nächsten Interrupts (Abstand 1 024 PIT-Takte; mit 32 Phasen nur Laden Woche 0 breiter, 475–478). Bilder Spanne des Originals /
Port:

| Woche | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
|---|---|---|---|---|---|---|---|---|---|---|
| Laden | 475–477 / 476 | 453–454 / 454 | 549–552 / 550 | 492–494 / 492 | | | | | | |
| Aufstellung | | 545–550 / 546 | 546–550 / 548 | 547–551 / 549 | 545–549 / 545 | 545–550 / 544 | 545–550 / 545 | 545–550 / 546 | 756–761 / 757 | 545–549 / 547 |

Port-Spalte nachgeführt (Review-P3-2 zu #432): Stand PR #434 nach den Teilen 1 und 2 (Wochenbilanz und Ernte ganz gezählt,
dadurch eine andere Interruptphase am Laden), Lauf des Spannentests mit `--logger "console;verbosity=detailed"`; die Spannen
des Originals sind unverändert. Alle Werte in der Spanne ±1 (Woche 5 am Rand).

Alle Wochen innerhalb der Spanne ±1; die feste Toleranz `ShopSlack`/`ShopShort` entfällt.

**Nutzerentscheidung 12.12.2026 (Weg a, PR #434):** Mit den in `rechenzeit-folge` gezählten Teilen 2–4 verschob sich die
Interruptphase weiter; die Aufstellung in Woche 4 brauchte im Port 543 Bilder bei einer Spanne des Originals von 545–549 (Arbeit
je Warten gleich, drei Warten an der Bildgrenze). Seitdem gilt für Laden und Aufstellung die Spanne des Originals **±2 Bilder**
(benannte Konstante `PhaseSpanTolerance` im Spannentest). Lauf zum Head `dddfefd` (vor Teil 5): Laden 476, 454, 550, 493;
Aufstellung 546, 548, 551, 543, 545, 545, 547, 757, 547 – alle innerhalb ±2. Den Stand nach Teil 5 (Handel gezählt, wieder
eine andere Phase in den Wochen ab 1) prüft derselbe Test im Lauf von `tools/pruefen.sh`. Die Bewegungen mit Drift > 1 im
Ablaufvergleich (§7.5) bleiben als Folge der Phase bestehen; sie sind durch die Entscheidung gedeckt.

### 7.9 Spur `rechenzeit-rest`, Endstand (PR #432 Fortsetzung 3, Teil 4)

Gezählt ist jetzt auch der Kopf des Roboterkampfs (`0EDE:0009` bis zum ersten Durchlauf, Befund
[0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md)). Maßstab (Nutzer 11.12.2026): Bewegungen gegen den RefEmu
±2 Bilder; wo das Original selbst mit der Interruptphase schwankt, dessen Spanne ±1 (Aufstellung, §7.8). Lauf wie §7
(`vergleich.py ablaeufe … --folgen 3`), Stand Head dieser Fortsetzung:

`h2-h6-partie`:

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 79 / 39 | 37 (37) | 29 von 35 | 4 (21, 18) | 0 | 0 | 3 (+1) |
| Anbau (Feld) | 328 / 322 | 322 (322) | 291 von 320 | 8 (297, 274) | 1 | 0 | 6 (+1) |
| Stationen, Rakete, Piraten | 274 / 261 | 260 (260) | 248 von 258 | 9 (213, 207) | 1 | 0 | 4 (+4) |
| Ernte | 170 / 156 | 156 (156) | 143 von 154 | 10 (132, 125) | 1 | 0 | 4 (+1) |
| Handel | 1058 / 982 | 882 (590) | 872 von 881 | 17 (740, 740) | 0 | 0 | 9 (+114) |
| Fat Mike | 166 / 158 | 158 (158) | 153 von 157 | 4 (138, 135) | 0 | 0 | 1 (+1) |
| Einkauf | 50 / 42 | 42 (42) | 39 von 41 | 2 (16, 16) | 0 | 0 | 2 (+1) |
| Endprüfung, Endbilder, Rang | 1740 / 1496 | 1496 (1496) | 1441 von 1495 | 14 (1250, 1227) | 5 | 1: 5 (468) | 31 (+140) |

`roboter` (2500 s, Wochen 0–12):

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 447 / 228 | 216 (216) | 171 von 205 | 22 (128, 107) | 0 | 0 | 13 (+1) |
| Katastrophen | 576 / 543 | 543 (543) | 524 von 541 | 28 (437, 433) | 3 | 2: 3 (8), 3 (8) | 13 (+137) |
| Anbau (Feld) | 2269 / 2209 | 2209 (2209) | 2082 von 2198 | 44 (2080, 2002) | 1 | 0 | 38 (+1) |
| Wochenereignisse | 161 / 147 | 147 (147) | 143 von 145 | 14 (98, 96) | 0 | 0 | 0 (+0) |
| Stationen, Rakete, Piraten | 2110 / 1990 | 1982 (1982) | 1831 von 1971 | 72 (1640, 1531) | 1 | 0 | 31 (+5) |
| Ernte | 1644 / 1755 | 1567 (1567) | 1493 von 1556 | 54 (1431, 1389) | 3 | 3: 3 (90), 2 (154), 2 (73) | 21 (+1) |
| Roboterphase (Kauf, Feld) | 5142 / 4915 | 4915 (4915) | 4618 von 4905 | 38 (4839, 4566) | 5 | 5: 5 (343), 3 (395), 3 (293) | 14 (+1) |
| Roboterkampf | 2606 / 2508 | 2508 (2508) | 2437 von 2508 | 85 (1277, 1255) | 0 (vorher 4) | 0 | 49 (+1) |
| Handel | 10353 / 9626 | 8407 (5691) | 8282 von 8397 | 179 (6865, 6827) | 2 | 5: 2 (113), 2 (113), 2 (113) | 77 (+114) |
| Zusatzphase | 242 / 235 | 235 (235) | 229 von 234 | 6 (196, 194) | 1 | 0 | 3 (+2) |
| Fat Mike | 1924 / 1838 | 1837 (1837) | 1776 von 1827 | 50 (1587, 1549) | 1 | 0 | 13 (+136) |
| Einkauf | 1333 / 1241 | 1241 (1241) | 1216 von 1231 | 34 (949, 949) | 0 | 0 | 15 (+2) |
| Wettbewerb | 623 / 584 | 584 (584) | 525 von 581 | 25 (501, 463) | 1 | 0 | 18 (+137) |

**Gegen §7.4:** Anbau Drift 3 → 1 (Teil 2), Roboterkampf 4 → 0 (Kopf gezählt: die vier Panel-Warten sind wie im Original 2
Bilder), Roboterphase 12 → 5 (Aufstellung gezählt, Rest Interruptphase – durch die Spanne §7.8 gedeckt).

**Über ±2 bleiben** (Folgespur, A063): Ernte 3 (`roboter`), Katastrophen 3 (`roboter`), Endprüfung/Endbilder/Rang 5
(`h2-h6-partie`, eine Folge von 468 Abständen). Ihre Spiellogik ist noch nicht gezählt, ebenso Handel (Drift 2, im Maß) und die
Wochenbilanz vor ihrer Warteschleife (Drift 0, aber Bildaufbau und Wischblende je Warten ungleich, Restliste A063).

### 7.10 Spur `rechenzeit-folge`, Endstand (PR #434 Fortsetzung 3)

Gezählt sind seit §7.9 die Wochenbilanz, die Ernte, die Katastrophen, die zweite Feldrunde, die Endprüfung mit den Endbildern und
der Handel (bis auf die Gebotsplanung `141D:0464` und `141D:0008`, A088); Befund
[0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md). Maßstab (Nutzer 11./12.12.2026): Ladepausen dürfen kürzer sein;
Bewegungen gegen den RefEmu ±2 Bilder; wo das Original selbst mit der Interruptphase schwankt, dessen Spanne ±2 (§7.8, A066).
Lauf wie §7 (`vergleich.py ablaeufe … --folgen 3`), frisch zum Head dieser Fortsetzung:

`h2-h6-partie`:

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 79 / 39 | 37 (37) | 27 von 35 | 4 (21, 17) | 0 | 0 | 4 (+1) |
| Anbau (Feld) | 328 / 322 | 322 (322) | 291 von 320 | 8 (297, 274) | 1 | 0 | 6 (+1) |
| Stationen, Rakete, Piraten | 274 / 261 | 260 (260) | 248 von 258 | 9 (213, 207) | 1 | 0 | 4 (+4) |
| Ernte | 170 / 156 | 156 (156) | 145 von 154 | 10 (132, 125) | 1 | 0 | 2 (+1) |
| Handel | 1058 / 982 | 882 (590) | 874 von 881 | 17 (740, 740) | 0 | 0 | 7 (+114) |
| Fat Mike | 166 / 158 | 158 (158) | 153 von 157 | 4 (138, 135) | 0 | 0 | 1 (+1) |
| Einkauf | 50 / 42 | 42 (42) | 39 von 41 | 2 (16, 16) | 0 | 0 | 2 (+1) |
| Endprüfung, Endbilder, Rang | 1740 / 1496 | 1496 (1496) | 1442 von 1495 | 14 (1250, 1227) | 5 | 1: 5 (468) | 30 (+140) |

`roboter` (2500 s, Wochen 0–12):

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 447 / 228 | 216 (216) | 153 von 205 | 22 (128, 97) | 0 | 0 | 21 (+1) |
| Katastrophen | 576 / 543 | 543 (543) | 523 von 541 | 28 (437, 431) | 1 | 0 | 12 (+137) |
| Anbau (Feld) | 2269 / 2209 | 2209 (2209) | 2082 von 2198 | 44 (2080, 2002) | 1 | 0 | 38 (+1) |
| Wochenereignisse | 161 / 147 | 147 (147) | 143 von 145 | 14 (98, 96) | 0 | 0 | 0 (+0) |
| Stationen, Rakete, Piraten | 2110 / 1990 | 1982 (1982) | 1831 von 1971 | 72 (1640, 1531) | 1 | 0 | 31 (+5) |
| Ernte | 1644 / 1755 | 1567 (1567) | 1504 von 1556 | 54 (1431, 1392) | 1 | 0 | 13 (+1) |
| Roboterphase (Kauf, Feld) | 5142 / 4915 | 4915 (4915) | 4644 von 4905 | 38 (4839, 4592) | 5 | 7: 5 (215), 5 (215), 4 (343) | 14 (+1) |
| Roboterkampf | 2606 / 2508 | 2508 (2508) | 2437 von 2508 | 85 (1277, 1255) | 0 | 0 | 49 (+1) |
| Handel | 10353 / 9626 | 8407 (5691) | 8293 von 8397 | 179 (6865, 6820) | 1 | 0 | 59 (+114) |
| Zusatzphase | 242 / 235 | 235 (235) | 229 von 234 | 6 (196, 194) | 1 | 0 | 3 (+2) |
| Fat Mike | 1924 / 1838 | 1837 (1837) | 1776 von 1827 | 50 (1587, 1549) | 1 | 0 | 13 (+136) |
| Einkauf | 1333 / 1241 | 1241 (1241) | 1216 von 1231 | 34 (949, 949) | 0 | 0 | 15 (+2) |
| Wettbewerb | 623 / 584 | 584 (584) | 527 von 581 | 25 (501, 464) | 1 | 0 | 17 (+137) |

**Gegen §7.9:** Ernte 3 → 1, Katastrophen 3 → 1, Handel 2 → 1 (`roboter`) bzw. 0 (`h2-h6-partie`); Roboterkampf bleibt 0,
Wochenbilanz 0.

**Wochenbilanz: weniger gleiche Abstände als in §7.9** (Review-P3-1 zu PR #434; beide Läufe zusammen 200 → 180 von 240 gleich,
Drift weiter 0). Ursache ist weder die Interruptphase noch ungezählte Logik, sondern die Darstellung der Wischblende `0825:09C9`
(Behebung nicht nötig):
- Belegt (Fixlauf zu PR #434, `ComputingTimeProbe` mit `PROBE_WORK_OUT`, Aufruf 3, Head `4197d47` im Port unverändert): in
  `h2-h6-partie` Wochen 0–1 hat jedes Warten außer der Ladepause dieselbe Bildzahl und dieselbe eigene Arbeit wie das Original;
  in `roboter` (Szenario `roboterwochen`, Wochen 0–10, 3 861 Warten) ebenso, die Arbeit bis auf die Abfrageverschiebung von
  höchstens 13 Befehlen zwischen Nachbarwarten (wie `PollShift` in `Report_wait_loop…`, das `wochen` prüft). Einzige
  Ausnahme: Woche 9 Warten 12 mit 13/14 Bildern bei gleicher Arbeit (554 200), der Port mit 3 362 Interruptbefehlen gegen 2 213
  im Original (Musiktick als Mittel, A073) – ein Bild, keine Logik.
- Das Original zeichnet die Spalten jeder Wischstufe (gut 107 000 Befehle, 3 Bilder je Warten) direkt auf die gezeigte Seite; der
  RefEmu nimmt jedes Bild mitten in dieser Arbeit auf und zeigt Zwischenstände (Wochenbilanz `h2-h6-partie` 79 Bildwechsel gegen 39
  im Port). Der Port zeigt jede Stufe fertig am Ende ihres Wartens. Die Paarung gleicher Bilder trifft im Original das Bild, in dem
  die letzte Spalte gezeichnet ist – oft ein Bild vor dem Wartenende. Beispiel `h2-h6-partie` Woche 1: Abstände der Stufenbilder
  2/2/3/3 (RefEmu) gegen 3/3/3/2 (Port), danach Pause 16/15; von `5A72…` bis `E31B…` sind es in beiden Läufen 26 Bilder.
- Darum heben sich die Abweichungen von ±1 innerhalb der Wischblende auf (Drift 0). Dass §7.9 mehr gleiche Abstände zeigte, lag
  vermutlich an den damals noch falschen Wartelängen (Warten 2/3/10/11, PR #434 Teil 1), die zufällig näher an der Sichtbarkeit
  im Original lagen (nicht einzeln belegt).

**Über ±2 bleiben:**
- Roboterphase (Kauf, Feld) 5 (`roboter`, Folgen von 215 und 343 Abständen): Laden und Aufstellung, deren Bildzahl im Original selbst
  mit der Interruptphase schwankt; der Spannentest (`Robot_phase_takes_frames_within_the_span…`, ±2 um die Spanne über 16 Phasen,
  §7.8) ist grün.
- Endprüfung, Endbilder, Rang 5 (`h2-h6-partie`, eine Folge von 468 Abständen): die Endmusik verlängert im Original Interrupts in
  der Abfrageschleife um 6 000–22 000 Befehle, die das Interruptmodell des Ports nicht zählt (Marker A073 in `HostSound.cs`: der
  vorherige Zeitgeber-Handler mit Musik als Mittel von 1 394 Befehlen); die Arbeit jedes Wartens ist gleich
  (`End_screens_count_the_work_of_the_original`), dort ist der Port ein Bild schneller. A073 ist darum Klasse **V** (Drift über
  ±2; Review-P3-3 zu PR #434). Nutzerentscheidung 13.12.2026: beheben. **Behoben** in Spur `rechenzeit-kampf` Teil 1 (PR #439):
  jeder Musiktick zählt genau, und ein Interrupt über den ganzen Rücklauf verdeckt ihn der Abfrageschleife; das Original
  selbst braucht für Abend und Rangbild über 16 Interruptphasen 4 678–4 686 Bilder, der Port 4 679
  (`End_screens_count_the_work_of_the_original`); die Drift 5 der Folge liegt damit in der Spanne des Originals (Maßstab ±2 um
  die Spanne). Endstand der Tabellen folgt mit Teil 5.

Offen (A063/A088): Logik des Wettbewerbs `1F63:0B03`, aus einem Kampfdurchlauf `150F:07C2`, `0EDE:00F1` und `150F:012E` (seit PR #439 gezählt: `06E4`, `18A0`, `0362`, `23BA`, `1E7E:0BCA`) und das Kampfende (in beiden Läufen
ohne Bildunterschied: Roboterkampf Drift 0, Wettbewerb 1), `141D:0008/0464` (gleiche Bilder in `roboterkauf` Wochen 0–3).

### 7.11 Spur `rechenzeit-kampf`, Endstand (PR #439 Fortsetzung 3, Teil 5)

Gezählt sind seit §7.10 der ganze Roboterkampf (Teil 2), die Gebotsplanung `141D:0008/0464` (Teil 3, A088 entfällt), das echte
Land `0E31:0465` (A085 entfällt), der Musiktick je Tick (Teil 1, A073 behoben) und in Teil 5 das Segment `1F63` (Fat Mike und
Wettbewerb Zweig für Zweig) und die eigenen Befehle von `1C68:000B` mit `006B`/`03C8`; Befund
[0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md). Maßstab wie §7.10. Lauf wie §7 (`vergleich.py ablaeufe …
--folgen 3`, Release), frisch zum Head dieser Fortsetzung (Code-Stand `2c0451a`):

`h2-h6-partie` (gleich dem Stand vor Teil 5, Head `413f429`):

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 79 / 39 | 37 (37) | 27 von 35 | 4 (21, 17) | 0 | 0 | 4 (+1) |
| Anbau (Feld) | 328 / 322 | 322 (322) | 290 von 320 | 8 (297, 273) | 1 | 0 | 6 (+1) |
| Stationen, Rakete, Piraten | 274 / 261 | 260 (260) | 248 von 258 | 9 (213, 207) | 1 | 0 | 4 (+4) |
| Ernte | 170 / 156 | 156 (156) | 145 von 154 | 10 (132, 125) | 1 | 0 | 2 (+1) |
| Handel | 1058 / 982 | 882 (590) | 874 von 881 | 17 (740, 740) | 0 | 0 | 7 (+114) |
| Fat Mike | 166 / 158 | 158 (158) | 153 von 157 | 4 (138, 135) | 0 | 0 | 1 (+1) |
| Einkauf | 50 / 42 | 42 (42) | 39 von 41 | 2 (16, 16) | 0 | 0 | 2 (+1) |
| Endprüfung, Endbilder, Rang | 1740 / 1496 | 1496 (1496) | 1430 von 1495 | 14 (1250, 1220) | 5 | 1: 5 (468) | 35 (+140) |
  Endprüfung, Endbilder, Rang: Drift 5 in 468 Abständen ab RefEmu-Bild 21511 / Port-Bild 18180 (2 Zeilen)

`roboter` (2500 s, Wochen 0–12):

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 447 / 228 | 216 (216) | 153 von 205 | 22 (128, 97) | 0 | 0 | 21 (+1) |
| Katastrophen | 576 / 543 | 543 (543) | 523 von 541 | 28 (437, 431) | 1 | 0 | 12 (+137) |
| Anbau (Feld) | 2269 / 2209 | 2209 (2209) | 2080 von 2198 | 44 (2080, 2000) | 1 | 0 | 38 (+1) |
| Wochenereignisse | 161 / 147 | 147 (147) | 143 von 145 | 14 (98, 96) | 0 | 0 | 0 (+0) |
| Stationen, Rakete, Piraten | 2110 / 1990 | 1982 (1982) | 1831 von 1971 | 72 (1640, 1531) | 1 | 0 | 31 (+5) |
| Ernte | 1644 / 1755 | 1567 (1567) | 1504 von 1556 | 54 (1431, 1392) | 1 | 0 | 13 (+1) |
| Roboterphase (Kauf, Feld) | 5142 / 4915 | 4915 (4915) | 4622 von 4905 | 38 (4839, 4570) | 5 | 5: 5 (215), 4 (293), 4 (215) | 14 (+1) |
| Roboterkampf | 2606 / 2508 | 2508 (2508) | 2439 von 2508 | 85 (1277, 1255) | 0 | 0 | 47 (+1) |
| Handel | 10353 / 9626 | 8407 (5691) | 8294 von 8397 | 179 (6865, 6819) | 2 | 1: 2 (113) | 57 (+114) |
| Zusatzphase | 242 / 235 | 235 (235) | 229 von 234 | 6 (196, 194) | 1 | 0 | 3 (+2) |
| Fat Mike | 1924 / 1838 | 1837 (1837) | 1778 von 1827 | 50 (1587, 1550) | 1 | 0 | 12 (+136) |
| Einkauf | 1333 / 1241 | 1241 (1241) | 1216 von 1231 | 34 (949, 949) | 0 | 0 | 15 (+2) |
| Wettbewerb | 623 / 584 | 584 (584) | 527 von 581 | 25 (501, 464) | 1 | 0 | 17 (+137) |
  Roboterphase (Kauf, Feld): Drift 5 in 215 Abständen ab RefEmu-Bild 19515 / Port-Bild 16341 (10 Zeilen)
  Roboterphase (Kauf, Feld): Drift 4 in 293 Abständen ab RefEmu-Bild 144737 / Port-Bild 130566 (10 Zeilen)
  Roboterphase (Kauf, Feld): Drift 4 in 215 Abständen ab RefEmu-Bild 83146 / Port-Bild 74173 (10 Zeilen)
  Handel: Drift 2 in 113 Abständen ab RefEmu-Bild 164958 / Port-Bild 148839 (2 Zeilen)

**Gegen den Stand vor Teil 5** (`413f429`, gleicher RefEmu-Lauf): Fat Mike 1 776 → 1 778 gleiche Abstände, Pausen ≠ 13 → 12;
Anbau 2 081 → 2 080, Roboterphase 4 621 → 4 622; im Handel eine Folge von 113 Abständen mit Drift 2 (vorher 1) – die geänderte
Arbeit in Aufruf 18 und 26 verschiebt die Phase der Zeitgeber-Interrupts für alles Spätere (A066), die Arbeit jedes Wartens im
Handel ist gleich (`Trade_counts_…`). `h2-h6-partie` ist unverändert (dort liegt die neue Arbeit von Fat Mike unter den
Bildgrenzen).

**Über ±2 bleiben** nur die beiden bekannten Fälle innerhalb der Spanne des Originals über die Interruptphase (A066, E):
Roboterphase (Laden, Aufstellung; `Robot_phase_takes_frames_within_the_span…`) und Endbilder/Rang (`h2-h6-partie`,
`End_screens_count_…`: 4 679 in 4 678–4 686). `packaging/LIESMICH.txt` nennt darum höchstens 2 Bilder (fast überall 1).

**Spielablauf** (Probe P-2, temporär wie in Review #437, nicht eingecheckt: `DosboxProbe.Port` mit Rechenzeit gegen
`--ohne-rechenzeit`, Menütasten an den Menüdurchläufen des ersten Laufs): je Wochenwechsel `DS:10D2` und SHA-256 des DGROUP in
`roboterkauf` und `wochen` Wochen 0–4 gleich (Woche 4 `8B2EB969` bzw. `3AFBCCF1`), Tonbefehle ohne Tick im gemeinsamen Teil
gleich (5 239/5 263 bzw. 3 867/3 871); dieselben Werte wie zum Stand vor Teil 5.

**Restliste (A063, weiter V):** Fat Mike, Wettbewerb und `1C68:000B` sind je Warten genau. Die Messung dieser Fortsetzung
(`roboterkauf` Wochen 0–3, Arbeit je Warten RefEmu ohne Interrupts gegen Port) zeigt aber ungezählte Spiellogik außerhalb des
Auftrags von Teil 5: Stationen/Rakete/Piraten (Aufruf 11, 700–1 100 Warten je Woche, bis 242 000 Befehle in einem Warten, das
dort 5 Bilder kürzer ist), Einkauf `08CF:0004` (Aufruf 29, 806 Warten, bis 23 000), Zusatzphase `1DEF:000C` (Aufruf 24, bis
58 000), Wochenereignisse (Aufruf 9, bis 5 700). Ihre Bewegungen liegen in beiden Läufen bei Drift ≤ 1 (Tabellen oben). Ob A063
damit Klasse E wird (Maßstab erfüllt, der Port nur schneller) oder eine Folgespur diese vier Aufrufe zählt, entscheidet der
Nutzer (PR #439).

**Nachtrag gegen `main`** (Review #440 P3-1; Spur `rechenzeit-phasen`): Gegen `main` vor PR #439 (`2edff19`) war dieser Stand im
Handel schlechter (größte Drift 1 → 2, eine Bewegung von 113 Abständen ab RefEmu-Bild 164958), in der Roboterphase 4 644 → 4 622
gleiche Abstände (Drift > 1: 7 → 5 Bewegungen) und im Anbau 2 082 → 2 080; besser Fat Mike 1 776 → 1 778, Roboterkampf
2 437 → 2 439. Alles im Maß. Die Ursache der Handels-Drift belegt §7.12.

### 7.12 Spur `rechenzeit-phasen`, Endstand der Zählung (PR #441, Fortsetzung 1)

Gezählt sind seit §7.11 die Spiellogik der Aufrufe 11 (`1B03`), 29 (`08CF`), 24 (`1DEF`), 9 (`17CB`) (Teile 1–4) und in Teil 5
das Kampffeld `1E7E:0004` mit `150F:012E`, `12C8:000B`, den Stärketafeln `0535:078A/08ED`, der Aufbau der Aufstellung (A074,
A075) und der Ladenaufbau mit dem Kaufplan `16D6:000E` (A070, A071 entfallen), dazu der Rest von Aufruf 8 (`0609:0FA9`). Befund
[0D73_00D3_rechenzeit.md](../routines/0D73_00D3_rechenzeit.md). Lauf wie §7 (`vergleich.py ablaeufe … --folgen 3`, Release),
Code-Stand `6cf4362` gegen `main` `0885132` (= §7.11, beide Läufe frisch, RefEmu-CSV byteweise gleich).

`h2-h6-partie` (Zeilen ohne Änderung gegen `main` weggelassen):

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich (`main`) | Bewegungen (Abstände, gleich) | größte Drift (`main`) | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Stationen, Rakete, Piraten | 274 / 261 | 260 (260) | 248 (248) von 258 | 9 (213, 207) | 1 (1) | 0 | 4 (+0) |
| Einkauf | 50 / 42 | 42 (42) | 40 (39) von 41 | 2 (16, 16) | 0 (0) | 0 | 1 (+1) |
| Endprüfung, Endbilder, Rang | 1740 / 1496 | 1496 (1496) | 1423 (1430) von 1495 | 14 (1250, 1221) | **1 (5)** | 0 (1) | 43 (+140) |

`roboter` (2500 s, Wochen 0–12; ohne Änderung weggelassen: Wochenbilanz, Katastrophen, Wochenereignisse, Ernte, Roboterkampf,
Wettbewerb):

| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich (`main`) | Bewegungen (Abstände, gleich) | größte Drift (`main`) | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Anbau (Feld) | 2269 / 2209 | 2209 (2209) | 2083 (2080) von 2198 | 44 (2080, 2003) | 1 (1) | 0 | 38 (+1) |
| Stationen, Rakete, Piraten | 2110 / 1990 | 1982 (1982) | 1832 (1831) von 1971 | 72 (1640, 1531) | 1 (1) | 0 | 30 (+1) |
| Roboterphase (Kauf, Feld) | 5142 / 4915 | 4915 (4915) | 4607 (4622) von 4905 | 38 (4839, 4551) | **2 (5)** | 4 (5): 2 (293), 2 (60), 2 (60) | 10 (+1) |
| Handel | 10353 / 9626 | 8407 (5691) | 8293 (8294) von 8397 | 179 (6865, 6818) | **1 (2)** | 0 (1) | 57 (+114) |
| Zusatzphase | 242 / 235 | 235 (235) | 228 (229) von 234 | 6 (196, 193) | 1 (1) | 0 | 3 (+1) |
| Fat Mike | 1924 / 1838 | 1837 (1837) | 1777 (1778) von 1827 | 50 (1587, 1549) | 1 (1) | 0 | 12 (+136) |
| Einkauf | 1333 / 1241 | 1241 (1241) | 1219 (1216) von 1231 | 34 (949, 949) | 0 (0) | 0 | 12 (+1) |

**Handels-Drift 2 (P3-1):** Sie ist mit diesem Stand weg (größte Drift 1), ohne dass sich am Handel etwas geändert hat: die
Arbeit jedes Wartens im Handel ist auf beiden Ständen gleich (`Trade_counts_…`), geändert hat sich nur die Arbeit in Aufruf 18
(Laden, Kampffeld, Aufstellung) vor der Folge. Das belegt die Deutung von §7.11: die Lage der Zeitgeber-Interrupts gegen die
Bildgrenzen (A066) verschiebt einzelne Schritte an der Bildgrenze, nicht die Handelslogik.

**Über ±2 bleibt nichts mehr:** die Roboterphase liegt jetzt in beiden Läufen bei Drift ≤ 2 (vorher 5, A066), die Endbilder bei 1
(vorher 5; Spanne des Originals über die Phase `End_screens_count_…`).

**Arbeit je Warten in der ganzen Partie** (Probe `AuditAll`, temporär, nicht eingecheckt: jedes Warten aller Wochenaufrufe der
Szenarien `roboterkauf`, `wochen`, `h2-h6-partie` RefEmu ohne Interrupts gegen Port): außer den Ladepausen hat jedes Warten die
Arbeit des Originals, bis auf 7 Warten je Woche in der Wochenbilanz (Warteschleife `21FD:0004` Modus 2, höchstens 13 Befehle
zwischen Nachbarn verschoben, Bilder gleich, Summe über den Aufruf hinaus gleich; A090, K – Nachfolger von A063, V). Menü und Spielstart sind nicht Teil der
Probe.

**Spielablauf** (Probe P-2, temporär, nicht eingecheckt: `DosboxProbe.Port` mit Rechenzeit gegen `--ohne-rechenzeit`, Menütasten
an den Menüdurchläufen des RefEmu-Laufs): je Wochenwechsel `DS:10D2` und SHA-256 des DGROUP gleich (`roboterkauf` Woche 4
`4F25D4E2`/`508D7696`, `wochen` Woche 4 `AE7F254D`/`CF37BD91`), Tonbefehle ohne Tick im gemeinsamen Teil gleich (5 136/5 146
bzw. 2 288/2 314; die Läufe enden zu verschiedenen Zeiten).

### 7.13 Fixlauf `fix/endbild-rang`: Zeichnen auf die angezeigte Seite (#445, PR #448)

**Befund.** Das Original zeichnet an einigen Stellen direkt auf die angezeigte Seite, ohne zwischen den Schritten auf einen
Rücklauf zu warten: das Aufdecken der Rangzeilen `20B3:069A` (Befund [20B3_008E_ende.md](../routines/20B3_008E_ende.md)), der
Öffnungswischer der Wochenbilanz `0825:09C9`, die Spalten der Katastrophe `111D:0519` (nach `21FD:0590`) und der Linienteil der
Wischblende `20B3:0C05`. Dauert diese Arbeit mehrere Bilder, zeigt der Bildschirm in jedem Bild den bis dahin gezeichneten Stand.
Der Port ließ in diesen Bildern das Bild des vorigen Rücklaufs stehen (`ComputingTime`, eingefroren) und zeigte das Ergebnis
erst mit dem nächsten Rücklauf in einem Bild.

**Änderung.** `ComputingTime` merkt sich während der Arbeit eines Rücklaufs jeden Schreibzugriff auf die angezeigte Seite
(`ModeXMemory.Written`) mit der Befehlszahl und rechnet ihn mit den Zeitgeber-Interrupts der Arbeit auf die Zeitachse um. Ein
Bild ohne Rücklauf zeigt das eingefrorene Bild mit allen Zugriffen bis zum Ende des Rücklaufs, mit dem das Bild beginnt (dort nimmt
auch der RefEmu sein Bild auf, `PcMachine.FrameNumber`). Zeichnen auf die verdeckte Seite bleibt bis zum Warten unsichtbar.

**Beleg.** `ComputingTimeDifferentialTests.End_screens_reveal_the_rank_rows_picture_by_picture_as_the_original` (Szenario
`h2-h6-partie`, fünf Aufdeckungen): Zahl der Bilder RefEmu/Port 37/37, 36/36, 36/35, 39/39, 38/37; gemeinsame Bilder höchstens
1 Bild versetzt; in 79–97 % der Bilder zeigt der Port genau das Bild des RefEmu. Die übrigen Bilder unterscheiden sich um eine
Zelle an einer Bildgrenze (eigene Interruptphase des Ports, A066). Vor der Änderung: je Zeile ein Bildwechsel (Test rot).

`h2-h6-partie` (Werkzeug und Spalten wie oben, Head `98b5a25`; ohne Änderung gegen §7.12 weggelassen):

| Ablauf | Bildwechsel RefEmu / Port (vorher) | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 79 / 78 (39) | 78 (37) | 68 von 76 | 4 (62, 58) | 1 | 0 | 4 (+1) |
| Endprüfung, Endbilder, Rang | **1740 / 1724 (1496)** | 1717 (1648) | 1631 von 1716 | 18 (1463, 1420) | 1 | 0 | 42 (+140) |

`roboter` (2500 s, Wochen 0–12; ohne Änderung gegen §7.12 weggelassen):

| Ablauf | Bildwechsel RefEmu / Port (vorher) | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) | größte Drift | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |
|---|---|---|---|---|---|---|---|
| Wochenbilanz | 447 / 447 (228) | 446 (216) | 383 von 435 | 22 (358, 327) | 1 | 0 | 21 (+1) |
| Katastrophen | 576 / 569 (543) | 565 (559) | 545 von 563 | 29 (459, 452) | 1 | 0 | 11 (+137) |
| Roboterkampf | 2606 / 2508 | 2508 (2508) | 2439 von 2508 | 85 (1277, 1255) | 0 | 0 | 47 (+1) |
| Fat Mike | 1924 / 1848 (1838) | 1847 (1847) | 1787 von 1837 | 50 (1597, 1559) | 1 | 0 | 12 (+136) |
| Einkauf | 1333 / 1250 (1241) | 1247 (1247) | 1225 von 1237 | 34 (955, 955) | 0 | 0 | 12 (+1) |

In keinem Ablauf ist die Drift größer geworden (Roboterphase unverändert 2, A066). In der Wochenbilanz zeigt der Port den
Wischer jetzt Bild für Bild (Bildwechsel wie der RefEmu); die Bilder sind wegen der Zellen an den Bildgrenzen nur zur Hälfte
gleich. Weitere Stellen mit Zeichnen auf die angezeigte Seite ohne Rücklaufwarten (`0B67:01D4`, `21FD:0590` im Disassembly):
der Übergang des Handels `0B9F:080C` wartet je Zeile `0185(1)` (schon Bild für Bild), `1B03:15D7` setzt nur die Seiten zurück;
beide brauchen nichts. Neue Issues: keine.

**Nachtrag Fixlauf `fix/seitenkopie` (#454 P3-1, P3-2).** Ursache von P3-1 belegt: Der RefEmu nimmt sein Bild am Ende eines
Rücklaufs auf (`PcMachine.FrameNumber`); das Bild des Rücklaufs im Port entspricht seinem ersten Bild nach dem Warteende, das
j-te Bild danach zeigt also, was bis j Bilder und einen Rücklauf nach dem Beginn der Arbeit gezeichnet ist. `ShowDrawnSoFar`
rechnete (j + 1) Bilder und einen Rücklauf – alles auf der angezeigten Seite kam 1 Bild früh. Beleg Ernte Woche 0
(`h2-h6-partie`): Seitenkopie `0B67:0299` (aus `0A96:0C3F`, auf die angezeigte Seite) im RefEmu 288 282 Befehle nach dem
Warteende in Bild 7 der Arbeit, Port 288 371; der RefEmu zeigt sie im 8. Bild nach dem Warteende. Das Original kopiert also nicht
später und nicht auf die verdeckte Seite; die Lage war richtig, das Fenster falsch. Auch die Zellen aller fünf Aufdeckungen
`20B3:069A` lagen absolut 1 Bild früh (P3-2; der relative Vergleich über `anchor` fing das auf).

Änderung: Fenster j Bilder und ein Rücklauf; Farbregister, die die Arbeit schreibt, erscheinen wie Seitenzugriffe mit ihrer Zeit
(`VgaDac.Written`/`Load`), `2295:00C5` zählt Register für Register (der Wischer der Wochenbilanz schreibt die Palette gleich nach
dem Warten, das Bild danach zeigt im RefEmu einen Teil davon). Das letzte Bild der Arbeit zeigt weiter das ganze Bild ([APPROX]):
Kopien, die der RefEmu erst nach dem Bild des Warteendes zeigt (Handel, Stationen Woche 1), oder dort vor einer anderen Seite
(Fat Mike, Endbild), kommen im Port 1 Bild früh wie in `360ebd5`. Ein Versuch, auch dieses Bild einzufrieren bzw. den
Seitenwechsel `23CD:30E9` mit seiner Zeit zu zeigen, traf diese Kopien genau, verschob aber Anbau, Einkauf, Handel und
Roboterphase (Drift 3), weil dort die Wartefolge des Ports um ein Bild abweicht (A066); verworfen.

Tests: `Page_copies_appear_on_the_frame_of_the_original` (Menü, Stationen, Ernte Woche 0 und 1, Einkauf: Bild nach dem Beginn der
Arbeit wie im RefEmu; mit dem Fenster von #448 rot: Stationen 5/6, Ernte 6/7 und 7/8, Fat Mike, Endbild 1 Bild früh),
`End_screens_reveal_…` absolut gegen das Warteende vor `069A` (meiste Bilder genau dort, alle ±2; mit dem Fenster von #448 in allen
fünf Aufdeckungen −1, rot), Modelltest `Writes_to_the_page_shown_…` (Farbregister im Bild des Rücklaufs; ohne `ShowDrawnSoFar` im
Rücklauf rot). Die Gegenprobe „`ShowDrawnSoFar()` im Rücklauf entfernt“ ändert die Aufdeckungen nicht mehr: das Bild des Rücklaufs
zeigt nur die ersten 4 296 Befehle, die erste Zelle kommt nach 9 785.

Port gegen RefEmu je Stand (`vergleich.py ablaeufe`, RefEmu-CSV aller Stände byteweise gleich; Zellen: Bildwechsel Port ·
gepaart (gleiches Bild) · Abstände gleich · größte Drift; nicht aufgeführte Abläufe in allen drei Ständen gleich):

| `h2-h6-partie` | Wechsel RefEmu | `360ebd5` | `main` `c75b583` | Head |
|---|---|---|---|---|
| Wochenbilanz | 79 | 39 · 37 (37) · 27/35 · 0 | 78 · 78 (37) · 68/76 · 1 | 77 · 55 (47) · 51/53 · 0 |
| Ernte | 170 | 156 · 156 (156) · 145/154 · 1 | 156 · 156 (156) · 141/154 · 1 | 156 · 156 (156) · 145/154 · 1 |
| Fat Mike | 166 | 158 · 158 (158) · 153/157 · 0 | 159 · 159 (159) · 154/158 · 0 | 158 · 158 (158) · 153/157 · 0 |
| Einkauf | 50 | 42 · 42 (42) · 40/41 · 0 | 43 · 42 (42) · 40/41 · 0 | 42 · 42 (42) · 40/41 · 0 |
| Endprüfung, Endbilder, Rang | 1740 | 1496 · 1496 (1496) · 1423/1495 · 1 | 1724 · 1717 (1648) · 1631/1716 · 1 | 1716 · 1704 (1661) · 1619/1703 · 1 |

| `roboter` | Wechsel RefEmu | `360ebd5` | `main` `c75b583` | Head |
|---|---|---|---|---|
| Wochenbilanz | 447 | 228 · 216 (216) · 153/205 · 0 | 447 · 446 (216) · 383/435 · 1 | 437 · 313 (270) · 290/302 · 0 |
| Katastrophen | 576 | 543 · 543 (543) · 523/541 · 1 | 569 · 565 (559) · 545/563 · 1 | 569 · 558 (555) · 529/556 · 1 |
| Stationen, Rakete, Piraten | 2110 | 1990 · 1982 (1982) · 1832/1971 · 1 | 1990 · 1982 (1982) · 1830/1971 · 1 | 1990 · 1982 (1982) · 1832/1971 · 1 |
| Ernte | 1644 | 1755 · 1567 (1567) · 1504/1556 · 1 | 1755 · 1567 (1567) · 1484/1556 · 1 | 1755 · 1567 (1567) · 1504/1556 · 1 |
| Roboterphase (Kauf, Feld) | 5142 | 4915 · 4915 (4915) · 4607/4905 · 2 | 4924 · 4924 (4924) · 4616/4914 · 2 | 4924 · 4924 (4924) · 4598/4914 · 2 |
| Handel | 10353 | 9626 · 8407 (5691) · 8293/8397 · 1 | 9626 · 8407 (5691) · 8327/8397 · 1 | 9626 · 8407 (5691) · 8293/8397 · 1 |
| Fat Mike | 1924 | 1838 · 1837 (1837) · 1777/1827 · 1 | 1848 · 1847 (1847) · 1787/1837 · 1 | 1838 · 1837 (1837) · 1777/1827 · 1 |
| Einkauf | 1333 | 1241 · 1241 (1241) · 1219/1231 · 0 | 1250 · 1247 (1247) · 1225/1237 · 0 | 1241 · 1241 (1241) · 1219/1231 · 0 |

Ernte, Stationen, Einkauf und Menü (Seitenkopie genau) wieder wie `360ebd5`; Einkauf ohne das Zwischenbild (`h2-h6` 43 → 42
Wechsel). Wochenbilanz: mehr Bilder genau gleich als in `main` (47 statt 37 bzw. 270 statt 216), weniger gepaart, Drift 0. Endbilder
und Katastrophen besser als `360ebd5`, etwas weniger gleiche Abstände als `main`. Gegenüber `main` zurück auf `360ebd5`: Handel,
Fat Mike (die „Verbesserungen“ aus #448 kamen von Bildern 1 Bild früh, die eine um ein Bild abweichende Wartefolge davor
ausglichen). **Schlechter als `360ebd5`:** Roboterphase 9 Abstände (je Woche ein Paar 30/31, 6/5; Drift unverändert 2).
Spielablauf, Tonfolge (Ereignisse, OPL) des Ports in beiden Abläufen byteweise wie `main`.

*Richtigstellung (Fixlauf `fix/palette-wischer`, #461, Review `2026-12-21-seitenkopie.md` P3-1):* Die 9 Paare sind Bilder der
Seitenkopie, die `360ebd5` nicht zeigte (Summe je Paar gleich); die Kopie liegt im Aufbau des Kampffelds (`w1c18`, Arbeit ohne
Ladepause), nicht am Ende des Ladens. Ursache des +1 davor war kein zusätzlicher Rücklauf des Ports (A066), sondern das ganze
Bild im letzten Bild jeder Arbeit: Es brachte jede Blendstufe und jeden Seitenwechsel 1 Bild früh, die zeitgenau gezeigte Kopie
lag dagegen richtig. Behoben in §7.14 (`w1c18` dort Bild für Bild wie der RefEmu).

### 7.14 Fixlauf `fix/palette-wischer`: Farbregister, Seitenwechsel und letztes Bild mit Zeit, Wischer (#461, PR #462)

**Befund P3-1 (Palette).** Eine Blendstufe schreibt nach ihrem Rücklaufwarten in `2295:00C5` die 256 Farbregister über 6 671
Befehle, der Rücklauf dauert 4 296. Der RefEmu nimmt sein Bild am Ende des Rücklaufs auf und zeigt jede Stufe zuerst halb
geschrieben, im nächsten Bild ganz (`roboter` W1: 192-Zeilen-Bilder 19444, 19449 … 19474). Der Port zeigte in Arbeiten von
einem Bild (und im letzten Bild jeder längeren Arbeit) das ganze Bild der Arbeit: jede Stufe und jeden Seitenwechsel 1 Bild
früh, ohne Zwischenbild. Was zeitgenau auf die angezeigte Seite kam (Seitenkopien, Aufdeckungen, Wischer), lag dagegen richtig
– daher die Paare ±1 um die Kopie im Kampffeld (§7.13, Richtigstellung). Die fünf Szenen, die die Farbregister von `21FD:03EB`
bis zum nächsten Bild zurückhalten (`Dac.Load`), schrieben sie dort auf einmal am Ende der Arbeit.

**Änderung.** Jedes Bild einer Arbeit, auch das letzte und das einzige einer Arbeit von einem Bild, zeigt das Bild des
Rücklaufs davor mit den Zugriffen bis zum Ende seines Rücklaufs: angezeigte Seite, Farbregister und Seitenwechsel `23CD:30E9`
(ein Wechsel im Lauf des Rücklaufs, der die Arbeit beendet, zeigt sich im Bild an dessen Ende; Einkauf Woche 0, Kopie und
Wechsel im RefEmu-Bild 12178). Das ganze Bild der Arbeit zeigt das Bild des nächsten Rücklaufs. Farbregister nach einem Warten
im Rücklauf gehören mit ihrer Zeit zur nächsten Arbeit. Das `[APPROX]` „letztes Bild ganz“ (PR #456) entfällt; neu ein kleines
`[APPROX]` `ComputingTime.ShowPage` (die neue Seite so, wie die Arbeit sie verlässt).

**Befund P3-2 (Wischer).** `0825:09C9` zeichnet das erste Spaltenpaar 98 Befehle nach dem Ende des Wartens von `0B67:028F`
(RefEmu `h2-h6-partie` W0: Warteende Bild 2231, Bild 2232 mit 9 Paaren, 18 Zeilen). Der Kern rechnete die eigenen Befehle aller
192 Durchläufe bis zum ersten Palettenschritt (7 802) vor dem ersten Paar der Szene; der Port begann ein Bild später mit 93
Zeilen. Jetzt ruft `Report.WipePass` die Szene je Durchlauf ohne Palettenschritt an seiner Stelle in der Arbeit.

**Belege.** `Report_wipe_shows_its_pictures_on_the_frames_of_the_original` (W0/W1: erstes Bild gleich, `446A…`/`1F0F…` 12 Bilder
danach wie im RefEmu; vorher 11, rot). `Palette_steps_show_half_written_as_the_original` (171 von 184 halb geschriebenen
RefEmu-Bildern im Port, jedes im selben Abstand zum Bild davor; vorher 11, rot; die übrigen 13 unterscheiden sich in einzelnen
Registern oder Zellen an der Bildgrenze, A066). `Page_copies_…` vergleicht jetzt alle 11 Kopien (vorher 7; mit dem letzten Bild
ganz die drei Kopien des Handels 1 Bild früh, rot; ohne zeitgenauen Seitenwechsel die Kopie des Einkaufs 1 Bild spät, rot).
`End_screens_reveal_…` unverändert grün. `roboter` `w1c18`: RefEmu `19437 →7→ 19444 (halb) →1→ 19445 … 19475 →30→ 19505 →6→ 19511`,
Port `16275 →7→ 16282 (halb) →1→ 16283 … 16313 →30→ 16343 →6→ 16349`: alle Bilder gleich, Versatz 3 162 durchgehend.

Port gegen RefEmu je Stand (`vergleich.py ablaeufe`, RefEmu-CSV aller Stände byteweise gleich; Zellen: Bildwechsel Port ·
gepaart (gleiches Bild) · Abstände gleich/verglichen · größte Drift (Bewegungen mit Drift > 1); Head = `b42dc31` und Nachfolger):

| `h2-h6-partie` | Wechsel RefEmu | `360ebd5` | `main` `d74c230` | Head |
|---|---|---|---|---|
| Wochenbilanz | 79 | 39 · 37 (37) · 27/35 · 0 | 77 · 55 (47) · 51/53 · 0 | 79 · 79 (50) · 77/77 · 0 |
| Anbau (Feld) | 328 | 322 · 322 (322) · 290/320 · 1 | 322 · 322 (322) · 290/320 · 1 | 328 · 328 (326) · 318/326 · 1 |
| Stationen, Rakete, Piraten | 274 | 261 · 260 (260) · 248/258 · 1 | 261 · 260 (260) · 248/258 · 1 | 274 · 274 (274) · 270/272 · 0 |
| Ernte | 170 | 156 · 156 (156) · 145/154 · 1 | 156 · 156 (156) · 145/154 · 1 | 170 · 170 (168) · 167/168 · 1 |
| Handel | 1058 | 982 · 882 (590) · 874/881 · 0 | 982 · 882 (590) · 874/881 · 0 | 1058 · 1058 (839) · 1054/1057 · 0 |
| Fat Mike | 166 | 158 · 158 (158) · 153/157 · 0 | 158 · 158 (158) · 153/157 · 0 | 166 · 166 (164) · 165/165 · 0 |
| Einkauf | 50 | 42 · 42 (42) · 40/41 · 0 | 42 · 42 (42) · 40/41 · 0 | 50 · 50 (50) · 49/49 · 0 |
| Endprüfung, Endbilder, Rang | 1740 | 1496 · 1496 (1496) · 1423/1495 · 1 | 1716 · 1704 (1661) · 1619/1703 · 1 | 1738 · 1732 (1683) · 1645/1731 · 1 |

| `roboter` | Wechsel RefEmu | `360ebd5` | `main` `d74c230` | Head |
|---|---|---|---|---|
| Wochenbilanz | 447 | 228 · 216 (216) · 153/205 · 0 | 437 · 313 (270) · 290/302 · 0 | 448 · 447 (296) · 435/436 · 0 |
| Katastrophen | 576 | 543 · 543 (543) · 523/541 · 1 | 569 · 558 (555) · 529/556 · 1 | 576 · 576 (561) · 570/574 · 0 |
| Anbau (Feld) | 2269 | 2209 · 2209 (2209) · 2083/2198 · 1 | 2209 · 2209 (2209) · 2083/2198 · 1 | 2269 · 2269 (2258) · 2214/2258 · 1 |
| Wochenereignisse | 161 | 147 · 147 (147) · 143/145 · 0 | 147 · 147 (147) · 143/145 · 0 | 161 · 161 (161) · 155/159 · 0 |
| Stationen, Rakete, Piraten | 2110 | 1990 · 1982 (1982) · 1832/1971 · 1 | 1990 · 1982 (1982) · 1832/1971 · 1 | 2109 · 2109 (2107) · 2063/2098 · 1 |
| Ernte | 1644 | 1755 · 1567 (1567) · 1504/1556 · 1 | 1755 · 1567 (1567) · 1504/1556 · 1 | 1831 · 1644 (1634) · 1633/1633 · 0 |
| Roboterphase (Kauf, Feld) | 5142 | 4915 · 4915 (4915) · 4607/4905 · 2 (4) | 4924 · 4924 (4924) · 4598/4914 · 2 (4) | 5143 · 5141 (5104) · 5015/5131 · 2 (5) |
| Roboterkampf | 2606 | 2508 · 2508 (2508) · 2439/2508 · 0 | 2508 · 2508 (2508) · 2439/2508 · 0 | 2606 · 2606 (2595) · 2601/2606 · 1 |
| Handel | 10353 | 9626 · 8407 (5691) · 8293/8397 · 1 | 9626 · 8407 (5691) · 8293/8397 · 1 | 10353 · 10353 (8084) · 10312/10343 · 1 |
| Zusatzphase | 242 | 235 · 235 (235) · 228/234 · 1 | 235 · 235 (235) · 228/234 · 1 | 242 · 242 (240) · 239/241 · 1 |
| Fat Mike | 1924 | 1838 · 1837 (1837) · 1777/1827 · 1 | 1838 · 1837 (1837) · 1777/1827 · 1 | 1924 · 1924 (1910) · 1909/1914 · 1 |
| Einkauf | 1333 | 1241 · 1241 (1241) · 1219/1231 · 0 | 1241 · 1241 (1241) · 1219/1231 · 0 | 1333 · 1333 (1333) · 1322/1323 · 0 |
| Wettbewerb | 623 | 584 · 584 (584) · 527/581 · 1 | 584 · 584 (584) · 527/581 · 1 | 624 · 623 (620) · 588/620 · 1 |

In jedem Ablauf zeigt der Port mehr Bilder des RefEmu und hat mehr gleiche Abstände als `360ebd5` und `main`; Roboterphase
5 015 statt 4 607 (`360ebd5`) bzw. 4 598 (`main`). Größte Drift nirgends größer als 2 (Maßstab ±2). Anders als vorher:
Roboterkampf größte Drift 1 statt 0 (2 601 von 2 606 Abständen gleich, vorher 2 439 von 2 508; je ein Paar ±1, A066);
Roboterphase 5 statt 4 Bewegungen mit Drift 2 – die zusätzliche (211 Abstände ab RefEmu-Bild 37546, Woche 1) war in
`360ebd5` durch zwei ungleiche Pausen (34/33, 15/14) in kürzere Bewegungen geteilt, die jetzt gleich sind; im Bereich der RefEmu-Bilder
37500–38300 6 ungleiche Abstände statt 18 (je ±1, A066); die übrigen vier wie `360ebd5`. Wochenereignisse 4 statt 2 ungleiche Abstände (zweimal 7/8, 5/4 an einem
jetzt gezeigten Zwischenbild, Summe gleich).

Spielablauf, Zufall und Ton: Port-Ereignisse (Status, Wochen, Tonbefehle mit Tick) und OPL-Folge in beiden Abläufen byteweise wie
`main`; Probe P-2 siehe PR #462.

**Nachtrag Fixlauf `fix/kampfbild` (#468, PR #469).** Code-Verhalten unverändert (nur die Diagnose `ComputingTime.ShownWritten`):
`vergleich.py ablaeufe` des Heads byteweise gleich `d14e84e` (Port-Bildwechsel, Ereignisse, OPL beider Abläufe), alle Zellen
beider Tabellen oben gleich (Head-Spalte = `d14e84e`, `360ebd5` frisch nachgerechnet, ebenfalls gleich).

- **Roboterkampf, Bild `C1068…` (`roboter` W7, Review P3-1 zu #462).** Kein zu kurz gezählter Ablauf: Der Durchlauf der
  Kampfschleife (`0EDE:0058` … `00B3`, Seitenwechsel `21FD:051F` → `0B67:0238`) hat im Port und im RefEmu 4 265 eigene Befehle,
  der Wechsel liegt nach 4 254 (Port 4 262); der Rücklauf dauert 4 294. Im RefEmu-Lauf fällt ein Zeitgeber-Interrupt (195
  Befehle) davor und schiebt den Wechsel über das Ende des Rücklaufs (Bild 2 nach dem vorigen); im Port liegt der Interrupt in
  seiner eigenen Phase anderswo (Bild 1 danach). Wiederholung des Originals ab der Momentaufnahme vor Bild 123445 mit 16 Phasen
  des nächsten Interrupts: in 15 von 16 Phasen kommt `C1068…` 1 Bild nach dem vorigen, wie im Port (A066, E). Ebenso der Einstieg in
  die Kämpfe der Wochen 2, 3 und 8 (`38671`, `53073`, `145503`): Original 5–6 Bilder über die Phase, Port 6.
- **Wischer `w0c3`/`w1c3`, Zwischenbilder.** Der Inhalt weicht nur in der Linie ab, die zum Bildende gerade gezeichnet wird
  (5–24 Pixel einer Diagonale, Woche 0); Spalten, Reihenfolge, Farben und Seite sind die des Originals: jeder der 88 200 Pixel
  des Wischers je Woche kommt im Port an derselben Stelle und in derselben Reihenfolge, 21–26 eigene Befehle nach dem Original
  (der Port zählt einen Pixel vor dem Schreiben). Wo die Arbeit am Bildende steht, hängt an den Interrupts davor: an ihrer Phase
  (A066) und ihrer Länge – der Port beginnt den Wischer rund 2 s früher (keine Ladepause für das Bilanzbild, A064), während
  Effekt 1 der Eingabetaste noch läuft; ein Interrupt dauert darum 189 statt 168 Befehle (Effekt-Tick 174 statt 153), über die
  zwölf Bilder des ersten Abschnitts 21 je Interrupt. Das Original selbst zeigt mit anderer Phase andere Zwischenbilder (je
  Bild zwei oder drei Varianten über 64 Phasen); die Hashbildung (6-Bit-RGB des ganzen Bilds) ist in beiden Läufen gleich.
- **Tests:** `Robot_battle_pictures_lie_within_the_span_of_the_original_over_the_timer_phase` (Szenario `roboterwochen` = `roboter`,
  Wochen 1–9: Arbeit jedes Kampfwartens gleich, jedes Bild im Bild des Originals, abweichende Abstände nur in den vier Fenstern
  und dort in der Spanne über 16 Phasen; Gegenproben lokal rot: Rücklauf im Modell 300 Befehle länger, 1 Befehl mehr je
  Schleifentest des Kampfs). `Report_wipe_draws_every_pixel_at_the_instruction_of_the_original` (Gegenprobe lokal rot: 1 Befehl
  mehr je Pixel einer flachen Linie).
- **Probe P-2** (temporärer Patch der Probe, nicht eingecheckt: `--ohne-rechenzeit` per Umgebung, je Wochenwechsel `DS:10D2` und
  SHA-256 des DGROUP): Head mit und ohne Rechenzeit gleich – `h2-h6-partie` W0–2 (W2 `rng E850D3A7`), `roboter` W0–11 (W11
  `rng 20DE886A`); Tonbefehle 1 244 = 1 244 bzw. 14 317/14 412 (ohne Rechenzeit läuft der Port weiter), gemeinsamer Teil gleich.

## 8. Nachvergleich nach #539, #540 und #542 (Spur `dosbox-nachvergleich`, #547, 01.01.2027)

**Stände.** Alt = `7c000ed` (vor #539), neu = `main` `c150c29`. Dieselbe Probe (`DosboxProbe`, `ToneProbe`, Release) auf beiden Ständen,
Folgen und Uhrwert wie §1 und §7 (`roboter` 2500 s). Referenz-Repo `e2b970d`. Die Aufnahmen sind dieselben wie in §2, §3.

| Lauf | Programm |
|---|---|
| O | unverändertes Original im RefEmu; OPL-Folge und Bildwechsel auf beiden Ständen byteweise gleich |
| K | Original im RefEmu mit den Korrekturen aus `tests/Traders.Tests/Support/CorrectedOriginal.cs` (`CorrectSideChoice`, `CorrectZeroDivisors`, `CorrectMoney`) |
| alt, neu | Port mit `--original-tasten --original-musik --original-laufen --original-kampf`; mit den Vorgaben schreibt er in allen fünf Folgen dieselbe OPL-Folge und dieselben Bilder |

Die weiterlaufende Menümusik der Vorgabe (#502) ist eine eigene Stimme und steht nicht in der gemessenen OPL-Folge.

### 8.1 Der Unterschied kommt allein aus der Handelskorrektur

- **Treffer der Korrekturen in K:** `CorrectZeroDivisors` und `CorrectMoney` greifen in keinem Lauf. Der Zweig ohne gesetzte Aktion in
  `141D:0397` kommt in O in `h2-h6-partie` 21-mal vor (5-mal mit einem Rest ungleich −1), in `roboter` 179-mal (74-mal).
- **Partie:** An allen gemeinsamen Aufrufstellen der Woche sind Zufallszustand `DS:10D2` und Bargeld gleich: O gegen K 49 von 49
  (`h2-h6-partie`) und 316 von 316 (`roboter`), alt gegen neu 15 von 15 und 102 von 102. Nicht verglichen ist das übrige Datensegment.
  In diesen zwei Partien ändert die Korrektur also, was die Computer im Handel zeigen, nicht den weiteren Verlauf.
- **Bilder:** Alt und neu unterscheiden sich nur im Handel; alle anderen Abläufe haben dieselben Bilder mit denselben Abständen.

| Bilder des Handels | nur alt | davon in O / in K | nur neu | davon in K / in O |
|---|---|---|---|---|
| `h2-h6-partie`, Woche 0 | 10 | 10 / 0 | 8 | 8 / 0 |
| `roboter`, Wochen 0, 3, 5, 8, 9 | 43 | 43 / 0 | 38 | 38 / 0 |
| `roboter`, Woche 10 (Läufe mit 2700 s) | 5 | 5 / 0 | 5 | 5 / 0 |
| zusammen | 58 | 58 / 0 | 51 | 51 / 0 |

Jedes weggefallene Bild gehört also zum unveränderten, jedes neue zum korrigierten Original. Die Dauer des Handels ist je Woche gleich.
Der RefEmu-Lauf mit 2500 s endet vor dem Handel der Woche 10; dafür sind O, K, alt und neu mit 2700 s gerechnet (bis Woche 11).

### 8.2 Ton

Messfenster wie §2, wo angegeben; „gleich“ = gleiche Schreibungen in Folge. Die Werte in §2 stammen vom Stand `84bfa7b`.

| Hörstelle, Vergleich | §2 | alt `7c000ed` | neu | Unterschied alt/neu |
|---|---|---|---|---|
| H1 DRO – O | 15 783 / 15 783 | 15 783 / 15 783 | 15 783 / 15 783 | – |
| H1 DRO – Port | 15 783 / 15 783, max 9,7 ms | gleich §2 | gleich §2 | keiner |
| H2 Vorspann bis ENTER, DRO – Port | 730 / 730 | 743 / 743 | 743 / 743 | keiner |
| H2 Menümusik (64 s), DRO – O und DRO – K | 3427 / 3426, gleich 3424 | gleich §2 (O) | gleich §2 (O, K) | keiner |
| H2 Menümusik (64 s), DRO – Port | 3427 / 3417, gleich 3359 | 3427 / 3413, gleich 3362 | 3427 / 3413, gleich 3362 | keiner; Rest wie §2.2 (Blockwerte aus dem kürzeren Vorspann) |
| H3 Stopp nach ENTER: RefEmu, Port | 0,10 s, 0,12 s | 0,10 s, 0,11 s | 0,10 s, 0,11 s | keiner (DOSBox 0,29–0,30 s) |
| H4/H5 Woche 0, Effektaufrufe RefEmu / Port | 660 / 660 | 659 / 659 (O), gleiche Folge | 655 / 655 (K), gleiche Folge | 4 Effekte weniger: Handelskorrektur |
| H4/H5 OPL-Schreibungen ohne Zeitgeberregister | 98,4 % (mit Zeitgeberregistern) | 12 107 / 12 180, gleich 11 938 (98,6 %) | 12 051 / 12 124 (K), gleich 11 883 (98,6 %) | Handelskorrektur |
| H4/H5 Anschläge | 1205 / 1202, gleich 1196 | 1205 / 1211, gleich 1200 | 1199 / 1205 (K), gleich 1194 | Handelskorrektur |
| ENTER → Bilanz Woche 1 (`h2-menue`) | 170,7 s / 148,7 s | 170,7 s / 151,2 s | 170,7 s / 151,2 s | keiner (Ladepausen, A064) |
| H6 Endmusik (145 s), DRO – O und DRO – K | 14 147 / 14 147, gleich 14 146 | gleich §2 (O) | gleich §2 (O, K) | keiner |
| H6 Endmusik (145 s), DRO – Port | 14 147 / 14 155, gleich 14 063 | 14 147 / 14 156, gleich 14 144 | 14 147 / 14 156, gleich 14 144 | keiner |
| H7 letzte Schreibung nach F7: RefEmu, Port | 0,14 s, 0,15 s, dann still | 0,14 s, 0,14 s, dann still | 0,14 s, 0,14 s, dann still | keiner |

Alle 18 240 Anschläge der fünf DRO haben ein Instrument, das K oder der neue Port auch spielt (unbekannt: 0, wie §2.5). Abweichungen
zwischen §2 und alt liegen vor #539 (Rechenzeit seit #429); diese Spur hat sie nicht einzeln untersucht. Das Zählfenster der
Effektaufrufe endet hier mit dem Bild der Bilanz. Gegen O hat der neue Port 655 von 659 Effektaufrufen.

### 8.3 Bildtakt an den festen Wartestellen (`a059-bildtakt`)

| Größe | DOSBox | O / K | alt | neu |
|---|---|---|---|---|
| Wartefolgen mit Abstand 4–6 | 367: 4:16, 5:313, 6:38 (5,06) | 248: 4:14, 5:226, 6:8 (4,98), O = K | 248: 4:12, 5:229, 6:7 (4,98) | gleich alt |
| 5-Bild-Warteschleife Woche 0 | 5, jedes 5. bis 6. Mal 6 | 151 × 5 | 151 × 5 | 151 × 5 |
| Blende 8 × Abstand 4 | 44444444 | 44444444 | 44444444 | 44444444 |
| Wechsel gleich DOSBox in Abstand und Zeilen (von 1194) | – | 498 / 498 | 479 | 479 |
| Wechsel gleich RefEmu in Abstand und Zeilen | – | – | 1176 von 1218 (O) | 1175 von 1217 (K), 1174 von 1218 (O) |

Alt und neu unterscheiden sich in diesem Ablauf an einer Stelle: Im Handel entfällt ein Bildwechsel (1488 → 1487), wie in K
gegen O (1218 → 1217).

### 8.4 Bewegte Abläufe, Port gegen RefEmu

`vergleich.py ablaeufe`, Spalten wie §7.14: Bildwechsel Port · gepaart (gleiches Bild) · Abstände gleich/verglichen · größte Drift
(Bewegungen mit Drift > 1). Das Werkzeug zählt nur die Richtung „Original langsamer“ (Port schneller), auch in §7; ist der Port
langsamer, steht hier 0. Diese Richtung steht unter den Tabellen. Alt gegen O ergibt in jeder Zelle die Head-Spalte aus §7.14, mit einer Ausnahme: Wochenbilanz in
`roboter`, dort 447 statt 448 RefEmu-Wechsel (jetzt 448 · 448 (297) · 436/437 · 0).

| `h2-h6-partie` | alt gegen O | neu gegen O | neu gegen K |
|---|---|---|---|
| Wochenbilanz | 79 · 79 (50) · 77/77 · 0 | gleich alt | 79 · 79 (56) · 77/77 · 0 |
| Handel | 1058 · 1058 (839) · 1054/1057 · 0 | 1056 · 1048 (829) · 1044/1047 · 0 | 1056 · 1056 (836) · 1052/1055 · 0 |
| Anbau, Stationen, Ernte, Fat Mike, Einkauf, Ende | wie §7.14 | gleich alt | gleich alt |

| `roboter` | alt gegen O | neu gegen O | neu gegen K |
|---|---|---|---|
| Wochenbilanz | 448 · 448 (297) · 436/437 · 0 | gleich alt | 448 · 448 (296) · 436/437 · 0 |
| Anbau (Feld) | 2269 · 2269 (2258) · 2214/2258 · 1 | gleich alt | 2269 · 2269 (2258) · 2201/2258 · 1 |
| Stationen, Rakete, Piraten | 2109 · 2109 (2107) · 2063/2098 · 1 | gleich alt | 2109 · 2109 (2108) · 2063/2098 · 1 |
| Ernte | 1831 · 1644 (1634) · 1633/1633 · 0 | gleich alt | 1831 · 1644 (1633) · 1633/1633 · 0 |
| Roboterphase (Kauf, Feld) | 5143 · 5141 (5104) · 5015/5131 · 2 (5) | gleich alt | 5143 · 5141 (5108) · 5013/5131 · **3** (5) |
| Roboterkampf | 2606 · 2606 (2595) · 2601/2606 · 1 | gleich alt | 2606 · 2606 (2594) · 2601/2606 · 1 |
| Handel | 10353 · 10353 (8084) · 10312/10343 · 1 | 10348 · 10324 (8041) · 10275/10314 · 1 | 10348 · 10348 (8066) · 10307/10338 · 1 |
| Fat Mike | 1924 · 1924 (1910) · 1909/1914 · 1 | gleich alt | 1924 · 1924 (1911) · 1909/1914 · 1 |
| Wettbewerb | 624 · 623 (620) · 588/620 · 1 | gleich alt | 624 · 623 (620) · 589/620 · 1 |
| Katastrophen, Wochenereignisse, Zusatzphase, Einkauf | wie §7.14 | gleich alt | gleich alt |

Außerhalb des Handels ist „neu gegen O“ gleich „alt gegen O“, weil der Port dort dieselben Bilder zur selben Zeit zeigt. Die kleinen
Unterschiede in der Spalte K kommen also vom RefEmu: O und K haben ab dem ersten Handel eine andere Lage der Zeitgeber-Interrupts
(A066).

**Port langsamer als das Original** (RefEmu- und Port-Datei vertauscht; „−4“ = Port 4 Bilder hinter dem Original). Über ±2 liegen vier
Folgen, alt und neu gleich:

| Folge (RefEmu-Bild, Abstände) | alt und neu gegen O | neu gegen K | Spanne des Originals über 16 Interruptphasen, Port |
|---|---:|---:|---|
| `roboter` Woche 0, Kauf (7343, 180) | −4 | −4 | Laden 475–477, Port 477 |
| `roboter` Woche 4, Kauf (68214, 379) | −4 | −4 | Laden 829–833, Port 833 |
| `roboter` Woche 9, Kauf (160591 in K, 160592 in O; 407) | −2 | −4 | Laden 865–869, Port 869 |
| `h2-h6-partie`, Endbilder (21511, 468) | −3 | −3 | Abend und Rangbild 4678–4686, Port 4688 |

Kein Fehler des Ports und keine Folge von #539, #540 oder #542: Der Port liegt im Laden in der Spanne, in den Endbildern 2 Bilder
darüber, also im Maßstab ±2 um die Spanne (§7.10). Die Spannen zählen den ganzen Abschnitt, nicht die einzelne Folge. Gemessen mit
`Robot_phase_takes_frames_within_the_span…`, lokal vom Laden der Wochen 0 bis 3 auf die Wochen 0 bis 9 erweitert (grün, der Port liegt in
jedem Laden und jeder Aufstellung in der Spanne), und mit `End_screens_count_the_work_of_the_original` (grün). Sonst ist der Port in der
Roboterphase höchstens 2, in allen anderen Abläufen höchstens 1 Bild langsamer.

**Port schneller: Drift 3 in der Roboterphase** (Woche 9, 234 Abstände ab RefEmu-Bild 161469) liegt als Zahl über dem Maßstab ±2. Kein Fehler des Ports:
O und K haben dort dieselbe Partie und weichen in derselben Folge selbst um 3 Bilder voneinander ab. Der Port liegt an jedem der 262
gemeinsamen Bilder zwischen O und K; gegen O ist seine Drift hier höchstens 2. In den zwei anderen Folgen, in denen sich O und K um 2 bis 3
Bilder unterscheiden (Woche 9 ab 160590, Woche 8 ab 144734), liegt er höchstens 2 bzw. 1 Bild neben der Spanne. Das ist der Maßstab aus
§7.10 (±2 um die Spanne des Originals). Die Spanne hier kommt aus zwei Läufen, nicht aus 16 Phasen wie im Test.

**Pausen:** Unterschiede über 2 Bilder gibt es nur als kürzere Ladepausen des Ports (103–139 Bilder: Handel, Katastrophen, Fat Mike,
Wettbewerb, Endbilder), an denselben Stellen wie im alten Stand. Länger als im RefEmu ist ein einzelner Abstand höchstens um 2 Bilder.

### 8.5 Bewegte Abläufe gegen DOSBox

Neu gegenüber §7: Die Bildfolgen der DOSBox-Läufe `dosbox-1`, `dosbox-2` aus `windows-abschluss/v0.9/bildfolgen/` (jedes ZMBV-Bild: `dosbox-1-2`, `dosbox-2-2`; Hash
wie `bildfolge.py`, §8.7) lassen sich über den Bildinhalt mit Port und K paaren, obwohl es andere Partien sind. Dauer gleicher Bildfolgen in
Bildern (DOSBox 70,086 Hz, sonst 70 Hz):

| Folge (Abstände) | DOSBox 1 / 2 | K | Port neu | Port alt |
|---|---|---|---|---|
| Roboterkauf Woche 0, laufende Figuren (171) | 439 / 437 | 399 | 401 | gleich neu |
| Roboterkauf Woche 1 (170) | 395 / 394 | 377 | 377 | gleich neu |
| Handel, erste Folge (106) | 219 / – | 217 | 217 | gleich neu |
| Endbilder, Rangbild (121 bzw. 120) | 489 / 486 | 483 / 480 | 484 / 480 | gleich neu |
| Endbilder, lange Folge (468) | 1025 / 1027 | 1014 | 1015 | gleich neu |

Port und K liegen höchstens 2 Bilder auseinander. DOSBox ist mit `cycles=fixed 3000` überall etwas langsamer als beide, wie in §3 und
§7 beschrieben. Fat Mike hängt an der Partie; gemeinsam ist nur eine Folge von 9 Abständen (DOSBox 33 Bilder, K und Port 32). Für den
Roboterkampf gibt es keinen Vergleich: Der eine Kampf im gepaarten Teil (`roboter` bis 430 s) hat mit den DOSBox-Läufen keine Folge von
mindestens 8 Abständen gemeinsam.

### 8.6 Was nicht mehr direkt mit DOSBox vergleichbar ist

- **Nur der Handel, und dort nur, was die Computer tun** (ab Woche 0): `h2-menue`, `h2-h6-partie` und `a059-bildtakt` (ab dem Handel
  der Woche 0) sowie alle Handelsphasen von `dosbox-1`, `dosbox-2`. Diese Abschnitte waren schon vorher nur als Struktur vergleichbar, weil
  DOSBox eine andere Partie spielt (§5). Blenden, Warteschleifen und Aufbau des Handels bleiben vergleichbar (§8.3, §8.5).
- **Weiter direkt vergleichbar:** H1, H2, H3, H6, H7, der Bildtakt der Wartestellen und die festen Bildfolgen aus §8.5.
- **Neue Aufnahme: nicht nötig.** Das unveränderte `T.EXE` zeigt in DOSBox wieder den alten Fehler, und der Zufall aus der Uhr ergäbe
  wieder eine andere Partie. Für den Handel genügt der RefEmu mit der Korrektur: dieselbe Partie, Bild für Bild.

### 8.7 Grenzen und Nachstellen

Gemessen sind zwei Partien (Uhrwert `2847C48B`, zwei Einstellungen) ohne Tongerät und ohne Fenster. Partien mit negativen oder sehr großen
Geldbeträgen kommen darin nicht vor; sie prüfen die Tests aus #539 und #542. Neue Issues: keine.

Die Probe liegt seit Dezember 2026 im Repo (die Angabe „nicht eingecheckt“ in §1, §5 und §7 ist überholt). Lokal geändert und nicht eingecheckt: Schalter des Ports, Ereignisse mit `DS:10D2` und
Bargeld je Aufruf, Zähler im Zweig `141D:03E7`, ein zweiter Bildhash und der Lauf K. Den zweiten Hash braucht nur §8.5: Die Probe schreibt
SHA-1 über das ganze Bild, `bildfolge.py` dagegen BLAKE2b (6 Byte) über die 6-Bit-RGB-Werte ohne 4 Bildpunkte Rand. Nur mit dem zweiten
Hash lassen sich die DOSBox-Folgen paaren (`roboter`: 998 gemeinsame Bilder mit K, 989 mit dem Port; mit SHA-1 keines). Der Lauf K:

```csharp
DosboxProbe.RefEmu(dosDir, outDir, name, (p, o) =>
{
    p.CorrectSideChoice();
    p.CorrectZeroDivisors(s => o.Events.Add((p.Machine.Seconds, $"zerodiv {s:X4}")));
    p.CorrectMoney(x => o.Events.Add((p.Machine.Seconds, $"money {x.Segment:X4}:{x.Offset:X4}")));
});
```

```bash
TON_PROBE_OUT=<t> TON_PROBE_SECONDS=230 TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter ToneProbeRuns
DOSBOX_PROBE_OUT=<p> DOSBOX_PROBE_ONLY=h2-h6-partie,h2-menue,h7-ton-aus,a059-bildtakt,roboter DOSBOX_PROBE_KEYS=30:40,33:3B,36:1C,39:1C \
  DOSBOX_PROBE_LANG=2500 TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter DosboxProbeRuns
python3 -I tools/dosbox/vergleich.py folge <ref>/audio/dosbox-0.74-3/h2-menue.dro <p>/port-h2-menue-opl.txt --dro-ab 200 --ab 164.3 --bis 64
python3 -I tools/dosbox/vergleich.py folge <ref>/audio/dosbox-0.74-3/h2-h6-partie.dro <p>/port-h2-h6-partie-opl.txt --dro-ab 286 --ab 220.02 --bis 145
python3 -I tools/dosbox/vergleich.py ablaeufe <p>/refemu-roboter-bildwechsel.csv <p>/port-roboter-bildwechsel.csv --folgen 5
# Port langsamer: Dateien vertauschen (die Ausgabe nennt den Port dann „RefEmu“ und umgekehrt)
python3 -I tools/dosbox/vergleich.py ablaeufe <p>/port-roboter-bildwechsel.csv <p>/refemu-roboter-bildwechsel.csv --folgen 5
```

Für Woche 10 (§8.1) gilt dieselbe Probe mit `DOSBOX_PROBE_LANG=2700`.
