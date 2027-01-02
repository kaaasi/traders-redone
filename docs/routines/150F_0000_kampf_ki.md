# 150F:000B / 150F:1736 / 150F:1774 / 150F:18A0 / 150F:18F1 / 150F:1A8E / 150F:1AD8 / 150F:1BFE / 150F:004C / 150F:06E4 / 150F:07C2 / 150F:0844 / 150F:0964 / 150F:09CA / 150F:0AB4 / 150F:0BB6 / 150F:0C0B / 150F:0C60 / 150F:0C7E / 150F:0DCC / 150F:0DEC / 150F:0FA3 / 150F:0FD4 / 150F:100B / 150F:11E9 / 150F:12CF / 150F:13C6 / 150F:140E / 150F:15AB / 150F:15E2 / 150F:15F2 / 150F:1629 / 150F:1644 – Kampf-KI (Segment `150F`)

- **Ladebild-Adresse:** Segment `150F` (Dateioffset `0x186F0`, Größe `0x1C70`); `1BFE` reicht über das Segmentende hinaus bis
  `1C7D` (in `analyse/disasm/150F.asm` ab `1C6E` als `db`, nachgeprüft mit `ndisasm` ab Dateioffset `0x1A2EE`).
- **Aufgabe:** Ziel- und Zugwahl der Computerspieler im Roboterkampf `0EDE:0009` (R11). Dieser Befund beschreibt das ganze
  Segment kurz, die Einsprünge für andere Spuren (Teil 1 der Spur `kampf-ki`) und Kampfbeginn `004C` mit Zugwahl `06E4`
  (Teil 2) ausführlich.
- **Aufgerufen von / Phase:** Aufruf 18 der Woche, Kampf (`tools/callgraph.py`): `000B` von `0EDE:0388`, `150F:100B`, `1736`;
  `18A0` von `0EDE:0388`, `150F:06E4`, `100B`; `1736` von `0EDE:136C`; `1774` von `0EDE:1039`; `004C` und `06E4` von `0EDE:0009`.
- **Parameter / Rückgabe:** siehe je Routine. Kein Bild, keine Grafik, keine Eingabe, kein Ton im ganzen R11-Teil.

## Segment im Überblick

