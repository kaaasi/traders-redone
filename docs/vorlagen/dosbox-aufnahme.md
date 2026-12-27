# Vorlage: DOSBox-Aufnahmen in einer lokalen Sitzung (Windows 11)

Auftrag für eine **lokale Claude-Code-Sitzung auf dem Rechner des Nutzers** (Windows 11), die DOSBox selbst startet und steuert.
Zweck: eine zweite, vom RefEmu unabhängige Quelle für Ton (Hörstellen H1–H7, `vorlagen/hoervergleich.md`) und Bildtakt (Restliste
A059: Lage der Warteschleifen zum Bildwechsel). Angelegt von der Leitstelle R12 (Nutzer 07.12.2026). Die Sitzung portiert nicht und
ändert keinen Port-Code.

## Regeln

- **Abgeleitete Daten** (DRO, WAV, Video, Bildschirmfotos, Mitschnitte) nur ins Referenz-Repo `kaaasi/traders-referenz`, Branch
  `daten/dosbox-<thema>`, per PR; **nie** ins Code-Repo (`AGENTS.md` §2.1). Je Datei ≤ 50 MB (GitHub-Grenze 100 MB).
- **Werkzeuge** (Steuer- und Auswerteskripte, DOSBox-Konfiguration ohne Pfade des Nutzers) ins Code-Repo unter `tools/dosbox/`,
  Branch `werkzeug/dosbox-aufnahme`, per PR; Python nur mit Standardbibliothek (Tasten per `ctypes`/`SendInput` mit Scancodes).
