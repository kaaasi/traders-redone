# 0EDE:0BEF / 0EDE:0C0D / 0EDE:0DC7 / 0EDE:1007 / 0EDE:1039 / 0EDE:11DA / 0EDE:136C / 0EDE:141A / 0EDE:167B / 0EDE:12E8 / 0EDE:0FA1 / 0EDE:1D26 / 0EDE:189C / 0EDE:1B83 / 1E7E:08B5 – Schüsse, Treffer und Explosion im Kampf

- **Ladebild-Adresse:** Segment `0EDE` (Dateioffset `0x123E0`, Größe `0x23F0`), Segment `1E7E` (Dateioffset `0x21DE0`);
  Routine `SSSS:OOOO` liegt bei Segmentoffset + `OOOO` (z. B. `0BEF` bei `0x12FCF`, `1E7E:08B5` bei `0x22695`).
- **Aufgabe:** Flug, Treffer und Ende der Schüsse (gerader Schuss und Lenkrakete), Ausklang der Explosion, Zähler `3CE8`, Minen
  (Marken) mit verzögerter Explosion; Beute beim Roboter-Treffer.
- **Aufgerufen von / Phase:** Kampfschleife `0EDE:0009` → `00F1` je Kampfbild. `00F1` arbeitet für `DS:37AA` = 0…3 nacheinander ab:
  Zug (`43B2[p]` = 0Fh → `0224`, 10h → `016D`; Spur `zug`), dann `2EA8[p]` (Wort) = 1 → `0BEF`, = 2 → `0FA1`, dann bei
  `3CE8[p]` (Wort) ≠ 0 → `1D26`, dann immer `189C`; danach der nächste Spieler (R11PL-5). Alle Routinen hier lesen den Spieler `p`
  aus `DS:37AA` (Byte, mit Vorzeichen erweitert) und laufen ohne eigenes Bild.
- **Parameter / Rückgabe:** je Routine unten; Rückgaben in AL (Byte).

## Routinenliste (`tools/callgraph.py`, transitive Hülle ab `0BEF`, `0FA1`, `1D26`, `189C`)

Eigene Routinen (15, zusammen 3 580 Byte = Planwert); Plan und Werkzeug stimmen überein, keine weitere eigene Routine.

| Routine | Byte | `random` | ruft |
|---|---:|---:|---|
| `0BEF` | 30 | – | `0C0D` oder `0DC7` |
| `0C0D` | 442 | – | `235F`², `1039`, `1007`, `11DA`, `12E8`, `1851`² |
| `0DC7` | 474 | – | `235F`², `1039`, Ton |
| `1007` | 50 | – | – |
| `1039` | 417 | – | `150F:1774`¹, Ton |
| `11DA` | 270 | – | `09C3`², `136C`, `167B`, `1E7E:083F`ᴿ, `1E7E:08D3`², Ton |
| `136C` | 174 | – | `1E7E:08F1`ᴿ, `150F:1736`¹, `141A`, Ton |
| `141A` | 609 | – | `0535:095C`ᴿ, Zeichnen, `0000:4F4E`/`4F89` (LXMUL/LDIV, `LongMath`) |
| `167B` | 87 | – | – |
| `12E8` | 132 | – | `1E7E:0E21`², Ton |
| `0FA1` | 102 | – | `23AA`² |
| `1D26` | 65 | – | `1D67`² |
| `189C` | 528 | – | `1B83`, `1E7E:088D`ᴿ, `1AAC`², `1E7E:08B5`, Ton |
| `1B83` | 170 | 3 | `21FD:01BA` (`random`), `1E7E:0E21`², Ton |
| `1E7E:08B5` | 30 | – | `1E7E:0DB3`ᴿ |

