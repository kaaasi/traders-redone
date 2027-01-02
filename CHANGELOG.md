# Zwischenstände

## Version 0.92.0 – Testversion, Stand Runde 13 mit Nachtrag (Nummer vom Nutzer, 02.01.2027; kein Release, kein Tag)

- Steuerung nur noch mit der Tastatur (Wunsch des Nutzers, #536): Joystick, Maus und Parallelport samt Kalibrierung sind entfernt. Im Spiel ändert sich mit den
  Standardeinstellungen nichts; Spielstände mit einer solchen Steuerung bekommen beim Laden wie bisher Tasten. `--original-tasten` betrifft nur noch Enter und W, A, S, D.
- Handel: Ein Computergegner wird nicht mehr durch einen zufälligen Rest im Speicher zum Käufer oder Verkäufer (Fehler des Originals, #537).
- Negative Geldbeträge bringen das Spiel nicht mehr zum Absturz: Ölpreis, Mindestpreise im Handel, Budget der Computer und Maßstab der Wochenbilanz
  rechnen auch dann weiter, wenn das Original durch null teilt (#537).
- Geldbeträge über 32.767 und unter 0 stimmen jetzt überall (Fehler des Originals, #541): Der Sieger im Roboterkampf bekommt die ganze Beute, ein negatives Vermögen
  beendet die Partie nicht mehr, Schulden erscheinen mit Minuszeichen (sehr hohe gekürzt, z. B. `-1234K`), und Preise, Vermögen, Computergegner und Wochenbilanz
  rechnen auch mit Millionen richtig.
- Zahlen werden nicht mehr abgeschnitten (Fehler des Originals, #546): Gewinne und Verluste ab 10.000 beim Geldereignis (aus 10.500 wurde `1050`), Raketenpreise ab 1.000,
  Wochen ab 100 an der Achse der Bilanz und Vorräte ab 1.000, die Fat Mikes Geschenk hinterlassen kann (Ernte, Geschenk, Fat Mike, Wettbewerb, Beute im Roboterkampf).
  Im Handel steht bei solchen Vorräten `1K`, und Tanks und Zeiger laufen nicht mehr über ihren Rand.
- Der Wettbewerb bei Fat Mike bleibt nicht mehr stehen (Fehler des Originals, #554): Selten lief die Figur eines Computers beim Aussuchen ihres freien Felds endlos
  zwischen zwei Feldern hin und her, und die Partie war verloren. Jetzt nimmt sie eines der beiden. Dasselbe gilt für den Anbau, wenn der Ölverbrauch
  ausgeschaltet ist; dort kam es öfter vor.
- Sehr kleine Spielfelder (vor allem 4 × 3) bleiben in der ersten Woche nicht mehr stehen (Fehler des Originals, #556): Ist für den Laden eines Spielers kein erlaubter
  Platz mehr übrig, darf er auf jedes freie Feld. Das gilt für Computer und Menschen; der Boden darunter wird zum Ladengrund.
- Im Roboterkampf bleibt der letzte Computerroboter nicht mehr für immer stehen (Fehler des Originals, #557): Sehr selten zielte er auf einen Gegner, der schon fort war,
  und der Kampf endete nie. Jetzt gibt er ihn auf und spielt weiter.
- Ein Roboterkampf, der nie enden würde, endet jetzt von selbst, als hätte jemand K gedrückt (Fehler des Originals, #559): Sehr selten liefen Computerroboter an einem Hindernis
  immer im Kreis. Das Spiel greift nur ein, wenn sich der Kampf nachweislich endlos wiederholt, und nie, solange noch ein Mensch im Kampf ist; die Beute bleibt erhalten.

## Version 0.91.0 – Testversion, Stand Runde 13 (Nummer vom Nutzer, 28.12.2026; kein Release, kein Tag)

- Roboterkampf abkürzen (Wunsch des Nutzers, #517): Ist nur noch ein Roboter unterwegs und fliegt nichts mehr, steht unten „Last robot: K ends the battle“. **K**
  beendet den Kampf sofort, die Beute bleibt erhalten. `--original-kampf` schaltet das ab.
- Fehlerbericht (F12): nennt nach dem Ende einer Partie auch in der nächsten die richtige Phase (#529). Die beim Nutzer getestete ZIP-Datei enthält das noch nicht.
- Intern: Die Tastenklicks beim Bauen und an den Stationen löst jetzt der Spielkern aus wie im Original, hörbar ändert sich nichts (#262, #443). Prüf- und Messwerkzeuge
  verbessert (#411, #451, #526).

## Version 0.9.0 – Testversion für Windows, aus Nutzersicht (veröffentlicht 26.12.2026, Tag `v0.9`, `main` `54e431c`)

[Release v0.9](https://github.com/kaaasi/traders-redone/releases/tag/v0.9), Vorabversion, nur für Windows. Freigabe durch den Nutzer am 26.12.2026.

**Was die Version kann**

- Ganze Partien vom Hauptmenü bis zum Endbild, mit Computergegnern, Roboterkampf, Musik und Effekten.
- Läuft unter Windows ohne Installation: ZIP entpacken, `Traders.exe` starten und den Ordner mit den eigenen Originaldateien der DOS-Fassung auf das Fenster
  ziehen. Das Spiel startet sofort und merkt sich den Ordner. Oder die Dateien nach `gamedata/dos/` legen (#503). Originaldateien sind nicht enthalten. Spielstände liegen in `spielstaende/`.
- Fehler melden direkt im Spiel: **F12** hält Spiel und Ton an und öffnet ein Fenster mit Bild und Textfeld. Strg+Enter legt einen Bericht mit Bildern, Spielzustand,
  Tasten und Ton-Log als ZIP-Datei in `fehlerberichte/` ab, Esc bricht ab; danach geht es genau an derselben Stelle weiter (#486, #512). Berichte enthalten Bilder und Daten des Originals
  und gehören nicht öffentlich ins Netz. Einzelheiten in `LIESMICH.txt`.
- Steuerung für zwei Spieler an einer Tastatur: Spieler 1 mit Pfeiltasten und **Enter** (auch Einfg oder Ziffernblock 0), Spieler 2 mit **W, A, S, D** und Leertaste.
  Tabelle in `LIESMICH.txt` (#490, #501).

**Geändert seit dem Rundenabschluss am 05.12.2026**

- Spieler 2 steuert mit W, A, S, D statt mit Q, A, Y, X (Testbefund, #501).
- Die Musik im Hauptmenü läuft weiter, wenn man etwas umstellt, bis die Partie beginnt (Testbefund, #502).
- F12 legt je Meldung eine ZIP-Datei an statt eines Ordners (Wunsch des Nutzers, #512).
- Im Roboterladen läuft die eigene Figur nur, solange links oder rechts gedrückt ist, und bleibt beim Loslassen stehen (Testbefund, #511).
- Findet das Programm die Originaldateien nicht, sagt es, welche fehlen, wo es gesucht hat und was zu tun ist, statt ein Farbbild zu zeigen (Testbefund, #503).
- Tasten zählen nach ihrem Platz wie im Original, nicht nach der Beschriftung. Auf deutscher Tastatur lag „links“ von Spieler 2 vorher auf Z statt auf Y;
  Tasten mit Umlauten und ß kamen gar nicht an, und das `+` neben Ü wirkte wie das des Ziffernblocks (#490).
- Tempo: Bewegungen und Abläufe laufen so schnell wie im Original auf einem Rechner mit 3 Millionen Befehlen je Sekunde, vorher
  teils schneller (z. B. Fat Mike und Roboterkauf). Abweichung höchstens 2 Bilder; beim Laden und Aufstellen der Roboter und bei den
  Endbildern schwankt schon das Original (#429). `--ohne-rechenzeit` schaltet das für Vergleiche ab.
- Endbild: Die Rangzeilen werden nach und nach aufgedeckt wie im Original, statt auf einmal zu erscheinen (#445).
- Bild: Farbblenden, Seitenwechsel und die Wischblende der Wochenbilanz folgen dem Takt des Originals; vorher fehlten Zwischenbilder (#454, #461).
- Ton: Effekte kommen in den gemessenen Szenen im Rahmen der Messgenauigkeit nicht mehr später zum Bild als in DOSBox, vorher rund 0,1 s zu spät (#447, #465).
- Ton läuft unabhängig vom Spielablauf: Musik und laufende Effekte spielen weiter, auch wenn das Spiel länger rechnet, eine Szene lädt oder das Fenster
  verschoben wird (#475). Gemessen und gehört auf zwei Windows-Rechnern, darunter ein langsamer: keine Aussetzer, kein Knacken (#465).
- Mehrere Partien nacheinander: Nach einem Spielende läuft und endet auch die zweite und jede weitere Partie wie die erste. Vorher blieb das Rangbild rund eine Stunde stehen (#505).
- Auslieferung nur noch für Windows, kein Linux-Paket (#416).

**Bewusst anders als im Original**

- Ladepausen sind kürzer (#426).
- Die Code-Abfrage beim Start wird nicht gezeigt.
- F12 (Fehlerbericht) gibt es im Original nicht; die Taste erreicht das Spiel nie.
- Enter ist zusätzlich Feuertaste von Spieler 1, und das Steuerungsmenü bietet nur die beiden Tastensteuerungen an: Joystick, Maus und Parallelport sind nicht
  angeschlossen. Spielstände mit solchen Steuerungen bekommen Tasten. Die linken Tasten sind W, A, S, D statt Q, A, Y, X. `--original-tasten` stellt alles wie im Original ein; Joystick, Maus und Parallelport bleiben trotzdem ohne Funktion (#490, #501).
- Menümusik: Im Original beendet sie der erste Klick, weil Musik und Klicks sich einen Tonchip teilen. Hier spielt sie auf einem eigenen weiter; nach dem Vorspann folgt
  das Menüstück und wiederholt sich. `--original-musik` schaltet das ab (#502).
- Roboterladen: Im Original läuft die Figur nach einem Tastendruck von selbst weiter. Hier läuft sie nur bei gehaltener Taste; `--original-laufen` schaltet das ab (#511).
- Ohne Originaldateien kommt eine Meldung, die einen Ordner annimmt (#503).
- Nach dem Spielende geht es zurück ins Hauptmenü (`--original-ende` beendet das Programm stattdessen wie das Original).

**Bekannte Einschränkungen**

- Der Start dauert rund 0,2 s (schneller PC) bis 0,4 s (langsamer Mini-PC) länger als vor dem Umbau des Tons.
- Rechnet das Spiel mehrmals kurz hintereinander lange, können Effekte gegeneinander verrutschen, in der Simulation um höchstens 0,18 s, und sehr selten wird
  ein Effektton abgeschnitten. Der Verzug baut sich in der nächsten Pause der Effekte oder nach etwa 10 s wieder ab. Die Musik bleibt im Takt. Im Hörtest ist das nicht aufgefallen (Einzelheiten: `docs/analyse/AUDIOTHREAD.md` §8.4).

**Prüfung und Freigabe**

- Gesamtreview aller Änderungen vom 04.12. bis 24.12.2026 (`main` `4ae775a`): „ja“, keine Programmfehler gefunden (`docs/reviews/2026-12-23-r12-gesamt-v09.md`).
- Alles danach (Fehlerbericht, Steuerung, Testbefunde, weitere Partien) hat je ein eigenes unabhängiges Review mit „ja“; kleine Korrekturen danach (Tests, Texte, Fehlerbericht, Rücksetzliste) hat die Leitstelle geprüft.

## Runde 12 – v0.9 zum Nutzertest (03.–05.12.2026) · letzter Code `bc36bae`, Abschluss nach Gesamtreview „Ja“ · Version 0.9.0

- Prozess: Plan (PR #363, Plan-Review „Nein“ R12P-1–9 eingearbeitet), Nachtrag (PR #382).
- Spur 2 `auslieferung` (PR #366): Version 0.9.0, Release-Workflow (Tag `v0.9`), Paketprüfung, `LIESMICH.txt`, Issue-Vorlage „Testbefund v0.9“; #341, #342.
- Spur 0 `ton` (PR #365): Ursache der Ton-Abweichungen belegt (Neuanschläge eines Ticks auf einer Samplestelle verloren; RefEmu = DOSBox) und behoben; #285–#287.
- Spur 1 `kampfbild` (PR #367): alle 14 Zufallsstellen des Kampfes Bild für Bild; Kampfende `37C7` im Spiel; #357, #359, #360.
- Fixläufe: Lizenztexte und Workflow (#378), Paketaufbau als Einzeldatei mit `lizenzen/`, `gamedata/dos/`, `spielstaende/` (#386), Tonausgabe über SDL2 statt OpenAL Soft (#384), Sammel-P3 aus der Abschlussprüfung (#390, #394, #408) mit #369 (Wunschart ohne Vorzeichen) und #403 (Joystick-Kalibrierung ohne Gerät wie im Original), Infrastruktur (#407: CI-Zeitgrenze 90 min, Release nur von `main`, festgeschriebene Paketversionen).
- Abschlussprüfung P1–P5 „Ja“; Gesamtreview (Codex, zwei Teile) „Ja“: kein Produktfehler; P3 → #411. **M14 ✅**, v0.9 auslieferungsbereit.

## Runde 11 – Roboterkampf mit KI, Nachlauf, Einbindung (01.–03.12.2026) · letzter Code `5c83d91`, Abschluss nach Gesamtreview „Ja“

- Prozess: Plan (PR #331, Plan-Review „Nein“ R11PL-1–6 eingearbeitet).
- Spur 1 `kampf-ki` (PR #334 vorab, #344): Kampf-KI `150F` (Rest, 33 Routinen, 7 Aufrufstellen von `random`).
- Spur 2 `zug` (PR #333 vorab, #345): Kampfzustand und Kampfhilfen, Zug `0EDE:0224`/`016D`.
- Spur 3 `treffer` (PR #336): Schüsse, Treffer, Explosion (15 Routinen).
- Spur 4 `sammel` (PR #335): #307, #313, #321, #328.
- Spur 0 `kampf` (PR #355): Kampf `0EDE:0009` mit Nachlauf `0535:06CE`, Szene pixelgenau, Aufruf 18 vollständig; Host spielt die
  Roboterphase standardmäßig original (`--ohne-roboter` schaltet ab); Gesamtpartie mit Roboterkampf; Issues #327, #346, #349–#351, #353, #354.
- Gesamtreview (Codex) „Ja“: Partie bis zum regulären Ziel mit 17 Kämpfen gleich dem Original; P3 → #359, Testlücke #360. **M12 ✅.**
- Fahrplan (Nutzer 03.12.2026): nächste Version ist v0.9 zum Test durch den Nutzer, frei von bekannten Fehlern; v1.0 erst nach Lösung der gemeldeten Fehler.

## Runde 10 – Roboterphase bis vor den Kampf (28.–30.11.2026) · letzter Code `0596d83`, Abschluss nach Gesamtreview „Ja“

- Prozess: Plan (PR #288, Plan-Review „Nein“ R10PL-1–6 eingearbeitet), Nachträge (PR #304).
- Spur 2 `kauf-ki` (PR #292 vorab, #306): gemeinsame Hilfen `1C68:0A28`/`0AB0`/`0B02`, `150F:1B56`; Kauf-KI `16D6` im Gleichschritt.
- Spur 3 `feld` (PR #291 vorab, #302): Feld-Hilfen, Kampffeld `1E7E:0004` (26 × 26), Kampfvorbereitung `150F:012E`, Szene pixelgenau.
- Spur 4 `aufstellung` (PR #295): Aufstellungs-KI `12C8`, Aufstellung `0535` im Kern und als Szene je Bild.
- Spur 1 `kauf` (PR #294): Roboterphase-Steuerung und Kauf `1C68` mit Mensch, Szene pixelgenau; Grenzfall Vorratsgrenze (#317).
- Spur 5 `sammel` (PR #293): Gesamtpartie mit regulärem Ziel Bild für Bild bis zum Teardown (#275), Fortsetzen nach dem Ende (#276), #249, #75; `tools/pruefen.sh --hintergrund`/`--stand`, Warnung für Ausnahmelisten ohne Test.
- Spur 0 `roboter` (PR #322): Aufruf 18 im Kern bis vor den Kampf, Mehrrundenprobe, Host `--original-roboter`; #312, #314.
- Fixläufe: #300 (#296 kein Portfehler, Tastenplanung der Probe; #75 B1), #303 (#297 fehlender Tastenklick bei Katastrophen).
- Gesamtreview (Codex) „Ja“: keine neuen Fehler; P3 → #327, #328. M12 🟡.
- Außerhalb der Runde: Abdeckungsüberblick `T.EXE` (PR #283), Hörvergleich M14 (PR #284, Befunde #285–#287 zurückgestellt).

## Runde 9 – Ende und Abend, Ton, Gesamtpartie ohne Roboterkampf (22.–24.11.2026) · letzter Code `c8e35de`, Abschluss nach Gesamtreview „Ja“

- Prozess: Plan (PR #239, Plan-Review „Nein“ R9PL-1–9 eingearbeitet; F1 = B, E8 nach v1.0), Einheit der OPL-Ticks und
  Phasenregel `DS:1180` (PR #250, R9M-1/R9T-1).
- Spur 5 `sammel` (PR #242): #236, #221, #220, #75 B2/B3, #49; #76 R3H-1/-3.
- Spur 3 `musik` (PR #244): CMF-Wiedergabe nach `FXDRIVER.EXE` V1.06, eigener LZEXE-Entpacker, Marker `[ORIGINAL-FX]`.
- Spur 2 `effekte` (PR #243): Tonsteuerung `218B`/`21A7` im Kern, Effektmaschine `0000:06FE`–`15B1` mit Ring und eigenem Zufall; #76 R3H-2.
- Spur 4 `klang` (PR #245): OPL2-Synthese als Übertragung von ymfm (BSD-3-Clause, `THIRD_PARTY.md`), Tonausgabe im Host, WAV-Export.
- Spur 1 `ende` (PR #241): Rest von `20B3:0005` (Endbild, Abend, Rangbild, 26 Routinen) Bild für Bild, Szene pixelgenau.
- Spur 0 `partie` (PR #259): Ende und Ton in Woche und Host eingebunden, Gesamtpartie gegen den RefEmu (Ziel und F10), Host
  spielt ohne Halt; Rückkehr ins Hauptmenü als Host-Abweichung (F3 = B, `--original-ende`); #253, #254, #256.
- Fix #264 (PR #265): `StationScene` las die Texttabelle aus dem Schichtenabbild; Folgelauf (PR #270): Probe mit Mensch frei,
  Tonmerker im Gleichschritt (#268). Zwischenziel **Gesamtpartie ohne Roboterkampf** erreicht.
- Gesamtreview (Codex, zwei Teile) „Ja“: keine neuen Fehler; Testlücken → #275, #276. M13 abgeschlossen, M14 bis auf den Hörvergleich.

## Runde 8 – Fat Mike, Wettbewerb, Einkauf, ganze Woche im Host (17.–22.11.2026) · letzte Spur `4aa1566`, Abschluss nach Gesamtreview „Ja“

- Prozess: Plan (PR #214, Plan-Review „Nein“ R8PL-1–5 eingearbeitet, Delta-Prüfung Leitstelle).
- Spur 3 `sammel` (PR #216): Alias-Regel im Architekturcheck (#193), Handel Wochen 1/3 Bild für Bild (#205), Host-Bildtest
  mit Roboter-Schalter und Zusatzphase (#208).
- Spur 1 `fatmike` (PR #217): Fat Mike `1F63:000F` und Wettbewerb `1F63:0B03` samt zweiter Feldrunde im Kern und als Szene.
- Spur 2 `einkauf` (PR #218): Einkauf `08CF:0004` (41 Routinen) Bild für Bild, Szene pixelgenau; Grenzfall Bargeld = Preis (R8E-1).
- `zeitlimit` (PR #223): Zeitlimit 20 min je Test in `tools/pruefen.sh` und CI, Abbruch gilt in jedem Lauf als Fehler; Regel
  Machbarkeitsprüfung/Abbruchzähler für Differenztests (Anlass: Endlosschleife im Testaufbau von #217); #228.
- Spur 0 `woche` (PR #230): Aufrufe 26, 29, 30 eingebunden, Mehrrundenprobe Wochen 0–4, Host spielt Woche für Woche; Rechenbudget
  im RefEmu (#222).
- Prozess: Nachtrag (PR #224, Aufräumen vor v1.0 im Fahrplan), Status (PR #233). 1204 Tests grün mit Originaldaten.
- Gesamtreview (Codex) „Ja“: keine neuen Fehler; Testlücke Endlosfall `1F63:08DA` → #236. M7 und M11 abgeschlossen.

## Runde 7 – Endprüfung, Handel, Handels-KI, Zusatzphase (16.–17.11.2026) · letzte Spur `b335163`, Abschluss nach Gesamtreview „Ja“

- Spur 2 `handelski` (PR #184): Handels-KI `141D` (17 Routinen) mit Vertrag für den Handel, Gleichschritt Wochen 0–3; #163,
  #165, #166.
- Spur 0 `ende` Teil 1 (PR #188): Endprüfung `20B3:0005` bis zur Entscheidung (32 Bit vorzeichenlos, R7P-1/-2), Host-Schalter
  `RobotPhaseSkip` für Aufruf 18 (abschaltbar `--original-roboter`, Nutzer 16.11.2026); #157, #158, #180.
- Spur 3 `zusatz` (PR #187): Zusatzphase `1DEF:000C` im Kern und als Szene; #162.
- Fix #189 (PR #199): Reihenfolge Wochenereignis → Stationsphase im Host.
- Spur 1 `handel` (PR #186): Handel `0B9F:0002`/`0C29` Bild für Bild mit KI-Anbindung (Stapelwort von `0397`), Szene pixelgenau; #192.
- Spur 0 `ende` Teil 3 (PR #206): Aufrufe 23/24 eingebunden, Mehrrundenprobe Wochen 0–4, Host bis Fat Mike; #194, #201.
- Prozess: Plan (PR #182, Plan-Review „Ja“ mit R7P-1–4), Status (PR #209), Modellwahl Haiku–Fable. 1141 Tests grün mit Originaldaten.
- Gesamtreview (Codex) „Ja“: keine neuen Fehler oder Testlücken. M8 abgeschlossen.

## Runde 6 – Katastrophen, Wochenereignisse, Stationen, Ernte (15.–16.11.2026) · letzte Spur `ebaddee`, Abschluss nach Gesamtreview

- Regelseite des Kerns (PR #149, Spur 1 Teil 1a): `src/Traders.Core/Pixels/` für regelrelevante Pixel ohne Projektreferenz
  (R6P-1, `AGENTS.md` §4); #155/#156.
- Fix #147 (PR #150): Host setzt die Heap-Zeiger von Atlas und Masken; Host-Test Bild für Bild durch den Anbau; #113.
- Spur 2 `ereignisse` (PR #146): Wochenereignisse `17CB:0005` im Kern und als Szene; Leseregel über Methodenparameter (#139),
  Rückrichtung für alle Projekte (#76 P3-1).
- Spur 1 `katastrophen` (PR #153): Katastrophen `111D:0009` mit Sternvorführung `0112` auf der Regelseite, alle Arten im
  Gleichschritt, Szene pixelgenau; #140, #131.
- Spur 3 `stationen` (PR #151, F1 = B): Stationen, Raketenflug, Piraten `1B03:0009` (44 Routinen), Takt je Bild nach R6S-1.
- Spur 0 `ernte` (PR #152): Ernte `22A3:02D3` mit Szene; Einbindung der Aufrufe 4, 9, 11, 16; Mehrrundenprobe Wochen 0–4 mit
  Mensch und Katastrophe; Host spielt bis zur Ernte, Halt an Aufruf 18; #135.
- Prozess: Plan (PR #143, #148), CI-Zeitlimit 30 min (PR #172, #167). 1041 Tests grün mit Originaldaten.
- Gesamtreview (Codex, zwei Teile) „Ja“: keine Fehler, eine Testlücke (Host-Seitenzustand, #180). M6, M9, M10 abgeschlossen.

## Runde 5 – Wochenbilanz, Wochenplanung, Anbau mit Anbau-KI (13.–14.11.2026) · letzte Spur `96b01bf`, Abschluss `9c7c564`

- Spur 2 `planung` (PR #123): Wochenplanung der Computerspieler `11A3` (15 Routinen, beide Durchgänge) mit Differenztests über vier
  Wochen; Sammelmarker in `abdeckung.py` (#109), Erbe nur für Far-Einsprünge des Kopfsegments (R5PL-1); #99 R1/R3.
- Spur 1 `anbau-ki` (PR #125): Computerzug `135D` (14 Routinen) und Helfer `0609:074D`/`100F`, Vertrag für die Anbauphase.
- Spur 3 `bilanz` (PR #124): Leseregel der Szenen (#101, #103, #105), Warteschleife `21FD:0004` mit `1F63:113E`, Wochenbilanz
  `0825:000A`/`02D7` im Kern und als Szene pixelgenau; #101 R4M-1.
- Spur 0 `anbau` (PR #122): Anbauphase `0609:0004`/`03E0` im Kern und als Szene Bild für Bild gegen den RefEmu; Einbindung der
  Aufrufe 3/6/8/21 und Wächter 4; Mehrrundenprobe mit Mensch über vier Wochen; Host spielt Bilanz und Anbau (F1 = A).
- Fix R4W-1 (PR #127, #126): Host richtet Seitennummern und ersten Seitenwechsel ein; Menüänderungen sofort sichtbar.
- Prozess: Plan (PR #117), Zugriffsweg Referenz-Repo (PR #118). 882 Tests grün mit Originaldaten.
- Gesamtreview (Codex) „Ja“: keine Fehler, eine Testlücke der Leseregel (R5G-1, #139). M5 abgeschlossen.

## Runde 4 – Programmablauf, Menüs, neue Partie, Spielfeldschicht (12.–13.11.2026) · letzte Spur `9efc2d2`, Abschluss nach Fix #111 `69db0d4`

- Spur 2 `partie` (PR #92): neue Partie `0E31` (sieben Routinen, Ziehungsfolge) mit Differenztests; #74.
- Spur 1 `menue` (PR #93): Menülogik `192D` im Kern (sieben Zufallsquellen), neues Projekt `Traders.Presentation` mit
  Menüszene pixelgenau, Bild- und Zufallsfolge je Rücklauf im Gleichschritt mit dem RefEmu (#86); Architekturregeln mit Rückrichtung.
- Spur 3 `spielfeld` (PR #95): Befehlsquelle `0E9E` mit sechs Steuerungsarten (Gerätemodell im RefEmu), Feldart `0609:10D2`,
  Cursor `0609:047B`, Spielfeld-Szene pixelgenau.
- Spur 0 `programm` (PR #96): Programmphasen `1777:000C`, Start `0DFD:000D`, Lader `186C`, Code-Abfrage `21FD:0687` (F1 = B),
  Host mit Menüszene, Mehrrundenprobe mit Mensch über vier Wochen (#81).
- Prozess: Plan (PR #90), Aufgaben legt allein die Leitstelle an (PR #94). 751 Tests grün mit Originaldaten.
- Gesamtreview (Codex) „Nein“ wegen P2 R4G-1 (Bildnachholung im Host, #110); Fix #111 mit Regressionstest. M4 abgeschlossen.

## Runde 3 – Phasenmaschine, Wochenregeln, Grafikschichten, Host (11.–12.11.2026) · letzte Spur `fd46c2b`

- Spur 0 `takt` (PR #66): Maschinenabzug im RefEmu (Wiederaufsetzen bitgleich), Phasenmaschine im Kern mit Tick-Takt und Zufall je
  Bild als Kern-Ereignis (F3 = A, `AGENTS.md` §4), acht Regelschritte angebunden, zwei Mehrrundenproben über vier Wochen gegen den
  RefEmu, Abbruchweg B; Fixlauf B1/B2/B5 (#79, #80).
- Spur 1 `regeln` (PR #67): Wochenpreise, Obergrenzen, Schwund, Vermögen/Rang/Verlauf, Produktion, Wetter, Edelsteinkurs,
  Warenpreise – 15 Originalroutinen mit Befund und Differenztest.
- Spur 2 `schichten` (PR #68): Seiten `0B67`, Paletten/Blenden `21FD`, Farbregister `2295`, Befehlsliste `0A96` (17 Typen), Hilfen
  `0A69`, bewegte Objekte `21AF`; #60 geklärt (nicht erreichbar).
- Spur 3 `host` (PR #69): Befunde Eingabe/Zeitgeber `27C6` und Steuerung `0E9E`, `src/Traders.App` (MonoGame, ohne Szenen),
  Ton-Analyse `docs/analyse/TON.md`.
- Prozess: Plan (PR #63), Freigaben der Leitstelle (Referenz-Repo, Labels, Merges; PR #64). 635 Tests grün mit Originaldaten.
- Gesamtreview (Codex, zwei Teile) „Ja“: keine neuen Fehler; Testlücke Bildschirmhandler mit Zufallsfolge → #86 (R4). M3 abgeschlossen.

## Runde 2 – Altbestand übernehmen (11.11.2026) · letzte Spur `b55ce3a`, Abschluss nach Fixlauf #59 `4022a66`

- Spur 0 Bestandsaufnahme (PR #33, Fable): Karte aller 45 Segmente von `T.EXE`, Spiegel gegen Port und Altbranches, RefEmu-Proben P1–P6
  (`docs/analyse/BESTAND.md`); Nachzug in `DATENLAYOUT.md`, `STATUS.md`, Plan (PR #40); Entscheidungen: nur VGA, Zwischenziel
  Gesamtpartie ohne Roboterkampf, F3 = A (Zufall je Bild als Kern-Ereignis).
- Spur 1 RefEmu (PR #46): Tastendruck mit Haltezeit, FXDRIVER als TSR, Code-Haken, Aufrufspur, OPL-Spur; Wochenlauf als Orakel
  (`StartGame`, `RunToWeekStart`, `RunToMarker`) mit festen Zufallszuständen aus P1/P5.
- Spur 2 VGA-Treiber `23CD` (PR #43): Mode-X-Speicher, RAM-Atlas, 29 Treiberadressen mit Sammelbefunden und Differenztests.
- Spur 3 Phasen (PR #44): `tools/callgraph.py` (Ausgabe nur lokal), Befunde `1777:000C`/`01F8`, Test der Markenfolge über zwei Wochen.
- Prozess: Zugriff der Läufe auf das Code-Repo (PR #32), `proben.sh` nach Übernahme (PR #45).
- Gesamtreview (Codex) „Nein“ wegen P2 #57; Fixlauf #59 behebt #57, #58, #50 (16-Bit-Umlauf, Speicher außerhalb der Fenster). 451 Tests
  grün mit Originaldaten.

## Runde 1 – Umstellung auf den Ablauf des Eishockey-Managers (11.11.2026) · `main` `1aead2b`

- 1. Werkzeuge (PR #4): SDK-Release `claude-werkzeuge`, `tools/pruefen.sh`, schlanke `build.yml` statt `ci.yml`.
- 2. Prozessdoku (PR #5): Rollen, Runden, Kurzaufrufe, Review-Kette, Merge-Prüfung; Labels.
- 3. Abdeckung (PR #6): `tools/abdeckung.py` erzeugt die Routinen-/Segmenttabellen in `STATUS.md`; Marker `[ORIGINAL]`,
  `[DIFFERENTIAL]`; Kommentare im Quelltext Englisch.
- 4. Referenz-Repo (PR #19, traders-referenz#1): Originale, Disassemblierung, RefEmu-Bilder und Videobilder nur noch im privaten
  Repo `kaaasi/traders-referenz` (`tools/claude/fetch-reference.sh`); Tests mit Originaldaten `[GameDataFact]`; drei Prüfläufe;
  CI mit Originaldaten über Secret `TRADERS_REFERENZ_TOKEN`; Git-Historie bereinigt.
- Workflow „Branches aufräumen“ (PR #18).
- Kein neuer Portierungsmeilenstein; 396 Tests grün mit Originaldaten (`tools/pruefen.sh`, CI).

## Repositorymodernisierung (27.10.2026) · Integration `76df32b`

- Anbieterunabhängige AGENTS.md, Übergaben und Worktree-/PR-Ablauf.
- Integrationsprüfung mit JSON-Nachweisen und Fehlerfalltests.
- Lesende Build-CI, separater vertrauenswürdiger Publisher, manuelle Diagnosen.
- IDIV-Grenzfall korrigiert und gegen RefEmu abgesichert; gemeinsame Testpfade.
- Kein neuer Portierungsmeilenstein; Paketstände bleiben separat zu integrieren.


Jeder Meilenstein-Stand wird hier mit Commit festgehalten (keine Tags).

## v0.3 – Integration AP1 + AP3 (25.10.2026) · Commit `2c02a38`

- AP1: Referenz-Emulator (286, DOS/BIOS/VGA), T.EXE läuft bis ins Hauptmenü, `random()` gegen Original geprüft ✅
- AP3: Datenlayout (52 Spielstandfelder), C#-Spielzustand, Spielstand lesen/schreiben
- Leitstelle: VGA-Bildkopf korrigiert (Pixel ab Byte 772), Emulator-Startlauf in jedem CI-Lauf
- 388 Tests grün (Linux + Windows)

## v0.2 – Ressourcen M1 (25.10.2026) · Commit `502f9a1`

- Schriften (groß 16×12, klein 16×5), Masken-Atlas, Musik-Kopf „A.H.“
- Ton-Treiberschnittstelle `int 64h` dokumentiert
- Asset-Viewer (MonoGame) und erweiterter PNG-Export
- Formatdoku `docs/RESSOURCENFORMATE.md`

## v0.1 – Fundament (25.10.2026) · Commit `a6cc3fe`

- Portierungsplan M0–M15, Erweiterungen E1–E7
- Originaldateien (DOS, Amiga) mit SHA-256-Prüfung in CI
- Ressourcen: PowerPacker PP20, VGA-Atlas + Palette, Texttabelle, PNG-Export
- Analyse: Segmentkarte (45 Module, ~890 Funktionen), Disassemblierung je Modul
- Kern: Original-Zufallsgenerator `21FD:01BA`, 16-Bit-Arithmetik-Helfer


## AP3 Stand 2 – Savegame-Differenztests

- Stand `f45f778` mit bewahrter Branch-Historie integriert.
- Original-Speichern/Laden, Speicher-Nebenwirkungen und Kurzdatei-Fehlerfall gegen RefEmu geprüft.
