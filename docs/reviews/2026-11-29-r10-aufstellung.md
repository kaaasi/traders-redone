# Review R10 Spur `aufstellung` (PR #295)

- **PR:** #295 · **Base:** `00a6e8d` · **Head:** `6d1edbd` (eigener Diff gegen eingemergtes `main` `94fb602`: 20 Dateien)
- **Reviewer:** Claude Opus, geplanter Lauf, frische Sitzung ohne Implementierungskontext
- **Checkout:** `git rev-parse HEAD` = `6d1edbdbe6a44e229e1b4297cced433577a3e6ee`, `git status --porcelain` leer; Originaldaten aus
  `kaaasi/traders-referenz` (`0183d15`, Hashes geprüft)

## 1. Merge-Empfehlung

**Ja** für genau `6d1edbd`. Die Aufstellungs-KI `12C8` und die Aufstellung `0535` (samt `0EDE:1EA8`/`1F3F`) stimmen in allen
gelesenen Routinen mit `T.EXE` überein (Vorzeichen, Index-Breiten, Schleifenreihenfolgen, indizierte Schreibziele). Die
Differenztests gewinnen ihre Erwartungswerte aus dem RefEmu: Original mit gestubbten bzw. echten Ausgaberoutinen, Vergleich
von ganzem DS, RNG-Zustand, Aufruffolge mit Argumenten bzw. je Rücklauf mit VRAM, DAC und CRTC. Fünf eigene Mutationen
(KI, Kern, Szene) werden rot. Alle drei Läufe von `tools/pruefen.sh` sind grün. Kein P0–P2.

Hinweis für die Merge-Prüfung (§6 Nr. 2), kein Befund des PR: Gegen das aktuelle `main` `cb8a890` (#306 eingemergt) meldet
`git merge-tree` einen Konflikt **nur in `STATUS.md`**, dem erzeugten Block. Er braucht einen Merge von `main` mit neu
erzeugtem Block. Das genügt der Delta-Prüfung „nur Merge von main“ nach §5 Nr. 4.

## 2. Befunde

Keine P0–P2. Keine P3.

Geprüft und ohne Befund (Fundstellen im Disassembly `analyse/disasm/0535.asm`, `12C8.asm`, `0EDE.asm`):

- **`12C8` ganz.** `030B`: Grenze `2EF8/20` mit `div` (vorzeichenlos), Vergleich mit `3016` per `jnc`. Quote mit `idiv`,
  gegen die Grenze per `jng`, also mit Vorzeichen. Pass 2 läuft von Ring 3 nach 0 (Ring 0 mit Schritt 4), Abbruch bei `al ≥ 6`
  per `jl`, mit Vorzeichen. Pass 3 prüft `44CE`, nicht `374C`. Alles wie in `RobotLineupAi.PlanRings`.
  `0539`: Verzögerungen als Doppelwort mit Vorzeichen > 0 (`jg`/`ja` bzw. `jl`/`jg`/`jna`). `06D6`: Zellwerte mit `cbw`
  vor `imul 1Ah`. Block mit `cbw`/`dec`/`idiv 3`, als Byte an `02EA`/`024E` übergeben, dort als Wort gelesen. Der Aufrufer
  erweitert per `cbw`; das entspricht `(sbyte)(byte)` im Port. Restprüfung per `idiv` → `dx`. Ziel als `cbw`-Wort
  nach `454A`/`4552`. `0621` und `08EA`: Vergleiche wie im Port.
- **`0535:078A`/`07CA`.** Argumentreihenfolge aller acht Zeichenaufrufe stimmt, `01AA` mit sieben Argumenten.
- **`0535:08ED` mit `0EDE:1F3F`/`1EA8`.** `157A` = 1, sieben Marken FFh (`43FE + 7p + si`). `376C`/`376E` mit
  Index `p·4` (`shl` zweimal), Hochwort 0 (`xor dx,dx`).
- **`0535:000A` mit allen Unterroutinen.** Reihenfolge Ton → `0BFD` → `00B4` → `0C88` → `3CE6` = 4 → `026C` → `0B8D` → `0329`
  → `001B` → `012B` → je Spieler `21AF:0472`/`063A` → Ton.
  `012B` prüft vor dem ersten Durchlauf, in der Reihenfolge `051F`, `071C`, `06A8`, `001B`, `0245`, `12C8:0539`, `0E9E:000E`.
  Je Spieler werden die Merker (`43F0`, `44BE`, `4894` bzw. `439D`, `44BA`, `43F0`, `44BE`, `4894`) neu gelesen. Danach folgen
  `0D04`, `06A8`, `06E9` und am Ende `0665`.
  `027A`: Byte-Addition, mit Vorzeichen geprüft (`jl`/`jng`). `0360`: Byte nullerweitert gegen Wort, `jg`/`jl`.
  `041F`: `v ≥ 0Dh` per `jc`, Art `v − 6 > 5` per `jna`, vorzeichenlos. `05E8`: `v ≥ 7` per `jc`, `40EC += v − 6` als Wort.
  `063A`: y außen, x innen, Marken ohne Obergrenze. `0AE1`: Vergleich mit `idiv 2`. `0CB3`: `·8 + 37h`/`·8 − 5` nach
  `3320`/`3322 + 1Ah·p`. `0D04`: Sprung `jnz 0D41` in die ersten Bytes von `0609` (`00 5E 5D CB`); bei Zähler ≠ 0 bleibt
  `00A5` unverändert, wie im Port.
- **Indizierte Schreibziele:** `3016`, `33DC`, `40EC` (Wort, `p·2`); `302E`/`3030` und `3786`/`3788` (Doppelwort, `p·4`);
  `3320`/`3322`/`330E`/`3324` (`p·1Ah`); `43B2`, `2E90`, `37C3` (Byte, `p`). Im Port über `Word4`/`Dword4`/`Object`/`Byte4`
  mit 16-Bit-Umlauf, übereinstimmend.
- **Eingabe und Ton.** Die Menscheneingabe läuft wie in der Anbauphase über die Tastentabelle `DS:3D47` und
  `ControlReader.ReadAll` (`0E9E:000E`) im Kern; die Szene liest nur. Ton `21A7:0054` ist ein `FieldEvent` und
  wird im Harness als Stub mit Argumenten verglichen.
- **Szene und Bildzähler.** `LineupFrameHarness` vergleicht je Rücklauf `0D73:00D3`: Bildzähler, DS, `random`-Zähler, vier
  VRAM-Ebenen, DAC, CRTC. Abbruch: `MaxFrames` im Bildharness. In `Loop_…`/`Whole_lineup_…` werden Fälle verworfen und
  gezählt, wenn der Port nach 30 000 Durchläufen bzw. 60 000 Bildern nicht fertig ist. Das Original läuft mit Befehlsbudget.
  Die Mindestzahl fertiger Fälle (≥ 20) verhindert leere Tests.
- **Erwartet offen bestätigt:** `43B2` steht weiter nur in `RobotLineupLayout.Mode`, nicht in `DgroupLayout`. Spur `kauf`
  ist auf `main` nicht gemergt; dort liegt nur `kauf-ki` #292/#306. Die Einbindung in Aufruf 18 und den Host bleibt bei
  Spur `roboter`/Spur 0 (`LineupStep` ist nirgends gebunden).

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe, ohne Option, in `nohup`; die Option `--hintergrund` kennt dieser Stand nicht):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1444 | 0 | 0 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 589 | 0 | 516 |
| Pflichtlauf ohne Daten (muss scheitern) | 589 | 855 | 0 |

