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
Menü), `port.wav` (Kern, Effektmaschine und Treiber, Schreibungen am Tick gerendert), `host.wav` (dieselben Schreibungen über
`HostAudio`/`OplScheduler` in ein simuliertes Gerät), `port-gestaffelt.wav` (dieselben Schreibungen, innerhalb eines Ticks je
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
  Schreibungen eines Timerticks auf dieselbe Samplestelle (`OplRenderer`/`OplScheduler` → `OplStream.Write` ohne Chiptakt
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
  `TON_PROBE_JITTER=1`, Updates 0–33 ms, ebenso). Echtzeit: `TRADERS_TON_LOG=1` schreibt alle 10 s Leerlauf des Geräts,
  Neuverankerungen, Korrekturen, Wartende und längstes Update (`SoundLog`); in der Arbeitsumgebung ohne Tongerät **nicht
  ausgeführt** – Probe beim Nutzer bzw. auf einem Rechner mit Tongerät.

**Fix (Teil 2):** `OplStream` gibt Schreibungen **eine je Chipsample** an den Chip (Warteschlange; YM3812-Handbuch: nach einer
Datenschreibung 84 Takte = 23 µs warten, länger als ein Sample von 72 Takten), damit wirkt es für `OplRenderer` und den Host
(`OplScheduler`) gleich. `[APPROX]`: 20,1 µs je Schreibung statt der echten Wartezeiten des Treibers (RefEmu ≈ 35 µs); ein Tick hat
meist < 50 Schreibungen (< 1 ms), der Start 1497 (30 ms). `Opl2` bleibt bitgleich zu ymfm (`OplReferenceTests`). Rote Tests vorher:
`OplStreamTests.Back_to_back_key_off_and_on_retrigger_the_note`, `…Renderer_retriggers_a_note_keyed_off_and_on_in_the_same_tick`,
`OplHostAudioTests.Key_off_and_on_in_one_tick_retrigger_the_note`, `OplTraceTests.Intro_of_the_port_sounds_like_the_originals_for_ten_seconds`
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
| ohne Originaldaten (Farbbalken, kein `HostAudio`), 200 Bilder, `libopenal.so` vorhanden | nein (kein Ladeversuch) | Exit 0 |
| mit Originaldaten, alter Host (MonoGame `DynamicSoundEffectInstance`), 1500 Bilder | ja, erst in `HostAudio.Create` | Exit 0, „kein Tongerät (NoAudioHardwareException)“ |
| dito, alle `*openal*` aus der Ausgabe entfernt und System-`libopenal.so.1` verborgen | nur Ladeversuche, scheitern | Exit 0, stumm weiter |
| mit Originaldaten, neuer Host (SDL2), ohne jede OpenAL-Datei, 8000 Bilder (≈ 114 s), `SDL_AUDIODRIVER=disk` | nein (kein Ladeversuch) | Exit 0, „Ton: SDL2 (disk), 44100 Hz mono“, Ton in der Datei |

MonoGame lädt OpenAL also nur bei Nutzung seiner Tonklassen; Start und Spiel laufen ohne die Datei. Windows: Handprobe des
Nutzers im v0.9-Test.

**Umsetzung:** `SdlPcmOutput` (`src/Traders.App/Audio/`): `SDL_InitSubSystem(AUDIO)`, `SDL_OpenAudioDevice` mit S16 little-endian
(`0x8010`), mono, Rate wie bisher (44,1 kHz), Gerätepuffer 512 Samples, ohne erlaubte Abweichung (SDL wandelt bei Bedarf selbst –
gleiches Format auf allen Plattformen); `SDL_QueueAudio` je Puffer, `SDL_GetQueuedAudioSize` für die wartenden Puffer. SDL2 wird
dort gesucht, wo MonoGame es ausliefert (deps.json, Programmordner, `runtimes/<rid>/native`, System). `HostAudio`, `OplScheduler`
und die Pufferung (3 × 1/60 s) sind unverändert. `MonoGame.Library.OpenAL` steht in `Traders.App.csproj` mit
`ExcludeAssets="all"` (gleiche Version wie MonoGames Abhängigkeit); `tools/paket-pruefen.sh` meldet OpenAL im Paket rot (Dateiname,
Kennung `ALSOFT_DRIVERS` im ungepackten Bündel, Dateiname `libopenal.so`/`openal32.dll`/`soft_oal.dll` im Bündel-Manifest). Die
ausgelieferte Einzeldatei ist komprimiert (`EnableCompressionInSingleFile`): Die eingebetteten Bibliotheken sind dann gepackt, die
Kennung `ALSOFT_DRIVERS` ist nicht sichtbar, nur die Dateinamen im Manifest bleiben im Klartext (R12-Review B-1).

**Tests** (`tests/Traders.Tests/App/HostSoundSdlTests.cs`, SDL-Treiber „disk“ schreibt das Gerät in Echtzeit in eine Datei):
Samples kommen bitgleich, in Reihenfolge, mono S16LE mit der angeforderten Rate (`Frequency` = `obtained.freq`) an; `HostAudio.Create` gibt OPL-Schreibungen über SDL2 als Ton aus; ohne
Gerät stumm weiter. Vorher rot (Typ/Parameter fehlten); Rückmutationen Bytefolge vertauscht und Stereo → rot.

**Abnahme (Teil 4, wie §6):** `ToneProbeRuns`, 100 s ab Marker gegen DOSBox – Port und Host (offline, simuliertes Gerät) erfüllen
weiter alle vier Grenzen (Hüllkurve 0,98 bei 0,00 s, Einsatz +0,00 s, keine Pause, Tiefbereich Δ +0,2 dB, Raster 0,80 bzw. 0,82).
Das SDL-Gerät selbst gibt die Samples bitgleich weiter (Test oben), der Host-Pfad über SDL2 ist also gleich dem offline gemessenen.

**Echtzeit-Logprobe** (`TRADERS_TON_LOG=1`, Treiber „disk“, 100 s): Leerlauf 3, Korrekturen 0, längstes Update 44 ms, aber
71 Neuverankerungen. Ursache ist der Disk-Treiber, nicht der Host: er wartet je Gerätepuffer ganze Millisekunden (512 Samples →
11 ms statt 11,6 ms) und spielt gemessen mit 46,08 kHz statt 44,1 kHz (bei 441 Samples 43,66 kHz); das Gerät läuft dem Host-Takt
davon, jede Verspätung verankert neu. Die Aufnahme taugt deshalb nicht als Abnahme (Hüllkurve 0,31, Raster 0,65). Echte Geräte
laufen auf ihrem Quarz (Abweichung im ppm-Bereich); die Echtzeitprobe mit Tongerät bleibt beim Nutzer (v0.9-Test).

## 8. Versatz Bild → Effekt (Fixlauf `fix/ton-latenz`, #447)

**Seit #475 (Teil 3) benutzt das Programm den Audiothread, [AUDIOTHREAD.md](AUDIOTHREAD.md) §8.** Dieser Abschnitt beschreibt die Ausgabe davor
(`HostAudio`, `OplScheduler`, `TopUpTimer`) und deren Ton-Log; gekürzt wird er in Teil 4.

Stand 20.12.2026. Befund der Windows-Abschlussprüfung v0.9 (Daten `kaaasi/traders-referenz` `windows-abschluss/v0.9/`): Effekte
im Port 60–120 ms später zum Bild als in DOSBox 0.74-3.

**Kette im Port** (Bild → hörbarer Effekt): (1) Modell: Effektmaschine tickt mit den Zeitgeberticks, Key-on-Tick relativ zum
Bildwechsel (mit Rechenzeit tickt der Kern mit den Interrupts des Originals, `HostSound.Defer`/`RunDeferred`; die Ticks einer
Retrace-Arbeit können der Host-Uhr bis ≈ 65 ms voraus- oder ≈ 25 ms nachlaufen). (2) Host-Update: alle Ticks und Bilder seit dem
letzten Update, dann `HostAudio.Update`. (3) `OplScheduler`: Tick → Sample. (4) SDL-Warteschlange (`SDL_QueueAudio`). (5) SDLs
Audiothread nimmt je Periode `DeviceSamples` aus der Warteschlange in den Gerätepuffer. (6) Betriebssystem (WASAPI) und Anzeige.
(1)–(5) misst die Probe, (6) nur die Aufnahme beim Nutzer.

**Probe** `tests/Traders.Tests/Audio/SoundLatencyProbe.cs` (lokal, nicht in der CI): Port wie `HostGame` mit der Folge
`windows-abschluss.txt` (F6, F1, ENTER, ENTER bei 30–36 s; Woche 0 mit Roboterladen und Fat Mike), Updates 1/60 s, Ton über
`HostAudio` in ein simuliertes SDL-Gerät (`SimulatedSdlDevice`: Warteschlange, Periode, Unterlauf) auf derselben Wanduhr. Je
Key-on der Effektmaschine: Tick, Bildwechsel davor (Modell und Wanduhr), Zielsample, Füllstand, Hörzeitpunkt; je Bildwechsel das
Bild im Hash von `tools/dosbox/bildfolge.py` (blake2b, 6 Bit, ohne 4 px Rand), damit dieselben Bilder wie in den Aufnahmen
gefunden werden (`20d9b6336fee` Roboterladen W0, `2754c78be798` Beginn Fat Mike W0).

```bash
TON_LATENZ_OUT=<ordner> TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter SoundLatencyProbeRuns  # ≈ 15 s
```

Varianten: mit Rechenzeit (`port`), ohne (`port-ohne`), mit Stockungen (`port-stau`: erstes Update 0,25 s wie das erste Bild von
MonoGame nach dem Fensteraufbau, dann alle 20 s ein Update von 76 ms).

| Lauf (200 s) | Tick → hörbar vorher | nachher | Füllstand vor/nach Update vorher | nachher | Unterläufe |
|---|---:|---:|---|---|---|
| `port` | 84,8 ms (konstant) | 46,2 ms | 512–1693 / 1471–2205 | 512–768 / 1280 | 0 / 0 |
| `port-ohne` | 71,1 ms | 41,4 ms | wie oben | wie oben | 0 / 0 |
| `port-stau` | 89–343 ms, Median 144 (ab 60 s: 178) | 41–99 ms, Median 45 (ab 60 s: 46) | 0–1693 / 1471–2205 | 0–768 / 1280 | 36 / 82 Perioden in den Stockungen |

Bild → hörbar an den Bezugsbildern (Probe, ohne Anzeige und Betriebssystem): `20d9b` vorher +0 / +16 ms (mit/ohne Rechenzeit),
nachher −38 / −14 ms; `2754c` vorher +172 / +164 ms, nachher +134 / +134 ms.

**Ursache (belegt in der Probe):** (a) Fester Vorlauf: jede Schreibung 3 × 735 Samples nach dem *gerenderten* Ende einer
Warteschlange von 2–3 Puffern zu 735 Samples, dazu der Gerätepuffer von 512 – 71–85 ms Tick → hörbar. (b) Der Vorlauf wurde
gegen die gerenderte Position gemessen und erst ab 4 × Latenz + 0,1 s (≈ 300 ms) zurückgeholt: Jede Stockung des Hosts und jeder
Leerlauf des Geräts unter 0,3 s blieb **dauerhaft** im Vorlauf (`port-stau`: bis 343 ms, Median 178 ms nach 60 s). Das erste
Update nach dem Fensteraufbau ist eine solche Stockung. Die Echtzeit-Differenz (unten) passt dazu; ob dort (b) wirkte, zeigt erst
die Nachmessung.

**Vergleich mit den Aufnahmen** (Bildschirm `clips/*.mkv` + Loopback `*.flac`, Einsätze nach `ton_pruefen.py`, 5-ms-Blöcke; DOSBox
zusätzlich sein ZMBV-Video mit eigenem Ton = emulierte Gleichzeitigkeit):

| | DOSBox ZMBV (Modell) | DOSBox Bildschirm | Port Bildschirm | Port Modell (Probe) |
|---|---:|---:|---:|---:|
| `20d9b` → nächster Effekt | −93 / −94 ms | −20 / −10 ms | +113 (`port-1`), +120 / +107 (`port-ohne-1/-2`) | −85 / −55 ms |
| `2754c` → erster Effekt | +97 ms | +175 ms | +295 (`port-1`), +260 (`port-ohne-1`) | +87 / +93 ms |

- **DOSBox-Kette** (Bildschirm − ZMBV): 73–84 ms (`prebuffer=25`, Blockgröße 1024, WASAPI, Anzeige).
- **Port-Kette vorher** (Bildschirm − Modell): 162–208 ms. Davon in der Probe 71–85 ms (Host bis Gerätepuffer); Rest 90–125 ms =
  Betriebssystem und Anzeige (bei DOSBox in dessen 73–84 ms enthalten) und vermutlich Stockungen nach (b).
- Das Modell des Ports liegt mit Rechenzeit innerhalb ±10 ms zu DOSBox (ohne Rechenzeit `20d9b` 38 ms später); kein Anteil am Befund.

**Fix:** `HostAudio` füllt die Warteschlange je Update nur bis `Fill` = (⌊u/p⌋ + 1 + ⌈8 ms/p⌉ + Extra) · p (u: längstes Update der
letzten 4 s, höchstens 50 ms; p: Periode des Geräts, `SDL_AudioSpec.samples` wie geöffnet, angefordert jetzt 256 statt 512). Während
eines Updates nimmt SDL höchstens ⌊u/p⌋ + 1 Perioden, die Reserve deckt 8 ms längere Updates (Jitter von Takt und vsync, kurze
GC-Pause); nach einem Leerlauf bei normaler Updatelänge eine Periode mehr (`Extra`, höchstens 4, je 30 s ohne Leerlauf eine
weniger), Stockungen > 50 ms vergrößern nichts. `OplScheduler` setzt jede Schreibung auf „gespieltes Sample + Vorlauf + (Tick −
Host-Zeit)“: gespielt = gerendert − Warteschlange (`SDL_GetQueuedAudioSize`), Host-Zeit von `HostGame` (`SetHostTime`), Vorlauf =
`Fill` + eine Periode (deckt die Periodenauflösung der Warteschlange), Band zwei Perioden: darüber schrittweise zurück (wie bisher
um ein Viertel des Tickabstands), darunter Neuverankerung. 60 Hz, 44,1 kHz, Periode 256: `Fill` 1280 (29 ms), Vorlauf 1536,
Tick → hörbar 41–51 ms. Tonfolge, Zufall und Bildzeitachse unberührt (nur `src/Traders.App/Audio/`, `HostGame` reicht Updatelänge
und Host-Zeit durch).

**Tests** (`HostAudioLatencyTests`, ohne Originaldaten): Füllstand je Updatelänge und Periode; 60 Hz ±2 ms 60 s: kein Unterlauf,
Füllstand im Band, Tick → hörbar konstant, keine Korrektur; Stockungen (0,25 s am Start, alle 20 s 60 ms): nach 1 s wieder im
Band, kein `Extra`; langsamer Host (Updates 30–45 ms): Unterlauf höchstens im ersten Fenster, danach keiner; Leerlauf → `Extra`
und Rücknahme nach 30 s; Ticks der Host-Uhr voraus (Rechenzeit) ohne Neuverankerung, Gegenprobe ohne Host-Zeit mit.

**Erwartung Echtzeit (nicht belegt):** Die Probe spart 30–39 ms fest. Kam der Rest von 90–125 ms vor allem aus Stockungen (b),
fällt er weg bis auf den Anteil von Betriebssystem und Anzeige, und die Port-Kette läge bei etwa 70–100 ms, in der Größe der
DOSBox-Kette (73–84 ms). Ist er ganz Betriebssystem/Anzeige (SDL2-WASAPI, Umrechnung 44,1 → 48 kHz, OpenGL-vsync), bleiben
123–178 ms, und es braucht einen weiteren Schritt (z. B. SDL-Rückruf statt Warteschlange). Entscheiden kann nur die Nachmessung
unter Windows (Kurzaufruf in der Übergabe von PR #449). `TRADERS_TON_LOG=1` schreibt jetzt zusätzlich Füllstand vor dem Update,
Vorlauf und `Extra`; damit zeigt die Nachmessung auch, ob Leerlauf oder Stockungen auftreten.

**Lange Updates (Fixlauf `fix/ton-stockung`, #454 F1).** Bis #449 galt jedes Update > 50 ms als Stockung; aktualisiert ein
langsamer Rechner (NUC6CAY, Celeron J3455) dauerhaft unter 20 Bildern/s, blieb `Fill` bei 1280 und das Gerät lief öfter leer als
vor #447. Jetzt zählen Updates > 50 ms mit ins 4-s-Fenster: Bis zu zwei davon sind Stockungen (`StallsPerWindow`, vergrößern
nichts, Normalfall wie #449), ab drei sind sie der Takt des Hosts – `Longest` ist dann das längste von ihnen ohne die zwei
längsten (höchstens 0,25 s = `HostGame.MaxStep`), `Fill` folgt nach `FillFor`. Ein Leerlauf innerhalb des Takts erhöht `Extra`
wie bei 60 Hz, ein Update über dem Takt ist eine Stockung. Sinkt die Updatelänge wieder, fällt der Takt nach 4 s aus dem Fenster.
Simulation (`HostAudioLongUpdateTests`, `SimulatedSdlDevice`, 30 s feste Updatelänge; vorher = `9db919f`, Modell `BaseUnderruns`,
das die Werte des Reviews 2026-12-20 exakt ergibt):

| Update | vorher (3 × 735, Periode 512): Unterläufe | #449 (Periode 256) | jetzt, Periode 256: Unterläufe / `Fill` / Tick → hörbar | jetzt, Periode 512 |
|---|---:|---:|---|---:|
| 16,7 ms | 0 | 0 | 0 / 1280 / 42 ms | 0 |
| 40 ms | 252 | 0 | 0 / 2304 / 65 ms | 0 |
| 45 ms | 292 | 0 | 0 / 2560 / 73 ms | 0 |
| 55 ms | 545 | 2439 | 9 (nur in der ersten Sekunde) / 3072 / 75–84 ms | 4 |
| 70 ms | 868 | 3021 | 14 (ebenso) / 3840 / 101 ms | 6 |
| 100 ms | 1379 | 3655 | 24 (ebenso) / 5120 / 128 ms | 11 |
| 50–80 ms ungleich, 60 s | 1538 | 5686 | 8 (ebenso) / 4096 / 108 ms | – |

Seltene Spitzen (60 Hz, alle 5 s 40 ms, 120 s): 2 Unterläufe, wie #449. Ein Wechsel auf Periode 512 bei langen Updates ist nicht
nötig: `Fill` folgt der Periode, die längere Periode spart nur die Leerläufe der ersten Updates und kostet 10–26 ms Latenz.
Probe `SoundLatencyProbeRuns` (`port`, `port-ohne`, `port-stau`): alle Ausgabedateien bitgleich zu `c75b583` (Bilder, Key-ons,
Latenzen) – die Probe ruft `Update()` mit 1/60 s, die Stockungen erreichen `HostAudio` dort nicht; der Normalfall ist unverändert.

**Wiederkehrende Stockungen (Fixlauf `fix/ton-fenster`, #458; Review `2026-12-20-ton-stockung.md` F1–F3).** Mit zwei erlaubten
Stockungen je 4 s ließen 50–150-ms-Stockungen alle 1,4–4,5 s bei 60 Hz das Gerät 1,1- bis 2,9-mal so lange leer laufen wie vor
#447 (F1); bei 1,4–1,7 s lagen abwechselnd zwei und drei im Fenster, `Fill` pendelte zwischen 29 und 75 ms (F2). Jetzt zählen
Updates > 50 ms über ein eigenes Fenster von 10 s (`StallWindow`): eines davon ist eine Stockung (`StallsPerWindow` = 1), ab dem
zweiten wiederholen sie sich – `Longest` ist das zweitlängste von ihnen, falls länger als das längste reguläre Update der letzten
4 s (`Window`, unverändert). Dieser Wert bleibt, solange noch ein langes Update im 10-s-Fenster liegt (Hysterese: Stockungen bis
10 s Abstand halten `Fill`, ohne zu pendeln), und fällt erst 10 s nach dem letzten weg. Ein Fenster nur aus Stockungen (Pause
> 4 s in einem Update) behält `Longest` (F3). Preis: Wer zweimal in 10 s hängt, spielt danach bis zu 10 s mit dem Vorlauf der
Stockung (60 ms: `Fill` 3328, Tick → hörbar 86–91 ms statt 41 ms; vor #447 58–80 ms); nach einer langsamen Phase (Laden) bleibt
der größere Vorlauf 10 s statt 4 s. Ein langsamer Host läuft nur im ersten Update leer statt in den ersten zwei.

Simulation (`HostAudioStallPatternTests`, 60 Hz + eine Spitze je Intervall, 120 s; Lücke = vom Gerät mit Stille aufgefüllte
Zeit; `90f6bf1` mit derselben Messung, vorher = Modell `9db919f`, Periode 512):

| Spitze / Intervall | jetzt: Unterläufe (Lücke) | `90f6bf1` | vorher |
|---|---|---|---|
| 60 ms / 1,2 s | 10 (58 ms) | 16 (93 ms) | 121 (1,10 s) |
| 60 ms / 1,5 s | 10 (58 ms) | 417 (2,42 s) | 108 (1,08 s) |
| 60 ms / 2 s | 10 (58 ms) | 295 (1,71 s) | 59 (0,59 s) |
| 55 ms / 3 s | 9 (52 ms) | 176 (1,02 s) | 41 (0,40 s) |
| 100 ms / 2 s | 24 (139 ms) | 710 (4,12 s) | 280 (3,09 s) |
| 150 ms / 1,4 s bzw. 4,5 s | 42 (244 ms) | 1625 (9,43 s) bzw. 542 (3,15 s) | 773 (8,90 s) bzw. 258 (2,96 s) |
| 40 ms / 5 s (seltene Spitze) | 2 (12 ms) | 2 (12 ms) | 8 (29 ms) |

F2, 60 ms / 1,5 s: 1 `Fill`-Wechsel (`90f6bf1` 151), 4 Neuverankerungen (230; `c75b583` 131), 8 Korrekturen (1773; 490), Tick →
hörbar ab 5 s 91 ms fest (41–93; `c75b583` 41–81). Weitere Muster (30 s; jetzt / `90f6bf1` / vorher, Lücke): Wechsel 60 Hz ↔
70 ms alle 10 s 81 / 122 / 2859 ms; Laden alle 10 s (0,25 s + 1,7 s à 100 ms) 337 / 865 / 3104 ms; 20/70 ms abwechselnd 76 / 110 /
9347 ms; 70 ± 10 ms 35 / 87 / 8565 ms; Takt 300 ms 1,28 / 1,54 / 24,7 s; Takt 70 ms, Gerät 1 % schneller 41 / 81 / 8856 ms; Pause
10 s 9,97 / 9,97 / 9,95 s (vorher hielt die Warteschlange bis 3 × 735 Samples und eine 512er-Periode, jetzt 1280). Feste
Updatelängen (30 s, Periode 256 / 512): 55 ms 4 / 2 Unterläufe, 70 ms 7 / 3, 100 ms 12 / 6, 50–80 ms ungleich 4 – alle in der
ersten Sekunde. Probe `SoundLatencyProbeRuns`: alle neun Ausgabedateien bitgleich zu `90f6bf1` (`cmp`). Echtzeit nicht gemessen.

**WASAPI: Abruf in Schüben (Fixlauf `fix/ton-wasapi`, #465).** Die Windows-Nachmessung vom 21.12. (#447, Daten
`kaaasi/traders-referenz` `windows-abschluss/v0.9/nachmessung/`, auf `c75b583`) zeigte 194 Neuverankerungen in 530 s (Probe: 4 in
200 s), 3 Leerläufe ohne Stockung (Updates 9–15 ms), `Extra` bis +4 und beim Laden einen Vorlauf von 2048–2560 statt 1280 Samples.
Nur ein Teil von `Extra` kam aus Schüben: +1 → +3 (40 s) und +3 → +4 (70 s) fielen in Fenster mit einem einzelnen Update von 30,1
bzw. 35,7 ms (Fixlauf `fix/ton-extra`, unten); +1 bei 240 s kam bei höchstens 14,8 ms, also aus einem Schub.
Ursache: SDL2 über WASAPI meldet 256 Samples je Periode, holt aber je WASAPI-Periode (10 ms = 441 Samples) ganze Perioden auf
einmal – meist zwei, ab und zu eine, dazwischen nichts. Das gespielte Sample (gerendert − Warteschlange) läuft der Host-Uhr damit um
bis zu einen Schub und eine WASAPI-Periode (≈ 700 Samples) voraus, nicht nur um eine Periode. Das Band von zwei Perioden war
schmaler: Verankerte eine Schreibung kurz vor einem Schub, lag die nächste nach dem Schub in der gerenderten Vergangenheit
(Neuverankerung „Stockung“), umgekehrt über dem Band mit nichts wartend (Neuverankerung „über dem Band“) – der Vorlauf pendelte
mit den Schüben. Die Füllung für ⌊u/p⌋ + 1 Perioden deckte einen Schub bei 120 Hz (Menüs, `Fill` 1024) nicht; jeder solche Leerlauf
hob `Extra`.

**Simulation:** `SimulatedSdlDevice(rate, 256, burst: 441, jitter)` weckt den Audiothread alle 10 ms (bis `jitter` s später) und
nimmt ganze 256er-Perioden, bis der Gerätestrom die Periode hält (441 aufgerundet, Rest in die nächste Periode); zwischen zwei
Updates von 16,6 ms 1–4 Perioden, mit Updates von 8,3 ms dazwischen auch keine (wie gemessen). Port wie `HostGame` mit der Folge
`windows-abschluss.txt` (`SoundLatencyProbe`, 200 s, mit Rechenzeit, Updates 1/60 s ± 0,5 ms):

| Gerät | `9aefd1a`: Neuverankerungen / Füllstand vor Update / `Fill` / Tick → hörbar | jetzt |
|---|---|---|
| gleichmäßig (256) | 5 / 512–768 / 1280 / 44,9–47,6 ms | gleich (bitgleich) |
| Schübe, Wecken pünktlich | 31 / 256–1024 / 1280 / 35,5–49,8 ms | 4 / 512–1280 / 1280–1536 / 54,3–55,6 ms |
| Schübe, Wecken bis 1 ms später | 44 / 256–1024 / 1280 / 34,2–49,8 ms | 8 / 512–1536 / 1280–1792 / 45,9–66,2 ms |
| Schübe, Wecken bis 3 ms später | 66 / 256–1024 / 1280 / 33,6–49,2 ms | 2 / 512–1536 / 1280–1792 / 64,4 ms |

**Fix:** `HostAudio.Burst` = wie weit das Gerät der Host-Uhr höchstens vorauslief: größter Anstieg seiner Position (aus der
Warteschlange genommene Samples − Host-Zeit) innerhalb von 50 ms (`RiseWindow`) über die Updates der letzten 10 s, mindestens eine
Periode, höchstens 0,1 s; ein größerer Wert gilt sofort, ein um eine Periode kleinerer erst nach 30 s (`BurstHold`). `Fill` =
(⌊(u + Burst − p)/p⌋ + 1 + Reserve + `Extra`) · p, Vorlauf der Schreibungen `Fill` + `Burst` (bisher + p), Band p + `Burst`
(bisher 2p). Ein Leerlauf, bei dem das Gerät mehr als `Burst` über die Updatelänge hinaus nahm, ist ein Schub: `Burst` folgt, `Extra`
nicht. Mit gleichmäßigem Gerät ist `Burst` = p und alles wie `9aefd1a`: Probe `SoundLatencyProbeRuns` alle neun Ausgabedateien
bitgleich (`cmp`), `HostAudioStallPatternTests` alle Muster mit identischen Werten (Unterläufe, Lücken, `Fill`-Wechsel,
Neuverankerungen, Korrekturen, Verzug). Preis bei Schüben: Vorlauf + ≈ 9–17 ms (Tick → hörbar 54–66 statt 34–50 ms; DOSBox-Kette
73–84 ms). Tests `HostAudioBurstTests` (Gerätemodell; ruhiges Spiel 60 Hz: kein Leerlauf, höchstens eine Neuverankerung nach der
ersten, `Extra` 0, Tick → hörbar ≤ 73 ms; 120 Hz mit 15-ms-Updates: kein Leerlauf; Szenenwechsel mit Laden: `Extra` 0; Port mit
Originaldaten auf dem Schub-Gerät: kein Leerlauf, ≤ 6 Neuverankerungen, ≤ 73 ms). Geändert: `HostAudioLongUpdateTests` – ein
Leerlauf, weil das Gerät 30 ms vorauslief, gilt jetzt als Schub (`Burst` ≥ 753, `Fill` größer) statt `Extra` + 1.

**Ton-Log je Ereignis** (`TRADERS_TON_LOG=1`, `SoundLog`): zusätzlich zur Zeile je 10 s eine Zeile je Update mit Neuverankerung
bzw. Leerlauf, Zeit in s Host-Zeit:

```
Ton-Log 1.615 s: Neuverankerung <Grund> ×<n>, Verschiebung <Samples>, Füllstand vor Update <q>, nach vorigem <q>, Update <ms> ms, Vorlauf <Fill> Samples (+<Extra> Gerätepuffer)
Ton-Log 56.390 s: Leerlauf <Grund>, Füllstand vor Update 0, nach vorigem <q>, Update <ms> ms, Vorlauf <Fill> Samples (+<Extra> Gerätepuffer)
```

Gründe der Neuverankerung (`OplScheduler.AnchorReason`): „erste Schreibung“, „Stockung (Ziel in der gerenderten Vergangenheit)“,
„über dem Band, nichts wartend“, „über dem Band, vorige Schreibung ≥ 1 s zurück“; Verschiebung = neues Ziel − Ziel mit dem alten
Versatz. Gründe des Leerlaufs (`HostAudio.StarveReason`): „Stockung (Update länger als bemessen)“, „Unterlauf bei bemessener
Updatelänge“ (→ `Extra` + 1), „Schub (Gerät nahm mehr als bemessen)“ (→ `Burst`), seit #471 „einzelnes langes Update (über dem Takt des Hosts)“ (→ `Extra` + 1,
`Fill` höchstens bis zum Bedarf dieses Updates). `tools/dosbox/aufnahme.py port` schreibt die
Ausgabe des Ports jetzt selbst nach `<ausgabe>/<name>-port.txt` (unter Windows erbte die WinExe sonst keine Ausgabe).

**Arbeit im Update ist kein Schub (Fixlauf `fix/ton-schub-stockung`, #465).** Zweite Windows-Nachmessung vom 21.12. auf `cb67486`
(Daten `kaaasi/traders-referenz` `windows-abschluss/v0.9/nachmessung-2/`): Neuverankerungen 11 / 16 / 14 je Lauf, Leerläufe nur beim
Start, `Extra` 0, aber Laden nach `20d9b6336fee` −27 / +26 / −3 ms (DOSBox −20 / −10). Beim Laden stand `Fill` in Lauf 2 bei 3072 statt
1792 Samples; 9 s später fiel der Vorlauf mit einer Neuverankerung um 71 ms. Zurückgerechnet lag `Burst` dort bei ≈ 1790–2450.
Ursache (Code und Simulation): Die Updatelänge des Fensters läuft von Update-Beginn zu Update-Beginn, `HostAudio` las die Warteschlange
aber nach der Arbeit des Updates. Dauert diese einmal 30 ms (Szenenwechsel), hat das Gerät inzwischen weitergespielt, die Länge dazu
kommt erst mit dem nächsten Update: `HostAudio` sah 30 ms auf einmal genommen und hielt sie als `Burst` über `StallWindow` und
`BurstHold` (40 s), doppelt im Vorlauf (`Fill` und `Burst`). **Fix:** `HostGame` gibt `HostAudio` und Ton-Log die Zeit seit dem letzten
Auffüllen (`TopUpTimer`); `HostAudio` selbst ist unverändert.

Simulation (Schub-Gerät, Wecken bis 1 ms später, 120 Hz, Arbeit 1 ms, ab 50 s einmal bzw. alle 10 s länger; 110 s; Vorlauf =
`Fill` + `Burst`, vor der Störung 1747 Samples):

| Arbeit | Vorlauf 25 s danach vorher | jetzt | `Burst` max. vorher | jetzt | Unterläufe vorher / jetzt |
|---|---:|---:|---:|---:|---|
| 20 ms einmal | 2771 (63 ms) | 1747 (40 ms) | 979 | 467 | 0 / 0 |
| 30 ms einmal | 3283 (74 ms) | 2003 (45 ms) | 1235 | 467 | 0 / 0 |
| 36 ms einmal | 3283 (74 ms) | 2003 (45 ms) | 1235 | 467 | 2 / 2 |
| 20 ms alle 10 s | – | – | 1202 | 467 | 0 / 1 |
| 30 ms alle 10 s | – | – | 1570 | 467 | 0 / 1 |
| 36 ms alle 10 s | – | – | 1937 | 467 | 2 / 6 |

**Preis:** Der falsche Schub war nebenbei eine Reserve. Schreibungen wie im Spiel, Arbeit alle 10 s ab 15 s, 5 × 90 s je Zeile, Wecken bis
1 ms später (Tick → hörbar höchstens / Mittel; Unterläufe, Lücke zusammen):

| Arbeit im Update | vorher | jetzt |
|---|---|---|
| 20 ms | 95 / 83 ms; 3, 17 ms | 93 / 67 ms; 4, 23 ms |
| 30 ms | 123 / 103 ms; 8, 46 ms | 103 / 77 ms; 12, 70 ms |
| 36 ms | 142 / 124 ms; 16, 93 ms | 112 / 83 ms; 26, 151 ms |
| 45 ms | 155 / 143 ms; 31, 180 ms | 88 / 53 ms; **151, 877 ms** |

Bei 120 Hz ab ≈ 43 ms, bei 60 Hz ab ≈ 34 ms Arbeit liegt der Abstand der Füllungen über `LongestUpdate` (50 ms) und zählt als seltene
Stockung, die `Fill` nicht deckt. Im Ton-Log der Nachmessung waren die längsten Updates im Spiel 36–40 ms. Tests `HostAudioWorkTests`.
Windows: Nachmessung 3, siehe unten.

**Effekt beim Laden vor dem Bild (#465 Punkt 3).** Gemessen nach `20d9b6336fee` −79 / −13 / −33 ms (DOSBox −20 / −10). Der Effekt
liegt schon im Modell vor dem Bild: Probe −85 ms (Rechenzeit), DOSBox-ZMBV −93 / −94 ms – Originalverhalten, kein früher Zeitbezug
des Ports. Was danach kommt, ist die Kette: DOSBox 73–84 ms, Port Lauf 2/3 52–73 ms; der kürzere Port-Vorlauf (Ziel #447 „≤ DOSBox“)
lässt den Effekt bis ≈ 60 ms früher hören. Lauf 1 (−79, Fat Mike +75): andere Partie (Fat Mike 30 s später), für sie ist der
Modellversatz nicht gemessen; der Abstand des Ladeeffekts zum ersten Effekt der Ladeszene ist dort 30 ms kürzer (7,275 s gegen
7,305 s in Lauf 2/3; Bild zum ersten Effekt 7,354 gegen 7,318/7,338 s) – der Vorlauf hat sich innerhalb des Laufs verschoben, wie
es das Pendeln mit den Schüben (bis ≈ 16 ms) und das Abbauen von `Extra` (je 5,8 ms) auf `c75b583` tun. Einordnung: Streuung der
Kette, kein Fehler im Zeitbezug; mit #465 wird der Vorlauf bei Schüben fest und ≈ 9–17 ms länger (näher an DOSBox). Prüfen kann es
nur eine Nachmessung mit dem Ton-Log je Ereignis.

**Einzelne lange Updates (Fixlauf `fix/ton-extra`, #471; Review `2026-12-22-ton-wasapi.md` F1, F2).** In den 120-Hz-Menüs dauert ab
und zu ein Update 30–36 ms, unter `LongestUpdate` und damit keine Stockung. Es wirkte doppelt: 4 s lang als längstes Update der
Bemessung, mit Reserve und allen `Extra`-Perioden obendrauf, und nach einem Leerlauf 30 s je Periode über `Extra`. Tick → hörbar kam
so auf bis zu 98 ms, später als die DOSBox-Kette (73–84 ms).

**Fix:** `HostAudio.Rhythm` ist der Takt des Hosts: das längste Update der letzten 4 s, das höchstens 8 ms (`Reserve`) länger ist als
alle bis auf 3 % (`SingleShare`) der Updates des Fensters. Reserve und `Extra` gelten nur noch für ihn. Ein längeres einzelnes Update
wird nur selbst gedeckt (`CoverFor`: seine Perioden + 1 statt + Reserve + `Extra`; die eine entfällt, wenn der Vorlauf `Fill` + `Burst`
dadurch unter 68 ms bleibt, `MostSingleLead` = 84 ms − 16 ms vom Vorlauf bis zum Hören am simulierten WASAPI-Gerät). `Extra` nach
Leerläufen nur in solchen Updates hebt `Fill` höchstens bis zu deren Bedarf. Ohne einzelne lange Updates ist `Rhythm` = `Longest`
und alles wie vorher. Alle drei Werte sind Host-Wahl (`[APPROX]`).

Simulation (120 Hz bzw. 60 Hz ± 0,5 ms, ein langes Update alle 1/3/5/10/15 s, je 6 × 60 s, Schreibungen wie im Spiel; Tick → hörbar
höchstens über alle Abstände, `e57f694` → jetzt):

| langes Update | gleichmäßig | gleichmäßig, Länge ± 3 ms | Schübe, Wecken bis 3 ms später | Schübe, Länge ± 3 ms |
|---|---|---|---|---|
| 20 ms | 58 → 44 ms | 58 → 46 ms | 76 → 69 ms | 76 → 68 ms |
| 30 ms | 82 → 58 ms | 82 → 59 ms | 86 → 75 ms | 92 → 76 ms |
| 33 ms | 81 → 58 ms | 91 → 64 ms | 97 → 80 ms | 99 → 80 ms |
| 36 ms | 93 → 64 ms | 93 → 65 ms | 98 → 81 ms | 105 → 82 ms |
| 40 ms | 93 → 66 ms | 99 → 70 ms | 115 → 89 ms | 116 → 92 ms |
| 49 ms | 109 → 79 ms | 110 → 79 ms | 126 → 98 ms | 128 → 101 ms |

Die Unterläufe sind in jedem dieser Muster genau so viele wie auf `e57f694`. **Grenze:** Mit Schüben bleiben einzelne Updates ab ≈ 40 ms
über 84 ms. Wer 45 ms ohne Lücke überbrücken will, braucht schon 10 Perioden (58 ms) Füllung, dazu `Burst` und Gerät ≈ 30 ms; die Wahl
ist dort Lücke oder Verzug. In den Mustern der Tabelle kommt mit dem Fix keine Lücke dazu, in einer Zufallsprobe über 300 Läufe
insgesamt vier Perioden (563 → 567, Review `2026-12-22-ton-extra.md` F2). Gleiches gilt für einen dauernd langsamen Host (20–45 ms
ungleich, Schübe: 93 → 88 ms).

**Preis:** Der frühere Überhang fing auch Unvorhergesehenes ab. Beginnt eine Phase mit 70-ms-Updates kurz nach einzelnen
40-ms-Updates, läuft das Gerät beim Übergang 8 statt höchstens 3 Perioden (je 5,8 ms) leer, weniger als beim Übergang aus ruhigem
Spiel (14, unverändert). Eine Füllung für 70 ms ist mit ≤ 84 ms Tick → hörbar nicht vereinbar.

Normalfall unverändert: `SoundLatencyProbeRuns` alle neun Dateien bitgleich zu `e57f694` (`cmp`); `HostAudioStallPatternTests`
Unterläufe und Lücken in allen 19 Mustern gleich, anders nur 40 ms / 5 s (`Fill`-Wechsel 50 → 11, Neuverankerungen 48 → 4,
Korrekturen 134 → 0, höchstens 87 → 61 ms) und 50 ms / 1,4 s (87 → 75 ms). Tests: `HostAudioSingleUpdateTests` (Probe des Reviews,
Updatelängen des Ton-Logs, `CoverFor`, `Rhythm`), in `HostAudioBurstTests` Band über einen Schub, Haltezeit des Schubs und ruhiges
Spiel auf acht Geräten (9 Neuverankerungen, `9aefd1a` 36). Echtzeit unter Windows nicht gemessen.

**Erledigt mit #473: Arbeitszeit im Update zählte als Schub (#465).** Nachmessung 2 auf `cb67486`, Daten
`windows-abschluss/v0.9/nachmessung-2/` (kaaasi/traders-referenz#8). Gemessen: `Extra` immer 0, aber `Fill` bis 3584 und beim Laden in zwei von drei Läufen später als DOSBox
(+26 / −3 gegen −20 / −10 ms). Aus dem Code: `HostGame` bekommt die Updatelänge am **Anfang** des Updates, `HostAudio` liest die
Warteschlange **nach** dessen Arbeit. Dauert die Arbeit 36 ms, meldet das Update 8 ms, das Gerät hat aber 44 ms Samples genommen: Das
sieht wie ein Schub von ≈ 36 ms aus. `Burst` hält ihn mindestens 10 s, je nach Abstand bis über 30 s; erst das nächste Update ist 36 ms
lang. Länge und Schub gehen beide in `Fill`, `Burst` noch einmal in den Vorlauf. Die Simulation mit Arbeitszeit (`Loop.Step(…, work)`)
trifft die Messwerte: `Extra` 0, `Fill` 3328–4352, `Burst` 1700–2230. Nachmessung 3
(`windows-abschluss/v0.9/nachmessung-3/`, #472 + #473) stützt das: `Burst` ab 40 s 539–644, `Fill` 1280–2304 (10-s-Zeilen), Laden
−39 / −47 / −25 ms (DOSBox −20 / −10).

Schübe, Wecken bis 3 ms später, 120 Hz, Arbeit alle 10 s, 5 × 90 s (Tick → hörbar höchstens / Mittel, Unterläufe):

| Arbeit im Update | `e57f694` | mit diesem Fix | Probe: Abstand der Füllungen statt Updatelänge |
|---|---|---|---|
| 30 ms | 120 / 108 ms, 5 | 125 / 103 ms, 5 | 83 / 70 ms, 6 |
| 36 ms | 136 / 117 ms, 7 | 122 / 109 ms, 7 | 106 / 76 ms, 11 |
| 45 ms | 161 / 138 ms, 21 | 149 / 128 ms, 21 | 112 / 83 ms, 37 |

Eingebaut ist der Abstand der Füllungen (`TopUpTimer`, oben), die Stockungsgrenze blieb bei 50 ms. Preis: 3 / 4 / 2 Leerläufe im
Spiel, im Hörtest nicht zu hören. Bei 60 Hz ist die Grenze schon ab ≈ 34 ms Arbeit erreicht (120 Hz: ≈ 43 ms). Endgültige Lösung: #475.
`HostAudioSingleUpdateTests.Work_within_an_update_still_counts_as_a_burst` hält fest, was `HostAudio` mit der Fensterlänge täte.

**Ton-Log** seit #471: jede Zeile endet mit `, Schub <Burst> Samples, Abstand <ms> ms` (10-s-Zeile: `längster Abstand`), der Wandzeit
zwischen zwei Füllungen. Seit #473 ist auch „Update“ diese Zeit (gemessen vor statt nach dem Auffüllen); beide Werte sind fast gleich
und zeigen die Arbeitszeit nicht mehr. Ob Arbeit als Schub zählt, zeigt nur `Schub`.
