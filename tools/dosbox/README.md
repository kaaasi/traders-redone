# DOSBox-Aufnahmen (Werkzeuge)

Werkzeuge zur Vorlage [`docs/vorlagen/dosbox-aufnahme.md`](../../docs/vorlagen/dosbox-aufnahme.md): DOSBox 0.74-3 per Skript
steuern und Ton- und Bildmitschnitte des Originals aufnehmen. Diese zweite Quelle ist vom RefEmu unabhängig (Hörstellen H1–H7,
Restliste A059). Nur Windows, Python nur mit Standardbibliothek. Die Aufnahmen selbst liegen im Referenz-Repo
(`audio/dosbox-0.74-3/`, `videos/dosbox-0.74-3/`), nie hier.

| Datei | Zweck |
|---|---|
| `traders-aufnahme.conf` | DOSBox-Konfiguration ohne Nutzerpfade; `@SPIEL@` und `@CAPTURES@` setzt `steuern.py` ein |
| `steuern.py` | startet DOSBox, sendet die Tastenfolge (SendInput, Scancodes), schaltet Mitschnitte, schreibt das Protokoll |
| `folgen/<name>.txt` | Tastenfolge je Aufnahme (Befehle im Kopf von `steuern.py`) |
| `bildwechsel.py` | Bildwechsel eines ZMBV-Videos (über `ffmpeg`) → `<name>-bildwechsel.csv`, `<name>-abschnitte.csv` |
| `wav_teilen.py` | WAV verlustfrei in Teile ≤ 50 MB schneiden (Dateigrenze im Referenz-Repo) |
| `aufnahme.py` | Port oder DOSBox mit derselben Folge fahren und dabei den Bildschirm (`ffmpeg`) und den Systemton (`loopback.exe`) mitschneiden; Zeitstempel = Wanduhr |
| `loopback.cs` | WASAPI-Loopback des Standard-Ausgabegeräts (gemeinsamer Modus, ohne Adminrechte) → 32-Bit-float-WAV und JSON mit Startzeit |
| `bildfolge.py` | Bildfolge eines Mitschnitts oder ZMBV-Videos → CSV mit Hash je Bild (320×200, 6-Bit-Farben, ohne 4 px Rand) |
| `ruckler.py` | Dauer, Phasen, Hänger einer Bewegung; mit ZMBV-Bezug fehlende und verspätete Bilder |
| `ton_pruefen.py` | Aussetzer, Knacken und Einsätze eines Ton-Mitschnitts in Zeitfenstern |
| `eichung.py` | Zeitanker des Videos aus Farbmarken (von `aufnahme.py` benutzt, auch einzeln) |

## Einrichtung (Stand 08.12.2026, Windows 11, ohne Adminrechte)

| Werkzeug | Version | Quelle | SHA-256 |
|---|---|---|---|
| DOSBox | 0.74-3 | SourceForge-Projekt `dosbox`, `DOSBox0.74-3-win32-installer.exe` (1 493 703 Byte; MD5/SHA-1 wie auf der Projektseite) | Installer `a9e270217d12867c2609d9423d1b2ed83fcf7cd08aeeee3ab09a4afdf9e9418e`, `DOSBox.exe` `dcfd46fa521f5ce89dce3bf026056f3a1d15533f80321ee887403e30d7949f5e` |
| 7-Zip (nur zum Entpacken des Installers) | 23.01 | 7-zip.org: `7zr.exe` und `7z2301-x64.exe` | `256feca8e274e5da655e2a284fabafd9f554365eb164862089dacd4e8276d282`, `26cb6e9f56333682122fafe79dbcdfd51e9f47cc7217dccd29ac6fc33b5598cd` |
| ffmpeg | 9.1 essentials | gyan.dev, `ffmpeg-release-essentials.zip` (Prüfsumme gegen die `.sha256` der Seite geprüft) | ZIP `b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd`, `ffmpeg.exe` `ed8f66cb877087a96f5bbb40a2944f0e764f2ad8870d5cb647360d912e62bc07` |
| Python | 3.13.17 | python.org (war vorhanden, `py`-Starter) | – |
| Git, GitHub CLI | 2.56.1, 2.106.1 | waren vorhanden | – |

