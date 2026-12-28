# Ton: FXDRIVER, Musik `218B`, Effekte `21A7`

Stand 11.11.2026, Spur `host` (R3, Teil 3). Nur Analyse, nichts portiert; die Tonausgabe des Hosts folgt mit R10. Belege:
Disassemblierung (`tools/segmap.py`; `FXDRIVER.EXE` ist LZEXE-gepackt und wurde im RefEmu entpackt – resident laufen lassen,
Segment des `int 64h`-Vektors abziehen), RefEmu-Proben `tests/Traders.Tests/App/OriginalSoundProbeTests.cs` (**P**). Ohne
**P** gelesen aus dem Code (**C**), Vermutungen als solche markiert (**V**). Schalter in DGROUP: `0910` Tonart (1 = AdLib, beim
Start über den Timer-Test an Port 388h erkannt, sonst 0 = PC-Lautsprecher), `10A7` Ton an/aus (Menü), `10A3` Treiber bereit,
`10A5` Musik läuft, `10A9` Nummer des geladenen Stücks.

## 1. Drei Wege

| Weg | Was | Wo | Port |
|---|---|---|---|
| Musik | drei CMF-Stücke `TRADINTR`, `TRADMENU`, `TRAD_END` (Namen ab `DS:10AB`, Zeiger `DS:1094+4i`) | residenter Treiber `FXDRIVER.EXE` über `int 64h`; Aufrufer `218B` | ja, R10 |
| Effekte mit AdLib (`0910` = 1) | Effektnummer → eigene FM-Klangfolgen | Effektmaschine im Laufzeitsegment `0000` (Daten im Codesegment), Tick-Rückruf `0000:0732` | ja, R10 |
| Effekte ohne AdLib (`0910` = 0) | PC-Lautsprecher | `2850` (Tick-Rückruf `2850:0061`, Auftrag `2850:00CC`) | **nein** (Nutzer 11.11.2026, BESTAND §5) |

Musik und Effekte schließen sich aus: ein Effektauftrag beendet laufende Musik (§3).

## 2. Treiber `FXDRIVER.EXE` und `int 64h`

V1.06 (Ausgabe beim Start), Turbo-C-Programm, bleibt mit 756h Absätzen resident und setzt nur `int 64h` (**P**). Eingang:
AX = Funktion, BX/CX/DX = Parameter; Rückgabe in AX/BX/CX/DX (AX = Funktionsnummer). Sprungleiste mit 1Dh Einträgen (0…1Ch);
größere Nummern geben die Register unverändert zurück (**P**). Die Spalte „Spiel“ nennt die Aufrufer in `T.EXE`.

| Fn | Parameter → Ergebnis | Spiel | Beleg |
|---|---|---|---|
| 00h | BX:CX = Zeiger auf Dateinamen; Treiber öffnet die CMF-Datei selbst (Kopf 198 Bytes, Instrumente je 69 Bytes, dann Ereignisse in die Puffer aus Fn 10h) | `218B:0094` | **P** |
| 01h | Wiedergabe starten | `218B:0094` | **C**, **P** (Folge) |
| 03h | Wiedergabe beenden | `218B:0153` | **C** |
| 05h | Grundzustand: Fahrtwerte (`[17Ah]`, `[19Eh]`) = 0, dann interne Routine `0073h` | `218B:0002`, `01B1` | **C**; **V** Bedeutung |
| 06h | Karte suchen: BX = 0 → Ports 388h, 288h, 318h, 218h nacheinander, sonst BX = Port; ohne Karte Fehlerwert `DS:0042` = 2 | `218B:0002`, `01B1` | **C**, **P** (BX = 0) |
| 10h | Puffer BX (0…23) = DX:CX (Offset:Segment) | `218B:0002`, 24 × je 0C04h Bytes aus einem Block von 73 824 Bytes | **P** |
| 11h | → BX = 1, CX = 0 (Version) | – | **P** |
| 12h | → BX = Zustand (`[50h]`; 0 = steht) | `218B:013A` (BL ≠ 0 = läuft) | **P** (0 ohne Stück) |
| 15h | → BX = 0C04h (Größe eines Puffers) | – | **P** |
| 18h | Wiederholen an (BX = 1) / aus (0): am Ende der Reihenfolge von vorn statt Stopp | `218B:0094` (Merker Bit 1) | **C** (`FXDRIVER.md` §4) |
| 19h | Ausblenden: Dämpfung `[19Eh]` = 1, Richtung 0; je Takt + Schrittweite, ab 80h Stopp | `218B:016F` (kein Aufrufer gefunden) | **C** (`FXDRIVER.md` §4) |
| 1Ah | Einblenden: Dämpfung 7Fh, Richtung 1; je Takt − Schrittweite bis 0 | `218B:0094` | **C** (`FXDRIVER.md` §4) |
| 1Bh | Schrittweite der Fahrt = BX (3 langsam, 7Fh sofort) | `218B:0094`, `016F`, `01A4` | **C** (`FXDRIVER.md` §4) |
| 02h, 04h, 07h–0Fh, 13h, 14h, 16h, 17h, 1Ch | Kanal-, Instrument- und Registerzugriffe, Freigabe | – (nicht genutzt) | nicht untersucht |

