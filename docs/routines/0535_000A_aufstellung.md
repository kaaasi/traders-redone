# 0535:000A, 0535:00B4, 0535:012B, 0535:027A, 0535:02C1, 0535:031E, 0535:0360, 0535:041F, 0535:05E8, 0535:063A, 0535:078A, 0535:07CA, 0535:08ED, 0535:095C, 0535:0995, 0535:0A07, 0535:0AE1, 0535:0B3F, 0535:0B8D, 0535:0BFD, 0535:0C88, 0535:0CB3, 0535:0D04, 0EDE:1EA8, 0EDE:1F3F – Aufstellung der Roboterphase (Sammelbefund)

- **Ladebild-Adresse:** Segment `0535` (Dateioffset `0x8950`, Größe `0xD40`); `0D04` endet in den ersten 9 Byte von Segment
  `0609` (`mov word [00A5], 4`, `pop si`, `pop bp`, `retf` ab `0535:0D3B`, Sprungziel `0535:0D41` = `0609:0001`). `0EDE:1EA8`
  (Dateioffset `0x14288`) und `0EDE:1F3F` sind Hilfen der Kampfwertanzeige. Nicht in R10: `0535:06CE` (Nachlauf nach dem Kampf, R11).
- **Aufgabe:** Vor dem Kampf zeigt `078A` die Tafeln der Spieler, `08ED` ihre Werte; `000A` lässt jeden Spieler seinen Quadranten des
  Kampffelds `DS:48F4` bestücken: im Menü (Modus `43B2` = 0Dh) eine Wahl 0 Marke (`3016`), 1 Teil (`40EC`), 2 Block (`33DC`),
  3 fertig; dann (Modus 0Eh) mit einem Zeiger Zellen setzen. Computer steuert `12C8` über dieselben Steuerbits `37C3`.
- **Aufgerufen von / Phase:** Aufruf 18 der Woche (`1C68:000B`) nacheinander: `12C8:000B`, `0535:078A`, `0535:08ED`, `0535:000A`
  (Spur `roboter` setzt zusammen). `0EDE:1EA8`/`1F3F` ruft in R11 auch der Kampf.
- **Parameter / Rückgabe:** Einsprünge ohne Parameter, Hilfen siehe unten; keine Rückgabe.
- **Aufrufgraph** (`tools/callgraph.py`): nach außen nur schon portierte bzw. Ausgaberoutinen (`0A96`, `0A69`, `21A7:0054`, `21AF`,
  `21FD`, `23CD`), `0E9E:000E`, `12C8:003B`/`0539`, `1E7E:083F`/`0870`/`088D`, `0EDE:1EA8`/`1F3F`; keine Aufrufstelle von `random`.
  Indizierte Schreibziele aus dem Disassembly: `43B2`, `3052`, `305E`, `3786`/`3788`, `302E`/`3030`, `2E90`, `3016`, `33DC`,
  `40EC`, `157A`, `43FE`, `441A`, `330E`, `3320`/`3322`, `3324`, `330C` (+0 über `21AF:045E`); direkt `37AA`, `3CE6`, `00A3`, `00A5`.

## Routinen