| Routine | Größe | `random` | Zweck (vermutet) | Spur/Teil |
|---|---|---|---|---|
| `000B` | 65 | – | Aufträge eines Spielers zurücksetzen | 1/1 |
| `004C` | 226 | 4, 3 | Kampfbeginn: gemeinsames Ziel `2DD4` (ruft `0825:06CB`, LUDIV/LXMUL); Vermögen gegen 9/10 des Ziels im Original ohne, im Port mit Vorzeichen (`[APPROX]`, #541) | 1/2 |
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

## Ablauf Teil 2 (eigene Worte)

c wie oben; „Feld (x, y)“ ist `48F4[26·cbw(x) + cbw(y)]`, „Plan (x, y)“ `4478[8·cbw(x) + cbw(y)]`; Richtungen `0878`/`0880`
(acht Nachbarn) wie in R10. Alle Bytewerte bleiben Bytes (Addition, Subtraktion, Negation mit Überlauf wie im Original).

- **`004C`:** `2DD4` = FFh; Ende, wenn IQ `2E8E` ≤ 1 (Wort mit Vorzeichen) und `4581` = 0. Sonst `0825:06CB`, dann `37AA` = erster
  Spieler mit `302A` = 0 (bis 4, `jl`); s = 9·(`08F4` / 10) (LUDIV, LXMUL, 32 Bit ohne Vorzeichen); s > `2F06[4·37AA]` →
  `random(4)` ≠ 0 beendet. Dann `37AA` = `random(3)` und viermal `37AA` + 1 (nach 3 kommt 0): kein Computer (oder `4581` ≠ 0) mit
  Rang `3D42` = 0 → `2DD4` = `37AA`, Ende.
- **`06E4`:** `37AA` = 0…3 (`37AA` bleibt 4); nur Computer; `37C3[c]` = 0. Modus `43B2[c]` ≠ 0Fh → `07C2`. Modus 0Fh: `455C[c]` ≠ 2:
  `45D2[c]` = 0 → `455C[c]` = 2, sonst `37C3[c]` = 10h bei gesetztem Bit `08C6[c]` in `3488`, sonst 8. `455C[c]` = 2: Bit gesetzt →
  `37C3[c]` = 4; sonst bei `3D1A` mod 50 = 0 (`idiv`) und `45D2[c]` ≠ 0 → `18A0`.
- **`07C2`:** erster belegter Auftrag (siehe Überblick).
- **`0844`:** (x, y) = (`43C6`, `43CA`)[c]. Feldbit 0 → `15F2(x, y, 1)`. Sonst, außer bei `455C[c]` = 1: r = 2·(`43E6[c]` / 4)
  (`idiv`, Byte); bis zu viermal Nachbar (Lowbytes von `4BE2`/`4BEA`[c] + Richtung r); Feld / 8 = 6 oder ≥ 13 (ohne Vorzeichen)
  → r + 2 (über 7 → 0) und nächster Versuch; die zuletzt geprüfte Zelle → `15F2(…, 0)`. Immer `43C6[c]` = FFh.
- **`0964`:** `43E6[c]` = cbw(`37C8[c]`) → `37C8[c]` = FFh; sonst Byte d = Lowbyte `43E6[c]` − `37C8[c]`, negativ → + 16;
  `37C3[c]` = 2 bei d < 8 (mit Vorzeichen), sonst 1.
- **`09CA`** (`3480`/`3484`) und **`0AB4`** (`48E4`/`48E8`): `45C0[c]` ≠ 1 → `37C8[c]` = `12CF(4BE2[c], 4BEA[c], cbw x, cbw y)`.
  `45C0[c]` = 1 und Flag (`3CCD` bzw. `4BA4`) = 1: Feld / 8 ≠ 0 → `0BB6` (bei `0AB4` vorher `37C3` |= 4), sonst `1629` bzw.
  `15E2`. Flag ≠ 1: Roboter nicht auf (x, y) (Wortvergleich) → `37C3` |= 4, sonst `1629` bzw. `15E2`.
- **`0BB6`/`0C0B`:** `2EA8[c]` = 0, `3CE8[c]` = 0 und Doppelwort `3C98[c]` < 1 bzw. < 25 (ohne Vorzeichen) → `37C3[c]` |= 10h.
- **`0C60`:** `455C[c]` = 1 → `0DEC`, sonst `0C7E`.
- **`0C7E`:** t = cbw(`3DC7[c]`), m = `376E[4c]`. `40E7[t]` > `40E7[c]` + 1: m ≠ 0 → `0C0B`, sonst `0DCC`. `40E7[t]` ≥ 4 und m ≠ 0
  → `0C0B`. Sonst Byte `0800[c]` − 1; > 0 → `0BB6`. Sonst o = `4BBA[c]`, `4BBA[c]` = FFh; (o = 0 und `random(2)` = 0) oder
  `43B2[t]` = 0Fh → `0DCC`; sonst `37C8[c]` = `12CF(375C[c]/10, 3764[c]/10, 375C[t]/10, 3764[t]/10)`, `0800[c]` = 1 bzw. 0Ah
  bei FFh.
- **`0DEC`:** t, m wie `0C7E`. `3D14[t]` ≠ `37AA` → `0FA3` (danach weiter mit t). `40E7[t]` > `40E7[c]` + 1: m ≠ 0 → `0C0B`,
  sonst `0FA3`. `3D42[c]` = 0 und m ≠ 0 → `0C0B`. Sonst Byte `0800[c]` − 1; > 0: `2DD0[c]` ≠ 0 → `0BB6`, `2DCC[c]` ≠ 0 →
  `37C3` |= 4. Sonst `2DD0[c]` = (`1644(375C[t], 3764[t])` = 1 und `4BBA[c]` ≠ 0), `2DCC[c]` = nicht `2DD0[c]`, `37C8[c]` =
  `12CF` wie `0C7E`, `0800[c]` = 0Ah bei FFh, sonst 1.
- **`0DCC`:** `1629`, `37C8[c]` = FFh, `3DC7[c]` = FFh. **`0FA3`:** `455C[c]` = 0, `3CE2`/`3DC7`/`4BBA`[c] = FFh.
- **`0FD4`:** `3C98[c]` < 50 → `37C3[c]` = 10h, sonst `37AB[c]` = 0.
- **`100B`:** Planzelle (x, y) = ((`4BE2[c]` − 1)/3, (`4BEA[c]` − 1)/3) (`idiv`, Bytes); k = `13C6(x, y)`; a = `3CE2[c]`.
  a = FFh: k = `37AA` → bei `455C[c]` = 2 Ziel Startzelle `0844`/`0848`[c] (`15AB(…, 0)`), steht der Roboter dort (Wortvergleich
  mit Bytes ohne Vorzeichen) stattdessen bei `3C98[c]` < 50 `37C3[c]` = 10h; bei anderem Ziel `000B(c)` und `18A0`; Ende.
  Sonst s = `0406(x, y, 37AA)`. a ≠ FFh: k = a und `140E` = 1 → Ende; sonst s = `0406(x, y, a)`. Dann e = `11E9(x, y, s)`,
  (x, y) += Richtung e (Bytes); Plan (x, y) = 0 → `37C8[c]` = 2s (Byte), `37AB[c]` = 1; sonst `15AB(3x + 2, 3y + 2, 0)`.
- **`11E9(x, y, s)`** → AL: s = 8: k = (`4BE2[c]` − 1) mod 3 + 3·((`4BEA[c]` − 1) mod 3) (Reste mit Vorzeichen, Byte), über 4
  (mit Vorzeichen) k − 1, Ergebnis `0804[k]`. Sonst `random(4)` ≠ 0 → s. Sonst k = s + `random(2)` − 1 (über 7 → 0, unter 0 →
  7); Nachbar (x, y) + Richtung k innerhalb 0…7 und Plan ≠ 0 → k, sonst s. Sind beide Nachbarrichtungen gesperrt, ist das Ergebnis
  immer s; im Port zählen die Ziehungen dann nicht als Entscheidung ([0EDE_0009_kampf.md](0EDE_0009_kampf.md), „Kampf ohne Ende“).
- **`12CF(x0, y0, x1, y1)`** → AL: `45C0[c]` = 1. Gleiche Punkte → FFh. Oktant o: +1 für x1 > x0, +2 für y1 > y0, +4 für
  |dy| > |dx| (Wörter mit Vorzeichen); q = (Wort)(1000·klein) / groß (`imul`, Low-Wort, `idiv`); r = `080C[o]`, plus
  `0814[o]` bei q > 250 und noch einmal bei q > 750; 16 → 0; r = `43E6[c]` → FFh, sonst r.
- **`13C6(x, y)`** → AL (Bytes mit Vorzeichen): x ≥ 6: y ≥ 6 → 2, y ≤ 1 → 1; x ≤ 1: y ≥ 6 → 3, y ≤ 1 → 0; sonst FFh.
- **`140E`** → AL: a = `3CE2[c]`; nächste Marke `43FE`/`441A`[7a + i] (i = 0…6, ≠ FFh) nach |dx| + |dy| (Bytes, Betrag per
  `neg`, Summe der `cbw`-Werte, kleiner als bisher, Start 100) zur Roboterzelle (Lowbytes). Ecke `081C`/`0824`[2a] (Lowbytes)
  nicht weiter → `15AB(Ecke, 1)`, 1; sonst Marke gefunden → `15AB(Marke, 1)`, 1; sonst 0.
- **`15AB`/`15F2(x, y, f)`:** `48E4`/`48E8` bzw. `3480`/`3484`[c] = x, y; `45C0[c]` = 0; `4BA4` bzw. `3CCD`[c] = f.
  **`15E2`:** `48E4[c]` = FFh. **`1629`:** `3480[c]` = FFh, `45C0[c]` = 0.
- **`1644(x, y)`** → AL: f = Lowbyte `43E6[c]`; w = Byte(`06BA[cbw f mod 4]` · (`43D1[6c]` / 10 + 1)); Endpunkt
  (`375C[c]` + `06DC[f]`·w, `3764[c]` + `06EC[f]`·w) (Wörter). x > `375C[c]`: x > Endpunkt + 40 → 0; sonst x < Endpunkt − 40 → 0;
  ebenso y; sonst 1.

Aufrufe nach außen in Teil 2: `0825:06CB` (`004C`, portiert `Ranking.Apply`), `150F:0406` (`100B`, portiert
`RobotBattlePreparation.Steps`) und die Laufzeit (LUDIV, LXMUL); keine Grafik, kein Ton, keine Eingabe, kein Bild.

## Endloses Stehen (Fehler des Originals, #557)

`0C7E` prüft zuerst die Stärke: Ist die Bedrohung t um mehr als eine Kampfstufe stärker oder hat sie mindestens Stufe 4, und hat der eigene Roboter noch Raketen
(`376E` ≠ 0), ruft sie `0C0B` und kehrt zurück. Dass t das Feld verlassen hat (`43B2[t]` = 0Fh → aufgeben, `0DCC`), prüft sie erst danach. `0C0B` hält Feuer, bis `3C98` = 25 ist,
beim Loslassen will `0EDE:0A37` eine Rakete abschießen. Die braucht einen Roboter im Feld als Ziel (`1AAC`). Sind alle anderen fort, wird keine Rakete abgeschossen und keine
verbraucht, der Roboter steht, und alles wiederholt sich. Der Auftrag `48E4` bleibt nur stehen, weil `07C2` die Bedrohung `3DC7` davor behandelt; er ist nicht die Ursache.

- **Beleg im RefEmu:** derselbe Kampf (Startwert 1268 · 1234567h, Woche 30) ab `0EDE:0009`: 60.004 Rückläufe lang in jedem Bild gleich dem Port ohne Behebung (DS, `10D2`); ab Rücklauf
  rund 7.280 steht der letzte Roboter auf (23, 22), 26.360 Durchläufe lang bis zum Abbruch mit Esc.
- **Port (`[APPROX]` A186, `Ai/Combat/LostThreat.cs`):** Vor `06E4` jedes Durchlaufs wird geprüft, ob der Stillstand feststeht; dann gibt der Roboter die Bedrohung auf
  wie das Original (`0DCC`) und macht mit seinen Aufträgen weiter. Es gibt keine Zeitgrenze: In 40.000 Kämpfen, die von selbst enden, stand der letzte Roboter bis zu
  16.599 Durchläufe still (etwa wenn er neben Minen steht). Bewiesen ist der Stillstand, wenn
  - nur noch ein Roboter im Kampf ist (`3488`), im Feld und der eines Computers, und alle anderen am Start stehen;
  - `07C2` nur zu `0C7E` und dort nur zu `0C0B` führen kann (kein Auftrag davor, Ziel `455C` ≠ 1, Stärke und Raketen wie oben, `3C98` < 50);
  - nichts mehr von außen kommt: kein Schuss, keine Rakete, keine Feldanimation, kein offener Schaden, keine laufende oder erreichbare Mine (`189C`, 3 Zellen);
  - kein anderer Computer zurückkäme: sein Roboter kämpft nicht mehr, oder `18A0` findet für ihn kein Ziel (hängt nicht vom Zufall ab).
- **Menschen:** Steuert ein Mensch den letzten Roboter, greift das nie. Ein Mensch, der den Kampf verlassen hat, kann wie bisher mit „runter“ zurückkommen; auf ihn wartet der Computer nicht.
- **Andere Ursache, gleiches Ende (#559):** Der letzte Roboter kann auch an einem Hindernis im Kreis laufen (`0844` weicht aus, `0AB4` steuert wieder dasselbe Hindernis an). Das fängt die
  allgemeine Absicherung in der Kampfschleife ab, [0EDE_0009_kampf.md](0EDE_0009_kampf.md), „Kampf ohne Ende“; sie fände auch das Stehen hier.
- **Prüfung:** `App/EndlessBattleSessionTests`: die ganze Partie; 3.000 Durchläufe ab dem Stillstand im RefEmu, je Durchlauf gleich; 600 abgewandelte Zustände: Was mit den Regeln des Originals
  endet, bleibt gleich, und wo der Stillstand gemeldet wird, ändert sich mit diesen Regeln auch in 12.000 weiteren Durchläufen nichts (Zähler `3D1A`: 10.000).

## Zustand

| DS-Offset | Breite | Vorzeichen | Bedeutung (vermutet) | gelesen/geschrieben |
|---|---|---|---|---|
| `37AA` | B | s | Spieler am Zug c | L |
| `0840` | B[4] | u | Computer (1) / Mensch (0) | L |
| `3CE2` | B[4] | – | `AttackTarget`: Angriffsziel, FFh keins | L/S |
| `3DC7` | B[4] | – | `Threat`: Spieler, dem geantwortet wird, FFh keiner | L/S |
| `455C` | B[4] | – | `Goal`: 0 Angriff, 1 Antwort, 2 keins | L/S |
| `3D14` | B[4] | s | `RobotIndex` (Spur `zug`): Viertel der Roboterzelle (`09C3`; `0489` schreibt p, `073E` das Viertel der neuen Zelle); `3D14[q]` = q heißt „im eigenen Viertel“, `3D14[i]` = c „im Viertel von c“ (#351) | L |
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
| `10D2` | D | u | Zufallszustand (`18F1`, `1774`, `004C`, `0C7E`, `11E9`) | L/S |
| `37C3` | B[4] | – | `Control`: Steuerbits des Computers je Bild (1/2 drehen, 4 gehen, 8 einsteigen, 10h feuern; vermutet) | S |
| `43CA`, `3484`, `48E8` | B[4] | – | y zu den Aufträgen `43C6`, `3480`, `48E4` | L/S |
| `2DCC`, `2DD0` | B[4] | – | `0DEC`: weitergehen / feuern, solange `0800` zählt | L/S |
| `4BE2`, `4BEA` | W[4] | s | Feldzelle des Roboters | L |
| `375C`, `3764` | W[4] | s | Roboterposition in Zehntelpixeln | L |
| `43E6` | W[4] | s | Blickrichtung 0…0Fh | L |
| `2EA8`, `3CE8` | W[4] | – | Schuss, Laser-Abklingzeit (nur = 0 geprüft) | L |
| `3C98` | D[4] | u | Bildzähler (< 1, < 25, < 50) | L |
| `3488` | B | u | Bit `08C6[p]` je Roboter im Kampf | L |
| `3D1A` | W | s | Zähler der Kampfschleife (mod 50) | L |
| `43B2`, `45D2` | B[4] | u | Modus (0Fh), Roboter kämpft | L |
| `48F4` | B[26][26] | u | Feld (Bit 0, Art = Wert / 8) | L |
| `4478` | B[8][8] | u | Plan (0 Loch) | L |
| `4804` | W[8][8] | u | Wegekarte (über `0406`) | L |
| `0844`, `0848` | B[4] | u | Startzelle | L |
| `2E8E`, `4581`, `08F4`, `302A`, `2F06` | – | – | IQ, alle Computer, Ziel, eindeutiger Rang, Vermögen (`004C`) | L (`06CB` S) |
| `0804`, `080C`, `0814`, `081C`/`0824`, `06BA`, `06DC`/`06EC`, `08C6`, `0878`/`0880` | – | – | Tabellen des Ladebilds (Richtung in der Planzelle, Oktanten, Ecken, Reichweite, Schritte, Spielerbits, Nachbarn) | L |

## Seiteneffekte in Reihenfolge

Nur die genannten Schreibzugriffe; Zufall: `18F1` höchstens ein `random(3)` vor der Schleife, `1774` höchstens ein
`random(3)` im letzten Zweig, `004C` höchstens `random(4)` und `random(3)` (in dieser Reihenfolge), `0C7E` höchstens `random(2)`,
`11E9` höchstens `random(4)` und `random(2)`; `06E4` zieht nur über `07C2` und `18A0`. `004C` und `06E4` hinterlassen `37AA`
(`004C`: gemeinsames Ziel oder letzter geprüfter Spieler; `06E4`: 4). Keine Uhr, keine Grafik, keine Eingabe, kein Ton.

## C#-Umsetzung

`src/Traders.Core/Ai/Combat/CombatAiTargets.cs` (`CombatAi`, `public static`, ohne Bild): `ResetOrders` (`000B`),
`DropTarget` (`1736`), `React` (`1774`), `ChooseTarget` (`18A0`), `ChooseAttackTarget` (`18F1`), `CanReach` (`1A8E`),
`Strength` (`1AD8`), `ChooseThreat` (`1BFE`); Felder der KI in `CombatAiLayout.cs`, Felder des gemeinsamen Kampfzustands unter
den Namen der Spur `zug` in `DgroupLayout.cs` (#333; `RobotIndex`, `Robot4BBA`, `Robot43C6`, `Robot45C0`, …), `37C3` als
`ControlReader.Bits`. Teil 2 in `CombatAiMoves.cs`: `StartBattle` (`004C`), `ChooseMoves`
(`06E4`), `Dispatch` (`07C2`), `FollowOrder43C6` (`0844`), `Turn` (`0964`), `FollowOrder3480` (`09CA`), `FollowOrder48E4`
(`0AB4`), `FireIfReady` (`0BB6`), `FireIfClose` (`0C0B`), `AnswerThreat` (`0C60`), `Retaliate` (`0C7E`), `GiveUpThreat` (`0DCC`),
`ChaseThreat` (`0DEC`), `DropGoal` (`0FA3`), `WaitToFire` (`0FD4`), `NewOrder` (`100B`), `Step` (`11E9`), `Heading` (`12CF`),
`Corner` (`13C6`), `ApproachTarget` (`140E`), `SetOrder48E4` (`15AB`), `ClearOrder48E4` (`15E2`), `SetOrder3480` (`15F2`),
`ClearOrder3480` (`1629`), `InRange` (`1644`).

## Prüfung

`tests/Traders.Tests/Ai/Combat/CombatAiTargetsDifferentialTests.cs` mit `CombatAiHarness.cs`: je Fall eigener Startwert
(`new Random(seed + n)`), ganzes DS, `DS:10D2`, Zahl der Ziehungen, AL/AX gleich dem RefEmu. Grenzfälle: Spieler 0–3, 4 und
negativ, Wortargumente mit Highbyte (nur Lowbyte zählt), Kampfstufen ±1 und negative Bytes, `376C` um 20 und ≥ 8000h, gerades,
ungerades und negatives Bargeld, Erreichbarkeit 0/1/2/negativ, Typ FFh/80h–FEh, `2EF8` um 10n und ≥ 8000h; Zähler belegen
die Zweige (Ziehungen, Übernahmen, gefundene Ziele und Bedrohungen, gemeinsames Ziel). Gegenproben (lokal ausgeführt, je rot):
Ziehung in `18F1` ausgelassen; Kampfstufen in `1774` ohne Vorzeichen; Schleife in `1BFE` bzw. `1736` ab 1; Division in `1AD8`
mit Vorzeichen; Schwelle 19 statt 20 in `18F1`; Rang in `18A0` mit Vorzeichen; `1A8E` Fall 2 statt 1; `1774` ganzes Wort statt
Lowbyte bzw. ohne `cbw`; Bargeldprobe in `18F1` weggelassen.
Teil 2: `tests/Traders.Tests/Ai/Combat/CombatAiMovesDifferentialTests.cs` je Routine mit Zufallszuständen (Zellen 0…26 mit
Feldrand, Feld- und Planwerte um die Schwellen 0, 6, ≥ 13, Wegekarte mit Nibble 8, Bildzähler um 1/25/50 und ≥ 10000h, Richtungen
außerhalb 0…0Fh, Bytedifferenzen über ±127, Vermögen genau an der Schwelle von `004C`) und Zählern der inneren Aufrufe im Original
(jeder Zweig des Verteilers erreicht). Gegenproben (lokal ausgeführt, je rot): Feldgrenze 25 statt 26 (R11KV-1, #340); Ziehung in
`0C7E` bzw. `11E9` ausgelassen; Schwelle 750 als ≥; `0964` und `11E9` ohne Vorzeichen; Spielerschleife `06E4` ab 1; Schleife
`004C` dreimal; `0C7E` Kampfstufe ohne Vorzeichen; `140E` ≤ statt <; `1644` Reichweite 41; `0FD4` ≤ 50; Planzeile 7 statt 8 in
`100B`; `004C` Schwelle ≥ statt >.
**Orakelzustände und Mehrrundenprobe (Teil 3):** `CombatAiStates.cs` spielt zwei Partien im RefEmu (vier Computer; Partie 1 Zyklus 1
mit Standard-IQ, vier Kampfwochen; Partie 2 Zyklus 2 mit IQ 0, drei Kampfwochen) und hält je Kampf den Zustand an `004C` und je
Kampfbild (höchstens 1200) an Einsprung und Rückkehr von `06E4` fest. In jedem Kampf werden beim Einsprung von `0EDE:0009` ein
oder zwei Spieler zu Menschen (`0840` = 0, Steuerung `083C` = 4, ohne Taste; nach dem Kampf zurückgesetzt): ein Kampf nur unter
Computern endet im Original schon nach dem ersten Bild (beobachtet in vier Kampfwochen beider Partien, Ursache nicht untersucht). Danach
springt der Lauf wie `RobotFieldStates` (R10) an `1C68:0069`, die Woche läuft weiter. `CombatAiGameDifferentialTests.cs`:
(a) Mehrrundenprobe – sieben Kämpfe zu je 1200 Bildern: in jedem Bild ergibt der Port von `06E4` auf dem Einsprungzustand das
Datensegment des Originals bei der Rückkehr im laufenden Spiel (ganzes DGROUP außer den Bytes der Zeitgeber- und Tastaturroutine,
mit `10D2`), ebenso `004C`; (b) `004C` direkt gerufen auf jedem Kampfbeginn mit IQ −1…3 und `4581` = 0/1; (c) `06E4` und `07C2`
je Computer direkt gerufen auf jedem 20. Bild, so wie festgehalten und abgewandelt (Kampfstufen ±2, Roboter beschädigt ohne
Munition, Roboter am Feldrand). `09CA` wird auch im echten Spiel erreicht (#349, Review R11K-1: `0844` → `15F2` setzt Auftrag
`3480`, in Partie 2, Kampf 1 zwölfmal); den Zweig decken die festgehaltenen Kämpfe und die Zufallszustände. Gegenproben: Ziehung in `11E9` ausgelassen → (a) und (c) rot; Schwelle 750 in `12CF` als ≥ bleibt
hier grün (Steigung genau 750/1000 kommt in den sieben Kämpfen nicht vor) und ist nur in den Zufallszuständen rot.