**Takt des Treibers:** Bei der Installation setzt er nur `int 64h` (und Laufzeitvektoren 0/4/5/6, **P**), `int 8` erst auf einen Aufruf aus `T.EXE` hin, also nach dessen Handlern. Der DOS-Filter `27C6:058B` leitet das
Setzen in das Weitergabeziel `27C6:[CS:0412]` um (Befund `docs/routines/27C6_0043_eingabe_zeitgeber.md`): nach dem Hochlauf zeigt
es in den Treiber (`1292:1262`), Vektor 8 bleibt `27C6:03E4`, PIT-Teiler `4000h` (**P**, Lauf mit `runFxDriver`). Die Musik läuft
damit auf jedem vierten Tick: 72,82 Hz / 4 ≈ 18,2 Hz. **Einheit in `OplWrite.Tick`** (R9M-1): Zeitgeberticks (72,82 Hz) für Effekte
und Musik; der Musiktakt kommt vom Aufrufer (Abstand 4, Phase 0…3 aus dem Zeitgeberzähler von `T.EXE`, gemessen: `FXDRIVER.md` §6).

## 3. `218B` – Musik

- `0002` Start (aus `1777`): nur bei `0910` = 1 und gesetztem `int 64h`. Fn 06h (BX = 0), Fn 05h, `farmalloc(73 824)`, 24 × Fn 10h,
  `10A3` = 1. Rückgabe 1 bei Erfolg (**P**).
- `0094(i, Merker)`: nur bei `10A7` und `10A3`. Erst `0153`; ist `i` ≠ `10A9`: `186C:0A6C(Name i, DS:10A0+i)` (öffnet und schließt die
  Datei, **P**), Fn 00h mit dem Namen, `10A9` = i. Dann Fn 18h (Bit 1), Fn 1Bh (Bit 0 → 3, sonst 7Fh), Fn 1Ah, Fn 01h; `10A5` = 1.
  Aufrufe: Vorspann `0DFD:02FE` (beim Hochlauf Stück 0 mit Merker 0, **P**), Menü `1777:015C` (1, Merker 2), Ende `20B3:0060` (2, Merker 3).
- `013A` Zustand (Fn 12h, ohne Treiber 0), `0153` Stopp (Fn 03h bei laufender Musik, `10A5` = 0), `01A4(x)` Fn 1Bh.
- `016F` (ausblenden), `0195` (warten bis Ende), `01B1` (Fn 06h/05h): kein Fernaufruf im Programm gefunden.

## 4. `21A7` – Effekte

- `000D` Tick-Rückruf wählen (`27C6:041B`): `0910` = 1 → `0000:06FE` (Effektmaschine zurücksetzen: Tabelle `CS:15B2` → `CS:0415`,
  Kopf/Ende `CS:0417/0419` = 0) und Rückruf `0000:0732`; sonst `2850:0061` (**P**). Aufruf beim Start (`1777`) und aus `0054`.
- `0043` (`1777`): bei `0910` = 1 `0000:0724` (Effekte anhalten, **V**).
- `0054(a, b)`, 144 Aufrufstellen, `b` = Effektnummer (beobachtet 1…52h), **`a` wird nicht gelesen**: läuft Musik (`10A5`), erst
  `218B:0153` und `000D` – der Rückruf zeigt danach auf die Effekte. Ist der Ton an (`10A7`): `0910` = 1 → `0000:0750(b)`,
  sonst `2850:00CC(b)` (**P**).
- **Tastenklick** `0054(1, 16h)` der Schreibmaschine `0A69:01AD`: in allen Phasen ein Tonereignis des Kerns, seit #262 auch in der
  Meldung der zweiten Feldrunde und in den Stationen; `10A5` bucht damit überall der Kern (`KeyClickDifferentialTests`).
- **P3 #39 R2:** Der Ruf nach `2850:00CC` steht bei `21A7:0085`; da `21A7` nur 80h Bytes lang ist, liegt die Stelle in der
  Segmentkarte schon in `21AF` (`21AF:0005`). `2850` wird also auf zwei Wegen erreicht: als Tick-Rückruf (`000D`) und direkt
  (`0054`). BESTAND §1.2 nennt nur den ersten; Nachtrag dort durch die Leitstelle (nicht in den Dateigrenzen dieser Spur).
- **Auftragsring `0000:0750`:** schreibt `b` als **Wort** nach `CS:041B + Kopf`, Kopf = (Kopf + 1) & 0Fh, ohne Prüfung auf vollen
  Ring. Der Kopf zählt Bytes, die Maschine liest nur das niedrige Byte (`0000:0770`). Folge: das hohe Byte (bei allen Aufrufern 0)
  überschreibt den nächsten Eintrag, Eintrag 15 schreibt in `CS:042B` hinter dem Ring; der 17. offene Auftrag überschreibt den
  ersten (**P**). Für den Port: Nummern als Bytes, Ring mit 16 Plätzen, Überlauf wie im Original.
