# Review R12 Spur 2 `auslieferung` – PR #366

Reviewer: Claude Opus (geplanter Lauf, frische Sitzung ohne Mitarbeit am PR) · Base `7e62954` · Head `78a7244`
(`git rev-parse HEAD` = `78a724475606886e2eadef59ecc53c9bd3019f78`, `git status --porcelain` leer) · Originaldaten geprüft
(`fetch-reference.sh original`, Referenz `0183d15`).

## 1. Merge-Empfehlung

**Ja** für genau `78a7244`. Alle drei Läufe von `tools/pruefen.sh` sind grün. CI auf dem Head ist grün (`build.yml` linux,
`auslieferung.yml` mit `bauen (win-x64)` und `bauen (linux-x64)`). Alle drei Gegenbeispiele sind rot bzw. erkannt. Der Workflow
hält die verlangten Grenzen ein. Die Befunde sind P3 und kein Merge-Hindernis. B-1 sollte die Leitstelle vor dem ersten
`workflow_dispatch` kennen.

Erwartet offen, bestätigt: Der Release- und der Lösch-Job lassen sich erst nach dem Merge per `workflow_dispatch` von `main`
prüfen. Im PR-Lauf sind `pruefen-eingaben`, `release` und `loeschen` übersprungen. Der Windows-Start bleibt Handprobe des Nutzers.

## 2. Befunde

