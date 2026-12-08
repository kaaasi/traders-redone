# Review: Auslieferung nur für Windows (PR #419, Issue #416)

**Geprüft:** PR #419 · Base `82e13a3` (= `main`) · Head `917cbf2d5005a05ccc586e4b6cbe39017d53aee9`
**Reviewer:** Claude Sonnet 5.5, unabhängige Sitzung (nicht an PR #419 beteiligt)
**Art:** 4 Dateien (+67/−16): Workflow, `tools/paket-pruefen.sh`, `README.md`, `packaging/LIESMICH.txt`. Checkout exakt am Head, `git status --porcelain` leer, Originaldaten vorhanden.

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Das Release lädt nur das `win-x64`-ZIP und `SHA256SUMS.txt` hoch; `linux-x64` entsteht nur im `pull_request`-Lauf. Rechte, Auslöser, Vorfahrenprüfung, Lock-Abgleich und Tagfilter sind unverändert. Kein P0–P2. Zwei P3 unten, beide ohne Merge-Sperre.

## 2. Befunde

**P3-1 – Issue-Vorlage nennt noch `traders --version`.** `.github/ISSUE_TEMPLATE/testbefund-v09.md:7` („Ausgabe von `traders --version`“). Unter Windows heißt das Programm `Traders.exe`; `LIESMICH.txt` wurde im PR schon auf `Traders.exe --version` angepasst. Die Datei steht nicht in den Dateigrenzen von #416, daher kein Fehler des PR, nur Folgearbeit (z. B. im nächsten Fixlauf).

**P3-2 – `--assets` prüft nur Namensmuster, keine Pfade.** `tools/paket-pruefen.sh:32-36`. Beleg: `bash tools/paket-pruefen.sh --assets x/win-x64.zip SHA256SUMS.txt` → Exit 0. Der Release-Job übergibt `find … -printf '%f\n'` (nur Dateinamen), daher ohne Wirkung im Einsatz; die Kopfzeile sagt „Only file names are looked at“. Hinweis, keine Änderung nötig. Ebenso: `*win-x64*.zip` lässt auch Namen wie `fremd-win-x64.zip` zu; das ist durch „genau ein ZIP“ begrenzt.

## 3. Ausgeführte Prüfungen

**Gegenbeispiele (`tools/paket-pruefen.sh --assets …`, Version 0.9.0):**

| Liste | Exit |
|---|---:|
| `win-x64.zip SHA256SUMS.txt` (echte Liste) | 0 (grün) |
| `win-x64.zip linux-x64.zip SHA256SUMS.txt` | 1 |
| `linux-x64.zip SHA256SUMS.txt` (kein Windows-ZIP) | 1 |
| `win-x64.zip` (keine Summen) | 1 |
| `win-x64.zip SHA256SUMS.txt Fremd.txt` | 1 |
| zwei `win-x64`-ZIPs + Summen | 1 |
| nur `SHA256SUMS.txt` / leere Liste | 1 / 1 |
| `linux-win-x64.zip SHA256SUMS.txt` | 1 |
| doppelte `SHA256SUMS.txt` | 1 |
| `win-x64.zip.exe SHA256SUMS.txt` | 1 |

**Besonders prüfen:**
1. `auslieferung.yml`: Matrix `fromJSON(pull_request && ["win-x64","linux-x64"] || ["win-x64"])`; im `workflow_dispatch` entsteht nur `win-x64` (diese Zweigseite des Ausdrucks lief im PR nicht, Ausdruck ist aber eindeutig). `download-artifact` mit `pattern: '*-win-x64'` passt zum Artefaktnamen `traders-redone-<Version>-win-x64`. Prüfsummen nur über `*win-x64*.zip`; `--assets` läuft vor `gh release create`, das nur `assets/*-win-x64.zip` und `SHA256SUMS.txt` hochlädt. Diff zeigt keine Änderung an `permissions` (nur `release`/`loeschen` mit `contents: write`), `on:`, `pruefen-eingaben` (main, Tagfilter `^v0\.9(-probe[0-9]+)?$`), `ziel` (Vorfahr von `origin/main`) und Lock-Abgleich.
2. `--assets`: richtig, siehe Tabelle; Fehlerausgabe auf stderr, Exit 1, Standardmodus (`<zip|Ordner> [rid]`) unverändert für beide Plattformen (nötig für den Linux-Prüfbau).
3. `README.md` (Abschnitt Auslieferung) und `packaging/LIESMICH.txt`: alle Linux-Stellen entfernt, `Traders.exe --version`, Pfade `%TEMP%\.net` und `%LOCALAPPDATA%\TradersRedone\spielstaende` stimmen mit dem übrigen Text; kein Rest `traders`/Linux in `packaging/` (Suche ohne Treffer, bis auf P3-1).
4. Dateigrenzen #416: nur die vier genannten Dateien; `README.md` nur Abschnitt Auslieferung; `CHANGELOG.md` unberührt; kein Tag, kein Release.

**`tools/pruefen.sh` (alle drei Läufe, da `.github/` berührt), Ergebnis „grün“:**

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1685 | 0 | 2 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 614 | 0 | 679 |
| Pflichtlauf ohne Daten (muss scheitern) | 614 | 1071 | 2 |

**GitHub auf dem Head:** `Auslieferung` (`pull_request`) success inkl. beider Bauten (`win-x64`, `linux-x64`) und Gegenprobe Asset-Liste; `Build` (Lauf 47950751025) success.

**Erwartet offen (nur bestätigt):** Release-Job nur per `workflow_dispatch` von `main` erprobbar; Release `v0.9` wartet auf Freigabe des Nutzers; Windows-Start ist Handprobe des Nutzers. Keine neuen `[APPROX]`; kein Code im Kern berührt.
