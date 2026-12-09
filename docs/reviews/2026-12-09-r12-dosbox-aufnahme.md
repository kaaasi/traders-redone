# Review: DOSBox-Aufnahmewerkzeuge `tools/dosbox/` (PR #422, Daten kaaasi/traders-referenz#3)

**Geprüft:** PR #422 · Base `aaeb334` (= `main`) · Head `0f321ca04901b201b6049b1abc6099e542fe7dd3`; Referenz-Repo Branch `daten/dosbox-aufnahmen` Head `19651c1`
**Reviewer:** Claude Sonnet 5.5, unabhängige Sitzung (nicht beteiligt), unbeaufsichtigter geplanter Lauf
**Art:** 10 Dateien (+909), nur `tools/dosbox/**`. Checkout exakt am Head, `git status --porcelain` leer. Originaldaten **nicht** geprüft (kein `gamedata/`, kein `dotnet`).

## 1. Merge-Empfehlung

**Ja für #422** (Head `0f321ca`): nur Werkzeuge, kein Port-Code, keine Originaldaten, keine Nutzerpfade; Gegenbeispiele reproduzieren.
Kein P0/P1 am Code-PR. **Referenz-PR #3 erst mergen, wenn P2-1 behoben ist:** vier CSV-Hashes in `videos/README.md` passen nicht zu den abgelegten Dateien (Zeilenenden). Das Code-Repo ist davon nicht betroffen. Hinweis: „Ja“ stützt sich auf Codelesen plus Läufe der Python-Werkzeuge; `tools/pruefen.sh --schnell` konnte die .NET-Schritte nicht ausführen (siehe 3).

## 2. Befunde