- **DOSBox portabel:** Der NSIS-Installer fordert Adminrechte an (UAC), auch mit `/S /D=…`. Stattdessen mit 7-Zip in den
  Arbeitsordner entpackt (`7z x DOSBox0.74-3-win32-installer.exe -o<arbeitsordner>\dosbox-0.74-3`); `DOSBox.exe` und die DLLs
  laufen so unverändert. 7-Zip selbst: `7zr.exe x 7z2301-x64.exe` (ebenfalls ohne Installation).
- DOSBox legt mit `-conf` keine eigene Konfiguration im Benutzerprofil an; eine vorhandene DOSBox-Staging-Einrichtung unter
  `%LOCALAPPDATA%\DOSBox` blieb unverändert (vorher/nachher verglichen).
- Für `steuern.py` ohne Rückfrage in Claude Code: Erlaubnis `PowerShell(py -3 <pfad>\tools\dosbox\steuern.py *)` in der
  lokalen `.claude/settings.local.json`.

## Konfiguration

Einstellungen wie bei der Nutzeraufnahme vom 28.11.2026 (`audio/README.md` im Referenz-Repo): `sb16`, `opl2`,
`oplrate=44100`, Mixer `rate=44100`, `blocksize=1024`, `prebuffer=25`, `machine=svga_s3`, `core=auto`. Abweichend davon:

- **`cycles=fixed 3000`.** Begründung: Der RefEmu rechnet mit 3 000 000 Befehlen/s (`PcMachine.InstructionsPerSecond`); DOSBox'
  „cycles“ sind Befehle je ms. Gleicher Wert heißt gleiche Rechenzeit je Wartestelle, was für A059 (Lage der Warteschleifen zum
  Bildwechsel) nötig ist. Bei 3000 lief das Spiel flüssig, ohne Tonaussetzer (geprüft in 50-ms-Blöcken: die Vorspannmusik in `h1-vorspann.wav` und die Endmusik in `h2-h6-partie.wav` laufen
  ohne einen stillen Block durch), und DOSBox
  lastete den Rechner nicht aus. `auto` hängt dagegen von der Rechnerlast ab und ist nicht wiederholbar.
- `keyboardlayout=none`, damit die Scancodes unabhängig vom deutschen Windows-Layout ankommen.
- `frameskip=0`, damit das Video jedes Bild enthält (70 Hz).
- `autoexec` hält vor dem Spiel mit `pause` an: Mitschnitttasten in den ersten ~1,5 s nach dem DOSBox-Start gehen verloren.
  `START` in der Folge drückt die Leertaste, startet so `TRADERS.BAT` und setzt den Zeitnullpunkt.

## Mitschnitt-Tasten (DOSBox 0.74-3, im Mapper `Strg+F1` geprüft)

| Taste | Wirkung | Datei in `captures/` |
|---|---|---|
| `Strg+F5` | Bildschirmfoto | `*.png` |
| `Strg+Alt+F5` | Video an/aus (ZMBV) | `*.avi` |
| `Strg+F6` | WAV an/aus (gemischte Ausgabe) | `*.wav` |
| `Strg+Alt+F7` | OPL-Registerschreibungen an/aus | `*.dro` (Format DRO 2.0) |

`audio/README.md` nannte für den WAV `Strg+Alt+F6`. Das ist falsch, richtig ist `Strg+F6` (im Referenz-Repo berichtigt).

## Ablauf

```powershell
py -3 tools\dosbox\steuern.py --dosbox <arbeitsordner>\dosbox-0.74-3\DOSBox.exe --original <traders-referenz>\original\dos --folge tools\dosbox\folgen\h1-vorspann.txt --ausgabe <arbeitsordner>\aufnahmen
py -3 tools\dosbox\bildwechsel.py <arbeitsordner>\aufnahmen\a059-bildtakt-2.avi --ffmpeg <pfad>\ffmpeg.exe
py -3 tools\dosbox\wav_teilen.py <arbeitsordner>\aufnahmen\h2-h6-partie.wav
```

