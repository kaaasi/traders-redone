# Review R11 Spur `kampf-ki` Teil 1 – Vorab-PR (PR #334)

Geprüfter Head `763524e` (Base `5080b75`), Checkout nachgewiesen: `git rev-parse HEAD` = `763524e1…`, `git status --porcelain`
leer. Originaldaten geprüft (`traders-referenz` `0183d15`, `fetch-reference.sh original`, Disassembly lokal mit
`tools/segmap.py`). Reviewer: Claude Opus, eigene geplante Sitzung, nicht am PR beteiligt.

## 1. Merge-Empfehlung

**Ja** für `763524e`. Alle sieben Einsprünge (`000B`, `1736`, `1774`, `18A0`, `18F1`, `1A8E`, `1AD8`, `1BFE`) habe ich Befehl für Befehl
gegen `T.EXE` gelesen; der Port deckt sich in jedem Zweig, jeder Vorzeichenwahl und jeder Indexbreite. Die Differenztests gewinnen
ihre Erwartung ausschließlich aus dem RefEmu (Far-Call, ganzes DS, `DS:10D2`, Zahl der Ziehungen, AL/AX). 27 gezielte
Mutationen, darunter alle vier geforderten Gegenproben, machen die Tests rot. `tools/pruefen.sh` (alle drei Läufe) ist auf genau diesem Head grün, CI `linux` grün. Keine P0–P2.

## 2. Befunde

