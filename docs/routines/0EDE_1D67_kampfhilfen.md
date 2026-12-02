# 0EDE:0489 / 0EDE:09C3 / 0EDE:1851 / 0EDE:1AAC / 0EDE:1D67 / 0EDE:1DB2 / 0EDE:1DCF / 0EDE:1DFF / 0EDE:1FC3 / 0EDE:2284 / 0EDE:22CF / 0EDE:2333 / 0EDE:235F / 0EDE:23AA / 1E7E:08D3 / 1E7E:0E21 – gemeinsame Kampfhilfen (Sammelbefund)

- **Ladebild-Adresse:** Segment `0EDE` (Dateioffset `0x123E0`, Größe `0x23F0`), Segment `1E7E` (`0x21DE0`); alle Far-Routinen
  (`retf`), Dateioffset = Segmentanfang + Offset (z. B. `1D67` bei `0x14147`, `1E7E:0E21` bei `0x22C01`).
- **Aufgabe:** kleine Hilfen des Roboterkampfs für den Spieler am Zug `p = DS:37AA` (Byte mit Vorzeichen): Startlage,
  Rückkehr an den Start, nächster Gegner, Objektlage und -bild, Tafel und Schadensbalken, Funken, leere Zelle, Trümmerbild.
  Bedeutungen der Felder sind aus dem Code gelesen; wo nur ein späterer Schreiber sie bestätigen kann, steht **vermutet**.
- **Aufgerufen von / Phase:** Aufruf 18 der Woche (Kampf `0EDE:0009`). Laut `tools/callgraph.py` (R11, Leitstelle-Schnitt
  nachgeprüft, Teil 1 dieser Spur): `0489` von `0388`, `1851`; `09C3` von `0535:06CE`, `073E`, `11DA`; `1851` von `0C0D`, `16D2`;
  `1AAC` von `0A37`, `189C`; `1D67` von `0388`, `0548`, `1CD1`, `1D26`; `1DB2` von `016D`, `0224`, `051C`; `1DCF` von `16D2`, `1DB2`;
  `1DFF` von `051C`, `16D2`; `1FC3` von `0623`, `06B0`, `073E`; `2284` von `073E`, `225F`; `22CF` von `0623`, `06B0`, `16D2`,
  `1D67`; `2333` von `0009`, `0548`, `1851`; `235F` von `0C0D`, `0DC7`, `2346`; `23AA` von `0009`, `0FA1`; `1E7E:08D3` von `091F`,
  `11DA`; `1E7E:0E21` von `12E8`, `1B83`.
- **Parameter / Rückgabe:** Wortargumente ab `bp+6`; Rückgabe nur `09C3` (AL), `1AAC` (AX). Kein `si`/`di` geht verloren.

## Ablauf (eigene Worte)

Indexrechnung immer 16 Bit: `p` per `cbw`, Wortfelder mit `shl` (2p), Doppelwortfelder 4p, Objekte `imul 1Ah`.

- **`0489` Startlage:** `RobotCellX/Y[p]` = Byte `StartX/StartY[p]` (`0844`/`0848`, ohne Vorzeichen); danach aus den eben
  geschriebenen Wörtern `RobotX10[p] = (8·x + 35h)·10`, `RobotY10[p] = (8·y − 4)·10` (unteres Wort von `imul`); `RobotIndex[p] = p`.
- **`09C3(x, y)` Viertel:** Vergleiche mit Vorzeichen gegen 0Dh: x < 0Dh → 0 bzw. 3 (y ≥ 0Dh); sonst 1 bzw. 2. Nur AL.
- **`1851` an den Start:** `0EDE:0322` (Bereitschaft, R10), `Robot37A6[p] = 0`, `2333`, `0489`, `RobotPhaseMode[p] = 0Fh`; für einen
  Menschen (`IsComputer[p] = 0`) `MoveDelay[p]` (Doppelwort) = 2710h. Bei `p = 4` (Rest einer Spielerschleife) ist `Robot37A6[4]`
  das Byte `37AA` selbst: danach gilt `p = 0` (jede Folgeroutine liest `37AA` neu).
- **`1AAC(x, y, r)` nächster Gegner:** für si = 0…3 ohne p und nur Modus 10h: `cx = |x − RobotCellX[si]|`, `dy = |y −
  RobotCellY[si]|` (16 Bit, Vergleich mit Vorzeichen), verworfen bei `cx > r` oder `dy > r`; Gewicht `(größer − kleiner)·5 +
  kleiner·7`; der erste mit Gewicht < bisher bestem (Start 2710h) gewinnt; Rückgabe dessen Nummer, sonst −1.