`steuern.py` kopiert die Originale in `<ausgabe>\<name>-lauf\spiel\`, prüft sie gegen `tools/originale/SHA256SUMS.dos` und setzt
sie schreibgeschützt. Danach startet es DOSBox (Arbeitsordner = Laufordner) und holt das Fenster in den Vordergrund. Die
Mitschnitte benennt es in `<name>.wav|dro|avi` um, weitere Teile in `<name>-2.avi` usw., Bildschirmfotos in `<name>-bild-NN.png`.
`<name>-protokoll.tsv` enthält die Zeitpunkte aller Tasten und Mitschnitte (ms, ab `START` ab Spielstart), die SHA-256 von Folge,
Konfiguration und `DOSBox.exe` sowie Größe und SHA-256 jeder Ausgabedatei. Während eines Laufs darf niemand am Rechner arbeiten:
DOSBox braucht den Fokus, und `WARTEFARBE` liest den Bildschirm.

Jede Folge gibt den Code „INSERT COIN!“ als `1` ×4 ein (das Original nimmt jede Eingabe an; im Port ausgelassen, R4 F1 = B), mit
Wartezeiten in ms ab Spielstart. So lässt sich derselbe Ablauf im RefEmu bzw. Port nachspielen. `WARTEFARBE` ersetzt dabei feste
Zeiten, wo die Länge einer Woche vom Zufall abhängt.

## Bekannte Grenzen

- **Jeder Lauf ist eine andere Partie.** Das Original setzt den Zufall aus der Uhr und zählt ihn im Menü je Bild weiter. Gleiche
  Tasten ergeben darum nicht dieselbe Partie, und eine fest gestellte DOSBox-Uhr änderte daran nichts.
- **Strg/Alt erreichen das Spiel.** DOSBox reicht die Umschalttasten der Mitschnitt- und Bildtasten durch. Das Original nimmt
  jeden Tastendruck als „irgendeine Taste“, darum `BILD`/`MITSCHNITT` nur an Stellen ohne Tastenwarten.
- **Tastenwiederholung.** DOSBox wiederholt gehaltene Tasten selbst. Ein gehaltenes F10 beendet deshalb nach dem Endbild das
  Tastenwarten und das Programm. `h2-h6-partie` lässt F10 los, sobald das Rangbild erscheint.
- **Kein Weg zurück ins Menü nach dem Spielende.** Das Original beendet nach dem Endbild das Programm. H2 (Menümusik nach
  einer Partie) nimmt `h2-menue` darum über Abbruchweg A auf: Rücktaste 1,5 s halten, sobald die Wochenbilanz erscheint
  (`DS:3D55` wird in `1777:020E` gleich nach der Bilanz gelesen).
- **F10 wirkt erst mitten in der Woche.** Die Endprüfung (`20B3:0005`) läuft erst nach der Roboterphase. Ein kurzer Druck kommt
  meist zu früh, darum hält die Folge F10 ab der ersten Wochenbilanz.
- **Video wird geteilt.** DOSBox beginnt bei jedem Wechsel des Videomodus eine neue AVI-Datei. `<name>.avi` ist dann der
  DOS-Prompt im Textmodus, `<name>-2.avi` das Spiel (320×200).
- **DRO beginnt mit der ersten Note,** nicht mit dem Tastendruck; die Zeitlage zum WAV ergibt sich aus dem Protokoll.
- `WARTEFARBE` braucht ein sichtbares, nicht verdecktes DOSBox-Fenster mit `scaler=normal2x` und Skalierung 100 %
  (DPI-bewusst gerechnet, andere Skalierungen ungeprüft).

## Windows-Abschlussprüfung (Port gegen DOSBox in Echtzeit, Stand 19.12.2026)

Eingesetzt für den Nachtrag zu #429. Zusätzliche Werkzeuge auf diesem Rechner (Windows 11 Pro 10.0.26300, ohne Adminrechte):

| Werkzeug | Version | Quelle | SHA-256 |
|---|---|---|---|
| ffmpeg | 9.1 full_build | gyan.dev über `winget` (`Gyan.FFmpeg`, war vorhanden) | `ffmpeg.exe` `3ab4a9c404504ebff6662d6a48661db952f88ee7fb7d5949a711cad7a763b2cf` |
| .NET SDK | 10.0.405 | war vorhanden | – |
| GitHub CLI | 2.108.0 | war vorhanden | – |

DOSBox, 7-Zip und Python wie oben (gleiche Prüfsummen).

```
dotnet build tools/dosbox/loopback.cs -c Release -o <arbeitsordner>/loopback-bin        # einmal
py -3 tools/dosbox/aufnahme.py dosbox --name dosbox-1 --folge tools/dosbox/folgen/windows-abschluss.txt \
      --original <original/dos> --dosbox <DOSBox.exe> --ausgabe <ordner> --ffmpeg <ffmpeg.exe> --loopback <loopback.exe>
