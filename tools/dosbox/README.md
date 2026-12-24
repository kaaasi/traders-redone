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