| Adresse | Name im Port | Inhalt |
|---|---|---|
| `000A` | `Run` | Ton (0, 38h), (1, 39h), (2, 3Ah); `0BFD`, `00B4`, `0C88`; `3CE6` = 4; `21FD:026C(DS:0E4C)`, `0B8D`, Einblenden `21FD:0329`, leere Liste, `012B`; je Spieler `21AF:0472` und `063A`; Ton (0, 0), (1, 0), (2, 0). |
| `00B4` | `Players` | Je Spieler: leere Liste, `031E(0)`, `21FD:060D`, Modus 0Eh, Zeiger = Start `0844/0848[p]` (Byte → Wort); Computer (`0840` = 1) → `12C8:003B`. |
| `012B` | `Loop`/`PassFrames` | Solange `3CE6` ≠ 0 (vorher geprüft): `21FD:051F`, `23CD:071C([082E])`, `0A96:06A8`, `001B`, `21FD:0245`, `12C8:0539`, `0E9E:000E`; je Spieler nach Modus: 0Dh → `0AE1(1Ah)`, links `027A(−1)`, rechts `027A(1)`, Feuer `02C1`; 0Eh → hoch `0360(0, −1)`, runter `(0, 1)`, links `(−1, 0)`, rechts `(1, 0)`, Feuer `041F`; Merker `43F0`/`44BE`/`439D`/`44BA`/`4894` je neu gelesen. Dann `0D04`, `06A8`, `23CD:06E9([082E])`. Am Ende `21FD:0665`. |
| `027A` | `StepOption` | o = `2E90[p]` + Schritt (Byte, mit Vorzeichen); 0 ≤ o ≤ 3 → `031E(o)`, Bewegungsverzögerung `3786` = 0Fh (Doppelwort). |
| `02C1` | `TakeOption` | `2E90` = 3 → `21AF:045E(p)`, `095C`, `3CE6` − 1, Modus 6; sonst Modus 0Eh. Feuerverzögerung `302E` = 2710h, `0B3F(0)`. |
| `031E` | `ShowOption` | `095C`, `0995(o, Text DS:37D0/37D2 + 4o)`, `0A07(o)`, `2E90[p]` = o. |
| `0360` | `MovePointer` | x = `3052[p]` + dx nur, wenn `0854[p]` ≤ x ≤ `0858[p]` (Wort mit Vorzeichen gegen Byte); y ebenso mit `085C`/`0860`; `0CB3`. Nur Mensch (`0840` = 0): Bewegungsverzögerung 6, Feuerverzögerung 0. |
| `041F` | `Press` | Zelle aus den Low-Bytes von `3052/305E[p]`, v = `48F4[26x + y]` / 8. v = 1 (eigener Roboter) → Feuerverzögerung 2710h, Modus 0Dh. Sonst Feuerverzögerung 7; v = 5, 6 oder ≥ 0Dh → nichts. Wahl 0: `3016` ≠ 0, v ≠ 4 → `05E8(v)`, `1E7E:088D`, `3016` − 1, `0A07(0)`. Wahl 1: `40EC` ≠ 0; v ≥ 7 → Art v − 6 (Byte; > 5 → nichts), ohne Erstattung; v < 7 → `05E8(v)`, Art 0; `1E7E:083F(x, y, Art)`, `40EC` − 1, `0A07(1)`. Wahl 2: `33DC` ≠ 0, v ≠ 3 → `05E8`, `1E7E:0870`, `33DC` − 1, `0A07(2)`. Andere Wahl: nichts. |
| `05E8` | `Refund` | v = 4 → `3016` + 1; v = 3 → `33DC` + 1; v ≥ 7 (vorzeichenlos) → `40EC` += v − 6. |
| `063A` | `CollectMarkers` | y von `085C` bis `0860[p]` (außen), x von `0854` bis `0858[p]`: Zelle / 8 = 4 → `43FE/441A[7p + n]` = x, y; n ohne Obergrenze (mehr als 7 Marken schreiben in die Nachbarfelder). |
| `078A` | `StrengthPanels` | Leere Liste, je Spieler `07CA(0868[p], 0870[p])`, `21FD:060D`. |
| `07CA` | `Panel` | (x, y): Rechtecke `04D7` (x+4, y, 34h, 4Ch, 0Bh), (x+5, y+1, 32h, 5Bh, Farbe), (x+7, y+5Ch, 2Eh, 3, Farbe), (x+6, y+4, 2Eh, 46h, 0Bh), Rahmen `0481` (x+7, y+3, 2Eh, 46h, 1), (x+1, y+4, 3, 48h, 0Ch), `0030(48h, 20h, 38h, 18h, x, y+4Ch)`, `01AA(F0h, 4Bh, 38h, 13h, x, y+4Ch, Farbe)`; Farbe = `0864[p]`. |
| `08ED` | `PanelValues` | Leere Liste; je Spieler `157A` = 1, `43FE[7p..7p+6]` = FFh, `377C[p]` = 0 → `0EDE:1F3F`, `0EDE:1EA8(0)`, `1EA8(1)`; `21FD:060D`. |
| `095C` | `ClearPanel` | `04D7(x+8, y+4, 2Ch, 44h, 0Bh)` mit x, y = `0868/0870[p]`. |
| `0995` | `OptionText` | (o, Text): o ≤ 2 (Wort mit Vorzeichen) → `0A96:02D6(DS:0090[o], A0h, 18h, x+8, y+0Ah)`; immer `0A69:0090(x+8, y+2Dh, 2Ch, Text, 0, 0Bh)`. |
| `0A07` | `Values` | (o): Farben 5, gewählte (o ≤ 2 vorzeichenlos) 7; `057A(x+15h, y+37h/3Dh/43h, 3016/40EC/33DC[p], 0, 3, Farbe, 0Bh)`. |
| `0AE1` | `BlinkStep` | (n): `157A[p]` − 1; = 0 → `0B3F(0)`, `157A` = n; sonst = n/2 (`idiv`) → `0B3F(1)`. |
| `0B3F` | `OptionFrame` | (b): `0481(x+7, y+3, 2Eh, 46h, b = 0 ? 1 : 4)`. |
| `0B8D` | `WeatherColours` | Wetter `40E6` = 3 → Farben 4..7 aus `DS:0093`; = 5 → 4..7 aus `DS:009B`, Farbe 0 = 567h, 0Ch = 247h (`21FD:02C9`). |
| `0BFD` | `PointerObjects` | Je Spieler Objekt `330E[26p]` (+2) = 0Ah; `21AF:022B(p, 20h·p, D0h, 20h·p, DAh)`; Bilder f = 0..5: `21AF:00CA(p, f, 10h·f + E0h, 0Ah·p, 10h·f + D0h, 3Ah)`. |
| `0C88` | `ShowPointers` | Je Spieler `0CB3`, `21AF:0412(p, 0)`. |
| `0CB3` | `PlacePointer` | Objekt p: x (+14h) = 8·`3052[p]` + 37h, y (+16h) = 8·`305E[p]` − 5. |
| `0D04` | `Animate` | `00A5` − 1; bei 0: `00A3` + 1, > 5 (mit Vorzeichen) → 0; Bild (+18h) der Objekte 0..3 = `00A3`; `00A5` = 4. |
| `0EDE:1EA8` | `PanelValue` | (b): b = 0 → `057A(x+0Ch, y+5Ah, 376C[4p], 0, 3, 8, 1)`, sonst `057A(x+25h, y+5Ah, 376E[4p], 0, 1, 0Bh, 1)`. |
| `0EDE:1F3F` | `PanelMark` | `04D7(x+9, y+56h, 2, 2, 1)`. |