**B-1 (P3): Die Tag-Prüfung lässt mehr zu als die Ausnahme in `AGENTS.md` §6.**
[auslieferung.yml#L59](https://github.com/kaaasi/traders-redone/blob/78a7244/.github/workflows/auslieferung.yml#L59)
Die Ausnahme erlaubt nur `v0.9` und `v*-probe*`. Der Regex `^v[0-9]+\.[0-9]+(-probe[0-9]*)?$` nimmt jede `v<a>.<b>` an.
Probe: `printf '%s' <tag> | grep -Eq '<regex>'` → `v1.0`, `v0.10`, `v2.3-probe7` akzeptiert; `v0.9.1`, `claude-werkzeuge`
abgelehnt. Der Kopfkommentar (L6) sagt „only v0.9 and the probe tags“. Folge: Ein Tippfehler bei der Eingabe legt einen Tag
außerhalb der Ausnahme an. Vorschlag: `^v0\.9(-probe[0-9]+)?$`, später je Version anpassen.

**B-2 (P3, Verdacht): Der Release-Job bestimmt den Ziel-SHA neu statt aus dem gebauten Stand.**
[auslieferung.yml#L132](https://github.com/kaaasi/traders-redone/blob/78a7244/.github/workflows/auslieferung.yml#L132),
[#L146](https://github.com/kaaasi/traders-redone/blob/78a7244/.github/workflows/auslieferung.yml#L146)
`bauen` und `release` checken `inputs.ref` je für sich aus. `--target` ist `git rev-parse HEAD` im Release-Job. Ist `ref` ein
Branch und bewegt er sich zwischen den Jobs (z. B. ein Merge auf `main`), zeigt der Tag auf einen anderen Commit als die ZIPs.
Codelesen: Kein Job-Output überträgt den SHA (`grep -n "outputs" auslieferung.yml` → nur `ver`). Nicht ausgeführt, weil Dispatch
erst nach dem Merge möglich ist. Vorschlag: den SHA in `bauen` als Job-Output setzen und im Release-Job auschecken bzw. als
`--target` nutzen. `ref` erlaubt außerdem Stände außerhalb von `main`; das ist laut Plan so gewollt.

**B-3 (P3): `actions/download-artifact@v5` ist nicht per SHA gepinnt.**
[auslieferung.yml#L135](https://github.com/kaaasi/traders-redone/blob/78a7244/.github/workflows/auslieferung.yml#L135)
Alle übrigen Actions im Repo sind per SHA gepinnt (`grep -n "uses:" .github/workflows/*.yml`). Dieser Job hat
`contents: write`. Der Kommentar nennt den Grund. Vorschlag: den SHA in einem Folgelauf nachtragen, z. B. aus dem Log des
ersten Dispatch-Laufs („Download action repository … SHA:“).

**B-4 (P3): Die Suchreihenfolge ohne Pfad ist in `LIESMICH.txt` unvollständig.**
[LIESMICH.txt#L19](https://github.com/kaaasi/traders-redone/blob/78a7244/packaging/LIESMICH.txt#L19) gegen
[Program.cs#L18](https://github.com/kaaasi/traders-redone/blob/78a7244/src/Traders.App/Program.cs#L18).
Das Programm sucht `gamedata/dos` erst ab dem Programmordner und danach ab dem aktuellen Arbeitsordner. Den zweiten Ort nennt
die Datei nicht. Für Tester ist das harmlos (Pfadangabe ist der Normalweg); ein Satz genügt.

**B-5 (P3, Verdacht, keine Rechtsberatung): Volltext der LGPL (OpenAL Soft) nicht im Paket.**
[LIZENZEN.txt#L13-L17](https://github.com/kaaasi/traders-redone/blob/78a7244/packaging/LIZENZEN.txt#L13-L17)
Die Datei verweist für die LGPL nur auf Links. LGPL-Lizenzen verlangen in der Regel, dass ihr Text der Weitergabe beiliegt.
Ob MonoGame.Library.OpenAL eine Lizenzdatei mitbringt, die `publish` kopiert, ist nicht geprüft: Das CI-Artefakt war aus der
Sitzung nicht ladbar (Blob-Host vom Proxy gesperrt), lokal fehlen die Runtime-Packs für `--self-contained`. Vorschlag: vor dem
Release `v0.9` die Liste der ZIP-Dateien ansehen und LGPL-Text ggf. ergänzen.

Keine weiteren Befunde. Geprüft und ohne Beanstandung:

- **Workflow (1):** `pull_request` baut und prüft nur. `pruefen-eingaben` bricht ab, wenn `github.ref` ≠ `refs/heads/main`.
  `bauen` läuft dann nicht (`!failure()`), `release`/`loeschen` nicht (implizites `success()`). Die Rechte sind oben
  `contents: read`; `contents: write` gibt es nur in `release` und `loeschen`. Eingaben gehen über `env` und werden nicht in Skripte
  interpoliert. Checkout mit `persist-credentials: false`. Kein `TRADERS_REFERENZ_TOKEN` und kein Zugriff auf
  `traders-referenz`. `loeschen` ruft `gh release delete … --cleanup-tag` auf und entfernt damit Release und Tag. Verbrauch: nur
  `ubuntu-24.04`, PR-Lauf 2 × ≈ 1 min (Logs: 19:05:32–19:06:25), Pfadfilter und `cancel-in-progress` für PRs. Anders als
  `build.yml` laufen auch Draft-PRs; bei diesem Umfang ist das unerheblich.
- **Paket (2):** Lokal `dotnet publish -r linux-x64 --self-contained false` (Runtime-Packs fehlen im Offline-Spiegel), ZIP wie
  im Workflow. Entpackt liefert `traders --version` → `Traders Redone 0.9.0`, rc 0. Inhalt: 16 Dateien, nur
  `Traders.{App,Assets,Audio,Core,Presentation,Vga}`, MonoGame, NVorbis, SDL2, OpenAL. Kein RefEmu, keine Tests, keine xUnit.
  CI-Log `bauen (linux-x64)`: „Paketprüfung grün … (203 Dateien, linux-x64)“ und `Traders Redone 0.9.0`; `win-x64`: 203 Dateien grün.
  `LIESMICH.txt` stimmt mit `HostArguments.Parse` überein: `--scale` 1–8, Standard 3; `--aspect`; `--ohne-roboter`;
  `--original-roboter` (die letzte Option zählt); `--original-ende`; `--frames`; `--version`. Abweichungen: Menü nach
  Partie-Ende (F3 = B) und `--ohne-roboter`. Speicherort `SAVEGAME.DAT` im Datenordner (`ProgramHost.cs` L541). Das Label
  `v0.9-test` existiert.
- **Dateigrenzen (3):** Alle 15 Dateien liegen in den Grenzen von Spur 2. `docs/arbeitspakete.md` ist nur der eigene
  Statusabsatz. `AGENTS.md` ändert nur den Tag-Punkt in §6. `HostGame.cs` ändert nur `Window.Title` (L80, L127–131); die frühere
  Debug-Anzeige im Titel entfällt. `Directory.Build.props` bekommt nur `<Version>`. Kein Konflikt mit `main` (Base = `main`).

## 3. Ausgeführte Prüfungen

| Prüfung | Ablauf | Ergebnis |
|---|---|---|
| Paketprüfung, Kontrolle | lokales Paket (s. o.), `tools/paket-pruefen.sh <Ordner> linux-x64` | grün, rc 0 |
| … `T.EXE` eingeschleust | `cp gamedata/dos/T.EXE <paket>/` | **rot** „Name eines Originals: T.EXE“ |
| … `t.exe` mit fremdem Inhalt in Unterordner | `echo x > sub/t.exe` | **rot** (Name, unabhängig von Groß/Klein) |
| … `E-MENU.PP` / `foo.pp` (eigener Inhalt) | Kopie bzw. `echo x` | **rot** (Name bzw. Endung `.PP`) |
| … Original unter anderem Namen | `TRADMENU.CMF`→`daten.bin`, `T.EXE`→`traders.dat`, `FONTS.PP`→`sub/x` | **rot** „Prüfsumme eines Originals“ (alle drei) |
| … `ENGLISCH.TXT`, Amiga-ZIP-Name | Kopie bzw. Leerdatei | **rot** (Name) |
| … `LIESMICH.txt` fehlt | entfernt | **rot** „Pflichtdatei fehlt“ |
| … als ZIP | `T.EXE` als `x.bin` gezippt | **rot** „Prüfsumme eines Originals: x.bin“ |
| #341 M1c | `yield return MenuWait.Retrace;` vor `Release(MenuKeys.Enter)` in `SettingsLoop`, Filter `HostSettingsNewGameDifferentialTests`, `TR_REQUIRE_GAMEDATA=1` | **rot** 3/3 („host frame 226/230: a core wait without a retrace that is no key poll (Retrace), key held“) |
| #341 M1d | dasselbe am Anfang von `SettingsMenu` | **rot** 3/3 („host frame 46 …“) |
| #341 ohne Mutation | derselbe Filter | grün 3/3 |
| #342 Erkennung | `test_method_names(HostArgumentsTests.cs)` | `The_version_switch_is_on_only_with_version` (Attribute mit `new string[0]`, `new[] {…}`) erkannt |
| #342 Gegenprobe | `ATTRIBUTE` auf alten Ausdruck `\[[^\]\n]*\]` zurück | Selbsttest **rot** („erwartet A, B, C, D, E, erhalten ['A', 'B', 'C']“), `abdeckung.py` rc 1; Head rc 0 |
| #342 Vollständigkeit | alle `tests/**/*.cs`: alt / neu / grobe Zählung `[Fact|Theory|GameData…]` | 817 / 821 / 821 (neu gefunden: 4 Theorien mit `new[]` in `InlineData`) |
| CI am Head | `gh api …/commits/78a7244/check-runs` | `linux` (build.yml) success; `bauen` win/linux success; übrige übersprungen |
| `--version` | entpacktes lokales Paket | `Traders Redone 0.9.0`, rc 0 |

`tools/pruefen.sh --hintergrund` (alle drei Läufe), Log endet mit `ENDE-MARKER rc=0`, „Ergebnis: grün“. Hashes, Architektur,
Abdeckung, Restore `--locked-mode` und Build ohne Warnungen bestanden.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1638 | 0 | 0 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 601 | 0 | 660 |
| Pflichtlauf ohne Daten (muss scheitern) | 601 | 1037 | 0 |

Markerbericht: `[ORIGINAL]` 1088, `[APPROX]` 54. Der PR fügt keine neuen Marker hinzu, also keine neuen `[APPROX]` zu
akzeptieren.

**Annahmen / nicht ausgeführt:** Der Release-, der Lösch- und der Eingabe-Job sind nicht gelaufen; das geht erst nach dem
Merge. Das self-contained Paket ist nur über das CI-Log geprüft, das Artefakt war nicht ladbar. Der Windows-Start bleibt
Handprobe. Die Reflexion auf `MainMenuProgramStep._run` im Test (#341) ist zerbrechlich, scheitert bei Umbenennung aber laut
(`InvalidOperationException`); das ist akzeptiert.
