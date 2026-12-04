# Review R12 Fixlauf `fix/auslieferung-p3` – PR #378 (Issue #374)

Reviewer: Claude Sonnet (geplanter Lauf, frische Sitzung ohne Mitarbeit am PR) · Base `34fe287` · Head `e4367b3`
(`git rev-parse HEAD` = `e4367b3725e33880c16d22b5c35a6e8be28dcbc3`, `git status --porcelain` leer) · Originaldaten geprüft
(`fetch-reference.sh original`, Referenz `0183d15`).

## 1. Merge-Empfehlung

**Ja** für genau `e4367b3`. B-1 bis B-5 aus `2026-12-03-r12-auslieferung.md` sind umgesetzt. Alle drei Läufe von
`tools/pruefen.sh` sind grün. Der `pull_request`-Lauf von `auslieferung.yml` ist grün (`bauen (win-x64)`, `bauen (linux-x64)`
success; `ziel`, `pruefen-eingaben`, `release`, `loeschen` übersprungen wie vorgesehen). Die Gegenbeispiele verhalten sich wie
verlangt. Befund: eine P3-Anmerkung, kein Merge-Hindernis.

Erwartet offen, bestätigt: B-2/B-3 im Release-Pfad sind erst per Probe-Release nach dem Merge belegbar (im PR-Lauf ist `ziel`
übersprungen). OpenAL-Soft-/LGPL-Text im Paket ist vorübergehend (fällt mit #379 weg); dazu kein Befund. Hinweis: Der
Leitstellen-Kommentar in #374 (23:11) wollte den Text in diesem Lauf nicht; der Auftrag dieses Reviews nennt ihn ausdrücklich als
vorübergehend, deshalb nicht beanstandet.

## 2. Befunde

**B-1 (P3, Verdacht): Dem MS-PL-Text fehlt die Urheberzeile des MonoGame-Teams.**
[MONOGAME-MS-PL.txt#L1](https://github.com/kaaasi/traders-redone/blob/e4367b3/packaging/lizenzen/MONOGAME-MS-PL.txt#L1),
[LIZENZEN.txt](https://github.com/kaaasi/traders-redone/blob/e4367b3/packaging/LIZENZEN.txt)
Die Datei enthält den reinen Lizenztext, `LIZENZEN.txt` nennt für MonoGame keinen Rechteinhaber (bei SDL2 und NVorbis steht
einer). Das NuGet-Paket `monogame.framework.desktopgl 3.8.6` bringt keine Lizenzdatei, nur `<license type="expression">MS-PL`
in der `.nuspec` (`grep -i licen *.nuspec`); die Urheberzeile aus dem MonoGame-Repository konnte ich nicht gegenlesen
(Repo außerhalb des Zugriffs). Keine Rechtsauslegung; nur Hinweis, die Zeile vor `v0.9` aus dem Projekt zu übernehmen.

Keine weiteren Befunde.

## 3. Ausgeführte Prüfungen

**(1) B-1–B-5 gegen den Head**

| Punkt | Prüfung | Ergebnis |
|---|---|---|
| B-1 Tag-Regex | `printf '%s' <tag> \| grep -Eq '^v0\.9(-probe[0-9]+)?$'` (Regex aus L59) | abgelehnt: `v1.0`, `v0.10`, `v2.3-probe7`, `v0.9.1`, `v0.9-probe`; angenommen: `v0.9`, `v0.9-probe2` |
| B-2 Ziel-SHA | Diff/`grep needs\.` | Job `ziel` (L65–84): `git rev-parse HEAD`, Format `^[0-9a-f]{40}$`, Output `sha`. `bauen` L99, `release`-Checkout L155 und `--target "$SHA"` L166 nutzen nur diesen Output; Release-Job bricht ab, wenn `HEAD` ≠ `$SHA`. `ziel` läuft nur bei Dispatch ohne `loeschen`; `bauen` hat `!cancelled() && !failure()`, im PR-Lauf mit `ref: ''` – CI bestätigt (`bauen` success) |
| B-3 Pin | `grep uses: .github/workflows/*.yml` | `download-artifact@634f93c…0335ce0 # v5`; alle 17 `uses:` per SHA gepinnt. SHA gegen Log Lauf 47206482046, Job `release`: „Download action repository 'actions/download-artifact@v5' (SHA:634f93cb…)“ – gleich |
| Rechte | `grep permissions/contents` | oben `contents: read`; `contents: write` nur in `release` (L150) und `loeschen` (L181); `ziel` ohne Zusatzrechte, `persist-credentials: false` |
| B-4 | `LIESMICH.txt#L19-L20` gegen `Program.cs#L18` | `Directory ?? FindOriginalDos() ?? FindOriginalDos(Environment.CurrentDirectory)`; Text nennt Programmordner, dann Arbeitsordner – stimmt |
| B-5 | `paket-pruefen.sh` `LICENSE_FILES` | siehe Gegenbeispiele; CI-Log: `cp -r packaging/lizenzen`, „Paketprüfung grün … (210 Dateien)“ für beide RIDs, `Traders Redone 0.9.0` |

**Gegenbeispiele (Paketprüfung)**, lokales Paket mit `LIESMICH.txt`, `LIZENZEN.txt`, `THIRD_PARTY.md`, `lizenzen/*`, Attrappe `traders`:

| Fall | Ergebnis |
|---|---|
| vollständig | grün, rc 0 (11 Dateien) |
| ohne `lizenzen/SDL2-zlib.txt` / `NVORBIS-MIT.txt` / `OPENAL-SOFT-LGPL-2.1.txt` | je **rot** „Pflichtdatei fehlt oder ist leer“, rc 1 |
| ohne Ordner `lizenzen/` | **rot**, alle 7 Dateien einzeln gemeldet |
| ohne `LIZENZEN.txt` / `THIRD_PARTY.md` / `LIESMICH.txt` | je **rot** |

**(2) Lizenztexte, Wortlaut/Herkunft (keine Rechtsauslegung)**

| Datei | Herkunft/Vergleich | Ergebnis |
|---|---|---|
| `SDL2-zlib.txt` | `diff` gegen `monogame.library.sdl/2.32.10.2/LICENSE.txt` | identisch |
| `NVORBIS-MIT.txt` | `diff` gegen `nvorbis/0.10.4/LICENSE` | identisch bis auf entferntes BOM in Zeile 1 |
| `OPENAL-BSD-3-Clause-Anteile.txt` | `diff` gegen `monogame.library.openal/1.24.3.4/LICENSE` | identisch |
| `DOTNET-MIT.txt` | `diff` gegen `dotnet/LICENSE.txt` der SDK-Installation 10.0.402 | identisch |
| `DOTNET-THIRD-PARTY-NOTICES.txt` | `diff` gegen `dotnet/ThirdPartyNotices.txt` | identisch (1451 Zeilen); das Laufzeitpaket für `--self-contained` liegt offline nicht vor, daher nur SDK-Stand |
| `OPENAL-SOFT-LGPL-2.1.txt` | `diff` gegen `/usr/share/common-licenses/LGPL-2.1` (Debian, GNU-Text) | identisch (502 Zeilen) |
| `MONOGAME-MS-PL.txt` | Lesen gegen den bekannten OSI-Text der Ms-PL (Abschnitte 1, 2(A)(B), 3(A)–(E)) | Wortlaut stimmt; kein maschineller Vergleich möglich (kein Zugriff auf opensource.org), Paket enthält keine Datei (B-1) |

**(3) Dateigrenzen:** 12 Dateien: `auslieferung.yml`, `paket-pruefen.sh`, `packaging/LIESMICH.txt`, `LIZENZEN.txt`,
`packaging/lizenzen/*` (7 neue), `THIRD_PARTY.md` (nur ein Verweisabsatz). Kein Eintrag unter `src/`, `tests/`, `docs/`,
`AGENTS.md`. Issue #374 enthält keine ausdrückliche Dateiliste; die Änderungen decken genau B-1–B-5. Base `34fe287` ist ein
Vorfahre von `main`; PR mergebar.

**(4) `tools/pruefen.sh --hintergrund` (alle drei Läufe)**, Log endet mit `ENDE-MARKER rc=0`, „Ergebnis: grün“. Hashes, Selbsttest
`fetch-reference.sh`, Architektur, Abdeckung, Restore `--locked-mode` und Build ohne Warnungen bestanden.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1638 | 0 | 0 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 601 | 0 | 660 |
| Pflichtlauf ohne Daten (muss scheitern) | 601 | 1037 | 0 |

CI am Head: `Build` (linux) success, `Auslieferung` (pull_request) success. Markerbericht: `[ORIGINAL]` 1088, `[APPROX]` 54; der PR
berührt keinen Code, also keine neuen `[APPROX]` zu akzeptieren.

**Annahmen / nicht ausgeführt:** Release-/Lösch-Pfad (`ziel` → `release`) nicht gelaufen, erst per Probe-Release nach dem Merge
belegbar. Self-contained Laufzeit-Notices nur über den SDK-Stand verglichen. Der MS-PL-Wortlaut beruht auf dem Lesen gegen den
bekannten Text, nicht auf einem Download.