## Zustand
| DS-Offset | Breite | Vorzeichen | Bedeutung | gelesen/geschrieben |
|---|---|---|---|---|
| `0090` | B[3] | u | Symbol der Wahl 0..2 | g |
| `0093`, `009B` | W[4] je | – | Grundfarben 4..7 bei Wetter 3 bzw. 5 | g |
| `00A3` / `00A5` | W | s | Bild der Zeigeranimation 0..5 / Durchläufe bis zum nächsten (4) | g/s |
| `0840` | B[4] | u | `IsComputer` (1 Computer; nur 0 bekommt in `0360` Verzögerungen) | g |
| `0844`/`0848` | B[4] | u | Startzelle | g |
| `0854`–`0860` | B[4] je | u | Quadrant | g |
| `0864` | B[4] | u | Farbe der Tafel | g |
| `0868`/`0870` | W[4] | s | Tafel x, y | g |
| `157A` | W[4] | s | Blinkzähler des Wahlrahmens | g/s |
| `2E90` | B[4] | u | gewählte Wahl 0..3 (`RobotLineupLayout.Wanted`) | g/s |
| `3016`, `40EC`, `33DC` | W[4] | s | Vorrat Marken, Teile, Blöcke (Roboterfelder 25, 23, 24) | g/s |
| `302E`, `3786` | DW[4] | s | Feuer- und Bewegungsverzögerung (`0E9E`) | s |
| `3052`/`305E` | W[4] | s | Zeiger (Feldzelle) | g/s |
| `330C` + 1Ah·p | Objekt | – | +0 aktiv, +2 Ebene, +14h/+16h x/y, +18h Bild (`21AF`) | s |
| `376C`/`376E` | W[4] Schritt 4 | u | Werte der Tafel (Roboterfelder 19, 20) | g |
| `377C` | B[4] | u | Roboterfeld 22; 0 → Marke `1F3F` | g |
| `37AA` | B | s | Spielerschleife | g/s |
| `37C3`, `43F0`, `44BE`, `439D`, `44BA`, `4894` | B[4] | u | Steuerbits und Merker (`0E9E:000E`) | g |
| `37D0` | far[] | – | Texttabelle (Text der Wahl o bei 4o) | g |
| `3CE6` | B | u | Spieler noch beim Aufstellen | g/s |
| `40E6` | B | s | Wetter | g |
| `43B2` | B[4] | u | Modus: 0Dh Menü, 0Eh setzen, 6 fertig | g/s |
| `43FE`/`441A` | B[4][7] | u | Marken x, y (FFh leer) | s |
| `48F4` | B[26][26] | u | Kampffeld (Spur `feld`) | g/s über `1E7E` |

