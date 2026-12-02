# 150F:000B / 150F:1736 / 150F:1774 / 150F:18A0 / 150F:18F1 / 150F:1A8E / 150F:1AD8 / 150F:1BFE – Kampf-KI (Segment `150F`)

- **Ladebild-Adresse:** Segment `150F` (Dateioffset `0x186F0`, Größe `0x1C70`); `1BFE` reicht über das Segmentende hinaus bis
  `1C7D` (in `analyse/disasm/150F.asm` ab `1C6E` als `db`, nachgeprüft mit `ndisasm` ab Dateioffset `0x1A2EE`).
- **Aufgabe:** Ziel- und Zugwahl der Computerspieler im Roboterkampf `0EDE:0009` (R11). Dieser Befund beschreibt das ganze
  Segment kurz und die Einsprünge für andere Spuren (Teil 1 der Spur `kampf-ki`) ausführlich; Kampfbeginn `004C` und Zugwahl
  `06E4` folgen in Teil 2.
- **Aufgerufen von / Phase:** Aufruf 18 der Woche, Kampf (`tools/callgraph.py`): `000B` von `0EDE:0388`, `150F:100B`, `1736`;
  `18A0` von `0EDE:0388`, `150F:06E4`, `100B`; `1736` von `0EDE:136C`; `1774` von `0EDE:1039`; `004C` und `06E4` von `0EDE:0009`.
- **Parameter / Rückgabe:** siehe je Routine. Kein Bild, keine Grafik, keine Eingabe, kein Ton im ganzen R11-Teil.

## Segment im Überblick

| Routine | Größe | `random` | Zweck (vermutet) | Spur/Teil |
|---|---|---|---|---|
| `000B` | 65 | – | Aufträge eines Spielers zurücksetzen | 1/1 |
| `004C` | 226 | 4, 3 | Kampfbeginn: gemeinsames Ziel `2DD4` (ruft `0825:06CB`, LUDIV/LXMUL) | 1/2 |
| `012E`–`065A` | – | – | Kampfvorbereitung (R10, [150F_012E_kampfvorbereitung.md](150F_012E_kampfvorbereitung.md)) | – |
| `06E4` | 222 | – | je Computerspieler im Modus 0Fh: Steuerbyte `37C3`, Zielwahl `18A0` (u. a. bei `3D1A` mod 50 = 0) oder Verteiler `07C2` | 1/2 |
| `07C2` | 130 | – | Verteiler nach dem ersten belegten Auftrag: `43C6`→`0844`, `37C8`→`0964`, `3480`→`09CA`, `3DC7`→`0C60`, `48E4`→`0AB4`, `37AB` = 1→`0FD4`, sonst `100B` | 1/2 |
| `0844`, `15F2` | 288, 55 | – | Auftrag `43C6` | 1/2 |
| `0964` | 102 | – | Auftrag `37C8` | 1/2 |
| `09CA`, `0BB6`, `1629`, `12CF` | 234, 85, 27, 247 | – | Auftrag `3480`, Lenkung `37C3` | 1/2 |
| `0C60`, `0C7E`, `0DEC`, `0FA3`, `0C0B`, `1644`, `0DCC` | – | 2 (`0C7E`) | Antwort auf die Bedrohung `3DC7` | 1/2 |
| `0AB4`, `15E2` | 258, 16 | – | Auftrag `48E4` | 1/2 |
| `0FD4` | 55 | – | Auftrag `37AB` = 1 | 1/2 |
| `100B`, `13C6`, `15AB`, `140E`, `11E9` | – | 4, 2 (`11E9`) | ohne Auftrag: neues Ziel (`000B`, `18A0`, `0406`) | 1/2 |
| `1736`, `1774` | 62, 300 | 3 (`1774`) | Rückmeldungen aus dem Kampf (Treffer) | 1/1 |
| `18A0`, `18F1`, `1A8E`, `1AD8`, `1BFE` | 81, 413, 74, 126, 128 | 3 (`18F1`) | Zielwahl | 1/1 |
| `1B56` | 168 | – | Kampfstufe (R10, [150F_1B56_kampfstufe.md](150F_1B56_kampfstufe.md)) | – |

Aufrufstellen von `random` im R11-Teil: 7 (`004C` 2, `0C7E` 1, `11E9` 2, `1774` 1, `18F1` 1), wie im Plan. Aufrufe nach außen:
nur `0825:06CB` (portiert) und die Laufzeit (`0000:4F4E` LXMUL, `4F90` LUDIV, `4F98` LMOD).