Code auf dem Head: [CombatAiTargets.cs@763524e](https://github.com/kaaasi/traders-redone/blob/763524e10522730b04ef2228bf30790877761a99/src/Traders.Core/Ai/Combat/CombatAiTargets.cs),
Tests [CombatAiTargetsDifferentialTests.cs@763524e](https://github.com/kaaasi/traders-redone/blob/763524e10522730b04ef2228bf30790877761a99/tests/Traders.Tests/Ai/Combat/CombatAiTargetsDifferentialTests.cs).

Keine P0–P2. Abgleich gegen das Disassembly (`/tmp/segmap/disasm/150F.asm`):

- **`000B`:** elf Bytespeicher `[si+…]` mit `si` = Wortargument ohne `cbw` (`150F:000F`–`0044`) = `ResetOrders` (Index unverändert).
- **`1736`:** Bytezähler `[bp-1]` 0…3 (`cmp 3; jng`), `0840[i]` = 1, `3CE2[i]` vs. `[bp+6]` als Byte, `000B(cbw i)` = `DropTarget`.
- **`1774`:** `cbw` auf Lowbyte p (`1779`), `40E7` beidseitig `cbw`, `inc ax`, `jng` (mit Vorzeichen); `376E[4p]` als Wort = 0;
  Zweige `17F8`/`1805`/`1825`/`1842`/`185A` und Übernahme `1862`–`1897` 1:1 im Port; Flag nur als Byte (`cmp byte [bp+8]`).
- **`18A0`:** `3D42[c]` mit `jna` (ohne Vorzeichen), Rückfallprobe `3CE2` bzw. `3DC7` = FFh – wie `ChooseTarget`.
- **`18F1`:** `376C[4c]` < 14h `jnc` (ohne Vorzeichen); Rang/`4BB6`/`1AD8(c)` < 3 `jnl`; `2DD4`-Zweig `1A57`–`1A83`;
  Teile `43CE`/`43CF[6c]` zero-extended `idiv 10`; genau ein `random(3)` (`198C`) vor der Schleife; Umlauf `jng 3` → 0;
  `0000:4F98` ist LMOD (`mov cx,2` in der Borland-Laufzeit, `4F89` LDIV/`4F90` LUDIV/`4FA0` LUMOD) = `LongMath.Mod`; Vergleich
  `40E7[c]` (cbw) vs. `1AD8(q)` `jnl`; `3D14[q]` cbw vs. Wort q, `40E7` als Byte `jng`; kein Abbruch nach Treffer.
- **`1A8E`:** `di` = Wortargument ohne `cbw`, `37B3[4c + q]` (`[bx+di+…]`), `cbw`, 0/1/sonst, `377C[c]` = `CanReach`.
- **`1AD8`:** sieben Marken `43FE[7q + i]`, `cmp [2EF8+2q], 10n` `jnl` (mit Vorzeichen), dann `div` (ohne), Typ `2F01[q]` `cbw`,
  −1 → `idiv 5`, sonst `imul` (untere 16 Bit, `cwd` auf AX) `idiv 4` = `Strength`.
- **`1BFE` über das Segmentende:** `segmap` endet bei `1C6E` mit `db`. Folgebytes aus `T.EXE` (Dateioffset
  `0x186F0 + 0x1C6C` = `0x1A35C`, `python3` + `ndisasm -b16 -o 0x1C6C`): `C6875C4501` `mov byte [bx+455C],1`; `EB07` → `1C7C`;
  `FEC1` `inc cl`; `80F903` / `7E98` `jng 1C14`; `5D CB` bei `1C7C`. Also `Goal[c]` = 1 und sofortiges Ende nach dem ersten
  Treffer, Bytezähler `cl` 0…3 mit Vorzeichen – wie `ChooseThreat` und der Befund (`1C7D`, Dateioffset `0x1A2EE` für `1BFE` stimmt).
- **Ziehungen:** `call 21FD:01BA` im ganzen Segment 7× (`00CC`, `00DA`, `0D27`, `1242`, `1250`, `184C`, `198C`) wie Befund/Plan;
  im Teil 1 je eine in `1774` (`184C`) und `18F1` (`198C`). Der Harness zählt die Ziehungen im RefEmu (Hook auf `21FD:01BA`) und
  vergleicht Zahl und Zustand `10D2`; da je Einsprung höchstens eine Ziehung fällt und `18A0` `18F1` höchstens einmal ruft, ist
  die Reihenfolge damit belegt.

**R11KV-1 (P3) – Gegenprobe „Feldgrenze 25 statt 26“ im Teil 1 nicht anwendbar.** Im Diff kommt keine Feldgrenze 25/26 vor
(`git diff 5080b75..763524e -- src tests | grep -E '\b(25|26|0x19|0x1A)\b'` → nur `r.Next(26)` für Markenwerte im Test). Im
Segment stehen die Grenzen in Teil-2-Routinen (`mov dx,1Ah` bei `0868`, `08FF`, `0A0A`, `0AF4`; `cmp word [bx+3C98],19h` bei
`0C3F`). Ersatzweise geprüft: Markergrenze 7 → 6 in `1AD8` → rot. Die Gegenprobe gehört in das Review von Teil 2.

**Zu Punkt (2) Abdeckung:** Aufrufer im Original: `0EDE:0477` ruft `18A0` nach `000B(c)` für jeden Computerspieler (`0EDE:0458`
ff.), also mit `3CE2[c]` = `3DC7[c]` = FFh – Teilmenge der Zufallszustände (`Slot` liefert FFh in 3/8 je Feld). `0EDE:116D`
ruft `1774(AL=[bp-2], Flag 0/1 als Wort)`, `0EDE:13F9` `1736(AL=[bp-2])` jeweils mit beliebigem AH – die Tests geben Highbytes
mit (`Arg` Fall 2, `0x100`-Flag). Spieler 4/negativ, `2DD4` = c/negativ, ungerades negatives Bargeld, `2EF8` ≥ 8000h und
Typ 7Fh (16-Bit-Überlauf im Produkt, `Strength_edges`) sind abgedeckt. Kein Fall gefunden, den `0388`/`136C`/`1039` erreichen
und die Tests nicht. Zustände aus echten Partien bleiben wie geplant für Teil 3.

**Zu Punkt (3) Schnittstelle:** `public static partial class CombatAi` in `Traders.Core.Ai.Combat`; alle Einsprünge nehmen
`Dgroup` (+ `OriginalRandom` nur bei `React`, `ChooseTarget`, `ChooseAttackTarget`), kein Bild, keine Uhr, kein eigener Zufall;
`tools/check-architecture.py` grün im Lauf unten. Passt zum Plan.

**Erwartet offen (bestätigt):** Teile 2–3 offen (Checkliste im PR, Status in `arbeitspakete.md`); Orakelzustände aus Partien erst
Teil 3 (PR „Mehrrundenprobe … Teil 3“); vorläufige Namen in `CombatAiLayout.cs` für `0EDE`-Felder (`4BBA`, `43C6`, `45C0` …),
`DgroupLayout.cs` unberührt (`git diff --stat`).

## 3. Ausgeführte Prüfungen

- Zugriff: `git ls-remote` auf beide Repos ok. SDK/NuGet `tools/claude/setup-workspace.sh`, Daten `fetch-reference.sh original`.
- Disassembly: `python3 -I tools/segmap.py gamedata/dos/T.EXE /tmp/segmap`; Folgebytes von `1BFE` wie oben mit `ndisasm`.
- Mutationen in separatem Worktree (`git worktree add … 763524e`), je `TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests
  --filter FullyQualifiedName~CombatAiTargets`; Basis 9/9 grün. **Alle 27 rot:** Ziehung ausgelassen in `1774` und `18F1`;
  ohne Vorzeichen in `1774`, `18F1`, `1BFE`; Rang mit Vorzeichen `18A0`; Schleife ab 1 in `1736` und `1BFE`; Umlauf auf 1 statt 0
  in `18F1`; Markergrenze 6 statt 7, Schwelle ohne Vorzeichen, Division mit Vorzeichen in `1AD8`; Schwelle 19 in `18F1`;
  `377C`-Probe weg `1A8E`; `45C0` = 0 in `000B`; Flag als Wort `1774`; Bargeldprobe weg `18F1`; `376E`-Probe weg `1BFE`;
  `1774` ohne Fluchtprobe bei Ziel ≠ 0, ohne Ende bei Computer-c ohne Ziel, `4BBA` nicht geleert, `Alerted` nicht gesetzt;
  `18F1` erster statt letzter Treffer, ohne `Aim`-Probe, Teile ohne zweites Byte; `1BFE` letzter statt erster Treffer;
  `18A0` Rückfall prüft falsches Feld. Danach Worktree sauber.
- CI auf `763524e`: `linux` success.
- `tools/pruefen.sh --hintergrund` (alle drei Läufe) auf dem Head:

  | Lauf | bestanden | fehlgeschlagen | übersprungen |
  |---|---:|---:|---:|
  | Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1548 | 0 | 0 |
  | Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 591 | 0 | 585 |
  | Pflichtlauf ohne Daten (muss scheitern) | 591 | 957 | 0 |

  Dazu Architekturgrenzen geprüft, „Abdeckung aktuell“ (`STATUS.md`-Block passt), Build Release mit Warnungen als Fehler,
  Markerprobe Pflichtlauf; `ENDE-MARKER rc=0`, „Ergebnis: grün“. Danach `git status --porcelain` leer, HEAD `763524e`.

**Akzeptierte `[APPROX]`:** keine (im Diff keine). **Annahmen:** Namen und vermutete Bedeutungen im Befund nicht geprüft
(nur Offsets und Abläufe); `0000:4F98` = LMOD aus dem Borland-Muster `mov cx,2` gefolgert, durch die rote Mutation
„ohne Bargeldprobe“ und grüne Differenztests mit ungeradem negativem Bargeld gestützt.