## Seiteneffekte in Reihenfolge
Kein Zufall (`DS:10D2` unverändert), keine Uhr. Eingabe nur über `0E9E:000E` (je Durchlauf einmal) und die Pause `21FD:0245`.
Grafik über die Befehlsliste `0A96` und die Objekte `21AF`/`23CD`, Seitenwechsel `21FD:051F`/`060D`/`0665`, Palette `21FD:026C`,
`02C9`, `0329`; Ton nur `21A7:0054` am Anfang (38h–3Ah auf Kanal 0–2) und Ende (0). Bilder: `060D` und `051F` je ein bis zwei
Rückläufe (`Planting.Flip`), `0329` 8·3 (Kartenmodus 1: 8·4); jeder Durchlauf von `012B` ein Seitenwechsel.

## C#-Umsetzung
`src/Traders.Core/Robots/Lineup/Lineup.cs` (eine Methode je Routine, `[ORIGINAL]`), Adressen `LineupLayout.cs`, Anforderungen
`LineupEvents.cs` (`LineupEvent` für eigene Zeichenaufrufe und die Befehle der Feld-Hilfen, `FieldEvent` für Liste, Seiten,
Objekte, Palette, Ton), Handler `LineupStep.cs` (`ResetMarks` = `12C8:000B`, `StrengthPanels`, `PanelValues`, `Lineup`) mit
`LineupHost` (`0E9E:000E` = `ControlReader.ReadAll`, Pause `Planting.Pause`). Aufrufe in Ausgaberoutinen gehen als Anforderung
an die Szene; die Kernanteile von `21AF:0412`/`045E`/`0472` (Objekt +0, +18h) macht der Kern. Keine `[APPROX]`.

**Szene (Teil 3):** `src/Traders.Presentation/Robots/LineupScene.cs`. Jede `LineupEvent` ist genau ein Aufruf der Grafikschicht mit
den Originalargumenten in Aufrufreihenfolge: `04D7` → `AddFilledRect`, `0481` → `AddFrame`, `0030` → `AddBlit`, `01AA` →
`AddMaskFill`, `02D6` → `AddBlit40`, `0A69:0090` → `AddCenteredText` (Farbe 0, Schatten 0Bh), `057A` → `AddNumber` (Low/High-Wort),
`0311` → `AddBlit8`, `0525` → `AddText`. Die `FieldEvent`s (Liste, Seiten, Objekte, Palette, Einblenden, letztes Bild) spielt die
Ausgabeseite von `FieldScene` (Ebene `0609`) Bild für Bild ab wie im Anbau; die Objektfelder des Kerns werden vor dem Lesen gespiegelt.