¹ Spur `kampf-ki` (Vorab-PR), ² Spur `zug` (Vorab-PR), ᴿ in R10 portiert. Diese werden gerufen, nicht nachgebaut. Weitere
Ziehungen in gerufenen Routinen: `150F:1774` 1×, `1E7E:0E21` 1× je Aufruf. Aufrufe nach außen: Ton `21A7:0054(Kanal, Effekt)`,
Zeichnen `0A69:0090`, `0A96:0311`/`057A`/`05FB` (Befehlsliste, wie `0535:095C`). Kein Aufruf wartet auf ein Bild (keine Routine
ruft `21FD:051F`, `0D73:00D3` oder `0A96:06A8`); nachzuweisen im Differenztest (Teil 2).

## Ablauf

Abkürzungen: `p` = `37AA`; `W(a)[i]` = Wort bei `a + 2i`, `B(a)[i]` = Byte bei `a + i`; `/` ist Division mit Vorzeichen
(`idiv`, rundet gegen 0), wo nicht „ohne Vorzeichen“ steht. Zelle (x, y) des Kampffelds = `B(48F4)[26·x + y]`
(`1E7E_0004_kampffeld.md`); Art = Zellwert / 8 ohne Vorzeichen.

- **`0BEF`:** `B(3748)[p]` = 0 → `0C0D` (gerader Schuss), sonst `0DC7` (Lenkrakete).
- **`0C0D`** (gerader Schuss): d = Low-Byte von `W(3478)[p]` (Richtung 0…15, mit Vorzeichen erweitert); `W(44E2)[p]` +=
  `B(06DC)[d]`, `W(44EA)[p]` += `B(06EC)[d]` (Bytes mit Vorzeichen; Ladebild: Schritte ±5/±10 je Richtung). Zelle
  x = (`44E2[p]` / 10 − 50) / 8, y = (`44EA[p]` / 10 + 9) / 8 (als Byte). `235F()`; `W(2F28)[p]` −= 1; `W(3424)[p]` += 1;
  `1039()` (Ergebnis verworfen). Gleiche Zelle wie zuletzt (`B(072F)[p]` = x und `B(2C12)[p]` = y) → Ende, wenn `12E8(x, y)` = 1.
  Sonst Ende, wenn `1007(x, y)` = 0, oder `11DA(x, y)` = 1, oder `12E8(x, y)` = 1, oder `B(2C3F)[p]` = 0 (in dieser Reihenfolge,
  Kurzschluss); andernfalls `072F[p]` = x, `2C12[p]` = y. **Ende:** `W(2F28)[p]` = 0, `W(45C4)[p]` = 0, `W(2EA8)[p]` = 2,
  `B(072F)[p]` = FFh; ist `W(376C)[2p]` (Wort bei `376C + 4p`) = 0, `1851()`.
- **`0DC7`** (Lenkrakete): `B(0733)[p]` −= 1; ≠ 0 → zurück (bewegt sich jedes zweite Kampfbild). Ziel q = `B(2C22)[p]`;
  vx = `W(2C2E)[p]`, vy = `W(2C36)[p]`: ist `W(375C)[q]` > `44E2[p]` (mit Vorzeichen), vx += 1 bis höchstens 10, sonst vx −= 1 bis
  mindestens −10; ebenso vy mit `W(3764)[q]` und `44EA[p]`. vx, vy zurückschreiben; `44E2[p]` += vx·10/10, `44EA[p]` += vy·10/10.
  `235F()`. `B(0737)[p]` −= 1; = 0 → `B(073B)[p]` ^= 1, `W(3324 + 26·p)` = `073B[p]` (mit Vorzeichen) + 4 (Bild des Objekts p,
  `GRAFIK.md` §4 `+18h`), `0737[p]` = 10. Dann `1039()` = 1 oder (`W(3424)[p]` += 1) = 400 → **Ende:** `B(2C3E)` −= 1; wird es 0,
  Ton `21A7:0054(2, 0)`; `W(45C4)[p]` = 0, `W(2EA8)[p]` = 2. Immer zum Schluss `0733[p]` = 2.
