# Review PR #435 – `ci-aufteilen` (CI-Lauf auf Matrix-Jobs aufgeteilt, Sammeljob `linux`, Zählprüfung)

- **Head:** `453d1f48dc7b342b0645c9e314e7e8ffd4048aa3` · **Base:** `7c725bb1f70a6311e05dfa5a27df1845a3fb7751` · Erstreview, geplanter Lauf,
  frische Sitzung ohne Mitarbeit am PR. Workflow-Änderung vom Nutzer am 13.12.2026 freigegeben (laut Auftrag).
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`228d7bf`, Hashes
  durch `tools/pruefen.sh` geprüft). SDK 10.0.402.

## 1. Merge-Empfehlung: **ja** für genau diesen Head

- Zählprüfung und Sammeljob verhalten sich wie beschrieben: fehlender, doppelter oder überzähliger Test macht `ci-teile.py pruefen` rot
  (Belege B-1 bis B-4); `linux` hängt an `needs.tests.result == success` **und** an der Zählung.
- Alle bisherigen Prüfungen laufen in jedem Teil-Job vor den Tests weiter (Pflichtlauf, Marker und Lauf ohne Daten im Job `ohne-daten`).
- CI auf dem PR-Head grün (Teile 1–4, `ohne-daten`, `linux`); lokal alle drei Läufe grün. Offen nur P3.

## 2. Befunde

| ID | Prio | Stelle | Befund und Beleg |
|---|---|---|---|
| B-5 | P3 | `tools/pruefen.sh` (`--teil`-Auswertung, Zeile mit `TEIL="${1:-}"`) | `--teil` ohne Wert startet still den **Gesamtlauf** (leerer String = keine Teilauswahl). Beleg: `tools/pruefen.sh --teil` gibt `Protokolle: …` und `== Originaldateien …` aus statt Exit 64 (bei mir nach 2 Zeilen per `head` abgebrochen). Falsche Werte (`5`, `x`) und `--teil 1 --schnell` enden korrekt mit Exit 64. Fix: nach `shift` auf leeres `$1` prüfen. |
| B-6 | P3 | `tools/pruefen.sh` (Schritt „Python-Tests der Werkzeuge“) | Das Log von `pruefen.sh` enthält jetzt viermal `FEHLER: …` aus den absichtlich roten Fällen von `tests/tools/test_ci_teile.py`, obwohl der Schritt grün ist (Lauf endet `rc=0`). Verwirrt beim Lesen von Logs; Ausgabe im Test unterdrücken. |
| B-7 | P3 | `tools/pruefen.sh` (`TEIL_MUSTER_*`) | Lastverteilung ungleich, Engpass ist Teil 3 (AI/Phasen/Katastrophen, 278 Tests) 22 min, Teil 1 und 2 je 15 min, Teil 4 (1149 Tests) 12 min. Keine Lücke, nur Hinweis für spätere Verteilung (`TEIL_MUSTER_*`). |
| B-8 | P3 (Annahme) | `build.yml` | Die SHA-Pins von `upload-artifact`/`download-artifact` (Kommentar `v5`) konnte ich nicht gegen das Tag prüfen (Repos `actions/*` liegen außerhalb des Sitzungszugriffs). Beide Actions laufen in der CI; offizielle Actions, keine neuen NuGet-Pakete (keine Lock-/`csproj`-Änderung im Diff). |

Keine P0–P2.

### Gegenproben zu den Prüfpunkten

- **B-1 Zählprüfung, Grundlage:** Listen aus `dotnet test --list-tests --filter "$(teil_filter n)"` mit den echten Mustern aus `pruefen.sh`
  (Funktion unverändert herausgelöst): 178 + 152 + 278 + 1149 = 1757 = Gesamtliste, keine Überschneidung (`sort | uniq -d` leer).
  `ci-teile.py pruefen` → `ok: jeder Test genau einmal`, rc 0. Gleiche Zahlen in der CI-Zusammenfassung von `linux`.