## Prüfung
- `tests/Traders.Tests/Robots/Lineup/LineupDifferentialTests.cs`: jede Routine einzeln auf erzeugten Zuständen (Modus, Wahl,
  Zeiger innen/am Rand/außen, Vorräte 0/1/groß/negativ, Zellwerte 0–13 und 31, Blinkzähler um n/2, Verzögerungen,
  Animation um 5, Wetter 3/5/sonst, Tafeln außerhalb des Bilds), dazu die Schleife `012B` Durchlauf für Durchlauf und `000A` ganz
  mit Computern und bis zu zwei Menschen (Steuerung 4 und 3, Tasten aus einer Strategie, auf der Portseite aufgezeichnet und im
  Original nachgespielt). Verglichen: ganzes DS (außer den Objektzeigern und Wiederherstellungssätzen von `21AF`, Ausgabe),
  `DS:10D2`, Folge der Aufrufe mit Argumenten. Endlichkeit: Die Schleife endet nur, wenn alle Spieler „fertig“ wählen; Fälle,
  in denen der Port nach 30 000 Durchläufen bzw. 60 000 Bildern nicht fertig ist, werden verworfen und gezählt, das Original
  läuft mit Befehlsbudget.
- `tests/Traders.Tests/Robots/Lineup/LineupGameStateDifferentialTests.cs` (Mehrrundenprobe): Standardpartie mit Roboterkampf,
  Zyklus 2/1, Zustände am Einsprung von `078A`, `08ED`, `000A` in den Wochen 1–4 (`RobotLineupGame`, gemeinsam mit Teil 1);
  `000A` mit vier Computern und mit einem bzw. zwei Menschen.
- Gegenprobe (lokal, nicht eingecheckt): v ≥ 0Ch statt 0Dh in `041F`, Animation > 4 statt > 5, gewählte Farbe 6 statt 7 → rot.
- `tests/Traders.Tests/Presentation/Robots/LineupFrameDifferentialTests.cs` (Teil 3, Bildharness `LineupFrameHarness` nach dem
  Vorbild `PlantingFrameHarness`): Schnappschüsse der Partie von `RobotLineupGame` am Einsprung von `078A`, `08ED`, `000A` in den
  Wochen 1 und 2 (Zyklus 1 und 2); das Original läuft mit echter Grafik, der Port als `LineupStep` (Aufruf 18) in der
  `PhaseMachine` mit `LineupScene`. Je Rücklauf des Originals (Einsprung `0D73:00D3`): Bildzähler (k-ter Rücklauf = k-tes Bild
  des Ports, k-te Rücklaufwarte der Szene im selben Bild), DS (außer `PlantingFrameHarness.Owned`), Zahl der `random`-Aufrufe,
  vier VRAM-Ebenen, DAC, CRTC-Start; beim Rücksprung noch einmal. `000A` mit vier Computern (auch Wetter 3 und 5) und mit
  einem oder zwei Menschen (Steuerung 4 und 3, anderen Vorräten): Tasten werden je Rücklauf aus dem Portzustand gewählt und dem Original als echte
  Make-/Break-Codes innerhalb dieser Rücklaufwarte gegeben (wo sie Interrupts sperrt, gleich nach ihrem Ende vor dem nächsten
  Rücklauf oder Steuerlesen; Tastaturabstand des RefEmu dafür 16 PIT-Takte statt 10 ms). Gegenproben im Test: Seitenwechsel ausgelassen, Objekte nicht
  gezeichnet, Tafelfarbe + 1, ein Bild zu viel → rot.