Hashes, Selbsttest `fetch-reference.sh`, Architektur, `abdeckung.py --check` („aktuell“), Restore `--locked-mode`, Build
mit Warnungen als Fehler: grün. Ergebnis: **grün**. CI `linux` auf `6d1edbd`: success.

Mutationen in einem temporären Worktree, je mit `dotnet test -c Release --filter …` (Originaldaten). Grundlauf derselben
Filter ohne Mutation: 5/5 grün.

| ID | Mutation | Test | Ergebnis |
|---|---|---|---|
| M1 | `RobotLineupAi.PlanRings`: Abbruch `>= 6` → `>= 7` | `RobotLineupAiDifferentialTests.PlanRings*` | rot (2/2), „DS:44D2 original 06, port 07“ |
| M2 | `RobotLineupAi.Steer`: Bewegungsverzögerung `> 0` → `>= 0` | `…Steer_matches_the_original` | rot |
| M3 | `Lineup.Press`: Art `> 5` → `> 6` | `LineupDifferentialTests.Pressing_on_a_cell…` | rot |
| M4 | `Lineup.StepOption`: Grenze `> 3` → `> 2` | `LineupDifferentialTests.Menu_step…` | rot |
| M5 | `LineupScene` `CellTile`: y + 1 | `LineupFrameDifferentialTests.Lineup_of_four_computers…` | rot, „week 1 retrace 86: plane 0 offset 369D original 05 port 06“ |

Weitere Probe: `git merge-tree --write-tree origin/main 6d1edbd` → Konflikt nur `STATUS.md`. Disassembly gelesen:
`0535:000A–0D43`, `12C8:024E–08EA`, `0EDE:1EA8–1F77`.

**Akzeptierte `[APPROX]`:** keine neuen. **Testaufbau, kein Port:** Tastaturabstand des RefEmu im Bildharness 16 PIT-Takte.
Das ist nachvollziehbar, damit Make und Break in einer Rücklaufwarte ankommen.

**Annahmen, nicht selbst geprüft:** `21AF:045E`/`0472` setzen nur Objekt +0. Das stützt der DS-Vergleich der Tests, die
Routinen selbst habe ich nicht gelesen. Den Rest von `12C8:08EA` nach `0950` (Fall „gleich“ → 10h) habe ich nicht gelesen;
er ist durch `SteerByPass_matches_the_original` belegt.