- **`1D67(t)`:** `RobotTurn[p] = (byte)t`, dann `22CF`.
- **`22CF` Bild des Roboterobjekts p + 4:** `+18h` = `13h − HitFlash[p]` falls ≠ 0, sonst `12h + RobotTurn[p]` falls ≠ 0, sonst
  `RobotDirection[p]`.
- **`2284` / `235F`:** Objekt p + 4 (`+14h`, `+16h`) = `RobotX10/Y10[p] / 10`; Objekt p = `ShotX10/Y10[p] / 10` (`idiv`).
- **`2333` / `23AA`:** `21AF:045E(p + 4)` bzw. `(p)`: Byte `+0` des Objekts = 0 (im Kern, wie R10 `21AF:0472`).
- **`1DB2` Tafel:** `0535:095C` (Tafel leeren, R10), dann `1DCF(0)`, `1DCF(1)`, `1DCF(2)`.
- **`1DCF(k)` Teilebalken:** `1C68:0E87(PanelX[p] + 8, PanelY[p] + 4, k)` (R10, Szene des Kaufs; der Kern gibt den Befehl mit
  der Stufe `1C68:0B02(k)` weiter).
- **`1DFF(k)` Schadensmarke:** x = `PanelX[p] + (k/2)·12 + 12`, y = `PanelY[p] + (k mod 2)·4 + 4Eh` (`idiv` mit Vorzeichen);
  `0A96:04D7(x, y, 0Ch, 3, 1)`; ist `w = RobotParts[6p + k] / 10 · 2` > 0, dazu `0A96:04D7(x, y, w, 3, PartBarColour[k])`.
- **`1FC3` Funken:** Basis `(RobotX10[p]/10 + 1, RobotY10[p]/10)`, si = `RobotDirection[p]`; je Tabelle `075E`, dann `076E`:
  `random(3)`; ist das Ergebnis ≠ 0, Punkt (Basis x + Byte/16, Basis y + Byte & 0Fh) lesen (`23CD:06DE`) und bei Farbe 6
  `0A96:03FB(x, y, 0Eh)` setzen. Immer **zwei** Ziehungen; der gelesene Punkt entscheidet nur über das Zeichnen.
- **`1E7E:08D3(x, y)`:** `1E7E:0DB3(8, 28h, x, y, 0)` (R10: Blit und Rasterbyte 0).
- **`1E7E:0E21(x, y)` Trümmer:** `s = random(1)·8` (**eine** Ziehung, 0 oder 1); `0A96:013B(s, 20h, s + 60h, 3Fh, 8, 8, x, y)`.

## Zustand

Felder, die mehr als eine Kampfspur schreibt, legt diese Spur in `DgroupLayout.cs` an (Schnittstelle R11, R11PL-3); Liste und
Beleg in `docs/analyse/DATENLAYOUT.md` „Runde 11, Spur `zug`“ (Schreibziele aller 115 Routinen der Hülle, auch `[bx+…]`/`[si+…]`).