- **`1007(x, y)`** (Wörter): 0 ≤ x ≤ 25 und 1 ≤ y ≤ 24 (mit Vorzeichen) → 1; sonst `B(4BBA)[p]` = 0, Rückgabe 0.
- **`1039()`** (Nähe): für q = 0…3, q ≠ p, `B(43B2)[q]` = 10h: |`W(375C)[q]` − `44E2[p]`| ≤ 40 und |`W(3764)[q]` − `44EA[p]`| ≤ 40
  (als `375C[q]` ≥ x − 40 und ≤ x + 40, mit Vorzeichen) → erster Treffer q:
  - `3748[p]` = 0 (Schuss): `B(2C3F)[p]` = 0 → Rückgabe 0. Sonst `B(37A6)[q]` += (`B(43D0)[6p]` / 10 + 1)·2 (Byte, ohne Vorzeichen
    gelesen); lim = `B(06BA)[t mod 4]` · (`B(43D1)[6q]` / 10 + 1) mit t = `W(3478)[p]` (Rest mit Vorzeichen; Ladebild 10, 9, 7, 9);
    `150F:1774(q, W(3424)[p] ≤ lim ? 1 : 0)`; `2C3F[p]` = 0; Ton `(0, 3Fh)`.
  - sonst (Rakete): `37A6[q]` += 28h; Ton `(0, 40h)`.
  - beide: `B(3782)[q]` = 4, `B(4BBA)[p]` = 1, Rückgabe 1. Kein q → 0.
- **`11DA(x, y)`** (Zelle getroffen): c = Zelle; Bit 0 = 0 → Rückgabe 0. k = c / 8. `W(3424)[p]` > 16 → **Halt**. Sonst
  o = `09C3(x, y)`; o = p und k ≠ 2 → **Halt**. (**Halt:** `4BBA[p]` = 0, Ton `(0, 41h)`, Rückgabe 1.) k = 5 → `136C(x, y)`,
  `4BBA[p]` = 3, Rückgabe 1. Sonst `4BBA[p]` = 2; k = 4 → `167B(x, y)`, weiter bei „Rest“; k ≥ 8 (k < 7 ohne Vorzeichen geht zu
  „Rest“; n = k − 8 als Byte mit Vorzeichen, n < 0 → „Rest“) → `1E7E:083F(x, y, n)`, Ton `(0, 42h)`, Rückgabe 1. **Rest:** Ton
  `(0, 42h)`, `1E7E:08D3(x, y)`, Rückgabe 1.
- **`12E8(x, y)`** (Reichweite): `W(2F28)[p]` ≠ 0 → 0. Sonst bei freier Zelle (k = 0) `1E7E:0E21(44E2[p] / 10 + 4, 44EA[p] / 10)`;
  `4BBA[p]` = 0; Ton `(0, 43h)`; Rückgabe 1.
- **`136C(x, y)`** (Roboter in der Zelle): erstes q = 0…3, q ≠ p, mit `B(084C)[q]` ∈ {x, x − 1} und `B(0850)[q]` ∈ {y, y − 1}
  (Roboter belegt 2 × 2 Zellen; Bytes ohne Vorzeichen): `1E7E:08F1(q, 1)`; `B(37C7)` |= 2 (Kampfende-Merker); Ton `(0, 44h)` und
  `(2, 44h)`; `150F:1736(q)`; `141A(q)`. Sonst nichts.