- **B-2 Test doppelt (Filter gedoppelt):** `Traders.Tests.Ai.` zusätzlich in `TEIL_MUSTER_1` → Teil 1 hat 266 statt 178 Tests,
  `ci-teile.py pruefen` → `FEHLER: 0 fehlende, 88 überzählige oder doppelte Tests`, rc 1.
- **B-3 Test doppelt (Rest nimmt Teil 3 mit):** Schleife des Rests um einen Teil verkürzt → Teil 4 hat 1427 statt 1149 Tests →
  `FEHLER: 0 fehlende, 278 überzählige …`, rc 1.
- **B-4 Test fehlt:** erste Zeile aus Teil 4 gestrichen → `FEHLT (1x): Traders.Tests.AssetTests.All_vga_pictures_load_with_full_atlas`, rc 1.
  Zusätzlich lehnt der Sammeljob fehlende Teillisten, zu viele Listen und eine Mischung aus Lauf mit/ohne Daten ab (Lesen von `build.yml`
  und `test_ci_teile.py`, 6/6 grün: `python3 -I tests/tools/test_ci_teile.py`).
  Grenze: Die Proben liefen auf `--list-tests`-Listen, nicht auf CI-TRX (Artefakt-Download war im Lauf vom Proxy gesperrt, nicht umgangen).
  Der Dispatch-Lauf (`49160927518`) und der PR-Lauf (`49171809812`) zeigen beide `Tests je Teil: 178 + 152 + 278 + 1149 = 1757; erwartet 1757`.
  Randfälle ohne Rot: ein Teil, dessen Filter nichts trifft, ist nur durch die Zählung sichtbar; so gewollt, Rest ist per Konstruktion der Rest.

## 3. Ausgeführte Prüfungen

- **Merge-Prüfung/Doku (Punkt 3):** Jobnamen in `AGENTS.md` §5 und `zusammenarbeit.md` §6 Nr. 3/4 (`tests (1)`…`tests (4)`, `tests (ohne-daten)`,
  `linux`) stimmen mit `build.yml` und den echten Check-Run-Namen überein. Nebenbefund: im Entwurfszustand erscheint der Check
  `tests (${{ matrix.teil }})` als `skipped` (Matrixname nicht aufgelöst, nur Anzeige); `linux` ist dann ebenfalls `skipped`, wie vorher.
- **`tools/pruefen.sh --teil`:** `5`, `x`, `1 --schnell` → Exit 64 mit klarer Meldung; sonst wie B-5. Gesamtlauf ohne Option unverändert
  (Diff berührt nur Optionsparsing, `FILTER` und die drei `lauf`-Aufrufe; Tabelle und Marker identisch).
- **CI auf dem Head** (Lauf `49171809812`, `pull_request`, Start 22:20 UTC): `tests (1)` 14,5 min, `tests (2)` 14,5 min, `tests (3)` 22 min,
  `tests (4)` 12 min, `tests (ohne-daten)` 1,5 min, `linux` 8 s; alle `success`. Vorher ein Dispatch-Lauf auf demselben Head, ebenfalls grün.
  (Vorgänger: ein Lauf ca. 135 min laut Kommentar im Workflow.)
- **`tools/pruefen.sh` (lokal, alle drei Läufe, `ENDE-MARKER rc=0`):**

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1749 | 0 | 8 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 617 | 0 | 742 |
| Pflichtlauf ohne Daten (muss scheitern) | 617 | 1132 | 8 |

  Schritte davor grün: Hashes, Selbsttest `fetch-reference.sh`, Architekturgrenzen, Abdeckung, Python-Tests, Restore `--locked-mode`,
  Build mit Warnungen als Fehler, Marker. 1749 + 8 = 1757 = Zählung der CI.
- **Akzeptierte `[APPROX]`:** keine neuen (kein Quelltext geändert). Annahmen getrennt: B-8 (Pins), Randfall „Filter trifft nichts“.
