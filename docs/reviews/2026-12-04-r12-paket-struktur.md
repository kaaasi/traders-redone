# Review PR #386 – Paketstruktur, Einzeldatei, Spielstände (R12A-3, #380)

**Reviewer:** Claude Sonnet (neue Sitzung, kein Anteil an der Umsetzung) · Base `88dbc7a` · Head `cf74795` (Checkout geprüft: `git rev-parse HEAD` = Head, `git status --porcelain` leer) · Originaldaten geprüft.

## 1. Merge-Empfehlung

**Ja** für `cf74795`. Kein P0–P2. Der Zielbaum wird von `tools/paket-pruefen.sh` erzwungen, alle genannten Gegenbeispiele werden rot, CI (`Auslieferung`, `Build`) ist grün. Offen bleiben vier P3 (unten) und die erwarteten Punkte (Windows-Handprobe, OpenAL mit #384, Runtime-Pack nur in CI).

## 2. Befunde

| ID | Prio | Befund | Beleg |
|---|---|---|---|
| B-1 | P3 | Das Paket enthält **kein** `spielstaende/`; Wurzel hat nur `LIESMICH.txt`, `gamedata`, `lizenzen`, `traders`. #380 zeigt den Ordner im Zielbaum, der Auftrag dieses Reviews erwartet ihn leer. Der Workflow legt ihn nicht an (`mkdir -p "$PKG/lizenzen" "$PKG/gamedata/dos"`, [auslieferung.yml:126](../../.github/workflows/auslieferung.yml)); `LIESMICH.txt` Abschnitt 1 nennt ihn „wird vom Programm angelegt“ (stimmig zum Verhalten, `SaveFileHost.SaveGame` ruft `CreateDirectory`). Entscheidung der Leitstelle: leeren Ordner mitliefern oder Zielbaum in #380/README als „entsteht beim ersten Speichern“ stellen. | CI-Log Lauf 47255797690, Schritt „Start check“: `ls smoke/$NAME` → `LIESMICH.txt gamedata lizenzen traders`. Lokal: `paket-pruefen.sh` auf Paket mit leerem `spielstaende/` bleibt grün, ohne ihn auch. |
| B-2 | P3 | `NativeLibraries.Preload` ([Program.cs:43](../../src/Traders.App/Program.cs)) meldet nichts, wenn SDL2 nirgends gefunden/geladen wird (`TryLoad` false, Ausnahmen leer gefangen). Kein Absturz, aber keine Meldung; der Fehler erscheint erst später als MonoGames `Failed to load library`. Die Prüfzeile des Auftrags („Fehlerfall mit Meldung“) ist damit nur halb erfüllt. | Code: leerer `catch`, kein Ausgabepfad bei `TryLoad == false`. |
| B-3 | P3 | PR-Text nennt 7 Tests in `SaveFileHostTests`; die Datei hat 6 `[Fact]`. | `dotnet test --filter SaveFileHostTests` → `Total: 6`. |
| B-4 | P3 | `THIRD_PARTY.md` (Wurzel) beschreibt den Ort noch als `packaging/lizenzen/`, „im Paket als `lizenzen/`“ (Z. 3–4): stimmt, nennt aber nicht, dass `THIRD_PARTY.md` selbst jetzt in `lizenzen/` liegt; und `README.md`/`LIZENZEN.txt` verweisen auf `THIRD_PARTY.md` ohne Pfad. Nur Doku-Feinheit. | `grep -n lizenzen THIRD_PARTY.md`. |
| B-5 | P3 | `SaveFileHost.ForPackage` nutzt `AppContext.BaseDirectory` auch bei `dotnet run`/Entwicklerbuilds (Spielstand dann unter `bin/…/spielstaende`). Kein Fehler für das Paket; nur vermerkt. | Code [ProgramHost.cs:551](../../src/Traders.App/ProgramHost.cs). |

## 3. Ausgeführte Prüfungen

**Gegenbeispiele** (Paket aus Workflow-Schritten lokal zusammengesetzt, Host als Dummy; `bash tools/paket-pruefen.sh <ordner> linux-x64`):

| Fall | Ergebnis |
|---|---|
| Zielbaum, als Ordner und als ZIP | grün (12 Dateien) |
| `Fremd.dll` im Wurzelverzeichnis | rot, rc=1 („Unerlaubte Datei im Wurzelverzeichnis“) |
| `spielstaende/SAVEGAME.DAT` | rot, rc=1 |
| `lizenzen/LIZENZEN.txt` bzw. `lizenzen/SDL2-zlib.txt` fehlt | rot, rc=1 |
| Datei `gamedata/dos/T.EXE`; Ordner `bin/` in der Wurzel | rot, rc=1 |
| leerer `spielstaende/` | grün (siehe B-1) |

**Mutation `SaveFileHostTests`:** in temporärer Kopie `time > bestTime` → `time < bestTime` ([ProgramHost.cs:570](../../src/Traders.App/ProgramHost.cs)): `NewerOfPrimaryAndFallbackIsLoaded` rot (1 von 6 fehlgeschlagen); ohne Mutation grün.

**(1) Zielbaum im Paket:** Artefakt-Download vom Blob-Host aus der Sitzung gesperrt (nicht umgangen). Stattdessen CI-Log des `pull_request`-Laufs `Auslieferung` auf `cf74795` (Linux): Paketprüfung grün (12 Dateien), beide Gegenproben „erwartungsgemäß rot“, Wurzel `LIESMICH.txt gamedata lizenzen traders`, `--version` → `Traders Redone 0.9.0`. Win-x64-Job: Publish, Paketprüfung, Gegenproben grün. Runtime-Pack lokal nicht verfügbar (Offline-Spiegel), Einzeldatei lokal **nicht** gebaut; maßgeblich ist der CI-Lauf.
**(2) Preload:** Code gelesen (Linux `libSDL2-2.0.so.0`, Windows `SDL2.dll`, `break` nur innerhalb der Ordnerschleife, leere Ordner/Dateien übersprungen, kein Absturz). Lokal (Framework-abhängiger Build, System-SDL2 vorhanden, also nicht trennscharf): `traders --version` rc=0; `xvfb-run traders --frames 20` rc=0. Linux-Fensterlauf der Einzeldatei in CI grün (kein „xvfb fehlt“-Hinweis im Log). Meldung im Fehlerfall: B-2.
**(3) Spielstände:** Ort `AppContext.BaseDirectory/spielstaende`, Rückfall `LocalApplicationData/TradersRedone/spielstaende`, Laden: jüngere der beiden, sonst Altort nur lesend (`LegacyFileIsReadButNeverChanged` prüft Bytes unverändert), Dateiinhalt weiter `SaveGame.Write`. Ohne Host-Übergabe (`CreateProgram` in `HostArgumentsTests`) bleibt `new SaveFileHost(dosDirectory)` am alten Ort – sauber getrennt. Rückfall bei echtem Schreibschutz nur über „Datei statt Ordner“ getestet (Annahme, wie im PR genannt).
**(4) `LIESMICH.txt`:** Abschnitte 1 und 4 stimmen mit dem Code überein (Speicherorte, jüngere Datei, Altort lesend, Entpackordner `%TEMP%\.net`/`~/.net`). MonoGame-Urheberzeile „MonoGame Team“ mit Quelle (`<authors>` der `.nuspec`) in `MONOGAME-MS-PL.txt` und `LIZENZEN.txt`; Quelle nicht von mir gegen die `.nuspec` im Spiegel nachgeprüft (Annahme). `THIRD_PARTY.md`: B-4.
**(5) Dateigrenzen:** geändert: `Traders.App.csproj`, `Program.cs`, `ProgramHost.cs` (Speicherort), `auslieferung.yml`, `packaging/**`, `tools/paket-pruefen.sh`, `tests/Traders.Tests/App/SaveFileHostTests.cs`, `README.md`, `docs/arbeitspakete.md` (Statuszeile) – innerhalb #380. `Audio/**` unberührt. Startaufruf: Windows `Traders.exe`, Linux `traders`, doppelklickbar über `gamedata/dos` (laut Doku; Windows ungeprüft).

**`tools/pruefen.sh` (alle drei Läufe, `.github/` berührt), Ergebnis grün, `ENDE-MARKER rc=0`:**

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1649 | 0 | 2 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 611 | 0 | 663 |
| Pflichtlauf ohne Daten (muss scheitern) | 611 | 1038 | 2 |

**Erwartet offen, nur bestätigt:** Windows-Start der Einzeldatei (Handprobe Nutzer); OpenAL-Vorabladen und OpenAL-Lizenztexte entfallen mit #384; Runtime-Pack lokal nur Ersatz, maßgeblich der `pull_request`-Lauf.
**Akzeptierte `[APPROX]`:** keine neuen; bestehendes `[APPROX]` am `SaveFileHost` (Diskwechsel/DOS-Fehler) unverändert.