- **`141A(q)`** (Beute von q für p): Tafel x0 = `W(0868)[p]` + 8, y0 = `W(0870)[p]` + 4. Anteil a = (`B(43CE)[6p]` / 10 + 1)·10,
  mindestens 20; Geldanteil g = (`B(43CF)[6p]` / 10 + 1)·2, mindestens 4 (32 Bit, Bytes ohne Vorzeichen). `0535:095C()`;
  `0A69:0090(x0, y0 + 0Fh, 2Ch, Text 24 [3832]:[3830], 1, FFFFh)`; `0A96:0311(48h, A0h, 20h, x0 + 8, y0 + 15h)`. Für w = `W(45D0)` =
  0…3 (globale Schleifenvariable, bleibt 4): m = `W(3CF4)[4q + w]` (mit Vorzeichen) · a / 100 (LXMUL, LDIV); `0A96:057A(x0 + 11h,
  y0 + 1Ah + 8w, m, 3, 0, FFFFh)`; `3CF4[4q + w]` −= m; `W(3D22)[4p + w]` += m (16 Bit). Danach G = Geld `D(3CD2)[q]` · g / 100;
  `0A96:05FB(x0 + 2, y0 + 3Ah, G, 5, 0, FFFFh)`; `3CD2[q]` −= G (32 Bit); `W(4BDA)[p]` += Low-Wort von G; `W(2C26)[p]` = 1000.
  Der Port sammelt G mit 32 Bit (`Dgroup.RobotLoot`, `4BDA` bleibt das Low-Wort) und zahlt sie in `1C2D` ganz aus (`[APPROX]`, korrigierter Fehler des Originals, Nutzer 31.12.2026, #541, [geldbetraege-32-bit.md](../analyse/geldbetraege-32-bit.md)).
  Ab 1.000 erbeuteten Waren zeigt der Port vier Ziffern (`[APPROX]`, korrigierter Fehler des Originals, Nutzer 01.01.2027, #546, [anzeigefelder.md](../analyse/anzeigefelder.md)).
- **`167B(x, y)`** (Marke entfernen): j = 0…3 außen, i = 0…6 innen: erste Marke mit `B(43FE)[7j + i]` = x und `B(441A)[7j + i]` = y
  (Bytes **mit** Vorzeichen erweitert) bekommt `43FE[7j + i]` = FFh. Alle Spieler, auch p.
- **`0FA1`** (Explosion klingt aus, `2EA8[p]` = 2): nur bei `W(3D1A)` mod 6 = 0 (Rest mit Vorzeichen): `W(45C4)[p]` += 1; < 4 →
  `W(3324 + 26·p)` = `45C4[p]`; sonst `23AA()`, `W(2EA8)[p]` = 0.
- **`1D26`:** `W(3CE8)[p]` −= 1; = 8 → `1D67(2)`, = 0 → `1D67(0)`.
- **`189C`** (Minen): t = `B(2F01)[p]` + 1 (Typ, FFh → 0), i = `B(0751)[p]`. `W(0749)[p]` −= 1, dann:
  - = `W(073F)[t]` − 7 → `1B83(W(2C16)[p])`;
  - sonst = `073F[t]` − 8 → bei `2C16[p]` ≠ −1 und `43FE[7p + i]` ≠ FFh `1E7E:088D(43FE[7p + i], 441A[7p + i])` (mit Vorzeichen);
  - sonst = 0 → `W(2C16)[p]` = −1; bei `W(2EF8)[p]` > 0 (ohne Vorzeichen): i += 1, ab 7 wieder 0, `0751[p]` = i; Marke vorhanden
    (`43FE[7p + i]` ≠ FFh) → `2C16[p]` = `1AAC(43FE[7p + i], 441A[7p + i], 3)`; ≠ −1 → `1E7E:08B5(x, y)` der Marke, Ton `(0, 45h)`,
    `2EF8[p]` −= 1. In allen Fällen dieses Zweigs zum Schluss `0749[p]` = `073F[t]` (Ladebild `073F` = 25, 18, 15, 12, 9).
- **`1B83(q)`** (Explosion an q): q = −1 → nichts. r = `random(1)` (0…1). r = 0 → `B(37A6)[q]` += 8, `B(3782)[q]` = 4, Ton `(0, 46h)`.
  Sonst Zelle (X, Y) = (`W(4BE2)[q]`, `W(4BEA)[q]`) frei (k = 0) → r1 = `random(6)`, r2 = `random(6)`,
  `1E7E:0E21(8·X + 34h + r2, 8·Y − 7 + r1)` (Turbo C wertet rechts zuerst aus: y-Ziehung zuerst). Ziehungen: 1 oder 3, dazu
  `0E21` 1×.
- **`1E7E:08B5(x, y)`:** `1E7E:0DB3(40h, 30h, x, y, 21h)` – Zellwert 21h (Art 4, Bit 0 gesetzt), Kachel (40h, 30h).

## Zustand (geschrieben; direkt und indiziert)

Spalte „auch“: weitere Schreiber in den Robotersegmenten (Durchsuchung der Disassembly `0EDE`, `150F`, `1E7E`, `0535`, `1C68`,
`16D6`, `12C8`). Alle Felder, die mehrere Spuren schreiben, stehen in der Schnittstelle des Plans (Spur `zug` legt sie an) oder
haben schon einen Namen; nur hier geschrieben sind `072F`, `2C12`, `0733`, `0737`, `073B`, `0749`, `0751`, `2C16`, `45C4`.

| DS-Offset | Breite | Vorz. | Bedeutung (vorläufig) | geschrieben von (hier) | auch |
|---|---|---|---|---|---|
| `44E2` / `44EA` | W[4] | s | Schusslage x/y in Zehntelpixeln | `0C0D`, `0DC7` | `0A37` |
| `2F28` | W[4] | s | Restreichweite des Schusses | `0C0D` | `0A37` |
| `3424` | W[4] | s | Flugschritte | `0C0D`, `0DC7` | `0A37` |
| `072F` / `2C12` | B[4] | s | zuletzt geprüfte Zelle x/y, FFh keine | `0C0D` | – |
| `45C4` | W[4] | s | Explosionsbild 0…4 | `0C0D`, `0DC7`, `0FA1` | – |
| `2EA8` | W[4] | s | Schusszustand 0 / 1 fliegt / 2 Explosion | `0C0D`, `0DC7`, `0FA1` | `0388`, `0A37` |
| `0733` / `0737` / `073B` | B[4] | s | Rakete: Schrittteiler (2), Bildzähler (10), Bildwechsel 0/1 | `0DC7` | – |
| `2C2E` / `2C36` | W[4] | s | Rakete: Geschwindigkeit vx/vy (−10…10) | `0DC7` | `0A37` |
| `3324 + 26·p` | W | s | Bild des Objekts p (`330C + 1Ah·p + 18h`) | `0DC7`, `0FA1` | `0535:0D04` |
| `2C3E` | B | s | fliegende Raketen | `0DC7` | `0009`, `0A37` |
| `2C3F` | B[4] | – | Schuss scharf (≠ 0) | `1039` | `0A37` |
| `37A6` | B[4] | – | Schaden je Spieler (Summe, Byte) | `1039`, `1B83` | `0388`, `091F`, `16D2`, `1851` |
| `3782` | B[4] | – | Trefferanzeige (4) | `1039`, `1B83` | `0388`, `091F`, `16D2` |
| `4BBA` | B[4] | – | Ergebnis des Schusses 0/1/2/3 | `1007`, `1039`, `11DA`, `12E8` | `073E`, `150F:000B`/`0C7E`/`0FA3`/`1774` |
| `37C7` | B | – | Bit 1 = Roboter getroffen | `136C` | `0009`, `1D7E`, `150F:012E`, `1E7E:09FD` |
| `45D0` | W | s | globale Schleifenvariable (bleibt 4) | `141A` | `0388`, `1C2D` |
| `3CF4` | W[4][4] | s | Vorrat je Spieler und Ware (Abstand 8) | `141A` | `1C2D` |
| `3CD2` | D[4] | s | Geld | `141A` | `1C2D` |
| `3D22` | W[4][4] | s | erbeutete Ware je Spieler (Abstand 8) | `141A` | `0388` |
| `4BDA` | W[4] | s | erbeutetes Geld (Low-Wort) | `141A` | `0388` |
| `2C26` | W[4] | s | 1000 nach Beute | `141A` | `016D` |
| `43FE` | B[4][7] | s (gelesen) | Marke x, FFh leer | `167B` | `0535:063A`/`08ED` |
| `3CE8` | W[4] | s | Zähler zu `1D67` | `1D26` | `0A37` |
| `0749` | W[4] | s | Minentakt | `189C` | – |
| `0751` | B[4] | s | aktuelle Marke 0…6 | `189C` | – |
| `2C16` | W[4] | s | Ziel der Mine (Spieler, −1 keins) | `189C` | – |
| `2EF8` | W[4] | u | Minenvorrat (Roboterfeld 21) | `189C` | `1C68:03C8` |
| `48F4` (Zelle) | B | – | über `1E7E:0DB3` (`08B5`), `083F`, `08D3` | `1E7E:08B5` | R10 |

**Nur gelesen:** `37AA`, `3748`, `3478` (Wort; `0C0D` liest nur das Low-Byte), `06DC`/`06EC`/`06BA`/`073F` (Tabellen), `2C22`,
`375C`/`3764` (Roboterlage in Zehntelpixeln), `43B2`, `43CE`…`43D1` (`RobotParts`), `376C`, `084C`/`0850`, `0868`/`0870`,
`3830`/`3832`, `441A`, `2F01`, `3D1A`, `4BE2`/`4BEA`, `48F4`. Neue Namen trägt Teil 2 in `DATENLAYOUT.md` („R11 treffer“) und in
`src/Traders.Core/Robots/Combat/Hits/` ein; Felder der Schnittstelle über die Namen der Spur `zug`.

## Seiteneffekte in Reihenfolge

- **Zufall:** nur `1B83` (`random(1)`, bei r ≠ 0 und freier Zelle `random(6)` für y, dann für x) und die gerufenen `150F:1774`
  (1×), `1E7E:0E21` (1× je Aufruf aus `12E8` und `1B83`).
- **Ton** `21A7:0054(Kanal, Effekt)`: `0DC7` (2, 0) beim letzten Ende einer Rakete; `1039` (0, 3Fh) Schuss / (0, 40h) Rakete;
  `11DA` (0, 41h) Halt, (0, 42h) Hindernis; `12E8` (0, 43h); `136C` (0, 44h), (2, 44h); `189C` (0, 45h); `1B83` (0, 46h).
  Nur als Tonbefehl über `SoundControl`.
- **Grafik:** Befehlsliste: `141A` (`0535:095C`, `0A69:0090`, `0A96:0311`, je Ware `057A`, `05FB`), Zellen über `1E7E:0DB3`
  (`08B5`, `083F`, `08D3`, `08F1`, `088D`, `0E21`); Objektbild `3324 + 26·p`. Keine Uhr, keine Eingabe.

## C#-Umsetzung

`src/Traders.Core/Robots/Combat/Hits/` (Namensraum `Traders.Core.Robots.Combat.Hits`): `CombatHits` mit je einer
`public static`-Methode auf `Dgroup` und `[ORIGINAL]`-Marker je Routine – `Fly` (`0BEF`), `StraightShot` (`0C0D`), `Rocket`
(`0DC7`), `FadeExplosion` (`0FA1`), `Bounds` (`1007`), `Proximity` (`1039`), `CellHit` (`11DA`), `Reach` (`12E8`), `RobotHit`
(`136C`), `Loot` (`141A`), `RemoveMarker` (`167B`), `CountDownCooldown` (`1D26`), `Mines` (`189C`), `Explode` (`1B83`), `MineCell`
(`1E7E:08B5`). `OriginalRandom` nehmen die Routinen, die (auch über Gerufene) ziehen. Ton und Zeichnen gehen als `HitCommand`-Liste
(Arten `Sound`, `FillRect`, `Blit8`, `MaskedBlit`, `Text`, `CellText`, `Number`, `Money`, Argumente in der Reihenfolge des
Originals) an den Aufrufer; Befehle der gerufenen Hilfen (`CombatCommand`, `FieldCommand`, `LineupEvent`) werden in diese Liste
übernommen. Gerufen, nicht nachgebaut: `CombatHelpers` (`235F`, `1851`, `09C3`, `1AAC`, `1D67`, `23AA`, `1E7E:08D3`/`0E21`),
`CombatAi.React`/`DropTarget` (`150F:1774`/`1736`), `FieldCells` (`1E7E:083F`/`088D`/`08F1`/`0DB3`), `Lineup.ClearPanel`
(`0535:095C`), `LongMath` (LXMUL/LDIV). Neue Felder in `HitsLayout.cs` und `DATENLAYOUT.md` („Runde 11, Spur `treffer`“). Wie im
Original wird `37AA` vor jedem Zugriff neu gelesen und jeder Index 16-bittig gebildet.

## Prüfung

- `tests/Traders.Tests/Robots/Combat/Hits/CombatHitsDifferentialTests.cs`: `[DIFFERENTIAL]` je Routine gegen den RefEmu
  (`CombatHitsHarness`: `LoadOnly`, direkter Far-Call; Ton `21A7:0054` und die Zeichenroutinen `0A96:04D7`/`0311`/`013B`/`0525`/
  `057A`/`05FB`, `0A69:0090` durch `retf` ersetzt und mit Argumenten aufgezeichnet, alle gerufenen Routinen der anderen Spuren
  laufen im Original). Verglichen: Datensegment `0`…`DgroupLayout.Size` mit `DS:10D2`, Zahl der Ziehungen (`21FD:01BA`), AL und
  die Ton- und Zeichenaufrufe. Ein Bild (`21FD:051F`, `0D73:00D3`, `0A96:06A8`) würde als Aufruf „Frame“ den Vergleich brechen –
  keine Routine wartet auf ein Bild (belegt). Zufällige Kampfzustände je Fall (`new Random(seed + n)`) mit den Fällen oben; jeder
  Test prüft, dass seine Zweige erreicht wurden (z. B. `11DA`: Halt, Roboterzelle mit Beute, Marke, Hindernis, leere Zelle;
  `1B83`: 0, 1 und 4 Ziehungen; `189C`: Explosion, Marke neu, Suche, Mine gelegt).
- `CombatHitsGameDifferentialTests.cs` (Mehrrundenprobe): Zustände am Einsprung von `0BEF`, `0FA1`, `1D26`, `189C`, `11DA`, `12E8`,
  `136C`, `141A`, `1B83` aus einer echten Partie (`CombatHitsGame`: Standardpartie, Roboterkampf eingeschaltet, Zyklus 2/1 im
  Wechsel, Kampf für Kampf bis mindestens vier Kämpfe mit Schüssen in beiden Zyklen vorliegen – in der Standardpartie enden die Kämpfe der Wochen 1–3 nach einem Durchlauf ohne Schuss –, je Routine und Woche höchstens 60 Zustände als Stichprobe) im Gleichschritt mit dem
  Original; dieselben Zustände auch mit dem Schützen bzw. allen vier Spielern als Mensch (`IsComputer` = 0).
- Gegenproben (lokal, Mutation des Ports → rot): ohne Mindestanteil 20 % in `141A`, ausgelassene y-Ziehung in `1B83`,
  `37C7` Bit 1 nicht gesetzt in `136C`, Schrittgrenze `> 16` als `≥ 16` in `11DA`. Die Reihenfolge `1D26` vor `189C` je Spieler
  prüft Spur 0 im Kampfbild (`00F1`).

**Grenzfälle für den Port:** Divisionen runden gegen 0 (negative Lagen in `0C0D`); `1007` lässt x = 0 und 25 zu, y nur 1…24;
`1039`-Ergebnis in `0C0D` verworfen, in `0DC7` genutzt; `0C0D` liest die Richtung als Byte, `1039` als Wort (Rest mit Vorzeichen,
negativer Index möglich); `167B` vergleicht Marken mit Vorzeichen, `136C` Roboterlage ohne; `2EF8` ohne Vorzeichen; `37A6` und
`4BDA` laufen über (8 bzw. 16 Bit); `45D0` bleibt nach `141A` 4.
