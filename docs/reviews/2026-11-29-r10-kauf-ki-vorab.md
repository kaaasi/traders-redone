# Review R10 Spur `kauf-ki` Teil 1 (Vorab-PR #292) – Erstreview

- **PR:** #292 · **Base:** `00a6e8d` · **Head:** `a603fbb` (geprüft: `git rev-parse HEAD` = `a603fbb3d388…`, `git status --porcelain` leer)
- **Reviewer:** Claude Opus (geplanter Lauf, frische Sitzung ohne Implementierungskontext)
- **Originaldaten:** geprüft (`kaaasi/traders-referenz` `0183d15`, Hashes grün); Disassemblierung `analyse/disasm/` aus demselben Stand

## 1. Merge-Empfehlung

**Ja** für genau Head `a603fbb`.

- `1C68:0A28`/`0AB0`/`0B02` und `150F:1B56` gegen `T.EXE` Befehl für Befehl gelesen; Port stimmt in Ablauf, Vorzeichen,
  Ganzzahldivision und 16-Bit-Indizes überein (Einzelheiten unten).
- Differenztests gewinnen alle Erwartungswerte aus dem RefEmu (`p.Call` gegen Port auf demselben DS, Vergleich `AX`, ganzes DS,
  `DS:10D2`); einzige feste Zahl ist die Stufe 25 im Volltest, zusätzlich zum RefEmu-Vergleich.
- Acht gezielte Mutationen im Port → jeweils rot. Alle drei Läufe von `tools/pruefen.sh` grün, CI `linux` auf dem Head grün.
- Erwartet offen bestätigt: Teile 2–3 offen (PR-Checkliste, Status in `docs/arbeitspakete.md`, Fortsetzung `paket/kauf-ki-2`);
  Namen `0E8F`/`0E9F`/`2F01`/`40E7` in `RobotSharedLayout.cs` als vorläufig gekennzeichnet („Names are tentative“, DATENLAYOUT „vermutet“).

## 2. Befunde

Keine P0–P2. Kein P3.

Hinweis ohne Handlungsbedarf (kein Befund): `0A28` mit `item < 8` und negativem Posten `−1864` liest das Wort bei `DS:FFFF`.
Probe (temporärer Test, `ItemPrice(ds, -1864)` gegen `p.Call(0x1C68, 0x0A28, 0xF8B8)`): RefEmu
„Instruction budget exhausted … stopped at CS:IP E000:016B“ (Segmentüberlauf, Original hängt), Port
`ArgumentOutOfRangeException`. Beide Seiten brechen ab; die Aufrufer übergeben nur kleine Postennummern. Nicht testen, nicht ändern.

### Nachvollzug gegen `T.EXE` (Besonders prüfen 1)

- **`0A28`:** `cmp word [bp+6],8` / `jnl` und `cmp …,0Ch` / `jnl` → Vergleiche mit Vorzeichen auf dem Wort ✔. Zweig < 8:
  `shl bx,1; mov si,[bx+0E8F]` ✔. Zweig < 12: `cbw` von `37AA`, Byte `[bx+2F01]`, `cmp al,FF`, sonst `cbw; shl ax,1;
  sub si,[bx+0E9F]` (Vorzeichenerweiterung des besessenen Postens) ✔. Sonst `add al,F4` (nur unteres Byte), `cbw; cwd; idiv 7`,
  `shl dl,1` (Rest, Byte), `cbw; imul 4Bh`, zweites `idiv 7` → Quotient als Wort an `0AB0`, `sub si,di` ✔.
  Ladebildwerte `0E8F[8..11]` = 90, 190, 380, 660 per RefEmu-Probe bestätigt (`LoadOnly`, DS gelesen); `2F01[0..3]` = 0.
- **`0AB0`:** `cbw(37AA)·6` (`imul`, unteres Wort) + `slot<<1` → `bx`; Bytes `[bx+43CE]`/`[bx+43CF]` mit `ah=0`, `idiv 10`,
  Summe, `imul 4Bh` (unteres Wort) ✔.
- **`0B02`:** gleiche Indizes; **jedes** Byte einzeln `/10` (`idiv`), dann Summe, `cwd; idiv 2` → `(T0+T1)/2` abgeschnitten ✔.
  Port `PartPairAverage` = `Int16Math.Div(PartTenth(0)+PartTenth(1), 2)` ✔.
- **`1B56`:** `cbw(37AA)`, `shl ax,1` ×2, `cmp word [bx+376C],5` / **`ja`** (ohne Vorzeichen) ✔; Nullzweig
  `mov byte [bx+40E7],0` ✔; sonst `[bx+43D0]/10` `shl` ×2, plus `43D1`/`43D2`/`43D3` je `/10`, `idiv 7`, `mov [bx+40E7],al` ✔.