- Nur im Arbeitsordner der Sitzung arbeiten (z. B. `C:\traders-aufnahme\`); keine Systemeinstellungen ändern, nichts außerhalb
  löschen. DOSBox-Fenster braucht den Fokus; der Nutzer arbeitet währenddessen nicht am Rechner.
- **Vor jeder Zeitmessung eichen** (Erfahrung R12, #451): Der Zeitanker des Videos lag auf dem NUC je Lauf um 33 bis 189 ms daneben. Mit
  Farbmarken gegen die Wanduhr eichen und den Versatz je Lauf ins Protokoll schreiben; ohne Eichung nur Unterschiede innerhalb eines
  Laufs auswerten, keine Absolutwerte.
- Unklare Stelle → anhalten und im PR fragen (Label `spur-wartet`), nicht raten.

## Umgebung

Die Sitzung besorgt und richtet alle Werkzeuge **selbst** ein (Nutzer 07.12.2026). Vorgaben:

- **Nur offizielle Quellen:** DOSBox 0.74-3 von dosbox.com bzw. dem SourceForge-Projekt `dosbox`; Python von python.org bzw.
  `winget` (`Python.Python.3.x`); `ffmpeg` über `winget` (`Gyan.FFmpeg`) oder das Release-ZIP von gyan.dev; Git und GitHub CLI über
  `winget` (`Git.Git`, `GitHub.cli`), falls nicht vorhanden. Keine anderen Spiegel, keine inoffiziellen Builds.
- **Möglichst ohne Administratorrechte:** `winget … --scope user` bzw. portable Fassungen im Arbeitsordner (DOSBox-Installer mit
  `/S /D=<arbeitsordner>\dosbox`). Braucht ein Schritt Adminrechte oder eine Bestätigung des Nutzers (UAC), anhalten und den Nutzer im
  Chat fragen, nicht umgehen.
- Prüfsumme (SHA-256) jeder heruntergeladenen Datei festhalten; Version und Quelle aller Werkzeuge in `tools/dosbox/README.md`.
- Vorhandene Installationen des Nutzers nicht ändern oder entfernen; nur Ergänzungen im Benutzerkontext bzw. im Arbeitsordner.

1. Repos klonen: `kaaasi/traders-redone` (Vorlagen, `tools/`), `kaaasi/traders-referenz` (`original/dos/`, `audio/README.md`).
   Prüfsummen der Originale: `tools/originale/SHA256SUMS.dos` im Code-Repo.
2. **DOSBox 0.74-3** (gleiche Version wie die Aufnahme vom 28.11.2026). Konfiguration als `tools/dosbox/traders-aufnahme.conf`:
   Einstellungen aus `audio/README.md` des Referenz-Repos (`sbtype=sb16`, `oplmode=opl2`, `oplrate=44100`, Mixer `rate=44100`,
   `machine=svga_s3`, `core=auto`) mit **`cycles=fixed <n>`** statt `auto` (Wert festlegen und begründen: Spiel läuft flüssig, keine
   Tonaussetzer); `captures=` auf einen Ordner im Arbeitsordner; `autoexec` mountet `original/dos/` (schreibgeschützt kopieren in
   einen Arbeitsordner, Original nicht verändern) und startet `TRADERS.BAT`.
3. Mitschnitt-Tasten im DOSBox-Mapper prüfen und dokumentieren (0.74: Video `Strg+Alt+F5`, WAV `Strg+F6`, OPL roh `Strg+Alt+F7`;
   `audio/README.md` nennt für den WAV `Strg+Alt+F6` – klären und richtigstellen).

## Steuerung

- `tools/dosbox/steuern.py`: startet DOSBox mit der Konfiguration, wartet auf das Fenster, sendet eine **Tastenfolge aus einer
  Textdatei** (Taste, Haltezeit, Pause in ms; Scancodes), startet/stoppt Mitschnitte per Tastenkürzel, legt ein Protokoll
  (Zeitpunkte der gesendeten Tasten, Mitschnittdateien, SHA-256) neben die Aufnahmen.
- Je Aufnahme eine Tastenfolge-Datei unter `tools/dosbox/folgen/<name>.txt`, so gewählt, dass derselbe Ablauf auch im RefEmu/Port
  nachgespielt werden kann (Code-Abfrage „INSERT COIN!“ dokumentieren: im Port ausgelassen, R4 F1 = B).

## Aufnahmen

| Name | Inhalt | Mitschnitt |
|---|---|---|
| `h1-vorspann` | Programmstart bis 220 s im Hauptmenü ohne Eingabe nach der Code-Abfrage | DRO + WAV |
| `h2-h6-partie` | Neue Partie (H3), Wochenbericht mit Tastenklick (H4), eine Woche mit Effekten (H5), F10 zum Ende mit Endmusik (H6), zurück ins Menü mit Menümusik (H2) | DRO + WAV |
| `h7-ton-aus` | Ton im Menü aus, eine Woche spielen | DRO |
| `a059-bildtakt` | Video eines Ablaufs mit bekannten Wartestellen (Palettenblende beim Start, Schreibmaschinentext, Wochenschritte) | Video (ZMBV) + DRO |

Für A059: Video mit voller Bildrate (70 Hz, DOSBox schreibt je Retrace ein Bild), Auswertung `tools/dosbox/bildwechsel.py`
(Python, Standardbibliothek; ZMBV ggf. über `ffmpeg`, falls vorhanden, sonst nur Rohdaten ablegen): Bildnummern der Bildwechsel
und Abstände je Wartestelle, als CSV neben dem Video. Den Vergleich mit dem RefEmu macht später ein Cloud-Lauf.

## Ergebnis

- PR im Referenz-Repo (`daten/dosbox-aufnahmen`): Dateien unter `audio/dosbox-0.74-3/` bzw. `videos/dosbox-0.74-3/`, Tabelle in
  `audio/README.md` (Quelle, Einstellungen, Aufnahmeweg, Tastenfolge, Format, SHA-256).
- PR im Code-Repo (`werkzeug/dosbox-aufnahme`): `tools/dosbox/` (Konfiguration ohne Nutzerpfade, `steuern.py`, `bildwechsel.py`,
  `folgen/`), `tools/dosbox/README.md` (Einrichtung, Ablauf, bekannte Grenzen).
- Übergabe als Kommentar am Code-PR: was aufgenommen ist, was offen blieb, Auffälligkeiten (z. B. Abweichungen zum Port, die beim
  Zuschauen auffielen – nur melden, nicht beheben).
