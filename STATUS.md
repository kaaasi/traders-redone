# Portierungsstatus

Stand: 02.01.2027 · Runde 12 (v0.9 zum Test durch den Nutzer) mit Nachtrag umgesetzt ([archiv/runde-12.md](docs/archiv/runde-12.md)); [v0.9](https://github.com/kaaasi/traders-redone/releases/tag/v0.9) am 26.12.2026 als Vorabversion veröffentlicht (Freigabe des Nutzers); Runde 13 (offene Issues nach v0.9, Testversion 0.91) abgeschlossen, Gesamtreview ja, danach Nachtrag mit korrigierten Originalfehlern ([archiv/runde-13.md](docs/archiv/runde-13.md)); nächste: Runde 14 (Aufräumen vor v1.0)

**Legende:** ✅ portiert und gegen Original geprüft · 🟢 portiert, Tests grün, Originalvergleich
(RefEmu) noch offen · 🟡 in Arbeit · 🔍 analysiert, noch nicht portiert · ⬜ offen

## 1. Meilensteine

| # | Meilenstein | Status | Bemerkung |
|---|---|---|---|
| M0 | Fundament (Repo, CI, Originale, Plan) | ✅ | Hash-Prüfung der Originale in CI |
| M1 | Ressourcen | 🟢 | PP20, VGA-Atlas (Kopf korrigiert), Palette, Texte, Schriften, Masken, Musik-Kopf, Asset-Viewer |
| M2 | Analyse-Infrastruktur / RefEmu | 🟢 | 286-Emulator (SingleStepTests grün), DOS/BIOS/VGA, Bildabzug; Partie mit FXDRIVER über mehrere Wochen, Halt an Phasenmarken (`RunToWeekStart`/`RunToMarker`, R2 Spur 1); Bestandsaufnahme aller 45 Segmente (R2 Spur 0); Maschinenabzug zum Wiederaufsetzen an Marken (R3 Spur 0) |
| M3 | Kern-Fundament | ✅ | RNG ✅, 16-Bit-Arithmetik, Spielzustand/DS-Layout + Spielstand; VGA-Treiber `23CD` (R2) und Grafikschichten `0A96`/`0A69`/`0B67`/`21AF`/Paletten (R3); Phasenmaschine mit Takt und Zufall je Bild, Wochenregeln ohne Bildschirm mit Differenztests und Mehrrundenprobe über vier Wochen (R3); Host `Traders.App` ohne Szenen (R3). Gesamtreview R3 „Ja“ |
| M4 | Menü & Setup | ✅ | Programmablauf `1777:000C` mit Start `0DFD`, Lader `186C`, Code-Abfrage `21FD:0687` (ohne Anzeige, F1 = B); Menüs `192D` im Kern, erste Szene pixel- und zufallsgenau je Bild gegen den RefEmu; neue Partie `0E31`; Host zeigt Menüszene und holt Bilder bildweise nach (#111); Mehrrundenprobe mit Mensch über vier Wochen (R4). Gesamtreview R4 nach Fix R4G-1 erledigt; Windows-Start per Hand bestätigt (Nutzer 13.11.2026), Menü-Neuzeichnen #126 behoben (#127) |
| M5 | Anbau | ✅ | Anbauphase `0609:0004`/`03E0` im Kern mit Szene Bild für Bild gegen den RefEmu, Computerzug `135D` mit Helfern `0609:074D`/`100F`, Wochenplanung `11A3` (beide Durchgänge), Warteschleife `21FD:0004`; Wochenschritte 3/6/8/21 und Wächter 4 im Port, Mehrrundenprobe über vier Wochen mit Mensch; Host spielt Bilanz und Anbau, Halt an Aufruf 9 (F1 = A). Gesamtreview R5 „Ja“ |
| M6 | Produktion & Wetter | ✅ | Wetter `21FD:021F`, Produktion `22A3:0003`, Schwund `22A3:026B` (R3); Ernte zeigen und einsammeln `22A3:02D3` im Kern und als Szene Bild für Bild gegen den RefEmu (R6 Spur 0). Gesamtreview R6 „Ja“ |
| M7 | Fat Mike / Schnecken | ✅ | Fat Mike `1F63:000F` (23 Routinen) und Wettbewerb `1F63:0B03` mit zweiter Feldrunde `0609:0080` im Kern Bild für Bild, Szene pixelgenau (R8 Spur 1); Aufrufe 26 und 30 eingebunden (Spur 0). Gesamtreview R8 „Ja“ |
| M8 | Auktion / Handel | ✅ | Handel `0B9F:0002` mit Bildschirm `0C29` und Handels-KI `141D` im Kern Bild für Bild, Szene pixelgenau (R7 Spuren 1/2); Aufrufe 19 (Endprüfung `20B3:0005` bis zur Entscheidung), 23, 24 (Zusatzphase `1DEF:000C`, Spur 3) eingebunden, Mehrrundenprobe Wochen 0–4; Host überspringt Aufruf 18 (abschaltbare Abweichung, Nutzer 16.11.2026) und spielt bis Fat Mike. Gesamtreview R7 „Ja“ |
| M9 | Rakete & Stationen / Piraten | ✅ | Stationswahl, Raketenflug, Piraten, Stationsertrag `1B03:0009` (44 Routinen) im Kern Bild für Bild, Pixel über die Regelseite `Pixels/`, Szene pixelgenau (R6 Spur 3, F1 = B). Gesamtreview R6 „Ja“ |
| M10 | Ereignisse & Katastrophen | ✅ | Katastrophen mit Sternvorführung `111D:0009` (Regelseite) und Wochenereignisse `17CB:0005` im Kern und als Szene (R6 Spuren 1/2); Aufrufe 4, 9, 11, 16 eingebunden, Mehrrundenprobe Wochen 0–4 mit Mensch und Katastrophe; Host spielt bis zur Ernte, Halt an Aufruf 18. Gesamtreview R6 „Ja“ |
| M11 | Wochenbilanz & Einkauf | ✅ | Wochenbilanz `0825:000A` mit Szene (R5); Einkauf `08CF:0004` (41 Routinen) im Kern Bild für Bild, Szene pixelgenau (R8 Spur 2), Aufruf 29 eingebunden; Host spielt Woche für Woche (Roboterphase übersprungen). Gesamtreview R8 „Ja“ |
| M12 | Roboterkampf | ✅ | Aufruf 18 `1C68:000B` vollständig im Kern Bild für Bild gleich dem RefEmu: Kauf mit KI, Kampffeld, Aufstellung (R10), Kampf `0EDE:0009` mit Kampf-KI `150F`, Zug, Treffer, Nachlauf `0535:06CE`, Szenen pixelgenau (R11); Host spielt die Roboterphase standardmäßig original (`--ohne-roboter` als Abweichung); Gesamtpartie mit Roboterkampf bis zum Programmende. Gesamtreview R11 „Ja“ |
| M13 | Ende / Rang | ✅ | Endprüfung `20B3:0005` vollständig: Endbild, Abend und Rangbild (26 Routinen) im Kern Bild für Bild, Szene pixelgenau (R9 Spur 1); in Aufruf 19 und Host eingebunden, Gesamtpartie bis zum Ende gegen den RefEmu (Spur 0); Rückkehr ins Hauptmenü als Host-Abweichung (F3 = B). Gesamtreview R9 „Ja“ |
| M14 | Ton | ✅ | Tonsteuerung `218B`/`21A7` im Kern, Effektmaschine `0000:06FE`–`15B1` (R9 Spur 2), CMF-Wiedergabe nach `FXDRIVER` mit eigenem LZEXE-Entpacker (Spur 3), OPL2-Synthese nach ymfm (F1 = B) und Tonausgabe (Spur 4); im Host eingebunden, Tonbefehle und OPL-Folge der Gesamtpartie gleich dem RefEmu (Spur 0). Ursache der Hörabweichung (Neuanschläge je Tick) belegt und behoben (R12 #365), Ausgabe über SDL2 (#384), Messung gegen die DOSBox-Aufnahme in allen Grenzen; Hörurteil im v0.9-Test des Nutzers |
| M15 | Gesamtpartie = v1.0 | 🟡 | Gesamtpartie **mit Roboterkampf** erreicht (R11): Host spielt vom Hauptmenü bis zum Ende Bild für Bild und mit Ton gleich dem Original, Roboterphase standardmäßig original. Weg zu v1.0 (Nutzer 03.12.2026): v0.9 ohne bekannte Fehler (R12: Ton, Testlücken, Abschlussprüfung P1–P5, Gesamtreview „Ja“) zum Test durch den Nutzer; danach seine Fehlermeldungen lösen und aufräumen |
| E1–E7 | Erweiterungen | ⬜ | nach v1.0, siehe Plan |

## 2. Ressourcen

| Datei | Inhalt | Laden | Format verstanden | Status |
|---|---|---|---|---|
| `V-*.PP` (10) | VGA-Bilder: Palette + Größenkopf + 320×256-Atlas | `VgaImage` | ja (Kopf bei 768, Pixel ab 772 – Befund AP2) | 🟢 |
| `E-*.PP` (10) | EGA-Bilder | entpackt | nein | – entfällt (nur VGA, Nutzer 11.11.2026) |
| `FONTS.PP` | 2 Schriften (16×12, 16×5) | `FontSet` | ja (Breiten aus Code offen) | 🟢 |
| `MASKS.PP` | 1-Bit-Masken 320×200 | `MaskImage` | ja (Zuordnung aus Code offen) | 🟢 |
| `ENGLISCH.TXT` | 303 Spieltexte | `TextTable` | ja | 🟢 |
| `*.CMF` (3) | Musik, eigenes Format „A.H.“ | `MusicModule` (Kopf), Wiedergabe über `FxMusicDriver` | ja: Wiedergabe nach dem Treiber, Tonfolge gleich dem RefEmu | ✅ Messung gegen DOSBox in den Grenzen (R12); Hörurteil im v0.9-Test |
| `FXDRIVER.EXE` | Ton-Treiber (Linel), `int 64h` | `FxDriverImage` (LZEXE-Entpacker), `FxMusicDriver` | ja: alle 38 Offsets mit Differenztest | ✅ |

## 3. Originalmodule (Codesegmente in T.EXE)

Rollen nach der Bestandsaufnahme [docs/analyse/BESTAND.md](docs/analyse/BESTAND.md) §1.2 (Stufe S: Aufrufer, Aufrufziele,
Texte, geschriebene Felder; nicht Routine für Routine gelesen). Einsprünge: [docs/analyse/segments.md](docs/analyse/segments.md) –
die Zahlen „×n“ dort zählen nur Far-Aufrufe, Aufrufe innerhalb eines Segments fehlen (BESTAND B7). Nur VGA wird portiert
(Nutzer 11.11.2026): EGA-, Tandy-Teile, `E-*.PP` und PC-Lautsprecher entfallen.

| Segment | Größe | Rolle | Status |
|---|---:|---|---|
| `0000` | 0x5350 | Turbo-C-Laufzeit (Startcode ruft `1777:000C`, Long-Arithmetik, Dateien, `time()`, Tonroutinen `06FE/0724/0750`) | ✅ alle Einsprünge mit Befund und Differenztest (§5: Effektmaschine `06FE…15B1`, Laufzeithilfen); die übrige Laufzeit wird nicht nachgebildet |
| `0535` | 0xD40 | Roboterkampf: Aufstellung, Kampfwerte | ✅ alle 24 Routinen mit Differenztest: Aufstellung `000A` (R10), Nachlauf `06CE` im Kampf (R11) |
| `0609` | 0x21C0 | Anbauphase und gemeinsame Spielfeldschicht (Raster, Cursor, Feldart `10D2`, Kopfzeile); Obergrenzen `1178` | ✅ `1178` (R3); Feldart `10D2`, Cursor `047B`, Spielfeld-Szene `1256/1879/1ED9/1F04/1854/1A61` (R4 Spur 3); Anbauphase `0004` mit Spielfeldschleife `03E0`, `DrawSelection` `0C73` und allen Anbauroutinen in Kern und Szene (R5 Spur 0), Helfer `074D`/`100F` (R5 Spur 1); `13C5` Ernte-Teil (R6) |
| `0825` | 0xAA0 | Wochenbilanz (Darstellung), Vermögen/Rang (`0813`, `06CB`, `07C4`) | ✅ Vermögen/Rang/Verlauf `0813`/`06CB`/`07C4` (R3 Spur 1); Wochenbilanz `000A`/`02D7` mit Szene `0072…09C9` (R5 Spur 3) |
| `08CF` | 0x19A0 | Einkauf (Öl, Raketen, Lotto, Edelsteine), Edelsteinkurs `11D7` | ✅ Einkauf `0004` mit allen 41 Routinen im Kern Bild für Bild, Szene pixelgenau, Edelsteinkurs `11D7` (R3 Spur 1, R8 Spur 2) |
| `0A69` | 0x2D0 | Grafik: Linien-, Rahmen-, Texthilfen über der Befehlsliste | ✅ Hilfen portiert und gegen den RefEmu geprüft (R3 Spur 2) |
| `0A96` | 0xD10 | Grafik: Befehlsliste (17 Befehlstypen, Ausführung `06A8`) | ✅ Befehlsliste, alle 17 Typen (R3 Spur 2) |
| `0B67` | 0x380 | Grafik: Bildschirmseiten, Seitenwechsel, Warten | ✅ Seiten und Warten (R3 Spur 2) |
| `0B9F` | 0x8A0 | Handel: Ablauf und Regeln (Angebote, Warenpreise `DS:4898`) | ✅ Handel `0002` mit Regeln, Angeboten und Warenpreisen `06A0`/`078A` im Kern Bild für Bild (R3 Spur 1, R7 Spur 1) |
| `0C29` | 0x14A0 | Handel: Bildschirm und Bedienung, bucht Bargeld/Vorräte | ✅ Handelsbildschirm und Bedienung im Kern Bild für Bild, Szene pixelgenau (R7 Spur 1) |
| `0D73` | 0x8A0 | Systemschicht: Interrupts, Karten-/Tonerkennung, Speicher, Dateien | 🟡 Rücklauf-Takt `00D3` ✅; Maus `07E0` bewusst nicht portiert (Nutzer 31.12.2026, #536); der Rest ist Host bzw. nicht portiert (Einstufung Abschlussprüfung P5) |
| `0DFD` | 0x340 | Programmstart: Schrift, Masken, Bilder, Texte laden; Code-Abfrage | 🟡 `000D`/`0239` mit Differenztest (R4 Spur 0); `0074`/`0132` im Host; offen nur `0158` (Schriftsätze, Anzeige) |
| `0E31` | 0x6D0 | Neue Partie: Land, Stationen, Startwerte | ✅ alle sieben Routinen mit Differenztest (R4 Spur 2) |
| `0E9E` | 0x400 | Eingabe je Spieler nach Steuerungsart | ✅ Befehlsquelle im Kern, beide Tastensteuerungen; Joystick, Maus und Parallelport bewusst nicht portiert (Nutzer 31.12.2026, #536) |
| `0EDE` | 0x23F0 | Roboterkampf: Ablauf, Bewegung, Treffer, Beute | ✅ alle 56 Routinen mit Differenztest: Kampf `0009`, Zug `016D`, Treffer `0BEF`, Kampfhilfen `1D67` (R11) |
| `111D` | 0x860 | Katastrophen und Wochenereignis-Einblendung | ✅ Wächter `000D–001B` (R5 Spur 0); Katastrophen `0009` mit Sternvorführung `0112` auf der Regelseite `Pixels/`, Arten `0264`/`03B7`/`0519`, Fenster `0757`/`07E2`, Szene (R6 Spur 1) |
| `11A3` | 0x1250 | Computerspieler: Wochenplanung (zwei Durchgänge) | ✅ Wochenplanung `0000` mit allen 15 Routinen, beide Durchgänge (R5 Spur 2) |
| `12C8` | 0x950 | Computerspieler: Roboter-Aufstellung | ✅ alle 13 Routinen mit Differenztest: Aufstellung der Computerspieler (R10) |
| `135D` | 0xC00 | Computerspieler: Anbau | ✅ Computerzug `000E` mit `0935`/`0AB3` und allen 14 Routinen (R5 Spur 1) |
| `141D` | 0xF20 | Computerspieler: Handel | ✅ Handels-KI im Kern Bild für Bild, alle 17 Einsprünge (R7 Spur 2) |
| `150F` | 0x1C70 | Computerspieler: Roboterkampf | ✅ alle 42 Routinen mit Differenztest: Kampf-KI `0000`, Kampfvorbereitung `012E`, Kampfstufe `1B56` (R11) |
| `16D6` | 0xA10 | Computerspieler: Roboterkauf | ✅ alle 12 Routinen mit Differenztest: Roboterkauf der Computerspieler (R10) |
| `1777` | 0x540 | Hauptprogramm: `main` `000C`, Wochenschleife `01F8`, Wochenpreise `02DC` (ohne Uhr, BESTAND B1), Initialisierung `04E4` | ✅ `000C`, `04E4` (R4 Spur 0), Wochenschleife `01F8` als Phasenmaschine mit Mehrrundenprobe, `02DC` (R3); alle 4 Einsprünge, der Host spielt die Roboterphase (R6 Spur 0) |
| `17CB` | 0xA10 | Wochenereignisse (Geld, Felder) mit Fenster | ✅ `0005` mit allen Routinen im Kern und als Szene (R6 Spur 2) |
| `186C` | 0xC10 | Ressourcenlader: Bild *i* laden (`0002`), entpacken, Dateien | 🟡 Bildtabelle `0002`/`0997` im Kern (R4 Spur 0) |
| `192D` | 0x1D60 | Menüs (Haupt, Stufe, Einstellungen, Diskette, Steuerung), Texttabelle | ✅ Menülogik im Kern, Menüszene in `Traders.Presentation` (R4 Spur 1) |
| `1B03` | 0x1650 | Stationswahl, Raketenflug, Piraten, Stationsertrag | ✅ `0009` mit allen 44 Routinen im Kern Bild für Bild, Pixel über die Regelseite (`Pixels/StationsPage.cs`), Szene (R6 Spur 3) |
| `1C68` | 0x1870 | Roboterphase: Steuerung und Roboterkauf-Bildschirm | ✅ alle 41 Routinen mit Differenztest: Roboterphase `000B` und Hilfen `0A28` (R10, R11) |
| `1DEF` | 0x8F0 | Zufällige Zusatzphase nach dem Handel (Regel offen) | ✅ Zusatzphase `000C` nach dem Handel (R7 Spur 3), eingebunden als Aufruf 24 |
| `1E7E` | 0xE50 | Roboterkampf: Kampffeld erzeugen (Raster `DS:48F4`) | ✅ alle 19 Routinen mit Differenztest: Kampffeld `0004` (R10) |
| `1F63` | 0x1500 | Fat Mike und Wettbewerb nach dem Einkauf | ✅ `113E`, `104B` (R5 Spur 3), Fat Mike `000F` und Wettbewerb `0B03` im Kern Bild für Bild, Szene pixelgenau (R8 Spur 1) |
| `20B3` | 0xD80 | Endprüfung, Abend- und Endbildschirme | ✅ Endprüfung `0005`, Endbild, Abend und Rangbild (26 Routinen) im Kern Bild für Bild, Szene pixelgenau (R9 Spur 1) |
| `218B` | 0x1C0 | Musik über residenten Treiber (`int 64h`) | ✅ Tonsteuerung im Kern, alle 5 Einsprünge mit Differenztest (M14; Analyse `docs/analyse/TON.md`) |
| `21A7` | 0x80 | Toneffekt auslösen, Effektquelle wählen | ✅ alle 3 Einsprünge mit Differenztest (M14; Analyse `docs/analyse/TON.md`) |
| `21AF` | 0x4E0 | Grafik: bewegte Objekte (8 Sätze ab `DS:330C`) | ✅ bewegte Objekte (R3 Spur 2) |
| `21FD` | 0x980 | Hilfen: Zufall ✅, Wetter `021F`, Warten, Paletten/Blenden, Seitenwechsel, Code-Abfrage `0687`, leere Marke `0977` | ✅ Zufall, Wetter `021F`, Paletten/Blenden `026C…04DA`, Seitenwechsel `051F` (R3); Code-Abfrage `0687` (R4 Spur 0); Warteschleife `0004` mit `060D`/`0665`/`0590` (R5 Spur 3); die übrigen Einsprünge sind eingestuft (Abschlussprüfung P5) |
| `2295` | 0xE0 | Zahl → Text, Einzelfarbe, Palette an die Karte | ✅ portiert (R3 Spur 2), Grenzfälle der Kopien in Kern (#404) |
| `22A3` | 0x930 | Produktion (`0003`), Wochenschwund der Vorräte (`026B`), Erntedarstellung (`02D3`) (BESTAND B4) | ✅ Produktion `0003`, Schwund `026B` (R3 Spur 1); Ernte `02D3` mit allen Routinen im Kern und als Szene (R6 Spur 0) |
| `2336` | 0x970 | Spielstand speichern/laden (`000A`, `0539`) | ✅ |
| `23CD` | 0x3F90 | Grafiktreiber in Assembler; portiert wird nur der VGA-Teil (Mode X), Objekte `06E9/071C`, Atlas `3079` (`166A` nur für andere Karten, `[090E]` = 2/63h) | ✅ VGA-Teil (29 Adressen mit Differenztest, Randfälle laut Gesamtreview R2 behoben, #59; #60 statisch nicht erreichbar, GRAFIK.md §8) |
| `27C6` | 0x5B0 | Interrupt-Handler (Timer, Tastatur, DOS), Joystick, Farbregister | 🟡 Eingabe/Zeitgeber mit Differenztests, Host-Ersatz in `Traders.App` (R3 Spur 3); Joystick `00E6`, `0268` bewusst nicht portiert (Nutzer 31.12.2026, #536); Vektor-/PIT-Verwaltung und DOS-Filter ersetzt der Host (eingestuft, Abschlussprüfung P5) |
| `2821` | 0x2F0 | PP20-Entpacker (`PowerPacker` aus Formatwissen, ohne Differenztest) | 🟢 |
| `2850` | 0x8A0 | PC-Lautsprecher-Effekte | – entfällt (nur VGA/AdLib) |
| `28DA`, `28DB` | 0x10 | Segmentmarken der Laufzeit, kein Code | – |

## 4. Werkzeuge

| Werkzeug | Zweck | Status |
|---|---|---|
| `src/Traders.Viewer` | Asset-Viewer (MonoGame): Atlanten, Masken, Schriften; Maus zeigt Koordinate/Palettenindex; `--screenshot` für CI | 🟢 läuft unter virtuellem Bildschirm (13 Screenshots), Windows-Build als Download |
| `src/Traders.Tools` | Export aller Ressourcen als PNG/BIN | 🟢 |
| `tools/segmap.py` | Segmentkarte + Disassemblierung | 🟢 |
| `src/Traders.RefEmu` | Referenz-Emulator: führt T.EXE aus, `OriginalProgram` für Differenztests | 🟢 |
| `tools/datenlayout/` | DS-Zugriffe, Spielstandfelder aus der Disassemblierung | 🟢 |
| CI (`.github/workflows/build.yml`) | Ubuntu: `tools/pruefen.sh` je PR/Push auf main; Windows und Viewer-Downloads nur per Hand | ✅ |
| `tools/pruefen.sh`, `tools/claude/` | Einheitliche Prüfung; SDK + NuGet-Spiegel für Claude (Release `claude-werkzeuge`) | ✅ |
| `kaaasi/traders-referenz` | Originale, Disassemblierung, RefEmu-Bilder, Videobilder (alle 4 s bzw. 5 s); `tools/claude/fetch-reference.sh` | ✅ |
| `experiments/apN/` | Analysen, lokal ausgeführt | 🟢 |

## 5. Einzelne Routinen

Die Tabellen dieses Abschnitts erzeugt `tools/abdeckung.py --write` aus `T.EXE`, `docs/routines/`, den Markern
`[ORIGINAL] SSSS:OOOO` im Code und den Differenztests (`tests/**/*Differential*.cs`); `tools/pruefen.sh` prüft, dass sie aktuell
sind. Mitgeprüfte Laufzeithilfen (`0000:4F4E`/`5058`/`4FA0` Long-Arithmetik, `0000:3405` `time()`) stehen im Befund von
`21FD:01BA`, der 16-Bit-IDIV-Grenzfall in [Int16Math_IDIV.md](docs/routines/Int16Math_IDIV.md).

<!-- abdeckung:anfang -->
<!-- Erzeugt von tools/abdeckung.py --write; nicht von Hand ändern. -->

### Routinen mit Befund

| Adresse | Befund | C# (`[ORIGINAL]`) | Differenztest | Status |
|---|---|---|---|---|
| `0000:06FE` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.cs` | `EffectsDifferentialTests.cs`, `EffectsGameDifferentialTests.cs`, `EffectsSequenceTests.cs` | ✅ |
| `0000:0724` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.cs` | `EffectsDifferentialTests.cs` | ✅ |
| `0000:0732` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.cs` | `HostSoundOplDifferentialTests.cs`, `EffectsDifferentialTests.cs`, `EffectsGameDifferentialTests.cs`, `EffectsSequenceTests.cs` | ✅ |
| `0000:0750` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.cs` | `EffectsDifferentialTests.cs`, `EffectsGameDifferentialTests.cs`, `EffectsSequenceTests.cs` | ✅ |
| `0000:0770` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.cs` | `EffectsDifferentialTests.cs`, `EffectsSequenceTests.cs` | ✅ |
| `0000:0812` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0866` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsDifferentialTests.cs`, `EffectsSequenceTests.cs` | ✅ |
| `0000:0921` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0946` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:094B` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0953` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsDifferentialTests.cs`, `EffectsSequenceTests.cs` | ✅ |
| `0000:09A2` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:09A8` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:09B4` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:09CC` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:09DF` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:09E5` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:09FB` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0A18` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0A1F` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0A3A` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0A40` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0A5D` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0A81` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0A97` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0AAD` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0ABB` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0AC1` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0AE0` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0AE6` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B02` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B32` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B3B` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B4E` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B64` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B6D` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B74` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B7D` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B83` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0B89` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0BAA` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0BCD` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0BEB` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0C09` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0C15` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0C81` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0CB4` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0CBD` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0D77` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0D81` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0D85` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0D8B` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0DA8` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0DAB` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0E8A` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0EBA` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0ECD` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:0F71` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:1015` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:10A5` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:10AB` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Commands.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:10B5` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:116A` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:119A` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:11C2` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:11FA` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:120B` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:121C` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.cs` | `EffectsDifferentialTests.cs`, `EffectsSequenceTests.cs` | ✅ |
| `0000:127A` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:12A9` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:12E1` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:131F` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:1352` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:13BE` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:1408` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:1461` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:148A` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsSequenceTests.cs` | ✅ |
| `0000:150E` | [0000_0750_effekte.md](docs/routines/0000_0750_effekte.md) | `src/Traders.Audio/Effects/EffectMachine.Voices.cs` | `EffectsDifferentialTests.cs`, `EffectsSequenceTests.cs` | ✅ |
| `0000:4F65` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Sound/SoundControl.cs` | `SoundControlDifferentialTests.cs` | ✅ |
| `0000:5079` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Sound/SoundControl.cs` | `SoundControlDifferentialTests.cs` | ✅ |
| `0000:5101` | [21AF_000D_objekte.md](docs/routines/21AF_000D_objekte.md) | `src/Traders.Core/Field/ObjectRoutineCost.cs`, `src/Traders.Vga/Layers/Objects.cs` | `ObjectLayerTests.cs` | ✅ |
| `0535:000A` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupFrameDifferentialTests.cs`, `LineupDifferentialTests.cs`, `LineupGameStateDifferentialTests.cs` | ✅ |
| `0535:00B4` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0535:012B` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupFrameDifferentialTests.cs`, `LineupDifferentialTests.cs`, `LineupGameStateDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0535:027A` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs`, `LineupCostTests.cs` | ✅ |
| `0535:02C1` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs`, `LineupCostTests.cs` | ✅ |
| `0535:031E` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0535:0360` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0535:041F` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupFrameDifferentialTests.cs`, `LineupDifferentialTests.cs`, `LineupCostTests.cs` | ✅ |
| `0535:05E8` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0535:063A` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0535:06CE` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `CombatSceneDifferentialTests.cs`, `BattleDifferentialTests.cs`, `BattleStepCostTests.cs` | ✅ |
| `0535:078A` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupFrameDifferentialTests.cs`, `LineupDifferentialTests.cs`, `LineupGameStateDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0535:07CA` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupFrameDifferentialTests.cs`, `LineupDifferentialTests.cs` | ✅ |
| `0535:08ED` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupFrameDifferentialTests.cs`, `LineupDifferentialTests.cs`, `LineupGameStateDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0535:095C` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0535:0995` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0535:0A07` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0535:0AE1` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0535:0B3F` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0535:0B8D` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupFrameDifferentialTests.cs`, `LineupDifferentialTests.cs` | ✅ |
| `0535:0BFD` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0535:0C88` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0535:0CB3` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs`, `LineupCostTests.cs` | ✅ |
| `0535:0D04` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupDifferentialTests.cs` | ✅ |
| `0609:0004` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `HostPlantingFrameDifferentialTests.cs`, `PlantingDifferentialTests.cs`, `PlantingFrameDifferentialTests.cs` | ✅ |
| `0609:0080` | [1F63_0B03_wettbewerb.md](docs/routines/1F63_0B03_wettbewerb.md) | `src/Traders.Core/FatMike/ContestPhase.cs` | `FatMikeDifferentialTests.cs`, `FatMikeFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0609:00D6` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/FatMike/ContestPhase.cs`, `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0609:0160` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `0609:0204` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `FatMikeFrameDifferentialTests.cs`, `PlantingFrameDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs`, `KeyClickDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0609:032A` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `0609:03E0` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0609:047B` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs` | `FieldCursorDifferentialTests.cs`, `PlantingDifferentialTests.cs` | ✅ |
| `0609:064D` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0609:069F` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `HqAnywhereTests.cs`, `PlantingDifferentialTests.cs` | ✅ |
| `0609:074D` | [0609_074D_pflanzbar.md](docs/routines/0609_074D_pflanzbar.md) | `src/Traders.Core/Field/PlantingAiHelpers.cs` | `PlantingAiHelpersDifferentialTests.cs`, `PlantingDifferentialTests.cs` | ✅ |
| `0609:07D6` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Rules/LongMath.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `0609:096A` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `0609:0AEF` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `0609:0B8E` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs` | `FieldCursorDifferentialTests.cs` | ✅ |
| `0609:0BEA` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs` | `FieldCursorDifferentialTests.cs` | ✅ |
| `0609:0C73` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Field/FieldCursor.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:0D02` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:0DF9` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:0EA1` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs` | `FieldCursorDifferentialTests.cs` | ✅ |
| `0609:0EDD` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs`, `src/Traders.Core/Field/FieldPictureCost.cs` | `FieldCursorDifferentialTests.cs` | ✅ |
| `0609:0F0D` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs` | `FieldCursorDifferentialTests.cs` | ✅ |
| `0609:0F70` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs` | `FieldCursorDifferentialTests.cs` | ✅ |
| `0609:0FA9` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0609:100F` | [0609_100F_nachbar.md](docs/routines/0609_100F_nachbar.md) | `src/Traders.Core/Field/PlantingAiHelpers.cs` | `PlantingAiHelpersDifferentialTests.cs`, `PlantingDifferentialTests.cs` | ✅ |
| `0609:1072` | [0609_10D2_feldart.md](docs/routines/0609_10D2_feldart.md) | `src/Traders.Core/Field/FieldGrid.cs` | `FieldGridDifferentialTests.cs` | ✅ |
| `0609:10A7` | [0609_10D2_feldart.md](docs/routines/0609_10D2_feldart.md) | `src/Traders.Core/Field/FieldGrid.cs` | `FieldGridDifferentialTests.cs` | ✅ |
| `0609:10D2` | [0609_10D2_feldart.md](docs/routines/0609_10D2_feldart.md) | `src/Traders.Core/Field/FieldGrid.cs` | `FieldGridDifferentialTests.cs` | ✅ |
| `0609:1178` | [0609_1178_obergrenzen.md](docs/routines/0609_1178_obergrenzen.md) | `src/Traders.Core/Rules/ProductionLimits.cs` | `WeeklyRulesDifferentialTests.cs` | ✅ |
| `0609:11E7` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `0609:1256` | [0609_1256_rahmen.md](docs/routines/0609_1256_rahmen.md) | `src/Traders.Core/Pixels/FieldBackdrop.cs`, `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `StarShowDifferentialTests.cs`, `FieldSceneDifferentialTests.cs` | ✅ |
| `0609:13C5` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1540` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Field/FieldPictureCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1854` | [0609_1256_rahmen.md](docs/routines/0609_1256_rahmen.md) | `src/Traders.Core/Field/FieldPictureCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `FieldSceneDifferentialTests.cs`, `PlantingDifferentialTests.cs` | ✅ |
| `0609:1879` | [0609_1256_rahmen.md](docs/routines/0609_1256_rahmen.md) | `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Events/IncidentScene.cs`, `src/Traders.Presentation/Field/FieldScene.cs`, `src/Traders.Presentation/Week/ReportScene.cs` | `FieldSceneDifferentialTests.cs`, `WeekReportSceneDifferentialTests.cs` | ✅ |
| `0609:18E5` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Harvest/Harvest.cs`, `src/Traders.Core/Purchase/PurchaseCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1912` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Harvest/Harvest.cs`, `src/Traders.Presentation/Extra/ExtraScene.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:193C` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1978` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Purchase/PurchaseCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1A03` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1A61` | [0609_1256_rahmen.md](docs/routines/0609_1256_rahmen.md) | `src/Traders.Presentation/Field/FieldScene.cs` | `FieldSceneDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1A97` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Field/FieldPictureCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1AC0` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1B72` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs` | `FieldCursorDifferentialTests.cs` | ✅ |
| `0609:1BE5` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `FatMikeFrameDifferentialTests.cs`, `PlantingDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1C83` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Field/FieldPictureCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1CB1` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Field/FieldPictureCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingDifferentialTests.cs`, `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1CF4` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Field/FieldPictureCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1E6B` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Field/FieldPictureCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `PlantingSceneDifferentialTests.cs` | ✅ |
| `0609:1EA3` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `0609:1ED9` | [0609_1256_rahmen.md](docs/routines/0609_1256_rahmen.md) | `src/Traders.Core/Pixels/FieldBackdrop.cs`, `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `StarShowDifferentialTests.cs`, `FieldSceneDifferentialTests.cs` | ✅ |
| `0609:1F04` | [0609_1256_rahmen.md](docs/routines/0609_1256_rahmen.md) | `src/Traders.Core/Harvest/Harvest.cs`, `src/Traders.Core/Pixels/FieldBackdrop.cs`, `src/Traders.Presentation/Field/FieldScene.cs` | `FieldSceneDifferentialTests.cs` | ✅ |
| `0609:1F2D` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Ending/EndScreens.cs`, `src/Traders.Core/Field/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `0609:1FCC` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Week/WaitLoop.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `0609:1FE0` | [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md) | `src/Traders.Core/Field/Planting.cs` | `ExtraDifferentialTests.cs`, `PlantingDifferentialTests.cs` | ✅ |
| `0609:215E` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs` | `ExtraDifferentialTests.cs`, `FieldCursorDifferentialTests.cs` | ✅ |
| `0609:21BA` | [0609_047B_cursor.md](docs/routines/0609_047B_cursor.md) | `src/Traders.Core/Field/FieldCursor.cs`, `src/Traders.Core/Purchase/PurchaseCost.cs` | `FieldCursorDifferentialTests.cs`, `HarvestDifferentialTests.cs` | ✅ |
| `0825:000A` | [0825_000A_wochenbilanz.md](docs/routines/0825_000A_wochenbilanz.md) | `src/Traders.Core/Week/Report.cs`, `src/Traders.Core/Week/ReportCost.cs` | `ReportPictureStepTests.cs`, `WeekReportSceneDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `ReportCostTests.cs`, `ReportDifferentialTests.cs`, `ReportMultiWeekTests.cs` | ✅ |
| `0825:0072` | [0825_000A_wochenbilanz.md](docs/routines/0825_000A_wochenbilanz.md) | `src/Traders.Core/Week/Report.cs`, `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Week/ReportScene.cs` | `WeekReportSceneDifferentialTests.cs`, `ReportCostTests.cs`, `ReportDifferentialTests.cs` | ✅ |
| `0825:0178` | [0825_000A_wochenbilanz.md](docs/routines/0825_000A_wochenbilanz.md) | `src/Traders.Core/Week/Report.cs`, `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Week/ReportScene.cs` | `WeekReportSceneDifferentialTests.cs`, `ReportCostTests.cs`, `ReportDifferentialTests.cs` | ✅ |
| `0825:02D7` | [0825_000A_wochenbilanz.md](docs/routines/0825_000A_wochenbilanz.md) | `src/Traders.Core/Week/Report.cs`, `src/Traders.Core/Week/ReportCost.cs` | `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `ReportCostTests.cs`, `ReportDifferentialTests.cs` | ✅ |
| `0825:0364` | [0825_000A_wochenbilanz.md](docs/routines/0825_000A_wochenbilanz.md) | `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Week/ReportScene.cs` | `WeekReportSceneDifferentialTests.cs`, `ReportCostTests.cs` | ✅ |
| `0825:047D` | [0825_000A_wochenbilanz.md](docs/routines/0825_000A_wochenbilanz.md) | `src/Traders.Core/Rules/LongMath.cs`, `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Week/ReportScene.cs` | `NumberFieldTests.cs`, `WeekReportSceneDifferentialTests.cs`, `ReportCostTests.cs` | ✅ |
| `0825:0560` | [0825_000A_wochenbilanz.md](docs/routines/0825_000A_wochenbilanz.md) | `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Week/ReportScene.cs` | `WeekReportSceneDifferentialTests.cs`, `ReportCostTests.cs`, `ReportDifferentialTests.cs` | ✅ |
| `0825:0686` | [21FD_0004_warteschleife.md](docs/routines/21FD_0004_warteschleife.md) | `src/Traders.Core/Week/WaitLoop.cs`, `src/Traders.Presentation/Week/ReportScene.cs` | `WeekReportSceneDifferentialTests.cs`, `WaitLoopCostTests.cs`, `WaitLoopDifferentialTests.cs` | ✅ |
| `0825:06CB` | [0825_0813_vermoegen.md](docs/routines/0825_0813_vermoegen.md) | `src/Traders.Core/Rules/Wealth.cs` | `EndCheckDifferentialTests.cs`, `PlantingDifferentialTests.cs`, `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `WealthProductionDifferentialTests.cs` | ✅ |
| `0825:07C4` | [0825_0813_vermoegen.md](docs/routines/0825_0813_vermoegen.md) | `src/Traders.Core/Rules/Wealth.cs` | `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `WealthProductionDifferentialTests.cs`, `EndScreensCostTests.cs` | ✅ |
| `0825:0813` | [0825_0813_vermoegen.md](docs/routines/0825_0813_vermoegen.md) | `src/Traders.Core/Rules/Wealth.cs` | `HighMoneyDifferentialTests.cs`, `WealthProductionDifferentialTests.cs` | ✅ |
| `0825:086F` | [0825_0813_vermoegen.md](docs/routines/0825_0813_vermoegen.md) | `src/Traders.Core/Rules/Wealth.cs` | `WealthProductionDifferentialTests.cs` | ✅ |
| `0825:088D` | [0825_0813_vermoegen.md](docs/routines/0825_0813_vermoegen.md) | `src/Traders.Core/Rules/Wealth.cs` | `WealthProductionDifferentialTests.cs` | ✅ |
| `0825:08EB` | [0825_0813_vermoegen.md](docs/routines/0825_0813_vermoegen.md) | `src/Traders.Core/Rules/LongMath.cs`, `src/Traders.Core/Rules/Wealth.cs` | `HighMoneyDifferentialTests.cs`, `WealthProductionDifferentialTests.cs` | ✅ |
| `0825:096D` | [0825_0813_vermoegen.md](docs/routines/0825_0813_vermoegen.md) | `src/Traders.Core/Rules/Wealth.cs` | `HighMoneyDifferentialTests.cs`, `WealthProductionDifferentialTests.cs` | ✅ |
| `0825:09C9` | [0825_000A_wochenbilanz.md](docs/routines/0825_000A_wochenbilanz.md) | `src/Traders.Core/Week/Report.cs`, `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Week/ReportScene.cs` | `WeekReportSceneDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `ReportCostTests.cs`, `ReportDifferentialTests.cs` | ✅ |
| `08CF:0004` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/Purchase.cs` | `ProgramHostTests.cs`, `PurchaseFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `08CF:0082` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:00CD` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/Purchase.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:01BD` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/Purchase.cs` | `PurchaseFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `08CF:029A` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRealGameDifferentialTests.cs`, `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:039C` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:03E5` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:0455` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:0492` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs` | ✅ |
| `08CF:04BA` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:05F1` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:066D` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs` | ✅ |
| `08CF:069F` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:0813` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs` | ✅ |
| `08CF:084F` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs` | ✅ |
| `08CF:0886` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:0914` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:09C4` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs` | ✅ |
| `08CF:09F1` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:0AF0` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRealGameDifferentialTests.cs`, `PurchaseRulesDifferentialTests.cs`, `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:0BE1` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs` | ✅ |
| `08CF:0CD5` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRealGameDifferentialTests.cs`, `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:0DEF` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:0E53` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:0F4D` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRealGameDifferentialTests.cs`, `PurchaseRulesDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:115C` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:11D7` | [08CF_11D7_edelsteinkurs.md](docs/routines/08CF_11D7_edelsteinkurs.md) | `src/Traders.Core/Rules/GemPrice.cs` | `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `RandomRulesDifferentialTests.cs` | ✅ |
| `08CF:1348` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRealGameDifferentialTests.cs`, `PurchaseRulesDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:1543` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `NumberFieldTests.cs`, `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:15C6` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseCost.cs`, `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:15F5` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:161F` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs` | ✅ |
| `08CF:1688` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:16B4` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseCost.cs`, `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:16F5` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:172A` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseCost.cs`, `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:178D` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseRules.cs` | `PurchaseRulesDifferentialTests.cs`, `PurchaseCostTests.cs` | ✅ |
| `08CF:1859` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseCost.cs`, `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:18B5` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseCost.cs`, `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:1935` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:193E` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Core/Purchase/PurchaseCost.cs`, `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `08CF:1981` | [08CF_0004_einkauf.md](docs/routines/08CF_0004_einkauf.md) | `src/Traders.Presentation/Purchase/PurchaseScene.cs` | `PurchaseFrameDifferentialTests.cs` | ✅ |
| `0A69:000B` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Vga/Layers/DrawHelpers.cs` | `CommandListCostTests.cs`, `CommandListTests.cs` | ✅ |
| `0A69:002C` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Vga/Layers/DrawHelpers.cs` | `CommandListTests.cs` | ✅ |
| `0A69:004D` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Vga/Layers/DrawHelpers.cs` | `CommandListTests.cs` | ✅ |
| `0A69:0090` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Presentation/Robots/LineupScene.cs`, `src/Traders.Vga/Layers/DrawHelpers.cs` | `CommandListTests.cs` | ✅ |
| `0A69:00D3` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Vga/Layers/DrawHelpers.cs` | `CommandListTests.cs` | ✅ |
| `0A69:011B` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Vga/Layers/DrawHelpers.cs` | `CommandListTests.cs` | ✅ |
| `0A69:0164` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Vga/Layers/DrawHelpers.cs` | `CommandListTests.cs` | ✅ |
| `0A69:01AD` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Core/Disasters/Catastrophes.cs`, `src/Traders.Core/Events/WeekIncidents.cs`, `src/Traders.Core/FatMike/ContestPhase.cs`, `src/Traders.Core/Harvest/Harvest.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Presentation/Disasters/DisasterScene.cs`, `src/Traders.Presentation/Events/IncidentScene.cs`, `src/Traders.Presentation/Extra/ExtraScene.cs`, `src/Traders.Presentation/FatMike/FatMikeScene.cs`, `src/Traders.Presentation/Harvest/HarvestScene.cs`, `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Vga/Layers/DrawHelpers.cs` | `CatastropheFrameDifferentialTests.cs`, `HarvestDifferentialTests.cs`, `KeyClickDifferentialTests.cs`, `CommandListTests.cs` | ✅ |
| `0A69:0243` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Core/Disasters/Catastrophes.cs`, `src/Traders.Core/Events/WeekIncidents.cs`, `src/Traders.Core/FatMike/ContestPhase.cs`, `src/Traders.Core/Harvest/Harvest.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Presentation/Events/IncidentScene.cs`, `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Vga/Layers/DrawHelpers.cs` | `CatastropheFrameDifferentialTests.cs`, `HarvestDifferentialTests.cs`, `CommandListTests.cs` | ✅ |
| `0A69:0288` | [0A69_000B_hilfen.md](docs/routines/0A69_000B_hilfen.md) | `src/Traders.Core/Disasters/Catastrophes.cs`, `src/Traders.Core/Events/WeekIncidents.cs`, `src/Traders.Core/Field/TypewriterCost.cs`, `src/Traders.Core/Harvest/Harvest.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Presentation/Events/IncidentScene.cs`, `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Vga/Layers/DrawHelpers.cs` | `CatastropheFrameDifferentialTests.cs`, `HarvestDifferentialTests.cs`, `HarvestFrameDifferentialTests.cs`, `EventsSceneDifferentialTests.cs`, `HarvestCostTests.cs`, `CommandListTests.cs` | ✅ |
| `0A96:000A` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:001B` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Core/Pixels/EndingPage.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:0030` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Core/Pixels/RulePage.cs`, `src/Traders.Presentation/Robots/LineupScene.cs`, `src/Traders.Presentation/Robots/PurchaseShopScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `RulePageDifferentialTests.cs`, `CommandListCostTests.cs`, `CommandListTests.cs` | ✅ |
| `0A96:0089` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:00E2` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:013B` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Presentation/Extra/ExtraScene.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:01AA` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Presentation/Robots/LineupScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:020E` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:0267` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Core/Pixels/RulePage.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `StarShowDifferentialTests.cs`, `CommandListTests.cs` | ✅ |
| `0A96:02D6` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Presentation/Robots/LineupScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:0311` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Presentation/Robots/LineupScene.cs`, `src/Traders.Presentation/Robots/PurchaseShopScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:035F` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:03AD` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:03FB` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Core/Pixels/RulePage.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `RulePageDifferentialTests.cs`, `CommandListTests.cs` | ✅ |
| `0A96:0433` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:0481` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Presentation/Robots/LineupScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:04D7` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Core/Pixels/RulePage.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Presentation/Robots/LineupScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `RulePageDifferentialTests.cs`, `CommandListTests.cs` | ✅ |
| `0A96:0525` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Presentation/Robots/LineupScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:057A` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Presentation/Extra/ExtraScene.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Presentation/Robots/LineupScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:05FB` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:0686` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:06A8` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Core/Pixels/EndingPage.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListCostTests.cs`, `CommandListTests.cs` | ✅ |
| `0A96:07E4` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:0884` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:0A51` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `0A96:0C3F` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Core/Ending/EndScreens.cs`, `src/Traders.Core/FatMike/FatMikePhase.cs`, `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Core/Purchase/Purchase.cs`, `src/Traders.Core/Trade/Trade.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `ComputingTimeDifferentialTests.cs`, `CommandListTests.cs` | ✅ |
| `0A96:0C68` | [0A96_06A8_befehlsliste.md](docs/routines/0A96_06A8_befehlsliste.md) | `src/Traders.Vga/Layers/CommandList.cs` | `CommandListCostTests.cs`, `CommandListTests.cs` | ✅ |
| `0B67:0002` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.Vga/Layers/Pages.cs` | `ProgramHostTests.cs`, `PageLayerTests.cs` | ✅ |
| `0B67:016B` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.Vga/Layers/Pages.cs` | `PageLayerTests.cs` | ✅ |
| `0B67:0196` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/Pages.cs` | `PageCostTests.cs`, `PageLayerTests.cs` | ✅ |
| `0B67:01B5` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/Pages.cs` | `PageLayerTests.cs` | ✅ |
| `0B67:01D4` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.Core/Pixels/EndingPage.cs`, `src/Traders.Vga/Layers/Pages.cs` | `PageLayerTests.cs` | ✅ |
| `0B67:0206` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.Core/Pixels/EndingPage.cs`, `src/Traders.Vga/Layers/Pages.cs` | `PageLayerTests.cs` | ✅ |
| `0B67:0238` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/Pages.cs` | `PageLayerTests.cs` | ✅ |
| `0B67:028F` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.Vga/Layers/Pages.cs` | `PageLayerTests.cs` | ✅ |
| `0B67:0299` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.Vga/Layers/Pages.cs` | `PageLayerTests.cs` | ✅ |
| `0B9F:0002` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs` | `ProgramHostTests.cs`, `ComputingTimeDifferentialTests.cs`, `TradeCostTests.cs`, `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0B9F:005C` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:009E` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:00FE` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeCostTests.cs`, `TradeFrameDifferentialTests.cs`, `TradeRealGameDifferentialTests.cs`, `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:01E1` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:024A` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:02BE` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:0321` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `TradeRealGameDifferentialTests.cs`, `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:04FC` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:0549` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:0586` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:060A` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:0695` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0B9F:06A0` | [0B9F_06A0_warenpreise.md](docs/routines/0B9F_06A0_warenpreise.md) | `src/Traders.Core/Rules/WarePrices.cs` | `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `RandomRulesDifferentialTests.cs` | ✅ |
| `0B9F:078A` | [0B9F_06A0_warenpreise.md](docs/routines/0B9F_06A0_warenpreise.md) | `src/Traders.Core/Rules/WarePrices.cs` | `RandomRulesDifferentialTests.cs` | ✅ |
| `0B9F:080C` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs`, `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `ComputingTimeDifferentialTests.cs`, `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0001` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs` | `TradeFlowDifferentialTests.cs` | ✅ |
| `0C29:0046` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs` | `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0086` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs` | `ComputingTimeDifferentialTests.cs`, `TradeCostTests.cs`, `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:015C` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs` | `ComputingTimeDifferentialTests.cs`, `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:01B7` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs` | `ComputingTimeDifferentialTests.cs`, `TradeCostTests.cs`, `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0323` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRealGameDifferentialTests.cs`, `TradeRulesDifferentialTests.cs` | ✅ |
| `0C29:03B2` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRealGameDifferentialTests.cs`, `TradeRulesDifferentialTests.cs` | ✅ |
| `0C29:04BD` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:051A` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0C29:0635` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs`, `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:065C` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0739` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:09BB` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `NumberFieldTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0B1F` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs`, `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0B60` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `NumberFieldTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0BD9` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0C8A` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0CC1` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0D6A` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0E01` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs`, `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0F68` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:0FB9` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeRules.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `0C29:1050` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:109F` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/Trade.cs`, `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `NumberFieldTests.cs`, `TradeCostTests.cs`, `TradeFlowDifferentialTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:1108` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `NumberFieldTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:1163` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Presentation/Trade/TradeScene.cs` | `NumberFieldTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:127E` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs` | ✅ |
| `0C29:134D` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Core/Trade/TradeCost.cs`, `src/Traders.Core/Trade/TradeRules.cs`, `src/Traders.Presentation/Trade/TradeScene.cs` | `TradeFrameDifferentialTests.cs`, `TradeRulesDifferentialTests.cs` | ✅ |
| `0C29:146B` | [0B9F_0002_handel.md](docs/routines/0B9F_0002_handel.md) | `src/Traders.Presentation/Trade/TradeScene.cs` | `NumberFieldTests.cs`, `TradeFrameDifferentialTests.cs` | ✅ |
| `0D73:00D3` | [0B67_0002_seiten.md](docs/routines/0B67_0002_seiten.md) | `src/Traders.App/Timing/ComputingTime.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/GraphicsLayers.cs` | `ComputingTimeDifferentialTests.cs`, `PageLayerTests.cs` | ✅ |
| `0D73:07E0` | [0E9E_000E_steuerung.md](docs/routines/0E9E_000E_steuerung.md) | – | – | 🔍 |
| `0DFD:000D` | [0DFD_000D_programmstart.md](docs/routines/0DFD_000D_programmstart.md) | `src/Traders.Core/Phases/ProgramSteps.cs`, `src/Traders.Core/Startup/ProgramStart.cs` | `ProgramStartDifferentialTests.cs` | ✅ |
| `0DFD:0074` | [0DFD_000D_programmstart.md](docs/routines/0DFD_000D_programmstart.md) | `src/Traders.App/ProgramHost.cs` | `HostMenuPictureDifferentialTests.cs` | ✅ |
| `0DFD:0132` | [0DFD_000D_programmstart.md](docs/routines/0DFD_000D_programmstart.md) | `src/Traders.App/ProgramHost.cs` | `HostMenuPictureDifferentialTests.cs` | ✅ |
| `0DFD:0158` | [0DFD_000D_programmstart.md](docs/routines/0DFD_000D_programmstart.md) | – | – | 🔍 |
| `0DFD:0239` | [0DFD_000D_programmstart.md](docs/routines/0DFD_000D_programmstart.md) | `src/Traders.Core/Startup/ProgramStart.cs` | `ProgramStartDifferentialTests.cs` | ✅ |
| `0E31:0003` | [0E31_0003_neue_partie.md](docs/routines/0E31_0003_neue_partie.md) | `src/Traders.Core/Rules/NewGame.cs` | `ProgramHumanDifferentialTests.cs`, `NewGameDifferentialTests.cs` | ✅ |
| `0E31:0149` | [0E31_0003_neue_partie.md](docs/routines/0E31_0003_neue_partie.md) | `src/Traders.Core/Rules/NewGame.cs` | `NewGameDifferentialTests.cs` | ✅ |
| `0E31:01CD` | [0E31_0003_neue_partie.md](docs/routines/0E31_0003_neue_partie.md) | `src/Traders.Core/Rules/NewGame.cs` | `NewGameDifferentialTests.cs` | ✅ |
| `0E31:023D` | [0E31_0003_neue_partie.md](docs/routines/0E31_0003_neue_partie.md) | `src/Traders.Core/Rules/NewGame.cs` | `NewGameDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `0E31:0361` | [0E31_0003_neue_partie.md](docs/routines/0E31_0003_neue_partie.md) | `src/Traders.Core/Rules/NewGameLand.cs` | `NewGameDifferentialTests.cs`, `CatastropheCostTests.cs` | ✅ |
| `0E31:0379` | [0E31_0003_neue_partie.md](docs/routines/0E31_0003_neue_partie.md) | `src/Traders.Core/Rules/NewGameLand.cs` | `NewGameDifferentialTests.cs` | ✅ |
| `0E31:0465` | [0E31_0003_neue_partie.md](docs/routines/0E31_0003_neue_partie.md) | `src/Traders.Core/Rules/NewGameLand.cs` | `NewGameDifferentialTests.cs` | ✅ |
| `0E9E:000E` | [0E9E_000E_steuerung.md](docs/routines/0E9E_000E_steuerung.md) | `src/Traders.Core/Input/ControlReader.cs` | `ControlReaderDifferentialTests.cs`, `LogicCostTests.cs`, `RobotShopCostTests.cs` | ✅ |
| `0E9E:0035` | [0E9E_000E_steuerung.md](docs/routines/0E9E_000E_steuerung.md) | `src/Traders.App/Deviations/LeftHandKeys.cs`, `src/Traders.App/Deviations/WalkWhileHeld.cs`, `src/Traders.Core/Input/ControlReader.cs` | `ControlReaderDifferentialTests.cs` | ✅ |
| `0E9E:0264` | [0E9E_000E_steuerung.md](docs/routines/0E9E_000E_steuerung.md) | `src/Traders.Core/Input/ControlReader.cs` | `ControlReaderDifferentialTests.cs` | ✅ |
| `0E9E:0312` | [0E9E_000E_steuerung.md](docs/routines/0E9E_000E_steuerung.md) | `src/Traders.Core/Input/ControlReader.cs` | `ControlReaderDifferentialTests.cs` | ✅ |
| `0E9E:037A` | [0E9E_000E_steuerung.md](docs/routines/0E9E_000E_steuerung.md) | `src/Traders.Core/Input/ControlReader.cs` | `ControlReaderDifferentialTests.cs`, `LogicCostTests.cs` | ✅ |
| `0EDE:0009` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.App/Deviations/EndBattleKey.cs`, `src/Traders.Core/Robots/Combat/Battle.cs` | `HostRobotPhaseDifferentialTests.cs`, `CombatSceneDifferentialTests.cs`, `BattleFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0EDE:00F1` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `CombatSceneDifferentialTests.cs`, `BattleDifferentialTests.cs`, `BattleStepCostTests.cs` | ✅ |
| `0EDE:016D` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `BattleStepCostTests.cs`, `CombatMovesDifferentialTests.cs`, `CombatMovesGameDifferentialTests.cs` | ✅ |
| `0EDE:0224` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `BattleStepCostTests.cs`, `CombatMovesDifferentialTests.cs`, `CombatMovesGameDifferentialTests.cs` | ✅ |
| `0EDE:0322` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs`, `src/Traders.Core/Robots/Purchase/RobotReadiness.cs` | `RobotPurchaseRulesDifferentialTests.cs` | ✅ |
| `0EDE:0362` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `CombatSceneDifferentialTests.cs`, `BattleCostTests.cs`, `BattleDifferentialTests.cs` | ✅ |
| `0EDE:0388` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `BattleCostTests.cs`, `BattleDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `0EDE:0489` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:051C` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `CombatSceneDifferentialTests.cs`, `BattleDifferentialTests.cs` | ✅ |
| `0EDE:0548` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:0623` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:06B0` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:073E` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:091F` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:09C3` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:09EA` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:0A37` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `EndlessBattleSessionTests.cs`, `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:0BEF` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `BattleStepCostTests.cs`, `CombatHitsDifferentialTests.cs`, `CombatHitsGameDifferentialTests.cs` | ✅ |
| `0EDE:0C0D` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `CombatHitsDifferentialTests.cs` | ✅ |
| `0EDE:0DC7` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `CombatHitsDifferentialTests.cs` | ✅ |
| `0EDE:0FA1` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `BattleStepCostTests.cs`, `CombatHitsDifferentialTests.cs`, `CombatHitsGameDifferentialTests.cs` | ✅ |
| `0EDE:1007` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `CombatHitsDifferentialTests.cs` | ✅ |
| `0EDE:1039` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `CombatHitsDifferentialTests.cs` | ✅ |
| `0EDE:11DA` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `CombatHitsDifferentialTests.cs`, `CombatHitsGameDifferentialTests.cs` | ✅ |
| `0EDE:12E8` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `CombatHitsDifferentialTests.cs`, `CombatHitsGameDifferentialTests.cs` | ✅ |
| `0EDE:136C` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `BattleFrameDifferentialTests.cs`, `CombatHitsDifferentialTests.cs`, `CombatHitsGameDifferentialTests.cs` | ✅ |
| `0EDE:141A` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `NumberFieldTests.cs`, `CombatHitsDifferentialTests.cs`, `CombatHitsGameDifferentialTests.cs`, `MoneyLootTests.cs` | ✅ |
| `0EDE:167B` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `CombatHitsDifferentialTests.cs` | ✅ |
| `0EDE:16D2` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `BattleFrameDifferentialTests.cs`, `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:1826` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs`, `src/Traders.Core/Robots/Purchase/RobotReadiness.cs` | `RobotPurchaseRulesDifferentialTests.cs` | ✅ |
| `0EDE:1851` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:189C` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `BattleStepCostTests.cs`, `CombatHitsDifferentialTests.cs`, `CombatHitsGameDifferentialTests.cs` | ✅ |
| `0EDE:1AAC` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:1B83` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `BattleFrameDifferentialTests.cs`, `CombatHitsDifferentialTests.cs`, `CombatHitsGameDifferentialTests.cs` | ✅ |
| `0EDE:1C2D` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `BattleDifferentialTests.cs`, `BattleStepCostTests.cs`, `BattleFrameDifferentialTests.cs`, `MoneyLootTests.cs` | ✅ |
| `0EDE:1CBB` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `BattleCostTests.cs`, `BattleDifferentialTests.cs` | ✅ |
| `0EDE:1CD1` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:1D26` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `BattleStepCostTests.cs`, `CombatHitsDifferentialTests.cs`, `CombatHitsGameDifferentialTests.cs` | ✅ |
| `0EDE:1D67` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:1D7E` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `CombatSceneDifferentialTests.cs`, `BattleDifferentialTests.cs`, `BattleFrameDifferentialTests.cs` | ✅ |
| `0EDE:1DB2` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:1DCF` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:1DFF` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:1EA8` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupFrameDifferentialTests.cs`, `LineupDifferentialTests.cs` | ✅ |
| `0EDE:1F3F` | [0535_000A_aufstellung.md](docs/routines/0535_000A_aufstellung.md) | `src/Traders.Core/Robots/Lineup/Lineup.cs` | `LineupFrameDifferentialTests.cs`, `LineupDifferentialTests.cs` | ✅ |
| `0EDE:1F78` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:1FC3` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:20AC` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `BattleCostTests.cs`, `BattleDifferentialTests.cs` | ✅ |
| `0EDE:225F` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:2284` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:22CF` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:2333` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:2346` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `CombatMovesDifferentialTests.cs` | ✅ |
| `0EDE:235F` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:23AA` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `0EDE:23BA` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `BattleCostTests.cs`, `BattleDifferentialTests.cs` | ✅ |
| `111D:0009` | [111D_0009_katastrophen.md](docs/routines/111D_0009_katastrophen.md) | `src/Traders.Core/Disasters/Catastrophes.cs`, `src/Traders.Core/Phases/CatastropheGuardStep.cs` | `HostLoadedWeekFrameDifferentialTests.cs`, `CatastropheFrameDifferentialTests.cs`, `StarShowDifferentialTests.cs`, `CatastropheGuardDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `111D:0112` | [111D_0112_regelseite.md](docs/routines/111D_0112_regelseite.md) | `src/Traders.Core/Disasters/Catastrophes.cs` | `StarShowDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `111D:0264` | [111D_0009_katastrophen.md](docs/routines/111D_0009_katastrophen.md) | `src/Traders.Core/Disasters/Catastrophes.cs` | `StarShowDifferentialTests.cs`, `CatastropheCostTests.cs` | ✅ |
| `111D:03B7` | [111D_0009_katastrophen.md](docs/routines/111D_0009_katastrophen.md) | `src/Traders.Core/Disasters/Catastrophes.cs` | `StarShowDifferentialTests.cs`, `CatastropheCostTests.cs` | ✅ |
| `111D:0519` | [111D_0009_katastrophen.md](docs/routines/111D_0009_katastrophen.md) | `src/Traders.Core/Disasters/Catastrophes.cs` | `CatastropheDifferentialTests.cs`, `CatastropheCostTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `111D:0757` | [111D_0009_katastrophen.md](docs/routines/111D_0009_katastrophen.md) | `src/Traders.Core/Disasters/Catastrophes.cs` | `CatastropheFrameDifferentialTests.cs`, `StarShowDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `111D:07E2` | [111D_0009_katastrophen.md](docs/routines/111D_0009_katastrophen.md) | `src/Traders.Core/Disasters/Catastrophes.cs`, `src/Traders.Presentation/Disasters/DisasterScene.cs` | `CatastropheFrameDifferentialTests.cs`, `CatastropheCostTests.cs` | ✅ |
| `11A3:0000` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs`, `HighMoneyDifferentialTests.cs` | ✅ |
| `11A3:007D` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:0180` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:043F` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:0599` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:061A` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:067D` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:078A` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:0AA5` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:0B3B` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:0D35` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:0E01` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:0EB8` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:0F2E` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs` | ✅ |
| `11A3:104B` | [11A3_0000_wochenplanung.md](docs/routines/11A3_0000_wochenplanung.md) | `src/Traders.Core/Ai/WeekPlanning.cs` | `WeekPlanningDifferentialTests.cs`, `HighMoneyDifferentialTests.cs` | ✅ |
| `12C8:000B` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs`, `RobotLineupAiGameStateDifferentialTests.cs` | ✅ |
| `12C8:003B` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs`, `RobotLineupAiGameStateDifferentialTests.cs`, `LineupCostTests.cs` | ✅ |
| `12C8:005A` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs`, `RobotLineupAiGameStateDifferentialTests.cs` | ✅ |
| `12C8:00B5` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs` | ✅ |
| `12C8:015C` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs` | ✅ |
| `12C8:024E` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs` | ✅ |
| `12C8:02BB` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs` | ✅ |
| `12C8:02EA` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs` | ✅ |
| `12C8:030B` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs`, `RobotLineupAiGameStateDifferentialTests.cs`, `LineupCostTests.cs` | ✅ |
| `12C8:0539` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs`, `RobotLineupAiGameStateDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `LineupCostTests.cs` | ✅ |
| `12C8:0621` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs`, `RobotLineupAiGameStateDifferentialTests.cs` | ✅ |
| `12C8:06D6` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs`, `RobotLineupAiGameStateDifferentialTests.cs`, `LineupCostTests.cs` | ✅ |
| `12C8:08EA` | [12C8_000B_aufstellung_ki.md](docs/routines/12C8_000B_aufstellung_ki.md) | `src/Traders.Core/Ai/RobotLineupAi.cs` | `RobotLineupAiDifferentialTests.cs`, `RobotLineupAiGameStateDifferentialTests.cs` | ✅ |
| `135D:000E` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs`, `PlantingGameStateDifferentialTests.cs`, `TargetLoopTests.cs`, `HqAnywhereTests.cs`, `ComputingTimeDifferentialTests.cs`, `LogicCostTests.cs` | ✅ |
| `135D:00AC` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:0240` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:0263` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:0284` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:02BD` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:0480` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:04F5` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:05AF` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:06A1` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:0851` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:0935` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs`, `PlantingGameStateDifferentialTests.cs` | ✅ |
| `135D:0A59` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs` | ✅ |
| `135D:0AB3` | [135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md) | `src/Traders.Core/Ai/Planting.cs` | `PlantingDifferentialTests.cs`, `PlantingGameStateDifferentialTests.cs` | ✅ |
| `141D:0008` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs`, `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `TradeAiCostTests.cs` | ✅ |
| `141D:0029` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs`, `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs` | ✅ |
| `141D:008C` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs`, `HighMoneyDifferentialTests.cs` | ✅ |
| `141D:021A` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs`, `HighMoneyDifferentialTests.cs`, `TradeAiCostTests.cs` | ✅ |
| `141D:0397` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `SideChoiceCorrectionTests.cs`, `TradeAiDifferentialTests.cs`, `TradeAiCostTests.cs` | ✅ |
| `141D:0464` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs`, `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `TradeAiCostTests.cs` | ✅ |
| `141D:04A5` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs` | ✅ |
| `141D:05A3` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs`, `HighMoneyDifferentialTests.cs` | ✅ |
| `141D:0806` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs` | ✅ |
| `141D:09F3` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs`, `TradeAiCostTests.cs` | ✅ |
| `141D:0A1D` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs` | ✅ |
| `141D:0BFD` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs` | ✅ |
| `141D:0CCA` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs`, `TradeAiCostTests.cs` | ✅ |
| `141D:0E09` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs` | ✅ |
| `141D:0E67` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs`, `TradeAiCostTests.cs` | ✅ |
| `141D:0ED7` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs` | ✅ |
| `141D:0F01` | [141D_0008_handelski.md](docs/routines/141D_0008_handelski.md) | `src/Traders.Core/Ai/TradeAi.cs` | `TradeAiDifferentialTests.cs` | ✅ |
| `150F:000B` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiTargets.cs` | `CombatAiTargetsDifferentialTests.cs` | ✅ |
| `150F:004C` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs`, `src/Traders.Core/Rules/LongMath.cs` | `CombatAiGameDifferentialTests.cs`, `CombatAiMovesDifferentialTests.cs`, `BattleCostTests.cs`, `BattleFrameDifferentialTests.cs`, `HighMoneyDifferentialTests.cs` | ✅ |
| `150F:012E` | [150F_012E_kampfvorbereitung.md](docs/routines/150F_012E_kampfvorbereitung.md) | `src/Traders.Core/Ai/RobotBattlePreparation.cs` | `RobotBattlePreparationDifferentialTests.cs`, `BattleCostTests.cs` | ✅ |
| `150F:02C2` | [150F_012E_kampfvorbereitung.md](docs/routines/150F_012E_kampfvorbereitung.md) | `src/Traders.Core/Ai/RobotBattlePreparation.cs` | `RobotBattlePreparationDifferentialTests.cs` | ✅ |
| `150F:0331` | [150F_012E_kampfvorbereitung.md](docs/routines/150F_012E_kampfvorbereitung.md) | `src/Traders.Core/Ai/RobotBattlePreparation.cs` | `RobotBattlePreparationDifferentialTests.cs` | ✅ |
| `150F:0406` | [150F_012E_kampfvorbereitung.md](docs/routines/150F_012E_kampfvorbereitung.md) | `src/Traders.Core/Ai/RobotBattlePreparation.cs` | `RobotBattlePreparationDifferentialTests.cs` | ✅ |
| `150F:0438` | [150F_012E_kampfvorbereitung.md](docs/routines/150F_012E_kampfvorbereitung.md) | `src/Traders.Core/Ai/RobotBattlePreparation.cs` | `RobotBattlePreparationDifferentialTests.cs` | ✅ |
| `150F:04D1` | [150F_012E_kampfvorbereitung.md](docs/routines/150F_012E_kampfvorbereitung.md) | `src/Traders.Core/Ai/RobotBattlePreparation.cs` | `RobotBattlePreparationDifferentialTests.cs` | ✅ |
| `150F:05BB` | [150F_012E_kampfvorbereitung.md](docs/routines/150F_012E_kampfvorbereitung.md) | `src/Traders.Core/Ai/RobotBattlePreparation.cs` | `RobotBattlePreparationDifferentialTests.cs` | ✅ |
| `150F:065A` | [150F_012E_kampfvorbereitung.md](docs/routines/150F_012E_kampfvorbereitung.md) | `src/Traders.Core/Ai/RobotBattlePreparation.cs` | `RobotBattlePreparationDifferentialTests.cs` | ✅ |
| `150F:06E4` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiGameDifferentialTests.cs`, `CombatAiMovesDifferentialTests.cs`, `CombatSceneDifferentialTests.cs`, `BattleCostTests.cs` | ✅ |
| `150F:07C2` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiGameDifferentialTests.cs`, `CombatAiMovesDifferentialTests.cs`, `BattleCostTests.cs` | ✅ |
| `150F:0844` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs`, `RepeatingBattleSessionTests.cs` | ✅ |
| `150F:0964` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:09CA` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:0AB4` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs`, `RepeatingBattleSessionTests.cs` | ✅ |
| `150F:0BB6` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:0C0B` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:0C60` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:0C7E` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs`, `EndlessBattleSessionTests.cs`, `BattleFrameDifferentialTests.cs` | ✅ |
| `150F:0DCC` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:0DEC` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:0FA3` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:0FD4` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:100B` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:11E9` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs`, `RepeatingBattleSessionTests.cs` | ✅ |
| `150F:12CF` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:13C6` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:140E` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:15AB` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:15E2` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:15F2` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:1629` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:1644` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiMoves.cs` | `CombatAiMovesDifferentialTests.cs` | ✅ |
| `150F:1736` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiTargets.cs` | `CombatAiTargetsDifferentialTests.cs` | ✅ |
| `150F:1774` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiTargets.cs` | `CombatAiTargetsDifferentialTests.cs`, `BattleFrameDifferentialTests.cs` | ✅ |
| `150F:18A0` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiTargets.cs` | `CombatAiTargetsDifferentialTests.cs`, `BattleCostTests.cs` | ✅ |
| `150F:18F1` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiTargets.cs` | `CombatAiTargetsDifferentialTests.cs`, `BattleFrameDifferentialTests.cs` | ✅ |
| `150F:1A8E` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiTargets.cs` | `CombatAiTargetsDifferentialTests.cs` | ✅ |
| `150F:1AD8` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiTargets.cs` | `CombatAiTargetsDifferentialTests.cs` | ✅ |
| `150F:1B56` | [150F_1B56_kampfstufe.md](docs/routines/150F_1B56_kampfstufe.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs`, `src/Traders.Core/Robots/Shared/RobotHelpers.cs` | `RobotHelpersDifferentialTests.cs` | ✅ |
| `150F:1BFE` | [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md) | `src/Traders.Core/Ai/Combat/CombatAiTargets.cs` | `CombatAiTargetsDifferentialTests.cs` | ✅ |
| `16D6:000E` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs`, `RobotPurchaseGameDifferentialTests.cs`, `RobotPurchasePlanCostTests.cs` | ✅ |
| `16D6:0067` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs`, `RobotPhaseFrameDifferentialTests.cs`, `RobotPurchasePlanCostTests.cs` | ✅ |
| `16D6:01ED` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs`, `RobotPurchasePlanCostTests.cs` | ✅ |
| `16D6:02F7` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs`, `RobotPurchasePlanCostTests.cs` | ✅ |
| `16D6:037C` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs`, `RobotPurchasePlanCostTests.cs` | ✅ |
| `16D6:0499` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs`, `RobotPurchasePlanCostTests.cs` | ✅ |
| `16D6:057C` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs`, `RobotPurchasePlanCostTests.cs` | ✅ |
| `16D6:05DB` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs`, `RobotPurchasePlanCostTests.cs` | ✅ |
| `16D6:06F6` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs`, `RobotPurchaseGameDifferentialTests.cs`, `LogicCostTests.cs`, `RobotShopCostTests.cs` | ✅ |
| `16D6:074B` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs` | ✅ |
| `16D6:0823` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs` | ✅ |
| `16D6:08D6` | [16D6_000E_roboterkauf_ki.md](docs/routines/16D6_000E_roboterkauf_ki.md) | `src/Traders.Core/Ai/RobotPurchase.cs` | `RobotPurchaseDifferentialTests.cs` | ✅ |
| `1777:000C` | [1777_000C_main.md](docs/routines/1777_000C_main.md) | `src/Traders.Core/Phases/ProgramLoop.cs`, `src/Traders.Core/Phases/ProgramMachine.cs`, `src/Traders.Core/Phases/ProgramSound.cs`, `src/Traders.Core/Phases/ProgramSteps.cs` | `ProgramHumanDifferentialTests.cs`, `ProgramMachineDifferentialTests.cs` | ✅ |
| `1777:01F8` | [1777_01F8_wochenschleife.md](docs/routines/1777_01F8_wochenschleife.md) | `src/Traders.Core/Phases/PhaseMachine.cs`, `src/Traders.Core/Phases/WeekLoop.cs` | `ProgramHostTests.cs`, `MultiWeekDifferentialTests.cs`, `MultiWeekRound7DifferentialTests.cs`, `MultiWeekScreenDifferentialTests.cs`, `PhaseMachineDifferentialTests.cs` | ✅ |
| `1777:02DC` | [1777_02DC_wochenpreise.md](docs/routines/1777_02DC_wochenpreise.md) | `src/Traders.Core/Rules/WeeklyPrices.cs` | `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs`, `WeeklyRulesDifferentialTests.cs` | ✅ |
| `1777:04E4` | [1777_04E4_initialisierung.md](docs/routines/1777_04E4_initialisierung.md) | `src/Traders.Core/Phases/ProgramSteps.cs` | `ProgramMachineDifferentialTests.cs` | ✅ |
| `17CB:0005` | [17CB_0005_wochenereignisse.md](docs/routines/17CB_0005_wochenereignisse.md) | `src/Traders.Core/Events/WeekIncidents.cs` | `HostLoadedWeekFrameDifferentialTests.cs`, `IncidentsBoundaryTests.cs`, `IncidentsDifferentialTests.cs`, `IncidentsMultiWeekTests.cs`, `LongAmountTests.cs`, `WeekScreensIncidentsDifferentialTests.cs`, `EventsSceneDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `IncidentsCostTests.cs` | ✅ |
| `17CB:001E` | [17CB_0005_wochenereignisse.md](docs/routines/17CB_0005_wochenereignisse.md) | `src/Traders.Core/Events/WeekIncidents.cs` | `IncidentsDifferentialTests.cs`, `IncidentsCostTests.cs` | ✅ |
| `17CB:02BD` | [17CB_0005_wochenereignisse.md](docs/routines/17CB_0005_wochenereignisse.md) | `src/Traders.Core/Events/WeekIncidents.cs` | `IncidentsDifferentialTests.cs`, `LongAmountTests.cs`, `IncidentsCostTests.cs` | ✅ |
| `17CB:039D` | [17CB_0005_wochenereignisse.md](docs/routines/17CB_0005_wochenereignisse.md) | `src/Traders.Core/Events/WeekIncidents.cs` | `IncidentsDifferentialTests.cs`, `LongAmountTests.cs`, `IncidentsCostTests.cs` | ✅ |
| `17CB:047E` | [17CB_0005_wochenereignisse.md](docs/routines/17CB_0005_wochenereignisse.md) | `src/Traders.Core/Events/WeekIncidents.cs` | `IncidentsBoundaryTests.cs`, `IncidentsDifferentialTests.cs`, `IncidentsCostTests.cs` | ✅ |
| `17CB:04D7` | [17CB_0005_wochenereignisse.md](docs/routines/17CB_0005_wochenereignisse.md) | `src/Traders.Core/Events/WeekIncidents.cs` | `IncidentsDifferentialTests.cs`, `IncidentsCostTests.cs` | ✅ |
| `17CB:0736` | [17CB_0005_wochenereignisse.md](docs/routines/17CB_0005_wochenereignisse.md) | `src/Traders.Core/Events/WeekIncidents.cs` | `IncidentsDifferentialTests.cs`, `IncidentsCostTests.cs` | ✅ |
| `17CB:0986` | [17CB_0005_wochenereignisse.md](docs/routines/17CB_0005_wochenereignisse.md) | `src/Traders.Core/Events/WeekIncidents.cs` | `IncidentsDifferentialTests.cs`, `EventsSceneDifferentialTests.cs`, `IncidentsCostTests.cs` | ✅ |
| `17CB:09E0` | [17CB_0005_wochenereignisse.md](docs/routines/17CB_0005_wochenereignisse.md) | `src/Traders.Core/Events/WeekIncidents.cs` | `IncidentsDifferentialTests.cs`, `EventsSceneDifferentialTests.cs`, `IncidentsCostTests.cs` | ✅ |
| `186C:0002` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | `src/Traders.Core/Disasters/CatastropheStep.cs`, `src/Traders.Core/Ending/EndingStep.cs`, `src/Traders.Core/Extra/ExtraStep.cs`, `src/Traders.Core/FatMike/ContestFieldHost.cs`, `src/Traders.Core/FatMike/ContestStep.cs`, `src/Traders.Core/FatMike/FatMikeStep.cs`, `src/Traders.Core/Field/PlantingStep.cs`, `src/Traders.Core/Harvest/HarvestStep.cs`, `src/Traders.Core/Phases/WeekSteps.cs`, `src/Traders.Core/Purchase/PurchaseStep.cs`, `src/Traders.Core/Robots/Purchase/RobotPurchaseStep.cs`, `src/Traders.Core/Startup/ImageTable.cs`, `src/Traders.Core/Stations/StationsStep.cs`, `src/Traders.Core/Trade/TradeStep.cs` | `ProgramStartDifferentialTests.cs` | ✅ |
| `186C:01A9` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:021E` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:02C6` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:0516` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:0705` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:076E` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:07B4` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:0809` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:08D9` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:0997` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | `src/Traders.Core/Startup/ImageTable.cs` | `ProgramStartDifferentialTests.cs` | ✅ |
| `186C:0AB1` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `186C:0B0A` | [186C_ressourcenlader.md](docs/routines/186C_ressourcenlader.md) | – | – | 🔍 |
| `192D:0007` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs`, `src/Traders.Core/Phases/ProgramSteps.cs` | `MainMenuDifferentialTests.cs`, `ProgramHumanDifferentialTests.cs` | ✅ |
| `192D:0058` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:00C5` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Core/Menus/MainMenu.cs`, `src/Traders.Presentation/Menus/MenuScene.cs` | `MainMenuDifferentialTests.cs`, `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0234` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs`, `MenuFrameDifferentialTests.cs` | ✅ |
| `192D:0376` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:03AB` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:03E3` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:040E` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:042F` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0495` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs`, `MenuFrameDifferentialTests.cs` | ✅ |
| `192D:0592` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:05DD` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:0653` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0698` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:06C2` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0698` |
| `192D:06E2` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0698` |
| `192D:0702` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0698` |
| `192D:0722` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0698` |
| `192D:0742` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0698` |
| `192D:076C` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:07AC` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:07FC` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:084A` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0899` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:08E7` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0935` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:09B0` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0A05` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `HostSettingsNewGameDifferentialTests.cs`, `MainMenuDifferentialTests.cs` | ✅ |
| `192D:0A26` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0AB4` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:0C08` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:0C34` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0C08` |
| `192D:0C75` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0C08` |
| `192D:0C9E` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0C08` |
| `192D:0CC7` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0C08` |
| `192D:0CE7` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0C08` |
| `192D:0D10` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:0D42` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:0D10` |
| `192D:0DC0` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0E11` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0E64` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0E8E` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0EAE` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0ED9` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0EF8` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0F16` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0F6E` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:0F96` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:0FB7` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:10F8` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:1177` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | – | 🟢 über `192D:10F8` |
| `192D:120C` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:1263` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:12A6` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:131B` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MenuBackdrop.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:138F` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MenuBackdrop.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:14B4` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MenuBackdrop.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:14FB` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MenuBackdrop.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:16AF` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Core/Menus/MainMenu.cs`, `src/Traders.Core/Startup/MenuTextPlaque.cs`, `src/Traders.Presentation/Menus/MenuScene.cs` | `MainMenuDifferentialTests.cs`, `MenuSceneDifferentialTests.cs`, `ProgramStartDifferentialTests.cs` | ✅ |
| `192D:17F9` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:1855` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:18B6` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MenuTexts.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:197F` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs` | ✅ |
| `192D:19A4` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:1A04` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Menus/MainMenu.cs` | `MainMenuDifferentialTests.cs`, `MenuFrameDifferentialTests.cs` | ✅ |
| `192D:1B06` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Presentation/Menus/MenuScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `192D:1B90` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | – | – | 🔍 |
| `1B03:0009` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Pixels.cs`, `src/Traders.Core/Stations/StationPhase.cs` | `HostPlantingFrameDifferentialTests.cs`, `StationsLockstepTests.cs`, `StationsSceneTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1B03:0079` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:00D4` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0101` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `StationsHostSceneTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0153` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:01C3` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0201` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:02C0` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0413` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:04D4` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0548` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:05E7` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0632` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0705` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Pixels.cs` | `StationsLockstepTests.cs` | ✅ |
| `1B03:0740` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0763` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:07C4` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0849` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:08ED` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Pixels.cs` | `StationsLockstepTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1B03:0A62` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0B7A` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0BE7` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Pixels.cs` | `StationsLockstepTests.cs` | ✅ |
| `1B03:0C89` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:0CAC` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0CCF` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0D75` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:0DC0` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0E11` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Yield.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:0EA9` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Yield.cs` | `StationsDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:10EA` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Yield.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:1178` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Pixels.cs` | `StationsLockstepTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1B03:1257` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:128D` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:12D7` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:131B` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:1345` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:139D` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:13C9` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:13EE` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:141D` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:1454` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Flight.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:148B` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.cs` | `StationsDifferentialTests.cs`, `StationsCostTests.cs` | ✅ |
| `1B03:15D7` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1B03:1617` | [1B03_0009_stationen.md](docs/routines/1B03_0009_stationen.md) | `src/Traders.Core/Stations/StationPhase.Selection.cs` | `StationsDifferentialTests.cs` | ✅ |
| `1C68:000B` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Combat/BattleStep.cs`, `src/Traders.Core/Robots/Phase/RobotPhaseStep.cs` | `HostRobotPhaseDifferentialTests.cs`, `RobotPhaseConditionDifferentialTests.cs`, `RobotPhaseFrameDifferentialTests.cs` | ✅ |
| `1C68:006B` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotReadiness.cs` | `RobotPurchaseRulesDifferentialTests.cs` | ✅ |
| `1C68:00A5` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:00FC` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `RobotShopCostTests.cs` | ✅ |
| `1C68:01A8` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotPurchaseRules.cs` | `RobotPurchaseRulesDifferentialTests.cs`, `HighMoneyDifferentialTests.cs`, `NegativeMoneyDifferentialTests.cs` | ✅ |
| `1C68:02ED` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotPurchaseRules.cs` | `RobotPurchaseRulesDifferentialTests.cs` | ✅ |
| `1C68:03C8` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotPurchaseRules.cs` | `RobotPurchaseRulesDifferentialTests.cs` | ✅ |
| `1C68:04A9` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:0515` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:0641` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotPurchaseRules.cs` | `RobotPurchaseRulesDifferentialTests.cs`, `LogicCostTests.cs` | ✅ |
| `1C68:0681` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs`, `RobotShopCostTests.cs` | ✅ |
| `1C68:0812` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:099D` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:0A28` | [1C68_0A28_roboterhilfen.md](docs/routines/1C68_0A28_roboterhilfen.md) | `src/Traders.Core/Robots/Shared/RobotHelpers.cs` | `RobotHelpersDifferentialTests.cs`, `LogicCostTests.cs` | ✅ |
| `1C68:0AB0` | [1C68_0A28_roboterhilfen.md](docs/routines/1C68_0A28_roboterhilfen.md) | `src/Traders.Core/Robots/Shared/RobotHelpers.cs` | `RobotHelpersDifferentialTests.cs` | ✅ |
| `1C68:0B02` | [1C68_0A28_roboterhilfen.md](docs/routines/1C68_0A28_roboterhilfen.md) | `src/Traders.Core/Robots/Shared/RobotHelpers.cs` | `RobotHelpersDifferentialTests.cs` | ✅ |
| `1C68:0B51` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:0B75` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs`, `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs`, `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:0D8C` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:0DEA` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:0E67` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:0E87` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:0EF6` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:0F41` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:0FA3` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:0FE9` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:1061` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs`, `RobotShopCostTests.cs` | ✅ |
| `1C68:10A3` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs`, `RobotShopCostTests.cs` | ✅ |
| `1C68:10DC` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:129F` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:1372` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:1422` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Presentation/Robots/PurchaseShopScene.cs` | `PurchaseShopSceneDifferentialTests.cs` | ✅ |
| `1C68:14B9` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:14D7` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:152E` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:15BB` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:1617` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:16F4` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:177F` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:17FE` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1C68:1824` | [1C68_000B_roboterphase.md](docs/routines/1C68_000B_roboterphase.md) | `src/Traders.Core/Robots/Purchase/RobotShop.cs` | `RobotShopFrameDifferentialTests.cs` | ✅ |
| `1DEF:000C` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs`, `src/Traders.Core/Extra/ExtraStep.cs` | `ProgramHostTests.cs`, `ExtraDifferentialTests.cs`, `ExtraFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1DEF:00DB` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:0105` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraFrameDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:0173` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:01AF` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:020E` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:0227` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:0308` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:03CD` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:04A9` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1DEF:0651` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:06F8` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `NumberFieldTests.cs` | ✅ |
| `1DEF:0751` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1DEF:07AD` | [1DEF_000C_zusatzphase.md](docs/routines/1DEF_000C_zusatzphase.md) | `src/Traders.Core/Extra/ExtraPhase.cs` | `ExtraDifferentialTests.cs`, `ExtraCostTests.cs` | ✅ |
| `1E7E:0004` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/BattleField.cs` | `BattleFieldDifferentialTests.cs`, `BattleFieldCostTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1E7E:0132` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/BattleField.cs` | `BattleFieldDifferentialTests.cs` | ✅ |
| `1E7E:049C` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/BattleField.cs` | `BattleFieldDifferentialTests.cs` | ✅ |
| `1E7E:06A7` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/BattleField.cs` | `BattleFieldDifferentialTests.cs` | ✅ |
| `1E7E:07AA` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/BattleField.cs` | `BattleFieldDifferentialTests.cs` | ✅ |
| `1E7E:07E8` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/BattleField.cs` | `BattleFieldDifferentialTests.cs` | ✅ |
| `1E7E:0812` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/BattleField.cs` | `BattleFieldDifferentialTests.cs` | ✅ |
| `1E7E:083F` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/FieldCells.cs` | `FieldCellsDifferentialTests.cs` | ✅ |
| `1E7E:0870` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/FieldCells.cs` | `FieldCellsDifferentialTests.cs` | ✅ |
| `1E7E:088D` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/FieldCells.cs` | `FieldCellsDifferentialTests.cs` | ✅ |
| `1E7E:08B5` | [0EDE_0BEF_treffer.md](docs/routines/0EDE_0BEF_treffer.md) | `src/Traders.Core/Robots/Combat/Hits/CombatHits.cs` | `CombatHitsDifferentialTests.cs` | ✅ |
| `1E7E:08D3` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `1E7E:08F1` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/FieldCells.cs` | `FieldCellsDifferentialTests.cs` | ✅ |
| `1E7E:09C4` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/BattleField.cs` | `BattleFieldDifferentialTests.cs` | ✅ |
| `1E7E:09FD` | [0EDE_016D_zug.md](docs/routines/0EDE_016D_zug.md) | `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` | `BattleFrameDifferentialTests.cs`, `CombatMovesDifferentialTests.cs` | ✅ |
| `1E7E:0BCA` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `CombatSceneDifferentialTests.cs`, `BattleCostTests.cs`, `BattleDifferentialTests.cs`, `BattleFrameDifferentialTests.cs` | ✅ |
| `1E7E:0C87` | [0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md) | `src/Traders.Core/Robots/Combat/Battle.cs` | `CombatSceneDifferentialTests.cs`, `BattleDifferentialTests.cs` | ✅ |
| `1E7E:0DB3` | [1E7E_0004_kampffeld.md](docs/routines/1E7E_0004_kampffeld.md) | `src/Traders.Core/Robots/Field/FieldCells.cs` | `FieldCellsDifferentialTests.cs` | ✅ |
| `1E7E:0E21` | [0EDE_1D67_kampfhilfen.md](docs/routines/0EDE_1D67_kampfhilfen.md) | `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` | `CombatHelpersDifferentialTests.cs` | ✅ |
| `1F63:000F` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `ProgramHostTests.cs`, `FatMikeDifferentialTests.cs`, `FatMikeFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1F63:01B2` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `NumberFieldTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1F63:0305` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `FatMikeFrameDifferentialTests.cs` | ✅ |
| `1F63:0390` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `FatMikeCostTests.cs` | ✅ |
| `1F63:04D8` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `FatMikeFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1F63:064A` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `FatMikeCostTests.cs` | ✅ |
| `1F63:0711` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `FatMikeCostTests.cs` | ✅ |
| `1F63:079A` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `FatMikeFrameDifferentialTests.cs` | ✅ |
| `1F63:08DA` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `FatMikeFrameDifferentialTests.cs` | ✅ |
| `1F63:0A8A` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:0B03` | [1F63_0B03_wettbewerb.md](docs/routines/1F63_0B03_wettbewerb.md) | `src/Traders.Core/FatMike/ContestPhase.cs` | `ProgramHostTests.cs`, `ContestDifferentialTests.cs`, `FatMikeDifferentialTests.cs`, `FatMikeFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1F63:0C82` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `FatMikeCostTests.cs` | ✅ |
| `1F63:0D24` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:0E5C` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:0E8F` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:0EC7` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `NumberFieldTests.cs` | ✅ |
| `1F63:0F46` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:0F84` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:0FDF` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:104B` | [21FD_0004_warteschleife.md](docs/routines/21FD_0004_warteschleife.md) | `src/Traders.Core/FatMike/FatMikePhase.cs`, `src/Traders.Core/Week/WaitLoop.cs`, `src/Traders.Presentation/FatMike/FatMikeScene.cs` | `FatMikeFrameDifferentialTests.cs`, `WaitLoopDifferentialTests.cs` | ✅ |
| `1F63:113E` | [21FD_0004_warteschleife.md](docs/routines/21FD_0004_warteschleife.md) | `src/Traders.Core/FatMike/FatMikePhase.cs`, `src/Traders.Core/Week/WaitLoop.cs` | `WaitLoopCostTests.cs`, `WaitLoopDifferentialTests.cs` | ✅ |
| `1F63:1185` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:11AD` | [1F63_0B03_wettbewerb.md](docs/routines/1F63_0B03_wettbewerb.md) | `src/Traders.Core/FatMike/ContestPhase.cs` | `ContestDifferentialTests.cs`, `FatMikeFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `1F63:1247` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:13FE` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:143E` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs` | ✅ |
| `1F63:147B` | [1F63_000F_fatmike.md](docs/routines/1F63_000F_fatmike.md) | `src/Traders.Core/FatMike/FatMikePhase.cs` | `FatMikeDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `20B3:0005` | [20B3_0005_endpruefung.md](docs/routines/20B3_0005_endpruefung.md) | `src/Traders.Core/Ending/EndCheck.cs`, `src/Traders.Core/Ending/EndScreens.cs` | `ProgramHostTests.cs`, `EndCheckDifferentialTests.cs`, `EndScreensDifferentialTests.cs`, `EndingFrameDifferentialTests.cs`, `PhaseMachineDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `EndCheckCostTests.cs`, `EndScreensCostTests.cs` | ✅ |
| `20B3:008E` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs`, `EndScreensCostTests.cs` | ✅ |
| `20B3:015B` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0267` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0304` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:034F` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:03BF` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:03E5` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0432` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:047B` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:04DE` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0525` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:05B4` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:069A` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.App/Timing/ComputingTime.cs`, `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs`, `EveningRulePageTests.cs`, `ComputingTimeDifferentialTests.cs`, `EndScreensCostTests.cs` | ✅ |
| `20B3:07BA` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0863` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs`, `EndScreensCostTests.cs` | ✅ |
| `20B3:0986` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:09D4` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0A9F` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0ADC` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0B40` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0B7D` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0BF0` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0C05` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0D0D` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0D65` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `20B3:0D77` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `218B:0002` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Phases/ProgramSound.cs`, `src/Traders.Core/Phases/ProgramSteps.cs`, `src/Traders.Core/Sound/SoundControl.cs` | `HostSoundDifferentialTests.cs`, `SoundControlDifferentialTests.cs` | ✅ |
| `218B:0094` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.App/Deviations/MenuMusic.cs`, `src/Traders.Core/Phases/ProgramSound.cs`, `src/Traders.Core/Phases/SoundRequests.cs`, `src/Traders.Core/Sound/SoundControl.cs` | `HostSoundDifferentialTests.cs`, `HostSoundOplDifferentialTests.cs`, `SoundControlDifferentialTests.cs` | ✅ |
| `218B:013A` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Phases/ProgramSound.cs`, `src/Traders.Core/Sound/SoundControl.cs` | `HostSoundDifferentialTests.cs`, `SoundControlDifferentialTests.cs` | ✅ |
| `218B:0153` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Sound/SoundControl.cs` | `SoundControlDifferentialTests.cs` | ✅ |
| `218B:01A4` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Sound/SoundControl.cs` | `SoundControlDifferentialTests.cs` | ✅ |
| `21A7:000D` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Phases/ProgramSound.cs`, `src/Traders.Core/Sound/SoundControl.cs` | `HostSoundDifferentialTests.cs`, `SoundControlDifferentialTests.cs` | ✅ |
| `21A7:0043` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Sound/SoundControl.cs` | `SoundControlDifferentialTests.cs` | ✅ |
| `21A7:0054` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Phases/ProgramSound.cs`, `src/Traders.Core/Phases/SoundRequests.cs`, `src/Traders.Core/Sound/SoundControl.cs`, `src/Traders.Core/Sound/SoundCost.cs` | `HostSoundDifferentialTests.cs`, `HostSoundOplDifferentialTests.cs`, `OriginalMenuMusicTests.cs`, `KeyClickDifferentialTests.cs`, `SoundControlDifferentialTests.cs`, `RobotShopCostTests.cs` | ✅ |
| `21AF:0002` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Sound/SoundControl.cs` | `SoundControlDifferentialTests.cs` | ✅ |
| `21AF:000D` | [21AF_000D_objekte.md](docs/routines/21AF_000D_objekte.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Purchase/PurchaseCost.cs`, `src/Traders.Vga/Layers/Objects.cs` | `PlantingDifferentialTests.cs`, `ObjectLayerTests.cs` | ✅ |
| `21AF:00CA` | [21AF_000D_objekte.md](docs/routines/21AF_000D_objekte.md) | `src/Traders.Core/Field/ObjectRoutineCost.cs`, `src/Traders.Vga/Layers/Objects.cs` | `ObjectLayerTests.cs` | ✅ |
| `21AF:022B` | [21AF_000D_objekte.md](docs/routines/21AF_000D_objekte.md) | `src/Traders.Core/Field/ObjectRoutineCost.cs`, `src/Traders.Vga/Layers/Objects.cs` | `ObjectLayerTests.cs` | ✅ |
| `21AF:0412` | [21AF_000D_objekte.md](docs/routines/21AF_000D_objekte.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Vga/Layers/Objects.cs` | `PlantingDifferentialTests.cs`, `ObjectLayerTests.cs` | ✅ |
| `21AF:045E` | [21AF_000D_objekte.md](docs/routines/21AF_000D_objekte.md) | `src/Traders.Core/Ending/EndScreens.cs`, `src/Traders.Core/Field/FieldCursor.cs`, `src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs`, `src/Traders.Core/Robots/Lineup/Lineup.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Presentation/Ending/EndingScene.cs`, `src/Traders.Vga/Layers/Objects.cs` | `FieldCursorDifferentialTests.cs`, `ObjectLayerTests.cs` | ✅ |
| `21AF:0472` | [21AF_000D_objekte.md](docs/routines/21AF_000D_objekte.md) | `src/Traders.Core/FatMike/FatMikePhase.cs`, `src/Traders.Core/Robots/Lineup/Lineup.cs`, `src/Traders.Core/Robots/Purchase/RobotShop.cs`, `src/Traders.Presentation/Robots/PurchaseShopScene.cs`, `src/Traders.Vga/Layers/Objects.cs` | `LineupDifferentialTests.cs`, `ObjectLayerTests.cs` | ✅ |
| `21AF:04A2` | [21AF_000D_objekte.md](docs/routines/21AF_000D_objekte.md) | `src/Traders.Vga/Layers/Palettes.cs` | `PaletteLayerTests.cs` | ✅ |
| `21AF:04CD` | [21AF_000D_objekte.md](docs/routines/21AF_000D_objekte.md) | `src/Traders.Vga/Layers/Palettes.cs` | `PaletteLayerTests.cs` | ✅ |
| `21FD:0004` | [21FD_0004_warteschleife.md](docs/routines/21FD_0004_warteschleife.md) | `src/Traders.Core/Week/WaitLoop.cs` | `ComputingTimeDifferentialTests.cs`, `WaitLoopDifferentialTests.cs` | ✅ |
| `21FD:0185` | [21FD_026C_paletten.md](docs/routines/21FD_026C_paletten.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Presentation/Disasters/DisasterScene.cs`, `src/Traders.Presentation/Events/IncidentScene.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Presentation/Trade/TradeScene.cs`, `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/GraphicsLayers.cs` | `PlantingFrameDifferentialTests.cs`, `PageCostTests.cs`, `PaletteLayerTests.cs` | ✅ |
| `21FD:01BA` | [21FD_01BA_random.md](docs/routines/21FD_01BA_random.md) | `src/Traders.Core/OriginalRandom.cs` | `ProgramHostTests.cs`, `RandomDifferentialTests.cs`, `LogicCostTests.cs` | ✅ |
| `21FD:021F` | [21FD_021F_wetter.md](docs/routines/21FD_021F_wetter.md) | `src/Traders.Core/Rules/WeatherRule.cs` | `RandomRulesDifferentialTests.cs` | ✅ |
| `21FD:0245` | [192D_0007_menues.md](docs/routines/192D_0007_menues.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Menus/MainMenu.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Core/Week/WaitLoop.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Presentation/Stations/StationScene.cs` | `MainMenuDifferentialTests.cs`, `MenuFrameDifferentialTests.cs`, `BattleFrameDifferentialTests.cs`, `RobotShopCostTests.cs` | ✅ |
| `21FD:026C` | [21FD_026C_paletten.md](docs/routines/21FD_026C_paletten.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Robots/Combat/Battle.cs`, `src/Traders.Presentation/Disasters/DisasterScene.cs`, `src/Traders.Presentation/Robots/PurchaseShopScene.cs`, `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Vga/Layers/Palettes.cs` | `PlantingDifferentialTests.cs`, `PaletteLayerTests.cs` | ✅ |
| `21FD:02C9` | [21FD_026C_paletten.md](docs/routines/21FD_026C_paletten.md) | `src/Traders.Core/Robots/Combat/Battle.cs`, `src/Traders.Vga/Layers/Palettes.cs` | `PaletteLayerTests.cs` | ✅ |
| `21FD:0329` | [21FD_026C_paletten.md](docs/routines/21FD_026C_paletten.md) | `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/Palettes.cs` | `FrameStepsTests.cs`, `PaletteLayerTests.cs` | ✅ |
| `21FD:0353` | [21FD_026C_paletten.md](docs/routines/21FD_026C_paletten.md) | `src/Traders.Core/Robots/Combat/Battle.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/Palettes.cs` | `FrameStepsTests.cs`, `PaletteLayerTests.cs` | ✅ |
| `21FD:037D` | [21FD_026C_paletten.md](docs/routines/21FD_026C_paletten.md) | `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Robots/Phase/RobotPhaseStep.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Presentation/Disasters/DisasterScene.cs`, `src/Traders.Presentation/Events/IncidentScene.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Vga/Layers/Palettes.cs` | `PlantingFrameDifferentialTests.cs`, `RobotShopCostTests.cs`, `PaletteLayerTests.cs` | ✅ |
| `21FD:03B4` | [21FD_026C_paletten.md](docs/routines/21FD_026C_paletten.md) | `src/Traders.Core/Robots/Combat/Battle.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/Palettes.cs` | `FrameStepsTests.cs`, `PaletteLayerTests.cs` | ✅ |
| `21FD:03EB` | [21FD_026C_paletten.md](docs/routines/21FD_026C_paletten.md) | `src/Traders.Core/Ending/EndScreens.cs`, `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Robots/Combat/Battle.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Presentation/Ending/EndingScene.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs`, `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Presentation/Trade/TradeScene.cs`, `src/Traders.Presentation/Week/ReportScene.cs`, `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/Palettes.cs` | `DriverCostTests.cs`, `PaletteLayerTests.cs` | ✅ |
| `21FD:04DA` | [21FD_026C_paletten.md](docs/routines/21FD_026C_paletten.md) | `src/Traders.Vga/Layers/Palettes.cs` | `PaletteLayerTests.cs` | ✅ |
| `21FD:04E5` | [21FD_04E5_countdown.md](docs/routines/21FD_04E5_countdown.md) | `src/Traders.Core/Rules/Countdown.cs`, `src/Traders.Core/Trade/Trade.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `21FD:04F9` | [21FD_04E5_countdown.md](docs/routines/21FD_04E5_countdown.md) | `src/Traders.Core/Rules/Countdown.cs`, `src/Traders.Core/Trade/Trade.cs` | `TradeRulesDifferentialTests.cs` | ✅ |
| `21FD:051F` | [21FD_051F_seitenwechsel.md](docs/routines/21FD_051F_seitenwechsel.md) | `src/Traders.Core/Events/WeekIncidents.cs`, `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Menus/MainMenu.cs`, `src/Traders.Core/Pixels/RulePage.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Core/Week/Report.cs`, `src/Traders.Core/Week/WaitLoop.cs`, `src/Traders.Presentation/Events/IncidentScene.cs`, `src/Traders.Vga/Layers/FrameSteps.cs`, `src/Traders.Vga/Layers/Pages.cs` | `MenuFrameDifferentialTests.cs`, `PageCostTests.cs`, `FrameStepsTests.cs`, `PageLayerTests.cs` | ✅ |
| `21FD:0590` | [21FD_0590_anzeigeseite.md](docs/routines/21FD_0590_anzeigeseite.md) | `src/Traders.Core/Disasters/Catastrophes.cs`, `src/Traders.Core/Pixels/RulePage.cs`, `src/Traders.Core/Trade/Trade.cs`, `src/Traders.Presentation/Disasters/DisasterScene.cs`, `src/Traders.Presentation/Ending/EndingScene.cs`, `src/Traders.Presentation/Trade/TradeScene.cs`, `src/Traders.Presentation/Week/ReportScene.cs`, `src/Traders.Vga/Layers/FrameSteps.cs` | `CatastropheFrameDifferentialTests.cs`, `WeekReportSceneDifferentialTests.cs` | ✅ |
| `21FD:05DB` | [192D_00C5_menueszene.md](docs/routines/192D_00C5_menueszene.md) | `src/Traders.Core/Pixels/EndingPage.cs`, `src/Traders.Core/Week/ReportCost.cs`, `src/Traders.Presentation/Events/IncidentScene.cs`, `src/Traders.Presentation/FatMike/FatMikeScene.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Presentation/Harvest/HarvestScene.cs`, `src/Traders.Presentation/Menus/MenuScene.cs`, `src/Traders.Presentation/Trade/TradeScene.cs`, `src/Traders.Presentation/Week/ReportScene.cs` | `MenuSceneDifferentialTests.cs` | ✅ |
| `21FD:060D` | [21FD_0004_warteschleife.md](docs/routines/21FD_0004_warteschleife.md) | `src/Traders.Core/Disasters/Catastrophes.cs`, `src/Traders.Core/Ending/EndScreens.cs`, `src/Traders.Core/Events/WeekIncidents.cs`, `src/Traders.Core/FatMike/ContestPhase.cs`, `src/Traders.Core/FatMike/FatMikePhase.cs`, `src/Traders.Core/Field/Planting.cs`, `src/Traders.Core/Harvest/Harvest.cs`, `src/Traders.Core/Pixels/EndingPage.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Core/Purchase/Purchase.cs`, `src/Traders.Core/Robots/Combat/Battle.cs`, `src/Traders.Core/Robots/Lineup/Lineup.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Core/Week/WaitLoop.cs`, `src/Traders.Presentation/Disasters/DisasterScene.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Presentation/Stations/StationScene.cs` | `PlantingFrameDifferentialTests.cs`, `WaitLoopDifferentialTests.cs` | ✅ |
| `21FD:0620` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `21FD:0634` | [20B3_008E_ende.md](docs/routines/20B3_008E_ende.md) | `src/Traders.Core/Ending/EndScreens.cs` | `EndScreensDifferentialTests.cs` | ✅ |
| `21FD:0665` | [0609_0C73_anbauszene.md](docs/routines/0609_0C73_anbauszene.md) | `src/Traders.Core/Ending/EndScreens.cs`, `src/Traders.Core/Extra/ExtraPhase.cs`, `src/Traders.Core/Harvest/Harvest.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Core/Purchase/Purchase.cs`, `src/Traders.Core/Robots/Combat/Battle.cs`, `src/Traders.Core/Robots/Lineup/Lineup.cs`, `src/Traders.Core/Stations/StationPhase.cs`, `src/Traders.Core/Trade/Trade.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Presentation/Stations/StationScene.cs` | `PlantingFrameDifferentialTests.cs` | ✅ |
| `21FD:0687` | [21FD_0687_codeabfrage.md](docs/routines/21FD_0687_codeabfrage.md) | `src/Traders.Core/Startup/CodeQuery.cs` | `ProgramStartDifferentialTests.cs` | ✅ |
| `21FD:081D` | [21FD_0687_codeabfrage.md](docs/routines/21FD_0687_codeabfrage.md) | `src/Traders.Core/Startup/CodeQuery.cs` | `CodeQueryDifferentialTests.cs` | ✅ |
| `21FD:08D3` | [21FD_0687_codeabfrage.md](docs/routines/21FD_0687_codeabfrage.md) | `src/Traders.Core/Startup/CodeQuery.cs` | `CodeQueryDifferentialTests.cs` | ✅ |
| `2295:0001` | [2295_0001_zahl.md](docs/routines/2295_0001_zahl.md) | `src/Traders.Core/Ending/EndScreens.cs`, `src/Traders.Core/Events/IncidentTexts.cs`, `src/Traders.Core/Events/WeekIncidents.cs`, `src/Traders.Core/Stations/StationPhase.Yield.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `NumberTextCopiesDifferentialTests.cs`, `CommandListTests.cs` | ✅ |
| `2295:0062` | [2295_0001_zahl.md](docs/routines/2295_0001_zahl.md) | `src/Traders.Core/Trade/Trade.cs`, `src/Traders.Vga/Layers/CommandList.cs` | `CommandListTests.cs` | ✅ |
| `2295:006D` | [2295_006D_farbregister.md](docs/routines/2295_006D_farbregister.md) | `src/Traders.Vga/Layers/Palettes.cs` | `PaletteLayerTests.cs` | ✅ |
| `2295:00C5` | [2295_006D_farbregister.md](docs/routines/2295_006D_farbregister.md) | `src/Traders.Vga/Layers/Palettes.cs` | `ComputingTimeDifferentialTests.cs`, `PaletteLayerTests.cs` | ✅ |
| `22A3:0003` | [22A3_0003_produktion.md](docs/routines/22A3_0003_produktion.md) | `src/Traders.Core/Rules/Production.cs` | `WealthProductionDifferentialTests.cs` | ✅ |
| `22A3:026B` | [22A3_026B_schwund.md](docs/routines/22A3_026B_schwund.md) | `src/Traders.Core/Rules/StockDecay.cs` | `WeeklyRulesDifferentialTests.cs` | ✅ |
| `22A3:02D3` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HostPlantingFrameDifferentialTests.cs`, `HarvestDifferentialTests.cs`, `HarvestFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `22A3:0340` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `22A3:0426` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `22A3:04B1` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs`, `HarvestCostTests.cs` | ✅ |
| `22A3:04DA` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs` | ✅ |
| `22A3:04F7` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs`, `HarvestCostTests.cs` | ✅ |
| `22A3:062E` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs`, `HarvestCostTests.cs` | ✅ |
| `22A3:0750` | [22A3_0003_produktion.md](docs/routines/22A3_0003_produktion.md) | `src/Traders.Core/Events/WeekIncidents.cs`, `src/Traders.Core/Rules/Production.cs` | `WealthProductionDifferentialTests.cs` | ✅ |
| `22A3:07C2` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs` | ✅ |
| `22A3:0806` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs` | ✅ |
| `22A3:082F` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs`, `NumberFieldTests.cs` | ✅ |
| `22A3:0874` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs`, `NumberFieldTests.cs` | ✅ |
| `22A3:08C1` | [22A3_02D3_ernte.md](docs/routines/22A3_02D3_ernte.md) | `src/Traders.Core/Harvest/Harvest.cs` | `HarvestDifferentialTests.cs`, `HarvestFrameDifferentialTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `2336:000A` | [2336_000A_spielstand.md](docs/routines/2336_000A_spielstand.md) | `src/Traders.Core/State/SaveGame.cs` | `SaveGameDifferentialTests.cs` | ✅ |
| `2336:0539` | [2336_000A_spielstand.md](docs/routines/2336_000A_spielstand.md) | `src/Traders.Core/State/SaveGame.cs` | `SaveGameDifferentialTests.cs` | ✅ |
| `23CD:04F6` | [23CD_04F6_kartenwahl.md](docs/routines/23CD_04F6_kartenwahl.md) | `src/Traders.Vga/ModeXSetup.cs` | `DriverEdgeCaseTests.cs` | ✅ |
| `23CD:05B6` | [23CD_05DD_text.md](docs/routines/23CD_05DD_text.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs` | ✅ |
| `23CD:05C3` | [23CD_05DD_text.md](docs/routines/23CD_05DD_text.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs` | ✅ |
| `23CD:05D0` | [23CD_311A_seiten.md](docs/routines/23CD_311A_seiten.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs` | ✅ |
| `23CD:05DD` | [23CD_05DD_text.md](docs/routines/23CD_05DD_text.md) | `src/Traders.Core/Pixels/EndingPage.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs` | ✅ |
| `23CD:06BE` | [23CD_378B_linie.md](docs/routines/23CD_378B_linie.md) | `src/Traders.Vga/ModeXLines.cs` | `DriverRoutineCostTests.cs`, `DriverLineAndObjectTests.cs` | ✅ |
| `23CD:06DE` | [111D_0112_regelseite.md](docs/routines/111D_0112_regelseite.md) | `src/Traders.Core/Pixels/RulePage.cs`, `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Presentation/Robots/Combat/CombatScene.cs` | `RulePageDifferentialTests.cs` | ✅ |
| `23CD:06E9` | [23CD_06E9_objekte.md](docs/routines/23CD_06E9_objekte.md) | `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Vga/Layers/Objects.cs`, `src/Traders.Vga/ModeXObjects.cs` | `DriverCostTests.cs`, `DriverLineAndObjectTests.cs`, `ObjectLayerTests.cs` | ✅ |
| `23CD:071C` | [23CD_06E9_objekte.md](docs/routines/23CD_06E9_objekte.md) | `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Presentation/Field/FieldScene.Output.cs`, `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Vga/Layers/Objects.cs`, `src/Traders.Vga/ModeXObjects.cs` | `DriverCostTests.cs`, `DriverLineAndObjectTests.cs`, `ObjectLayerTests.cs` | ✅ |
| `23CD:3042` | [23CD_04F6_kartenwahl.md](docs/routines/23CD_04F6_kartenwahl.md) | `src/Traders.Vga/ModeXSetup.cs` | `DriverEdgeCaseTests.cs` | ✅ |
| `23CD:3079` | [23CD_3079_atlas.md](docs/routines/23CD_3079_atlas.md) | `src/Traders.Vga/ModeXMemory.cs` | `DriverDifferentialTests.cs` | ✅ |
| `23CD:30D1` | [23CD_311A_seiten.md](docs/routines/23CD_311A_seiten.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverDifferentialTests.cs` | ✅ |
| `23CD:30E9` | [23CD_311A_seiten.md](docs/routines/23CD_311A_seiten.md) | `src/Traders.App/Timing/ComputingTime.cs`, `src/Traders.Vga/ModeXDriver.cs` | `ComputingTimeDifferentialTests.cs`, `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverEdgeCaseTests.cs` | ✅ |
| `23CD:311A` | [23CD_311A_seiten.md](docs/routines/23CD_311A_seiten.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverEdgeCaseTests.cs` | ✅ |
| `23CD:31A6` | [23CD_31A6_rechteck_pixel.md](docs/routines/23CD_31A6_rechteck_pixel.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverEdgeCaseTests.cs`, `DriverWrapTests.cs` | ✅ |
| `23CD:31FD` | [23CD_05DD_text.md](docs/routines/23CD_05DD_text.md) | `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Vga/ModeXDriver.cs` | `DriverDifferentialTests.cs` | ✅ |
| `23CD:328E` | [23CD_32D8_blits.md](docs/routines/23CD_32D8_blits.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverWrapTests.cs` | ✅ |
| `23CD:32D8` | [23CD_32D8_blits.md](docs/routines/23CD_32D8_blits.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverEdgeCaseTests.cs` | ✅ |
| `23CD:3386` | [23CD_32D8_blits.md](docs/routines/23CD_32D8_blits.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverWrapTests.cs` | ✅ |
| `23CD:3449` | [23CD_32D8_blits.md](docs/routines/23CD_32D8_blits.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverEdgeCaseTests.cs` | ✅ |
| `23CD:351E` | [23CD_32D8_blits.md](docs/routines/23CD_32D8_blits.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverEdgeCaseTests.cs`, `DriverWrapTests.cs` | ✅ |
| `23CD:35DF` | [23CD_35DF_masken.md](docs/routines/23CD_35DF_masken.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverEdgeCaseTests.cs`, `DriverWrapTests.cs` | ✅ |
| `23CD:373B` | [23CD_31A6_rechteck_pixel.md](docs/routines/23CD_31A6_rechteck_pixel.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs` | ✅ |
| `23CD:3764` | [23CD_31A6_rechteck_pixel.md](docs/routines/23CD_31A6_rechteck_pixel.md) | `src/Traders.Core/Disasters/Catastrophes.cs`, `src/Traders.Vga/ModeXDriver.cs` | `RulePageDifferentialTests.cs`, `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs` | ✅ |
| `23CD:378B` | [23CD_378B_linie.md](docs/routines/23CD_378B_linie.md) | `src/Traders.Vga/ModeXLines.cs` | `ComputingTimeDifferentialTests.cs`, `DriverEdgeCaseTests.cs`, `DriverLineAndObjectTests.cs` | ✅ |
| `23CD:38F2` | [23CD_378B_linie.md](docs/routines/23CD_378B_linie.md) | `src/Traders.Vga/ModeXLines.cs` | `DriverEdgeCaseTests.cs`, `DriverLineAndObjectTests.cs` | ✅ |
| `23CD:3A9A` | [23CD_32D8_blits.md](docs/routines/23CD_32D8_blits.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs` | ✅ |
| `23CD:3AAB` | [23CD_06E9_objekte.md](docs/routines/23CD_06E9_objekte.md) | `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Vga/ModeXObjects.cs` | `DriverLineAndObjectTests.cs` | ✅ |
| `23CD:3C42` | [23CD_06E9_objekte.md](docs/routines/23CD_06E9_objekte.md) | `src/Traders.Core/Pixels/StationsPage.cs`, `src/Traders.Vga/ModeXObjects.cs` | `DriverLineAndObjectTests.cs` | ✅ |
| `23CD:3CE8` | [23CD_35DF_masken.md](docs/routines/23CD_35DF_masken.md) | `src/Traders.Vga/ModeXDriver.cs` | `DriverRoutineCostTests.cs`, `DriverDifferentialTests.cs`, `DriverWrapTests.cs` | ✅ |
| `27C6:0000` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | – | – | 🔍 |
| `27C6:0027` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | – | – | 🔍 |
| `27C6:0043` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | `src/Traders.App/Input/KeyStateTable.cs`, `src/Traders.Core/Phases/StepHandling.cs` | `HostInputDifferentialTests.cs` | ✅ |
| `27C6:00AC` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | `src/Traders.App/Input/KeyStateTable.cs` | `HostInputDifferentialTests.cs` | ✅ |
| `27C6:00D2` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | `src/Traders.Core/Ending/EndScreens.cs` | `WaitKeyDifferentialTests.cs` | ✅ |
| `27C6:00E6` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | – | – | 🔍 |
| `27C6:0268` | [0E9E_000E_steuerung.md](docs/routines/0E9E_000E_steuerung.md) | – | – | 🔍 |
| `27C6:037A` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | `src/Traders.App/Timing/HostClock.cs` | `HostTimerTests.cs` | ✅ |
| `27C6:03C3` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | – | – | 🔍 |
| `27C6:03E4` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | `src/Traders.App/Sound/GameSound.cs`, `src/Traders.App/Timing/TimerTicks.cs` | `HostSoundOplDifferentialTests.cs`, `HostTimerTests.cs`, `ComputingTimeDifferentialTests.cs` | ✅ |
| `27C6:0416` | [218B_21A7_ton.md](docs/routines/218B_21A7_ton.md) | `src/Traders.Core/Sound/SoundControl.cs` | `SoundControlDifferentialTests.cs` | ✅ |
| `27C6:041B` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | `src/Traders.Core/Sound/SoundControl.cs` | `SoundControlDifferentialTests.cs` | ✅ |
| `27C6:0551` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | – | – | 🔍 |
| `27C6:0576` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | – | – | 🔍 |
| `27C6:058B` | [27C6_0043_eingabe_zeitgeber.md](docs/routines/27C6_0043_eingabe_zeitgeber.md) | `src/Traders.App/Sound/GameSound.cs` | `HostSoundInterruptCostTests.cs` | ✅ |

Status: ✅ portiert mit eigenem Differenztest (`[DIFFERENTIAL]`) · 🟢 portiert, Differenztest fehlt · 🔍 nur Befund · „über `X`“: Befund vom Listenkopf `X` geerbt (nur Far-Einsprünge desselben Segments; Differenztest wird nie geerbt, nicht in der Segmenttabelle gezählt).

### Abdeckung je Segment

| Segment | Größe | Far-Einsprünge | mit Befund | portiert | mit Differenztest |
|---|---:|---:|---:|---:|---:|
| `0000` | 0x5350 | 76 | 81 | 81 | 81 |
| `0535` | 0xD40 | 24 | 24 | 24 | 24 |
| `0609` | 0x21C0 | 56 | 57 | 57 | 57 |
| `0825` | 0xAA0 | 16 | 16 | 16 | 16 |
| `08CF` | 0x19A0 | 42 | 42 | 42 | 42 |
| `0A69` | 0x2D0 | 9 | 10 | 10 | 10 |
| `0A96` | 0xD10 | 24 | 27 | 27 | 27 |
| `0B67` | 0x380 | 8 | 9 | 9 | 9 |
| `0B9F` | 0x8A0 | 16 | 16 | 16 | 16 |
| `0C29` | 0x14A0 | 29 | 29 | 29 | 29 |
| `0D73` | 0x8A0 | 15 | 2 | 1 | 1 |
| `0DFD` | 0x340 | 5 | 5 | 4 | 4 |
| `0E31` | 0x6D0 | 7 | 7 | 7 | 7 |
| `0E9E` | 0x400 | 5 | 5 | 5 | 5 |
| `0EDE` | 0x23F0 | 56 | 56 | 56 | 56 |
| `111D` | 0x860 | 7 | 7 | 7 | 7 |
| `11A3` | 0x1250 | 15 | 15 | 15 | 15 |
| `12C8` | 0x950 | 12 | 13 | 13 | 13 |
| `135D` | 0xC00 | 14 | 14 | 14 | 14 |
| `141D` | 0xF20 | 17 | 17 | 17 | 17 |
| `150F` | 0x1C70 | 41 | 42 | 42 | 42 |
| `16D6` | 0xA10 | 12 | 12 | 12 | 12 |
| `1777` | 0x540 | 4 | 4 | 4 | 4 |
| `17CB` | 0xA10 | 9 | 9 | 9 | 9 |
| `186C` | 0xC10 | 19 | 13 | 2 | 2 |
| `192D` | 0x1D60 | 74 | 55 | 54 | 54 |
| `1B03` | 0x1650 | 44 | 44 | 44 | 44 |
| `1C68` | 0x1870 | 40 | 41 | 41 | 41 |
| `1DEF` | 0x8F0 | 14 | 14 | 14 | 14 |
| `1E7E` | 0xE50 | 19 | 19 | 19 | 19 |
| `1F63` | 0x1500 | 27 | 27 | 27 | 27 |
| `20B3` | 0xD80 | 27 | 27 | 27 | 27 |
| `218B` | 0x1C0 | 5 | 5 | 5 | 5 |
| `21A7` | 0x80 | 3 | 3 | 3 | 3 |
| `21AF` | 0x4E0 | 7 | 9 | 9 | 9 |
| `21FD` | 0x980 | 28 | 25 | 25 | 25 |
| `2295` | 0xE0 | 4 | 4 | 4 | 4 |
| `22A3` | 0x930 | 15 | 15 | 15 | 15 |
| `2336` | 0x970 | 4 | 2 | 2 | 2 |
| `23CD` | 0x3F90 | 25 | 30 | 30 | 30 |
| `27C6` | 0x5B0 | 15 | 15 | 8 | 8 |
| `2821` | 0x2F0 | 1 | 0 | 0 | 0 |
| `2850` | 0x8A0 | 1 | 0 | 0 | 0 |
| `28DA` | 0x10 | 0 | 0 | 0 | 0 |
| `28DB` | 0x10 | 0 | 0 | 0 | 0 |
| **Summe** | **0x28DC0** | **891** | **867** | **846** | **846** |

### FXDRIVER.EXE (`[ORIGINAL-FX]`, Offset im entpackten Abbild)

| Offset | C# (`[ORIGINAL-FX]`) | Differenztest | Status |
|---|---|---|---|
| `0FB4` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2928` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `296B` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `2993` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `2A3F` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `2AA1` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `2AF5` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `2B1D` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `2B45` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `2B5D` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2BFA` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `2C11` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2C79` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `2C97` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2CBB` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `2CE8` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2D05` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2D12` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2D29` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2D4F` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2D75` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `2D93` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2DBC` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2DC9` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `2DE1` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `2EFA` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `2F55` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `3031` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `307D` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `30D9` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3116` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3151` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `3176` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `31D8` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `322B` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `327E` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `3326` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `337E` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `33C8` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `3403` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `34AD` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `34EB` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3540` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3599` | `src/Traders.Audio/Music/FxMusicDriver.Adlib.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3657` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverDifferentialTests.cs`, `MusicGameDifferentialTests.cs` | ✅ |
| `3B82` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs`, `MusicGameDifferentialTests.cs` | ✅ |
| `3B9F` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3BA6` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3BBA` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3BCB` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3BDE` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3BED` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs`, `MusicGameDifferentialTests.cs` | ✅ |
| `3C1C` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3C1F` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3C5A` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3CE9` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3D2E` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3DCF` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3E0A` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3E70` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3E7A` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `3F9B` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `4007` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `401C` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `4026` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `403D` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `4054` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `405C` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs` | ✅ |
| `4069` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `4076` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `409E` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `40B4` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs`, `MusicDriverDifferentialTests.cs`, `MusicGameDifferentialTests.cs` | ✅ |
| `40BE` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `40E6` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `40EE` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `4146` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverCostTests.cs` | ✅ |
| `4150` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverDifferentialTests.cs`, `MusicGameDifferentialTests.cs` | ✅ |
| `4236` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverDifferentialTests.cs`, `MusicGameDifferentialTests.cs` | ✅ |
| `427D` | `src/Traders.Assets/FxDriverImage.cs`, `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverDifferentialTests.cs`, `MusicFxDriverImageTests.cs` | ✅ |
| `4287` | `src/Traders.Assets/FxDriverImage.cs` | `MusicFxDriverImageTests.cs` | ✅ |
| `4324` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverDifferentialTests.cs` | ✅ |
| `4630` | `src/Traders.Audio/Music/FxMusicDriver.cs` | `MusicDriverDifferentialTests.cs` | ✅ |

82 Offsets mit Marker, davon 82 mit Differenztest.

<!-- abdeckung:ende -->

## 6. Runden und Spuren

Vergabe und Stand: [docs/arbeitspakete.md](docs/arbeitspakete.md) (ab 10.11.2026 Runden nach dem Ablauf des Eishockey-Managers).
Nicht integriert und für Runde 2 vorgesehen: `dev/ap1-refemu`, `dev/ap2-vga`, `dev/ap5-phasen`. AP4 Ton offen. Übernahme nach
`main` nur durch die Leitstelle.

## 7. Bekannte offene Punkte

- Bewusst korrigierte Fehler des Originals (Nutzer 31.12.2026, #537): Seitenwahl der Computer im Handel `141D:0397` und vier Divisionen durch 0 bei
  negativen Geldbeträgen ([negative-geldbetraege.md](docs/analyse/negative-geldbetraege.md)); die Tests vergleichen dort mit dem Original samt dieser Korrektur.
- Ebenso Geldbeträge über 32.767 und unter 0 (Nutzer 31.12.2026, #541): Beute, Preise, Vermögen, Vergleiche mit Vorzeichen, Anzeige von Schulden
  ([geldbetraege-32-bit.md](docs/analyse/geldbetraege-32-bit.md)). Nicht negative Beträge ab 100.000 zeigen wie im Original nur ihre ersten fünf Ziffern.
- Ebenso zu schmale Zahlenfelder (Nutzer 01.01.2027, #546): alle 51 Zahlenausgaben, Balken und Zeiger geprüft; neun Zahlenfelder, Tank, Bedarfslinie und Zeiger des Handels korrigiert
  ([anzeigefelder.md](docs/analyse/anzeigefelder.md)).
- Ebenso das endlose Pendeln einer Computerfigur bei der Feldwahl (Nutzer 01.01.2027, #554): Wettbewerb `0609:0080` und Anbau ohne Ölverbrauch enden jetzt immer
  ([135D_000E_computerzug.md](docs/routines/135D_000E_computerzug.md), „Endloses Pendeln“).
- Ebenso zwei seltene Hänger (Nutzer 01.01.2027): erster Laden ohne zulässigen Platz auf kleinen Feldern (#556,
  [0609_0004_anbau.md](docs/routines/0609_0004_anbau.md)) und letzter Computerroboter, der im Kampf für immer steht (#557,
  [150F_0000_kampf_ki.md](docs/routines/150F_0000_kampf_ki.md)). Abläufe, die im Original enden, bleiben gleich.
- Ebenso der Kampf ohne Ende (Nutzer 01.01.2027, #559): Wiederholt sich ein Kampf nur noch unter Computern nachweislich für immer, endet er von selbst wie mit K
  ([0EDE_0009_kampf.md](docs/routines/0EDE_0009_kampf.md)). Kämpfe, die im Original enden, bleiben gleich.
- Bekannte Einschränkung (Nutzer 01.01.2027, #563): Ändert zwischendurch selten ein Zufallswert den Weg, ist das nicht beweisbar; ein solcher Kampf zweier Computerroboter endet nur mit Esc, wie im Original.
  Ebenso, wenn drei oder vier Roboter getrennt kreisen (KK-2, nur auf künstlichen Feldern gesehen): Der Beweis dauert dort zu lange.
- Differenztests gegen das ausgeführte Original: `random()` sowie Speichern/Laden (AP3 Stand 2); weitere Routinen folgen mit den Paketen.
- Die Videos zeigen eine andere Fassung (© 1991) als unsere T.EXE (© 1992). Bei Abweichungen gilt der RefEmu.
- IQ ist im Original ein globaler Wert (`DS:2E8E`); IQ je Gegner (E2) ist eine echte Erweiterung.
- Kampf und Ton waren schon im Vorversuch unverstanden.