py -3 tools/dosbox/aufnahme.py port --name port-1 --folge tools/dosbox/folgen/windows-abschluss.txt --paket <entpacktes paket> \
      --bereich 640,340,640,400 --ausgabe <ordner> --ffmpeg <ffmpeg.exe> --loopback <loopback.exe> -- --scale 2
py -3 tools/dosbox/bildfolge.py <ordner>/port-1.mkv --ffmpeg <ffmpeg.exe>
py -3 tools/dosbox/ruckler.py port-1-bildfolge.csv <von> <bis> [--bezug dosbox-1-2-bildfolge.csv <von> <bis>]
py -3 tools/dosbox/ton_pruefen.py port-1-loopback.wav --start json --fenster fatmike=<epoche>,<epoche>
```

- **`ddagrab` statt `gdigrab`.** `gdigrab` schaffte bei 640×400 nur etwa 80 Bilder/s und greift ohne Bezug zum Bildschirmtakt
  ab, Doppel- und Fehlbilder wären so nicht vom Mitschnitt zu trennen. `ddagrab` (Desktop Duplication) liefert jedes vom
  Bildschirm gezeigte neue Bild (`dup_frames=0`) mit seinem Zeitpunkt. Die Anzeige lief dafür mit 120 Hz; bei 60 Hz ist ein
  70-Hz-Spielbild nicht immer sichtbar. Wanduhr-Zeitstempel über `setpts` mit RTCTIME, verlustfrei mit `libx264rgb -qp 0`.
- **Zeitanker eichen (#451).** RTCTIME wird gelesen, wenn ffmpeg das erste Bild verarbeitet; die Anlaufzeit (NUC: 33, 75,
  189 ms) verschiebt alle Bilder eines Laufs, der Ton erscheint um so viel zu früh. `aufnahme.py` lässt darum vor dem
  Programmstart den Aufnahmebereich achtmal die Farbe wechseln und schreibt `<name>-marken.csv`, `<name>-eichung.json` und
  im Protokoll die Zeile `EICHUNG` (DOSBox: `# Eichung:`). `bildfolge.py` zieht den Anker ab (`--roh` lässt das). Beim Port
  nur mit `--bereich`. Ältere Messungen (alle vor dem 28.12.2026 außer den `-geeicht`-Folgen der Nachmessung 4) sind ungeeicht.
- **`loopback.exe <wav> <stop-datei> [höchstdauer_s]`** endet mit der stop-Datei, nach der Höchstdauer (3600 s) oder bei einem
  Gerätefehler; der WAV-Kopf ist in allen drei Fällen vollständig, das JSON nennt den Grund (`ended_by`).
- **Tasten nur mit Fokus.** `steuern.py`/`aufnahme.py` senden nichts, wenn das Programm beendet ist oder sein Fenster den
  Fokus nicht bekommt (Protokoll: `WARNUNG nicht gesendet`). Selbst gedrückte Tasten werden immer losgelassen.
- **`SDL_VIDEODRIVER=windib`** setzt `aufnahme.py` für DOSBox (SDL 1.2 brach sonst mit „DirectInput::CreateDevice: Device not
  registered“ ab).