**P2-1 – Referenz-Repo: SHA-256 der vier CSV in `videos/README.md` stimmen nicht mit den Dateien.** Abgelegt sind LF-Dateien, die README nennt die Hashes der CRLF-Fassung (`bildwechsel.py` schreibt über `csv.writer` immer `\r\n`; `.gitattributes`-Normalisierung bzw. Git machte LF daraus). Beleg: `sha256sum videos/dosbox-0.74-3/a059-bildtakt-2-bildwechsel.csv` → `1c9df6d0…c05c1e`, README `acd532fd…2fa3f`; mit `sed 's/$/\r/'` ergibt sich `acd532fd…`. Gleiches für `-2-abschnitte` (Datei `30907ab8…`, README `172feba8…`), `a059-bildtakt-bildwechsel` (`1f34a8a2…` / README `c4c31112…452b`), `a059-bildtakt-abschnitte` (`51db1e30…` / README `0e62196b…703a`). Inhalt gleich, nur Zeilenende. Behebung: README-Hashes auf die abgelegten Dateien setzen (LF: `30907ab8a24c…`, `1c9df6d06071…`, `51db1e305d8f…`, `1f34a8a2f145…`) oder die CSV mit CRLF ablegen und `-text` setzen. Außerdem sollte `bildwechsel.py` `lineterminator="\n"` schreiben, damit Lauf und Ablage dieselben Bytes ergeben (`bildwechsel.py:86`, `:102`, Code-Repo; kleine Folgearbeit, kein Merge-Hindernis für #422).

**P3-1 – Referenz-Repo: Tippfehler im gekürzten Hash der Konfiguration.** `audio/README.md` nennt `e047e8e6…cbe5`; tatsächlich `e047e8e60f80…cdf8bbe5` (`sha256sum tools/dosbox/traders-aufnahme.conf`; stimmt mit allen fünf Protokollen). Die Hashes aller WAV, DRO, AVI, PNG und des a059-Protokolls stimmen vollständig.

**P3-2 – `steuern.py` bricht unter Linux nicht mit der freundlichen Meldung ab.** `steuern.py:68` (`ctypes.WinDLL` auf Modulebene) läuft vor der Prüfung in `:450`. Beleg: `python3 -I tools/dosbox/steuern.py` → `AttributeError: module 'ctypes' has no attribute 'WinDLL'`. Das Werkzeug ist nur für Windows gedacht (README sagt es), daher nur Schönheit; Prüfung nach oben ziehen oder `sys.platform` vor dem Laden prüfen.

**P3-3 – Verdacht (nur Codelesen, ohne Windows nicht ausführbar):** Hat `nach_vorn` keinen Erfolg, schreibt `Lauf.fokus` nur `WARNUNG` und `taste_senden` sendet trotzdem an das Fenster mit dem Fokus (`steuern.py:274-279`). Ebenso schickt der `finally`-Block (`:420`) die Mitschnitt-Tasten (Strg+Alt+F5/F7) auch dann, wenn DOSBox schon beendet ist. Beides trifft bei gestörtem Lauf ein fremdes Fenster; im Normalbetrieb (alle Protokolle ohne `WARNUNG`) kommt es nicht vor. Vorschlag: bei fehlendem Fokus oder beendetem Prozess nichts senden.

**P3-4 – Verdacht/Hinweis: `h2-h6-partie.txt` im Code-Repo hat nicht den im Protokoll genannten Hash.** Protokoll `d0ff5c6c…`, Datei `9055453c…`; die vier anderen Folgen und die Konfiguration stimmen (`72d0e3a3`, `2f0bef98`, `bba9bd34`, `ba77e6b4`, `e047e8e6`). Bekannte Abweichung (Kommentarkopf nach dem Lauf auf H3–H6 geändert); die Ereignisse des Protokolls passen Zeile für Zeile zur Folge (F10 bei 221,508 s, Rangbild 290,382 s, `WARTE 150000` → ENTER bei 440,384 s). Nicht prüfbar, ob der Kopf die einzige Änderung ist.

## 3. Ausgeführte Prüfungen

**Gegenbeispiele**
- `python3 -I tools/dosbox/bildwechsel.py videos/dosbox-0.74-3/a059-bildtakt-2.avi --ausgabe <tmp>` (ffmpeg 6.1.1, README nennt 9.1) → „9489 Bilder (9489 laut Kopf), 320×200, 70.0863 Hz, 1194 Bildwechsel, 290 Abschnitte“. Ausgabe gleich den abgelegten CSV bis auf CRLF (`cmp` nach `tr -d '\r'`); SHA-256 `acd532fd…`/`172feba8…` = Werte der README (→ P2-1).
- `wav_teilen`: `h2-h6-partie-teil1/-teil2` mit `wave` gelesen, Sample-Hash `8b5ad3e1…b695` wie README; Teile mit gleichem Kopf zusammengesetzt → 78 654 644 Byte, SHA-256 `69b4eba4…9d0`, gleich dem Original im Protokoll. Verlustfrei.
- Alle WAV/DRO/PNG/AVI: `sha256sum` gegen README und Protokolle (bis auf P2-1/P3-1 gleich). Alle Dateien ≤ 47,4 MB. Keine Datei aus `original/` doppelt (SHA-256-Vergleich mit `original/`, `refemu/`, `analyse/`: 0 Treffer).
- DRO-Köpfe (DRO 2.0, Paare/Dauer): 19415/210,9 s, 39380/438,5 s, 16902/264,4 s, 2629/30,2 s, 11866/132,6 s — wie README. PNG 320×200; AVI: 9489 Bilder 320×200 bzw. 154 Bilder 640×400, ZMBV — wie README.
- Beschreibung gegen Protokolle: WAV beginnt 1,435 s vor `START` (H1: Musik ab 1,97 s nach Start, Pegel fällt bis ≈ 236 s auf 0; „still ab ≈ 226 s“ bei Spitze < 60 plausibel); `h2-menue`: Rücktaste 202,6–204,1 s, ab 207,7 s kein stiller 50-ms-Block; `h7`: DRO endet ≈ 32 s, F7 bei 32,0 s; a059: Moduswechsel ≈ 0,30 s nach Start (154 Bilder). Alle Tastenzeiten der fünf Protokolle entsprechen den Folgen.

**Statisch (erwartet offen, bestätigt):** `steuern.py` (SendInput) in Linux nicht ausführbar. Gelesen: `INPUT`-Union enthält `MOUSEINPUT` (richtige Größe), Scancodes (1, ENTER 1C, F7 41, F10 44, Rücktaste 0E, Strg 1D, Alt 38, Leertaste 39) und Erweiterungsbit stimmen; Folgenparser nimmt alle fünf Folgen an (`py_compile` aller `.py` ok). Es werden nur Dateien aus `tools/dosbox/` und die Kopie unter `<ausgabe>/<name>-lauf/spiel` geschrieben/entfernt; Originale werden nur gelesen, Kopie wird gegen `SHA256SUMS.dos` geprüft (29 Zeilen) und schreibgeschützt; DOSBox startet mit `cwd=Laufordner`. Vergleich der Aufnahmen mit dem Port: Runde 13, hier nicht geprüft.

**Besonders geprüft**
1. Code-Repo: `git diff --name-only origin/main...HEAD` nur `tools/dosbox/**`; `grep` nach `C:\`, `Users`, `token`, `secret`, `ghp_`, `AppData` nur der Hinweis `%LOCALAPPDATA%\DOSBox` in der README (kein Nutzerpfad); Importe nur Standardbibliothek; Konfiguration nur mit `@SPIEL@`/`@CAPTURES@`.
2. Konfiguration gegen `audio/README.md`: `sbtype=sb16`, `sbbase=220`, `irq=7`, `dma=1`, `hdma=5`, `sbmixer=true`, `oplmode=opl2`, `oplemu=default`, `oplrate=44100`, Mixer 44100/1024/25, `machine=svga_s3`, `core=auto` stimmen. Abweichungen `cycles=fixed 3000` (3 000 000 Befehle/s = RefEmu) und `frameskip=0` begründet; `keyboardlayout=none` ebenfalls genannt. Die übrigen Schlüssel (`memsize=16`, `mpu401`, `pcspeaker` …) stehen nicht in `audio/README.md`; ob sie der Aufnahme vom 28.11. entsprechen (Standardwerte), ist nicht belegbar.
3. Referenz-PR #3: Dateigrenze, Hashes (P2-1, P3-1), Protokolle/Folgen, H2/H3–H6-Beschreibung stimmig (`h2-menue` über Abbruchweg A, Antwort der Leitstelle vom 08.12.2026 umgesetzt).
4. `tools/dosbox/README.md`: Quellen, Versionen und Hashes der Werkzeuge angegeben (DOSBox 0.74-3 SourceForge, 7-Zip 23.01, ffmpeg gyan.dev, Python 3.13); `DOSBox.exe`-Hash stimmt mit allen Protokollen. Die Hashes der Installer sind hier nicht nachprüfbar (kein Zugriff auf die Quellen). Grenzen sind benannt.

**`tools/pruefen.sh --schnell`:** Architekturgrenzen grün; Originaldaten und Abdeckung „nicht geprüft“ (kein `gamedata/`); Build/Tests **blockiert** (`dotnet fehlt`, Paketinstallation in dieser Sitzung gesperrt). Der PR berührt keine .NET-Dateien; blockierter Lauf ist kein Testergebnis.

**Akzeptierte `[APPROX]`:** keine (kein Port-Code). Annahmen: Windows-Verhalten von `steuern.py` und die Echtheit der Aufnahmen stützen sich auf Protokolle und Prüfsummen, nicht auf eigenen Lauf.