| DS-Offset | Breite | Vorzeichen | Bedeutung | gelesen/geschrieben |
|---|---|---|---|---|
| `37AA` | B | s | Spieler am Zug | L (`1851` schreibt bei p = 4 über `37A6[4]`) |
| `0844`/`0848` | B[4] | u | `StartX`/`StartY` (R10) | L `0489` |
| `4BE2`/`4BEA` | W[4] | s | `RobotCellX`/`RobotCellY` | S `0489`, L `1AAC` |
| `375C`/`3764` | W[4] | s | `RobotX10`/`RobotY10`, Zehntelpixel | S `0489`, L `1FC3`, `2284` |
| `3D14` | B[4] | – | `RobotIndex`: Viertel der Roboterzelle; `0489` schreibt p (Startviertel = p), `073E` das Viertel der neuen Zelle (#351) | S `0489` |
| `37A6` | B[4] | u | `Robot37A6` (vermutet: Zähler von Zug und Treffer) | S `1851` |
| `43B2` | B[4] | u | `RobotPhaseMode` (0Fh wartet, 10h im Feld) | S `1851`, L `1AAC` |
| `0840` | B[4] | u | `IsComputer` | L `1851` |
| `3786` | D[4] | – | `MoveDelay` (Eingabeverzögerung) | S `1851` |
| `45D2`, `376C`, `43CE` | – | – | über `0EDE:0322` (R10) | L/S `1851` |
| `2C1E` | B[4] | u | `RobotTurn` (vermutet) | S `1D67`, L `22CF` |
| `3782` | B[4] | u | `HitFlash` (vermutet) | L `22CF` |
| `43E6` | W[4] | s | `RobotDirection` (Blickrichtung, vermutet) | L `22CF`, `1FC3` |
| `44E2`/`44EA` | W[4] | s | `ShotX10`/`ShotY10` | L `235F` |
| `330C` | B[8][1Ah] | – | Objektsätze: `+0` sichtbar, `+14h`/`+16h` Lage, `+18h` Bild | S `2284`, `22CF`, `2333`, `235F`, `23AA` |
| `0868`/`0870` | W[4] | s | `PanelX`/`PanelY` (R10) | L `1DCF`, `1DFF` |
| `0E6C` | B[6] | u | `PartBarColour` (R10) | L `1DFF` |
| `075E`/`076E` | B[16] | u | `SparkOffset1/2`: hohes Halbbyte x, niedriges y je Richtung | L `1FC3` |
| `48F4` | B[26][26] | – | Kampffeld (R10) | S `08D3` |
| `10D2` | D | – | Zufallszustand | S `1FC3` (2×), `0E21` (1×) |

## Seiteneffekte in Reihenfolge

- **Zufall:** `1FC3` genau 2×`random(3)`, `1E7E:0E21` genau 1×`random(1)`; alle anderen keine Ziehung.
- **Grafik** nur als Befehlsliste (`CombatCommand`): `1DB2` Rechteck (`095C`) + 3 Balken; `1DCF` Balken; `1DFF` 1–2 Rechtecke;
  `1FC3` 0–2 bedingte Punkte; `08D3` ein Blit; `0E21` ein maskierter Blit. Kein Bild wird gezeigt, kein Warten.
- **Pixel lesen:** nur `1FC3` (`23CD:06DE`, Zeichenseite); der Wert ändert keinen Zustand, nur ob der Punkt gezeichnet wird. Der
  Kern gibt deshalb den bedingten Befehl `PixelIfColour` weiter (keine Regelseite nötig, `AGENTS.md` §4).
- **Objekte:** `2333`/`23AA` blenden aus, `2284`/`235F`/`22CF` setzen Lage und Bild – Zustand im Datensegment, die Szene liest ihn.
- Keine Eingabe, kein Ton.

## C#-Umsetzung

`src/Traders.Core/Robots/Combat/Helpers/CombatHelpers.cs` (`public static` auf `Dgroup`, `OriginalRandom` bei `Sparks`/`Debris`,
Befehle `CombatCommand.cs`). Gerufen werden die R10-Ports `RobotReadiness.UpdateFights` (`0322`), `Lineup.ClearPanel` (`095C`),
`RobotHelpers.PartPairAverage` (`0B02`), `FieldCells.Cell` (`0DB3`). Namen der Felder: `DgroupLayout` (Abschnitt R11).

## Prüfung

`tests/Traders.Tests/Robots/Combat/Helpers/CombatHelpersDifferentialTests.cs` mit `CombatHelpersHarness`: zwei RefEmu-Maschinen;
die erste führt die Originalroutine aus, die zweite bekommt das Datensegment des Ports und spielt dessen Befehle mit den
Original-Zeichenroutinen nach (`0A96:04D7`/`013B`/`0311`/`03FB`, `23CD:06DE`, `1C68:0E87`). Verglichen: Datensegment bis
`DgroupLayout.Size` (Spielzustand, Befehlsliste, `DS:10D2`) und Zahl der Ziehungen (Haken auf `21FD:01BA`). Eingänge je Fall mit
eigenem Startwert: Spieler −4…7 (4 = Schleifenrest, Selbstüberschreibung in `1851`), Wörter an Vorzeichengrenzen, VRAM zur Hälfte
Farbe 6. Abdeckung beider Zweige gezählt (Mensch/Computer, Funke trifft/verfehlt, `random(1)` 0/1, Marke mit/ohne Balken).
Gegenprobe (lokal, je rot): Funkentabellen vertauscht, Ziehung negiert, Gewicht 7/5 statt 5/7, `≤` statt `<`, Menschenzweig
negiert, `37A6` nicht gelöscht, `35h` → `34h`, Trümmerziehung fest, `w ≥ 0`, Zeilenabstand 2, `12h − HitFlash`, Viertel `>`,
y aus `RobotX10`, nur zwei Balken.