- **Ausgabe des Ports:** `aufnahme.py port` schreibt `stdout`/`stderr` von `Traders.exe` nach `<ordner>/<name>-port.txt` (mit
  `TRADERS_TON_LOG=1` das Ton-Log, AUDIOTHREAD.md §8.5). Ohne eigene Umleitung erbt die WinExe unter Windows keine Ausgabe (Nachmessung
  #447, #465). `ton_pruefen.py --json` hält je Fenster die Grenzen (`fenster_epoche`) und die Epoche des ersten Samples
  (`start_epoche`) fest (#451 F3).
- **`--bereich`** startet den Mitschnitt vor dem Programm, damit der Vorspann ganz drauf ist. Das Fenster wird nicht verschoben;
  liegt es nicht im Bereich, warnt das Werkzeug.
- **Bildvergleich:** Windows 11 rundet Fensterecken ab, darum lässt `bildfolge.py` 4 Bildpunkte Rand aus. So stimmen die Hashes
  von Port, DOSBox-Bildschirm und DOSBox-ZMBV-Video überein; das ZMBV-Video (jedes gerechnete Bild) ist der Bezug für
  fehlende Bilder.
- **Paketbau lokal:** `tools/paket-pruefen.sh` in Git Bash braucht `python3`; dort ist nur der Store-Platzhalter, darum ein
  Skript `python3` im `PATH`, das `py -3` aufruft. `zip` fehlt in Git Bash; das ZIP entstand mit Python `zipfile`.
- `ruckler.py` gibt Zeichen außerhalb von cp1252 aus: `PYTHONIOENCODING=utf-8` setzen.
- Ergebnisse: kaaasi/traders-referenz `windows-abschluss/v0.9/`.

## Fenster und Optionen der Tabelle in #429 (nachgerechnet 28.12.2026, #451 F1)

Daten: `windows-abschluss/v0.9/bildfolgen/` im Referenz-Repo. Aufruf je Zelle:
`py -3 tools/dosbox/ruckler.py <lauf>-bildfolge.csv <von> <bis>` (Zeiten in s ab dem ersten Bild der CSV; `-2` = ZMBV).
Maßgebend ist die erste Zeile der Ausgabe (Schritte, Dauer); „Hänger“ steht in der Phasenzeile (Standard `--pause 20`).

| Stelle | Lauf: Fenster | Ergebnis (Schritte, Dauer) | Tabelle in #429 |
|---|---|---|---|
| Menüblende | `port-1` 2.2 2.5 · `port-ohne-1`/`-2` 2.0 2.23 | 8, 0,19 s · 8/7, 0,19/0,17 s | gleich |
| Menüblende | `dosbox-1` 27.55 27.8 · `dosbox-2` 27.5 27.8 | 8/9, 0,22/0,23 s | gleich (0,21–0,23) |
| Roboterkauf W0, Laufen | `port-1` 100.9 106.9 · `port-ohne-1` 86.9 92.2 | 173, 5,94 s · 156, 5,24 s | gleich |
| Roboterkauf W0, Laufen | `dosbox-1-2` 103.2 109.75 | 176, 6,49 s | gleich; die zweite Zahl 6,47 (`dosbox-2`) nicht nachvollzogen |
| Roboterkauf W0, Pause | Ende Laufen bis erster Schritt danach: `port-1` 106,892→107,025 · `dosbox-1-2` 109,722→111,506 | 0,13 s · 1,78 s | gleich |
| Roboterkauf W0, Ein-Bild-Schritte | `port-1` 107.0 108.1 · `port-ohne-1` 92.29 93.37 · `dosbox-1-2` 111.5 112.6 | 1,05 · 1,05 · 1,08 s | gleich bzw. 0,03 s kürzer; „80 Schritte“ sind am Bildschirm 43–44, im ZMBV 77 |
| Laufen mit Bezug | `port-1` 100.9 106.9 `--bezug dosbox-1-2-bildfolge.csv 103.2 109.75` | 176 Bezugsbilder, 0 fehlend, 1 verspätet | „2 von 253 verspätet“ nicht nachvollzogen |
| Fat Mike W0, Rollen | `port-1` 176.3 178.6 · `port-ohne-1` 187.7 188.8 · `dosbox-1` 222.5 224.2 · `dosbox-2` 195.2 196.6 | 45, 2,13 s · 32, 1,01 s · 38, 1,59 s · 33, 1,36 s | gleich |
| Fat Mike W0, Gehen | `port-1` 170.4 175.6 · `port-ohne-1` 181.7 187.0 · `port-ohne-2` 189.9 195.3 | 5,14 · 5,23 · 5,28 s | Fenster nicht überliefert (dort 4,43 / 4,59–4,65 s); diese ersetzen sie |
| Fat Mike W0, Gehen | `dosbox-1` 215.9 221.8 · `dosbox-2` 189.2 194.5 · ZMBV `dosbox-1-2` 211.5 217.4 · `dosbox-2-2` 184.8 190.1 | 5,75 · 5,22 · 5,75 · 5,21 s | dort 4,45–4,99 s; ersetzt |
| Endbild, Rangbild | `port-1` 588.3 595.4 · `port-ohne-1` 494.0 501.1 · `port-ohne-2` 1473.7 1480.8 · `dosbox-2` 1498.0 1505.1 · `dosbox-1` 546.0 554.2 | 6,93 · 6,91 · 6,90 · 6,92 · 8,05 s | gleich |
| Roboterkampf | – | nicht nachvollzogen (Fenster nicht überliefert) | 154 / 139 / 106 / 108,5 s |

**Hänger bei Fat Mike mit der Regel aus #451 F2** (Fenster wie oben; in Klammern die alte Regel im selben Fenster):

| | `port-1` | `port-ohne-1` | `port-ohne-2` | `dosbox-1` | `dosbox-2` | ZMBV `dosbox-1` | ZMBV `dosbox-2` |
|---|---:|---:|---:|---:|---:|---:|---:|
| Gehen | 6 (4) | 3 (3) | 6 (5) | 7 (3) | 4 (3) | 2 (2) | 1 (1) |
| Rollen | 4 (1) | 0 (0) | 2 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |

Beim Gehen liegt der Port in der Spanne des DOSBox-Bildschirms (4–7). Beim Rollen zeigt `port-1` 4 Hänger, DOSBox keinen:
Das war mit der alten Regel kaum zu sehen und ist offen (ein Lauf, ohne Bezugsbild; die Aufnahme ist ungeeicht, was die
Abstände nicht ändert). Der DOSBox-Bildschirm hat mehr Treffer als das ZMBV-Video derselben Läufe: Ein Teil kommt aus dem
120-Hz-Raster der Aufnahme.

## Probelauf unter Windows (#451)

Etwa 5 Minuten; `<a>` ist ein leerer Arbeitsordner, niemand bedient währenddessen den Rechner.

| # | Befehl | Erwartet |
|---|---|---|
| 1 | `dotnet build tools/dosbox/loopback.cs -c Release -p:TreatWarningsAsErrors=true -o <a>\bin` | Build erfolgreich, keine Warnung |
| 2 | `py -3 tools/dosbox/ruckler.py --selbsttest` und `py -3 tools/dosbox/eichung.py --selbsttest` | beide „ok“ |
| 3 | `<a>\bin\loopback.exe <a>\t.wav <a>\t.stop 5` | endet nach 5 s von selbst; `t.wav` spielt ab; `t.wav.json` hat `"ended_by": "timeout"` |
| 4 | `py -3 tools/dosbox/aufnahme.py port --name p0 --folge tools/dosbox/folgen/probelauf.txt --paket <paket> --ausgabe <a> --ffmpeg <ffmpeg.exe> --loopback <a>\\bin\\loopback.exe -- --scale 2` | Menü auf und zu; Protokoll: `EICHUNG WARNUNG: Port ohne --bereich …`, Exitcode 0 |
| 5 | wie 4 mit `--name p1 --bereich 640,340,640,400` vor `--` (Fenstermitte bei 1920×1080; sonst (Breite−640)/2,(Höhe−400)/2) | der Bereich blinkt achtmal magenta/grün, dann startet der Port; keine Zeile `WARNUNG` (sonst `--bereich` auf die `client=`-Werte setzen und wiederholen); `EICHUNG Video minus Wanduhr N ms (8 Marken, a–b)`, N zwischen 0 und 300, b − a ≤ 50; `p1-marken.csv`, `p1-eichung.json` |
| 6 | `py -3 tools/dosbox/bildfolge.py <a>\p1.mkv --ffmpeg <ffmpeg.exe>` | „Zeiten geeicht: N ms abgezogen“ |
| 7 | `py -3 tools/dosbox/bildfolge.py <a>\p1.mkv --ffmpeg <ffmpeg.exe> --roh --aus <a>\p1-roh.csv`, dann `py -3 tools/dosbox/eichung.py <a>\p1-marken.csv <a>\p1-roh.csv` | dasselbe N (± 1 ms) |
| 8 | `py -3 tools/dosbox/aufnahme.py dosbox --name d1 --folge tools/dosbox/folgen/probelauf.txt --dosbox <DOSBox.exe> --original <original/dos> --ausgabe <a> --ffmpeg <ffmpeg.exe> --loopback <a>\bin\loopback.exe` | Marken über dem DOSBox-Fenster, danach Menü auf und zu; `d1-protokoll.tsv` endet mit `# Eichung: Video minus Wanduhr …`, keine Zeile `nicht gesendet` |

Weicht etwas ab: Protokoll, `…-ffmpeg.log` und `…-eichung.json` an die Leitstelle (nicht in dieses Repo).