- **Geschriebene Adressen:** `0A28`/`0AB0`/`0B02` schreiben nur Stapel (`[bp-1..-3]`, push/pop); `1B56` einzig indiziert
  `[bx+40E7]` (Byte) in beiden Zweigen – im Befund und im DATENLAYOUT genannt ✔.

### Aufrufer (Besonders prüfen 2)

`grep` der Ferraufrufe in `analyse/disasm/*.asm` (plus `push cs`/Nahaufrufe in `1C68`):

| Ziel | Aufrufstellen |
|---|---|
| `1C68:0A28` | `16D6:0125`, `030D`, `0587`; `1C68:059C`, `0726`, `07AF`, `08EF`, `091C` |
| `1C68:0AB0` | nur `1C68:0A9C` (in `0A28`) |
| `1C68:0B02` | `16D6:08A5`; `1C68:0E91` (`push cs` + Nahaufruf in `0E87`); `0EDE:175B`, `17C1` |
| `150F:1B56` | `16D6:0151`; `0EDE:053B`, `1801` |

Spurmeldung bestätigt: `16D6` ruft `0A28`, `0B02` und `1B56`, **nicht** `0AB0`. Die Zeile der Schnittstellentabelle in
`docs/arbeitspakete.md` Z. 60 („`0A28`/`0AB0` von `16D6`“) ist damit ungenau – Sache der Leitstelle, kein Befund gegen den PR
(der PR nennt die Abweichung selbst).

### Tests (Besonders prüfen 3)

- Erwartung aus dem RefEmu: `RobotHelpersDifferentialTests.cs` ruft für jeden Fall erst `p.Call`, dann den Port auf einer
  Kopie desselben DS ✔. Fester Zufallsstartwert je Test, keine Schleife mit Abbruchbedingung (kein Endlosrisiko).
- Grenzfälle: Spieler 0–4 und negativ (1/12), Posten 7/8, 11/12, 18/19, 32/33, `±32767`, `−32768`, Byteüberlauf 139/140,
  267/268; Schwelle 0/5/6/`7FFF`/`8000`/`FFFF`; `2F01` = `FF`, 0–3, `80`–`FE`; Teilebytes `n·10`, `n·10+9`, 0–255 ✔.

## 3. Ausgeführte Prüfungen

| Prüfung | Befehl | Ergebnis |
|---|---|---|
| Zugriff | `git ls-remote …/traders-redone HEAD`, `…/traders-referenz HEAD` | beide erreichbar |
| Einrichtung | `fetch-reference.sh original`, `disasm`; `setup-workspace.sh` | ok |
| Volle Prüfung | `tools/pruefen.sh` (alle drei Läufe) auf `a603fbb` | **Ergebnis: grün** |
| CI | Check-Runs `a603fbb` | `linux` success, übrige skipped |
| Mutationen | temporärer Worktree, `dotnet test --filter RobotHelpersDifferentialTests` | unverändert 5/5 grün; alle 8 rot (s. u.) |

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1400 | 0 | 0 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 589 | 0 | 473 |
| Pflichtlauf ohne Daten (muss scheitern) | 589 | 811 | 0 |

Architektur, Abdeckung („Abdeckung aktuell.“), Hashes, Restore `--locked-mode`, Build ohne Warnungen und Markerprüfung grün.

Mutationen in `src/Traders.Core/Robots/Shared/RobotHelpers.cs` (je einzeln, danach zurückgesetzt):

| ID | Mutation | rote Tests |
|---|---|---:|
| M1 | `0B02`: Bytes erst summieren, dann `/10` | 1 |
| M2 | `0A28`: `item <= 8` statt `< 8` | 1 |
| M3 | `0A28`: Rest von `(byte)t` statt `sbyte` | 1 |
| M4 | `1B56`: Schwelle `< 5` statt `<= 5` | 1 |
| M5 | `0AB0`: Faktor 76 statt 75 | 2 |
| M6 | Teilebyte mit Vorzeichen gelesen | 3 |
| M7 | `1B56`: Spielerindex `p & 3` statt 16-Bit `40E7 + p` | 1 |
| M8 | `0A28`: `item − 12` geklemmt statt unteres Byte | 1 |

Dazu die Gegenproben der Spur laut PR (nicht wiederholt, durch M3/M4/M6 abgedeckt).

**Akzeptierte `[APPROX]`:** keine (keine neuen im Diff).
**Annahmen (nicht belegt):** Bedeutung der Kaufposten, „Upgrade“-Gruppe 8–11 und `BattleLevel` – laut PR vermutet, Klärung in Teil 2.
Gemeinsame Dateien: `STATUS.md` nur erzeugter Block (`abdeckung.py` aktuell), `DATENLAYOUT.md` additiver Abschnitt,
`arbeitspakete.md` nur die eigene Statuszeile – im PR begründet.