**Indizierte Schreibziele** (Disassembly, alle `[bx+…]`/`[si+…]` je Spieler, R8PL-3): `000B` `4BBA`, `3480`, `3CCD`, `3DC7`,
`3CE2`, `48E4`, `4BA4`, `43C6`, `45C0`, `37AB`, `37C8`; `1774` `4BBA`, `3CE2`, `3480`, `45C0`, `37C8`, `3DC7`, `0800`; `18A0`,
`18F1`, `1BFE` `455C`, `3CE2`, `3DC7`; Teil 2 zusätzlich `37C3` (`06E4`, `0964`, `09CA`, `0AB4`, `0BB6`, `0C0B`, `0DEC`, `0FD4`,
`100B`), `2DCC`/`2DD0` (`0DEC`), `3484` (`15F2`), `48E8` (`15AB`); direkt `2DD4` und `37AA` (`004C`, `06E4`). Kein `stos`, kein `rep`.

## Ablauf Teil 1 (eigene Worte)

c = `cbw(DS:37AA)` (Spieler am Zug); alle Indizes 16 Bit, Bytevergleiche mit `37AA` als Byte.

- **`000B(p)`** (Wort, unverändert als Index): `4BBA`, `3480`, `3DC7`, `3CE2`, `48E4`, `43C6`, `37C8` [p] = FFh; `3CCD`, `4BA4`,
  `37AB` [p] = 0; `45C0[p]` = 1.
- **`1736(t)`:** für i = 0…3 (Bytezähler, `jng 3`): `0840[i]` = 1 und `3CE2[i]` = Lowbyte t → `000B(i)`.
- **`1774(p, f)`** (je Lowbyte, p mit `cbw`): `0840[p]` = 0 → Ende. `3DC7[p]` = c → `4BBA[p]` = FFh, Ende.
  a = `40E7[c]` > `40E7[p]` + 1 (mit Vorzeichen), b = a und `376E[4p]` = 0.
  `455C[p]` ≠ 0: b → Ende, sonst übernehmen. `455C[p]` = 0: `0840[c]` = 1 und `455C[c]` = 0 → Ende; `3CE2[p]` = c und a:
  b → `3CE2[p]` = FFh, Ende, sonst übernehmen; anders: f = 0 → Ende, sonst `random(3)` ≠ 0 → Ende, sonst übernehmen.
  **Übernehmen:** `3480[p]` = FFh, `45C0[p]` = 0, `37C8[p]` = FFh, `3DC7[p]` = c, `0800[p]` = 1.
- **`18A0`:** `455C[c]` = 2. `3D42[c]` > 1 (ohne Vorzeichen): `18F1`, bei `3CE2[c]` = FFh danach `1BFE`; sonst `1BFE`, bei
  `3DC7[c]` = FFh danach `18F1`.
- **`18F1`:** `3CE2[c]` = FFh. Ende, wenn `376C[4c]` < 14h (ohne Vorzeichen) oder (`3D42[c]` = 0, `4BB6[c]` = 0 und `1AD8(c)` < 3).
  `2DD4` ≠ FFh: Ende bei `2DD4` = c; `1A8E(cbw 2DD4)` = 1 → `3CE2[c]` = `2DD4`, `455C[c]` = 0. `2DD4` = FFh: Ende, wenn
  `43CE[6c]`/10 + `43CF[6c]`/10 < 4 (Bytes ohne Vorzeichen); q = `random(3)`; viermal: q + 1, nach 3 kommt 0; übersprungen werden
  q = c, ein Computer q (`0840[q]` = 1) bei ungeradem `3CD2[4c]` (LMOD 2 ≠ 0), `40E7[c]` < `1AD8(q)`, (`3D14[q]` = q und
  `40E7[q]` > `40E7[c]`, Bytes mit Vorzeichen) und `1A8E(q)` = 0; sonst `3CE2[c]` = q, `455C[c]` = 0 **ohne Abbruch** (der letzte
  Treffer gilt).
- **`1A8E(q)`** → AL: `4BB6[q]` = 1 → 0; s = `37B3[4c + q]` (Byte mit Vorzeichen): 0 → 0; 1 und `377C[c]` = 0 → 0; sonst 1.
- **`1AD8(q)`** → AX: n = Zahl der i = 0…6 mit `43FE[7q + i]` ≠ FFh; `2EF8[2q]` < 10n (Wort mit Vorzeichen) → n = `2EF8[2q]` / 10
  (`div`, ohne Vorzeichen); t = `cbw(2F01[q])`: t = −1 → n / 5, sonst ((t + 1)·n, untere 16 Bit) / 4 (beide `idiv`).
- **`1BFE`:** `4BB6[c]` = 1 → Ende. Für i = 0…3 (Byte) außer c: `3D14[i]` = c und (`40E7[i]` ≤ `40E7[c]` + 1 oder `376E[4c]` ≠ 0)
  → `3DC7[c]` = i, `455C[c]` = 1, Ende.

## Zustand