- **Tick `0000:0732`** (72,82 Hz): `0770` (Auftrag holen, Klangfolge aus der Tabelle starten), `0866`, `121C` (Stimmen
  fortschreiben, OPL-Register) – Inhalt nicht untersucht.

### 4.1 Nachtrag R9, Spur `effekte`

- **Teil 1 portiert** (`src/Traders.Core/Sound/SoundControl.cs`, Befund `docs/routines/218B_21A7_ton.md`): `218B` und `21A7` geben
  `SoundCommand`s aus; `0153` lässt `10A5` stehen, wenn Fn 12h 0 meldet; `0002` übergibt den ersten Puffer mit dem unnormalisierten
  Zeiger der Zuteilung, die übrigen normalisiert (Huge-Zeiger `0000:5079`).
- **Teil 2 portiert** (`src/Traders.Audio/Effects/EffectMachine*.cs`, Befund `docs/routines/0000_0750_effekte.md`): Die
  Effektmaschine arbeitet nur auf ihrem Codesegment (`DS` = `CS` = Segment `0000`); der Port überträgt sie Befehl für Befehl auf
  einer Kopie des 64-KiB-Fensters aus `T.EXE` (Tabellen zur Laufzeit). Belegt: Ring mit Byteversatz und ohne Überlaufschutz (16
  offene Aufträge = leer, #76 R3H-2), eigener Zufall `03F8` nur in `0812` zurückgesetzt, Stapelrutsch in `148A` beendet die
  Stimmenschleife des Ticks, doppelte BDh-Schreibung in `0E8A`. Im Spiel tickt die Maschine ab dem ersten `21A7:000D`
  (Spielstart, oder der erste Effekt nach laufender Musik, den `0054` mit `0153` → `000D` einleitet – auch im Hauptmenü aus
  `192D:0360`). `0054` stoppt laufende Musik vor dem Effekt; `0094` startet Musik, ohne Effekte zu stoppen (`1777:014D`/`015C`:
  Effekt 1 und Musikstück 1 gleichzeitig) – der Host legt beide Schreibströme auf einen OPL2 (R9E-1, #253).

## 5. Für den Port (R10)

- Zwei Takte aus `Traders.App/Timing`: Effekte je Tick (72,82 Hz), Musik je vierten Tick (18,2 Hz; `FxMusicDriver.Tick(timerTick)` bekommt die Tick-Nummer samt Phase vom Host). Der Kern löst nur Ereignisse
  aus (Effekt `b`, Stück `i` mit Merkern); Ausgabe und FM-Synthese gehören in `Traders.Audio`.
- Geklärt (R9, Spur `musik`): Stückformat, Ereignisse in den 24 Puffern, Tempo, Wiederholen und Lautstärkefahrt sowie die
  AdLib-Schicht des Treibers – `docs/analyse/FXDRIVER.md` (Offsets im entpackten Abbild, Marker `[ORIGINAL-FX]`).
- Vor der Portierung zu klären: die Effektmaschine `0000:0750…131F` samt Tabelle `CS:15B2`. Referenz für den Vergleich: OPL-Spur des RefEmu (`AdLibStub`, Lauf mit
  `runFxDriver`).
- Offen: Tonart mit Treiber, aber ohne AdLib-Karte (Fn 06h findet nichts) – `10A3` wird trotzdem 1 (**C**: `0002` prüft das
  Ergebnis von Fn 06h nicht).

## 6. Diagnose R12 (Spur `ton`, Teil 1; #285, #286, #287)

Stand 03.12.2026. Messung relativ zum Marker = erster hörbarer Ton des Vorspanns (erster Key-on von Stück 0); Menü-Stück 1
erklingt in keinem der Läufe (s. u.), daher nicht der Key-on von Stück 1 als Marker (R12P-5). Beleg ist ausführbar:

```bash
TON_PROBE_OUT=<ordner> TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter ToneProbeRuns   # ≈ 25 s
python3 tools/ton_messung.py vergleich <referenz>/audio/dosbox-0.74-3/2026-11-28-programmstart-opl2.wav <ordner>/port.wav --dauer 100
```

`ToneProbeRuns` (nur mit `TON_PROBE_OUT`, nicht in der CI) schreibt `refemu.wav` (RefEmu mit FXDRIVER, Start bis 110 s nach dem
Menü), `port.wav` (Kern, Effektmaschine und Treiber, Schreibungen am Tick gerendert), `host.wav` (das Programm wie im Fenster in
ein simuliertes Gerät, seit #475 über den Audiothread), `port-gestaffelt.wav` (dieselben Schreibungen, innerhalb eines Ticks je
42 PIT-Takte ≈ 35 µs auseinander wie im RefEmu), je `-events.txt` (Treiberaufrufe, Effekte, Menü) und `-opl.txt` sowie
`port-retrigger.txt`. Ergebnis gegen die DOSBox-Aufnahme (100 s ab Marker; DOSBox-Marker 4,37 s):

| Lauf | Blöcke / längste Pause | Raster 0,22 s · Schlag 0,44 s | < 100 Hz / 100–300 Hz (rel. 300–1000 Hz) | Hüllkurve zu DOSBox |
|---|---|---|---|---|
| DOSBox | 1 / – | 0,81 · 0,70 | −0,2 / +3,8 dB | – |
| RefEmu | 1 / – | 0,80 · 0,70 | −0,1 / +3,8 dB | 0,99 bei 0,00 s |
| Port | 6 / 6,75 s | 0,21 · 0,00 | −13,8 / −4,9 dB | 0,44 |
| Host (offline) | 6 / 6,75 s | 0,20 · 0,00 | −13,8 / −4,8 dB | 0,44 |
| Port gestaffelt | 1 / – | 0,80 · 0,71 | −0,1 / +3,9 dB | 0,98 bei 0,00 s |

**Befunde (belegt):**

- **RefEmu als Orakel gültig:** Sein Render deckt sich mit DOSBox (Hüllkurve 0,99, Bänder ±0,2 dB, gleiches Raster); Zeitgeber
  und `int 08`-Rate brauchen keine Korrektur.
- **Befehle und Schreibfolge gleich:** Port und RefEmu geben dieselben Treiberaufrufe (`218B:0094(0, 0)`: Fn 06, 05, 00
  `TRADINTR.CMF`, 18, 1B 7Fh, 1A, 01; danach in 110 s nichts) und dieselbe OPL-Registerfolge (Folge nach der Kartenprüfung gleich;
  `-opl.txt`). Ein zweites Stück wird nicht geladen: Der Vorspann (Merker 0) läuft länger als 2 min, `1777:013B` startet Stück 1
  erst, wenn `218B:013A` 0 meldet, und das Hauptmenü `192D:0007` fragt das nicht ab.
- **Ursache HV-1, HV-2, HV-3 – eine Schicht: Zeitpunkt der Schreibungen innerhalb eines Ticks.** Port und Host legen alle
  Schreibungen eines Timerticks auf dieselbe Samplestelle (`OplRenderer` und die Ausgabe des Hosts → `OplStream.Write` ohne Chiptakt
  dazwischen). Die Synthese (ymfm-Modell, `Opl2Operator`) übernimmt Key-on je Chipsample; ein Aus und wieder An ohne Sample
  dazwischen ist keine Flanke, der Ton wird nicht neu angeschlagen. Im Original liegen zwischen zwei Schreibungen die Wartezeiten
  des Treibers (RefEmu ≈ 35 µs, länger als ein Chipsample von 20,1 µs). Gezählt im Port (110 s): Bass- und Snaredrum je 488
  Neuanschläge innerhalb eines Ticks, davon 487 verloren; Melodiekanäle 0–5: 85, 26, 91, 150, 520, 587 verloren. Folge: Schlag
  und Tiefbereich fehlen (HV-2), Stimmen bleiben stumm, bis ein Anschlag über die Tickgrenze fällt – Lücken und Blöcke (HV-3), die
  wie „mehrere Stücke“ und „kurzer Ton, dann Stille“ klingen (HV-1). Gegenprobe: dieselbe Folge gestaffelt erfüllt alle Grenzen.
- **Übersprungene Code-Abfrage (R4 F1 = B): keine Ursache.** Sie verschiebt nur den Menüeintritt gegen die Musik: RefEmu
  Vorspann-Start (Fn 01) 1,78 s, Code-Abfrage `21FD:0687` 11,76 s, Eingabe „1“ ×4 bei 14,08/14,48/14,88/15,28 s, Hauptmenü
  15,40 s; Port Vorspann-Start Tick 1 (0,01 s), Hauptmenü 0,37 s. Die Musik selbst ist ab dem Marker gleich.
- **Host-Takt/Puffer:** offline ohne eigenen Anteil (Host = Port; 1 Verankerung, 0 Korrekturen, 0 Leerlauf; mit
  `TON_PROBE_JITTER=1`, Updates 0–33 ms, ebenso). Echtzeit: `TRADERS_TON_LOG=1` schreibt alle 10 s Leerlauf des Geräts
  und längstes Update (`SoundLog`, heutiges Format: AUDIOTHREAD.md §8.5); in der Arbeitsumgebung ohne Tongerät **nicht
  ausgeführt** – Probe beim Nutzer bzw. auf einem Rechner mit Tongerät.

**Fix (Teil 2):** `OplStream` gibt Schreibungen **eine je Chipsample** an den Chip (Warteschlange; YM3812-Handbuch: nach einer
Datenschreibung 84 Takte = 23 µs warten, länger als ein Sample von 72 Takten), damit wirkt es für `OplRenderer` und den Host
gleich. `[APPROX]`: 20,1 µs je Schreibung statt der echten Wartezeiten des Treibers (RefEmu ≈ 35 µs); ein Tick hat
meist < 50 Schreibungen (< 1 ms), der Start 1497 (30 ms). `Opl2` bleibt bitgleich zu ymfm (`OplReferenceTests`). Rote Tests vorher:
`OplStreamTests.Back_to_back_key_off_and_on_retrigger_the_note`, `…Renderer_retriggers_a_note_keyed_off_and_on_in_the_same_tick`,
`AudioThreadSoundTests.Key_off_and_on_in_one_tick_retrigger_the_note` (bis #475 an der Ausgabe davor), `OplTraceTests.Intro_of_the_port_sounds_like_the_originals_for_ten_seconds`
(Port-Vorspann gegen RefEmu-Render, 10 s: vorher „port silent from 0.5 s“).

**Abnahme-Messung (Teil 3, nach dem Fix, gleicher Aufruf wie oben, 100 s ab Marker):**

| Lauf gegen DOSBox | Hüllkurve | Einsatz (ausgerichtet) | längste Pause | < 100 Hz | Raster 0,22 s · 0,44 s |
|---|---|---|---|---|---|
| Port | 0,98 bei 0,00 s | +0,00 s | – | −0,1 dB (Δ +0,2 dB) | 0,80 · 0,71 |
| Host (offline, simuliertes Gerät) | 0,98 bei 0,00 s | +0,00 s | – | −0,1 dB (Δ +0,2 dB) | 0,82 · 0,72 |

Grenzen (Plan Spur 0 Teil 3) alle erfüllt. Einsatz nach dem Start des Vorspanns (Fn 01): Port +0,10 s, RefEmu +0,10 s. Die
Echtzeit-Logprobe und das Hörurteil (F3 = B, v0.9-Test) stehen aus.

## 7. Host-Ausgabe über SDL2 statt OpenAL (Fixlauf `fix/ton-sdl2`, #379)

Stand 04.12.2026. Nutzerentscheidung 03.12.2026: OpenAL Soft (LGPL, `MonoGame.Library.OpenAL`) fällt aus dem Paket; der Host
gibt die Samples direkt an SDL2 (zlib), das MonoGame DesktopGL ohnehin für Fenster und Eingabe mitbringt und lädt.

**Beleg vorher (Teil 1, Linux, Xvfb, ohne Tongerät):** `LD_DEBUG=files` über einen Lauf des Hosts.

| Lauf | OpenAL geladen | Ergebnis |
|---|---|---|
| ohne Originaldaten (Farbbalken, kein Ton), 200 Bilder, `libopenal.so` vorhanden | nein (kein Ladeversuch) | Exit 0 |
| mit Originaldaten, alter Host (MonoGame `DynamicSoundEffectInstance`), 1500 Bilder | ja, erst beim Öffnen des Geräts | Exit 0, „kein Tongerät (NoAudioHardwareException)“ |
| dito, alle `*openal*` aus der Ausgabe entfernt und System-`libopenal.so.1` verborgen | nur Ladeversuche, scheitern | Exit 0, stumm weiter |
| mit Originaldaten, neuer Host (SDL2), ohne jede OpenAL-Datei, 8000 Bilder (≈ 114 s), `SDL_AUDIODRIVER=disk` | nein (kein Ladeversuch) | Exit 0, „Ton: SDL2 (disk), 44100 Hz mono“, Ton in der Datei |

MonoGame lädt OpenAL also nur bei Nutzung seiner Tonklassen; Start und Spiel laufen ohne die Datei. Windows: Handprobe des
Nutzers im v0.9-Test.

**Umsetzung:** `SdlPcmOutput` (`src/Traders.App/Audio/`): `SDL_InitSubSystem(AUDIO)`, `SDL_OpenAudioDevice` mit S16 little-endian
(`0x8010`), mono, Rate wie bisher (44,1 kHz), Gerätepuffer 512 Samples, ohne erlaubte Abweichung (SDL wandelt bei Bedarf selbst –
gleiches Format auf allen Plattformen); `SDL_QueueAudio` je Puffer, `SDL_GetQueuedAudioSize` für die wartenden Puffer. SDL2 wird
dort gesucht, wo MonoGame es ausliefert (deps.json, Programmordner, `runtimes/<rid>/native`, System). Die Pufferung
(damals 3 × 1/60 s) blieb unverändert. `MonoGame.Library.OpenAL` steht in `Traders.App.csproj` mit
`ExcludeAssets="all"` (gleiche Version wie MonoGames Abhängigkeit); `tools/paket-pruefen.sh` meldet OpenAL im Paket rot (Dateiname,
Kennung `ALSOFT_DRIVERS` im ungepackten Bündel, Dateiname `libopenal.so`/`openal32.dll`/`soft_oal.dll` im Bündel-Manifest). Die
ausgelieferte Einzeldatei ist komprimiert (`EnableCompressionInSingleFile`): Die eingebetteten Bibliotheken sind dann gepackt, die
Kennung `ALSOFT_DRIVERS` ist nicht sichtbar, nur die Dateinamen im Manifest bleiben im Klartext (R12-Review B-1).

**Tests** (`tests/Traders.Tests/App/HostSoundSdlTests.cs`, SDL-Treiber „disk“ schreibt das Gerät in Echtzeit in eine Datei):
Samples kommen bitgleich, in Reihenfolge, mono S16LE mit der angeforderten Rate (`Frequency` = `obtained.freq`) an; OPL-Schreibungen kommen über SDL2 als Ton heraus (seit #475 über
den Audiothread); ohne Gerät wird keines geöffnet und das gemeldet. Vorher rot (Typ/Parameter fehlten); Rückmutationen Bytefolge vertauscht und Stereo → rot.

**Abnahme (Teil 4, wie §6):** `ToneProbeRuns`, 100 s ab Marker gegen DOSBox – Port und Host (offline, simuliertes Gerät) erfüllen
weiter alle vier Grenzen (Hüllkurve 0,98 bei 0,00 s, Einsatz +0,00 s, keine Pause, Tiefbereich Δ +0,2 dB, Raster 0,80 bzw. 0,82).
Das SDL-Gerät selbst gibt die Samples bitgleich weiter (Test oben), der Host-Pfad über SDL2 ist also gleich dem offline gemessenen.

**Echtzeit-Logprobe** (`TRADERS_TON_LOG=1`, Treiber „disk“, 100 s): Leerlauf 3, Korrekturen 0, längstes Update 44 ms, aber
71 Neuverankerungen. Ursache ist der Disk-Treiber, nicht der Host: er wartet je Gerätepuffer ganze Millisekunden (512 Samples →
11 ms statt 11,6 ms) und spielt gemessen mit 46,08 kHz statt 44,1 kHz (bei 441 Samples 43,66 kHz); das Gerät läuft dem Host-Takt
davon, jede Verspätung verankert neu. Die Aufnahme taugt deshalb nicht als Abnahme (Hüllkurve 0,31, Raster 0,65). Echte Geräte
laufen auf ihrem Quarz (Abweichung im ppm-Bereich); die Echtzeitprobe mit Tongerät bleibt beim Nutzer (v0.9-Test).

## 8. Versatz Bild → Effekt und die Ausgabe vor dem Audiothread (#447, #454, #458, #465, #471)

**Seit #475 erzeugt ein eigener Audiothread den Ton: [AUDIOTHREAD.md](AUDIOTHREAD.md)** (Regeln §4, Messwerte und Ton-Log §8, Windows-Nachmessung §9).
Hier stehen der Befund, die Windows-Messungen und was die frühere Regelung gelehrt hat. Deren Einzelheiten, Simulationstabellen und
Ton-Log-Format stehen in der Fassung `8c4913b` dieser Datei und in den Reviews `docs/reviews/2026-12-20-ton-latenz.md`, `2026-12-20-ton-stockung.md`,
`2026-12-21-ton-fenster.md`, `2026-12-22-ton-wasapi.md`, `2026-12-22-ton-extra.md`, `2026-12-22-ton-schub-stockung.md`.

### 8.1 Befund

Windows-Abschlussprüfung v0.9 (Daten `kaaasi/traders-referenz` `windows-abschluss/v0.9/`): Effekte im Port 60–120 ms später zum Bild als in
DOSBox 0.74-3. Gemessen wird an zwei Bezugsbildern (Hash von `tools/dosbox/bildfolge.py`): `20d9b6336fee` (Laden, Roboterladen W0) und
`2754c78be798` (Beginn Fat Mike W0).

| | DOSBox ZMBV (Modell) | DOSBox Bildschirm | Port Bildschirm, v0.9 vor #447 | Port Modell (Probe) |
|---|---:|---:|---:|---:|
| `20d9b` → nächster Effekt | −93 / −94 ms | −20 / −10 ms | +113 (`port-1`), +120 / +107 (`port-ohne-1/-2`) | −85 / −55 ms |
| `2754c` → erster Effekt | +97 ms | +175 ms | +295 (`port-1`), +260 / +245 (`port-ohne-1/-2`) | +87 / +93 ms |

- **DOSBox-Kette** (Bildschirm − ZMBV): **73–84 ms** (`prebuffer=25`, Blockgröße 1024, WASAPI, Anzeige). Daran misst sich die Ausgabe des Ports.
  Folgerung, nicht gemessen: Die Bildschirmwerte sind nicht geeicht, die wirkliche Kette ist eher länger (§8.2).
- **Der Effekt beim Laden liegt schon im Modell vor dem Bild** (Probe −85 ms, DOSBox-ZMBV −93 / −94 ms). Das ist Originalverhalten, kein
  Fehler im Zeitbezug des Ports.
- Das Modell des Ports liegt mit Rechenzeit innerhalb ±10 ms zu DOSBox, es hat keinen Anteil am Befund.
- **Ursache:** ein fester Vorlauf von 71–85 ms (drei Puffer zu 1/60 s und der Gerätepuffer), und jede Stockung des Hosts blieb bis 0,3 s dauerhaft darin
  stehen (Probe: bis 343 ms).

### 8.2 Windows-Messungen

Rechner OptiPlex 3080 (PC), Anzeige 120 Hz, je drei Läufe, wo nichts anderes steht. Ziel: Toneinsatz nicht später als DOSBox.

| Stand | Daten in `windows-abschluss/v0.9/` | Laden `20d9b` (DOSBox −20 / −10 ms) | Fat Mike `2754c` (DOSBox +175 ms) | Neuverankerungen je Lauf | Leerläufe |
|---|---|---:|---:|---|---|
| vor #447 | `README.md` | +113 | +295 | – | – |
| `c75b583` (#449) | `nachmessung/` | −79 / −13 / −33 | +75 / +155 / +160 | 194 / 210 (Lauf 2/3) | 8 / 10 (Lauf 2/3) |
| `cb67486` (#466) | `nachmessung-2/` | −27 / +26 / −3 | +110 / +165 / +145 | 11 / 16 / 14 | 2 / 2 / 2, alle in den ersten 0,3 s |
| #472 + #473 | `nachmessung-3/` | **−39 / −47 / −25** | **+160 / +150 / +170** | 12 / 25 / 13 | 2 / 2 / 2 beim Start, **3 / 4 / 2 im Spiel** |
| `8c4913b` (#476, Audiothread), PC 120 Hz | `nachmessung-4/pc/` | −85\* / −49 / −108\* | +110 / +155 / +95 | entfällt | **0 / 0 / 0** |
| wie oben, PC 60 Hz (zwei Läufe) | `nachmessung-4/pc/` | −81 / −72\* | +100 / +130 | entfällt | **0 / 0** |
| wie oben, NUC 59 Hz, **geeicht** | `nachmessung-4/nuc/` | −15 / −20 / ≈ −24\* | +165 / +185 / +165 | entfällt | **0** in allen Läufen |

\* Bezugsbild nicht aufgenommen, Zeitpunkt aus Nachbarbildern bestimmt.

- **Absolutwerte nicht geeicht (#451):** `tools/dosbox/aufnahme.py:89` setzt den Zeitanker des Videos erst, wenn ffmpeg das erste Bild verarbeitet. Der Ton erscheint dadurch je Lauf
  um einen anderen Betrag **zu früh**, auf dem NUC gemessen 189, 33 und 75 ms. Das betrifft alle PC-Zeilen dieser Tabelle (Nachmessungen 1 bis 4 und die Messung davor), die
  DOSBox-Werte und damit das Ziel sowie die daraus berechnete DOSBox-Kette (§8.1); die Größe ist dort unbekannt. Vergleiche zwischen Läufen sind nur grob.
- **Nachmessung 4:** Ziel erreicht, Hörtest auf beiden Rechnern ohne Befund. Fat Mike liegt auf dem NUC einmal 10 ms über dem Ziel, innerhalb der Unsicherheit (rund 17 ms).
  Einzelheiten, Ton-Log und Startzeit: AUDIOTHREAD.md §9.
- Nachmessung 3 war der **Vergleichsstand für den Audiothread**: Ziel erreicht, Hörtest ohne Befund, aber Leerläufe im Spiel bei Updates von 27–66 ms (einmal 145 ms
  durch einen Hänger des Grafiktreibers). Die längsten Updates im Spiel dauern sonst 42–46 ms.
- Lauf 1 auf `c75b583` ist eine andere Partie (Fat Mike 30 s später), sein Modellversatz ist nicht gemessen.
- **WASAPI holt in Schüben:** SDL2 meldet 256 Samples je Periode, nimmt aber alle 10 ms (441 Samples) meist zwei Perioden auf einmal, ab und zu eine, dazwischen
  nichts. Das gespielte Sample läuft der Host-Uhr so um bis zu ≈ 700 Samples voraus. Nachgebildet in `SimulatedSdlDevice` (`burst: 441`,
  Wecken bis 3 ms später).

### 8.3 Die frühere Regelung in Kürze

Der Spielthread füllte die Warteschlange einmal je Update, **nach** dessen Arbeit. Die Füllung musste also das längste Update überbrücken und stand voll im Verzug.
Fünf Fixläufe haben diese Abwägung verschoben, nicht aufgehoben:

| Fixlauf | Änderung | Rest |
|---|---|---|
| #447 (PR #449) | Füllung nach dem längsten Update der letzten 4 s, Schreibungen gegen das gespielte Sample statt gegen das gerenderte Ende | Rechner unter 20 Bildern/s liefen leer |
| #454, #458 | wiederkehrende Updates > 50 ms zählen mit | einzelne Stockungen > 50 ms bleiben Lücken |
| #465 (PR #466) | Schübe des Geräts gemessen und eingerechnet | Arbeit im Update zählte als Schub, Vorlauf bis 40 s erhöht |
| #471 (PR #472) | einzelne lange Updates ohne Reserve gedeckt | mehr Lücke beim Übergang in eine langsame Phase |
| #465 (PR #473) | Abstand der Füllungen statt Länge des Updates | Lücken ab ≈ 34 ms Arbeit bei 60 Hz, ≈ 43 ms bei 120 Hz |

Geblieben sind im Audiothread: Gerätepuffer 256 statt 512, Füllung in ganzen Perioden mit Reserve, der gemessene Schub mit 30 s Haltezeit und die Obergrenze
von 0,1 s dafür.

### 8.4 Probe Bild → Ton

`tests/Traders.Tests/Audio/SoundLatencyProbe.cs` (lokal, nicht in der CI): der Port wie im Fenster (`HostLoop`) mit der Folge `windows-abschluss.txt`, Audiothread und simuliertem Gerät
auf derselben Wanduhr. Je Key-on der Effektmaschine: Tick, Bildwechsel davor, Sample, Hörzeitpunkt; je Bildwechsel das Bild für den Hash.

```bash
TON_LATENZ_OUT=<ordner> TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter SoundLatencyProbeRuns  # ≈ 15 s
```

Tick → hörbar über 200 s, gleichmäßiges Gerät, Updates 1/60 s (kleinster / mittlerer / größter Wert):

| Lauf | vor #447 | mit #472 + #473 | Audiothread, Wecker bis 15 ms zu spät |
|---|---:|---:|---:|
| `port` (mit Rechenzeit) | 84,8 ms fest | 46,2 / 46,2 / 46,9 ms | 63,4 / 63,6 / 64,2 ms |
| `port-ohne` | 71,1 ms fest | 41,4 ms fest | 63,4 / 63,7 / 64,2 ms |
| `port-stau` (erstes Update 0,25 s, alle 20 s 77 ms) | 89 / 144 / 343 ms | 41,1 / 45,3 / 99,1 ms | 63,4 / 63,6 / 64,2 ms |

Die Bilder von `port` und `port-ohne` sind mit und ohne Audiothread bitgleich. Mit Schüben: AUDIOTHREAD.md §8.3.

## 9. Menümusik läuft unter den Klicks weiter (#502)

**Original** (RefEmu mit FXDRIVER, Test `OriginalMenuMusicTests`): Der Vorspann (Stück 0, ohne Wiederholen) spielt im unberührten Hauptmenü weiter. Schon der erste Klick beendet
ihn: `21A7:0054` sieht `DS:10A5` = 1, fragt den Treiber (Fn 12h) und hält ihn an (Fn 03h), dann kommt der Effekt. Danach ruft niemand den Takt des Treibers mehr auf, `10A5` bleibt 0,
und kein Menü startet ein Stück; Stück 1 kommt erst, wenn `main` nach einer Partie wieder bei `1777:013B` ist. **Warum:** Es gibt nur einen OPL2. Der Klick schreibt
Pegel (`40h`–`55h`) von Operatoren, auf denen die Musik spielt, und `BDh`, in dem ihre Schlagzeugstimmen liegen.

**Port** (bewusste Abweichung, Nutzer 25.12.2026; `Deviations/MenuMusic.cs`, `Audio/MenuMusicVoice.cs`; aus mit `--original-musik`): In Hauptmenü und Untermenüs läuft
die Musik weiter, bis die Wochenschleife beginnt (neue, geladene oder fortgesetzte Partie).

| Punkt | Festlegung | Grund |
|---|---|---|
| Zweiter OPL2 | Ein zweiter Musiktreiber mit eigenem OPL2 im Audiothread spielt jedes Menüstück ab dessen Start unhörbar mit und wird hörbar, sobald der Treiber des Originals schweigt. Treiber, Effektmaschine und OPL2 des Originals bekommen alles wie bisher | Auf einem Chip stören sich beide (oben). So bleiben Spielseite (`DS:10A5`, `DS:10D2`, Bildzeitachse) und alle OPL-Schreibungen des Originals bitgleich, auch im Menü |
| Übergang | 10 ms Blende | Die Töne des ersten Chips klingen in dieser Zeit aus; kein eigener Knack |
| Lautstärke | wie vorher, beide Chips addiert, begrenzt | Spitze Musik mit Klicks 26 451 von 32 767 (420 s Vorspann und Menüstück, vier Klicks je Sekunde; Review #507), nichts begrenzt |
| Ende des Vorspanns (211 s) | Es folgt das Menüstück `TRADMENU` mit Wiederholen | So startet `main` es bei schweigendem Treiber selbst (`1777:013B`–`015C`); Stille widerspräche dem Wunsch, den Vorspann wiederholt auch das Original nie |
| Ton aus (S in den Einstellungen) | Musik blendet aus und steht | „Aus“ heißt alles aus |
| Ton wieder an | Musik geht an derselben Stelle weiter; lief keine, weil der Ton schon beim Betreten des Menüs aus war, beginnt das Menüstück | wie eine Pause; im Menü mit Ton spielt immer Musik |
| Rückkehr nach Backspace oder Spielende | Das Original startet das Menüstück, der zweite Treiber übernimmt dessen angefangene Zeile (`DS:004A` des Treibers) und spielt gleichauf | sonst wäre der Übergang ein Versatz bis 0,16 s |
| F12 | Das Anhalten wirkt auf die fertigen Samples beider Chips | Musik und Klicks gehen an derselben Stelle weiter |

Die Spielseite meldet dem Audiothread nur drei Zustände (Spiel, Menü, Menü ohne Ton; `SoundInstruction.Menu`). Diese Nachricht zählt nicht zum Verzug der Anweisungen
(`AUDIOTHREAD.md` §4.4). Kosten: unter 1 % eines Prozessorkerns, nur im Menü.

**Belegt** (`MenuMusicTests`): Was im Menü zu den Klicks hinzukommt, ist Sample für Sample die Musik des unberührten Menüs, vom ersten Klick bis zum Partiebeginn durch alle Untermenüs;
danach sind die Samples die von `--original-musik`. `AudioThreadProbeRuns` (54 Zeilen) ist bytegleich zu `main`.