| DS-Offset | Breite | Vorzeichen | Bedeutung (vermutet) | gelesen/geschrieben |
|---|---|---|---|---|
| `37AA` | B | s | Spieler am Zug c | L |
| `0840` | B[4] | u | Computer (1) / Mensch (0) | L |
| `3CE2` | B[4] | – | `AttackTarget`: Angriffsziel, FFh keins | L/S |
| `3DC7` | B[4] | – | `Threat`: Spieler, dem geantwortet wird, FFh keiner | L/S |
| `455C` | B[4] | – | `Goal`: 0 Angriff, 1 Antwort, 2 keins | L/S |
| `3D14` | B[4] | s | `Aim`: auf wen der Roboter zielt (nur gelesen) | L |
| `2DD4` | B | – | `CommonTarget`: gemeinsames Ziel aus `004C`, FFh keins | L |
| `4BBA`, `3480`, `48E4`, `43C6`, `37C8` | B[4] | – | Auftragsfächer, FFh leer (Verteiler `07C2`) | S |
| `3CCD`, `4BA4`, `37AB`, `45C0` | B[4] | – | Auftragszustand (`000B`: 0, 0, 0, 1) | S |
| `0800` | B[4] | – | `Alerted`: 1 nach Übernahme einer Bedrohung | S |
| `40E7` | B[4] | s | Kampfstufe (`150F:1B56`) | L |
| `3D42` | B[4] | u | Rang | L |
| `376C`, `376E` | W[4], Schritt 4 | u | Roboterfelder 19, 20 | L |
| `377C` | B[4] | u | Roboterfeld 22 | L |
| `2EF8` | W[4] | s/u | Roboterfeld 21 (Vergleich mit, Division ohne Vorzeichen) | L |
| `2F01` | B[4] | s | Robotertyp, FFh keiner | L |
| `43CE` | B[4][6] | u | Roboterteile (Bytes 0, 1) | L |
| `43FE` | B[4][7] | u | Marken x, FFh leer | L |
| `4BB6` | B[4] | u | Roboterbild (1 = ausgeschieden, vermutet) | L |
| `37B3` | B[4][4] | s | Erreichbarkeit (`150F:012E`) | L |
| `3CD2` | D[4] | s | Bargeld (nur Parität) | L |
| `10D2` | D | u | Zufallszustand (`18F1`, `1774`) | L/S |

## Seiteneffekte in Reihenfolge

Nur die genannten Byteschreibzugriffe; Zufall: `18F1` höchstens ein `random(3)` vor der Schleife, `1774` höchstens ein
`random(3)` im letzten Zweig. Keine Uhr, keine Grafik, keine Eingabe, kein Ton.

## C#-Umsetzung

`src/Traders.Core/Ai/Combat/CombatAiTargets.cs` (`CombatAi`, `public static`, ohne Bild): `ResetOrders` (`000B`),
`DropTarget` (`1736`), `React` (`1774`), `ChooseTarget` (`18A0`), `ChooseAttackTarget` (`18F1`), `CanReach` (`1A8E`),
`Strength` (`1AD8`), `ChooseThreat` (`1BFE`); Felder in `CombatAiLayout.cs` (vorläufige Namen; die Felder, die auch `0EDE`
schreibt, benennt Spur `zug` im gemeinsamen Kampfzustand).

## Prüfung

`tests/Traders.Tests/Ai/Combat/CombatAiTargetsDifferentialTests.cs` mit `CombatAiHarness.cs`: je Fall eigener Startwert
(`new Random(seed + n)`), ganzes DS, `DS:10D2`, Zahl der Ziehungen, AL/AX gleich dem RefEmu. Grenzfälle: Spieler 0–3, 4 und
negativ, Wortargumente mit Highbyte (nur Lowbyte zählt), Kampfstufen ±1 und negative Bytes, `376C` um 20 und ≥ 8000h, gerades,
ungerades und negatives Bargeld, Erreichbarkeit 0/1/2/negativ, Typ FFh/80h–FEh, `2EF8` um 10n und ≥ 8000h; Zähler belegen
die Zweige (Ziehungen, Übernahmen, gefundene Ziele und Bedrohungen, gemeinsames Ziel). Gegenproben (lokal ausgeführt, je rot):
Ziehung in `18F1` ausgelassen; Kampfstufen in `1774` ohne Vorzeichen; Schleife in `1BFE` bzw. `1736` ab 1; Division in `1AD8`
mit Vorzeichen; Schwelle 19 statt 20 in `18F1`; Rang in `18A0` mit Vorzeichen; `1A8E` Fall 2 statt 1; `1774` ganzes Wort statt
Lowbyte bzw. ohne `cbw`; Bargeldprobe in `18F1` weggelassen.
Orakelzustände aus echten Partien folgen mit der Mehrrundenprobe (Teil 3).
