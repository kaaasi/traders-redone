# 0EDE:016D / 0EDE:0224 / 0EDE:16D2 / 0EDE:0623 / 0EDE:06B0 / 0EDE:073E / 0EDE:091F / 0EDE:1CD1 / 0EDE:0548 / 0EDE:0A37 / 0EDE:2346 / 0EDE:09EA / 0EDE:1F78 / 0EDE:225F / 1E7E:09FD – Zug eines Spielers im Roboterkampf (Sammelbefund)

- **Ladebild-Adresse:** Segment `0EDE` (Dateioffset `0x123E0`), Segment `1E7E` (`0x21DE0`); alle Far-Routinen (`retf`),
  Dateioffset = Segmentanfang + Offset (z. B. `016D` bei `0x1254D`, `1E7E:09FD` bei `0x227DD`).
- **Aufgabe:** der Zug des Spielers `p = DS:37AA` (Byte mit Vorzeichen) in einem Kampfdurchlauf: `0224` für einen Roboter, der am
  Start wartet (Modus 0Fh), `016D` für einen Roboter im Feld (Modus 10h) mit Schaden, Drehen, Fahren, Schießen und Feldaktion.
- **Aufgerufen von / Phase:** Aufruf 18 der Woche, Kampf `0EDE:0009` → `00F1` je Spieler (`37AA` = 0…3): Modus 0Fh → `0224`,
  10h → `016D`, andere Modi kein Zug (R11PL-1). Innen (Disassembly): `016D` ruft `1DB2`, `16D2`, `06B0`/`0623`, `073E(1)`/`073E(−1)`,
  `1CD1`/`0548`; `16D2` ruft `22CF`, `random(5)`, `1C68:0B02`, `1DCF`, `1DFF`, `150F:1B56`, `1826`, `1F78`, `1851`; `073E` ruft `09C3`,
  `091F`, `1FC3`, `2284`; `091F` ruft `1E7E:08D3`, `21A7:0054`; `0548` ruft `0A37`, `2333`, `09EA`, `1D67`; `0A37` ruft `1AAC`,
  `21A7:0054`, `2346`, `1EA8`; `09EA` ruft `1E7E:09FD`, `1F3F`, `21A7:0054`; `0224` ruft `0535:0AE1`/`0B3F`/`095C`, `225F`,
  `0A69:0090`, `1DB2`. `tools/callgraph.py` (R11-Schnitt): `0A37` ruft außer `0548` niemand; `09C3`/`1AAC`/`1FC3`/`2284` sind Kampfhilfen
  (Teil 1, gerufen, nicht nachgebaut), ebenso die R10-Ports `0EDE:1826`/`1EA8`/`1F3F`, `0535:0AE1`/`0B3F`/`095C`, `150F:1B56`,
  `1C68:0B02`.
- **Parameter / Rückgabe:** `073E(way)` Byte mit Vorzeichen (1 vor, FFh zurück); `091F(x, y, q)` drei Bytes (x, y mit
  Vorzeichen), Rückgabe AL 0/1; `0A37(weapon)` Byte; `1E7E:09FD` Rückgabe AL 0/1. Sonst keine.

Bedeutungen sind aus dem Code gelesen; **vermutet** heißt: nur aus dem Gebrauch geschlossen.

## Ablauf (eigene Worte)

Indexrechnung immer 16 Bit (`cbw`, `shl`, `imul`); jede Teilroutine liest `37AA` neu – `1851` überschreibt es bei p = 4 über
`37A6[4]` (Befund Kampfhilfen), danach gilt p = 0 auch im Rest von `016D`.

- **`016D` Zug im Feld:** Ist das Wort `Robot2C26[p]` ≠ 0 (ohne Vorzeichen), −1, bei 0 `1DB2` (Tafel neu). Ist `Robot37A6[p]` > 0
  (mit Vorzeichen) `16D2`. Rechts (`44BE[p]`) → `06B0`, sonst links (`43F0[p]`) → `0623`. Hoch (`439D[p]`) → `073E(1)`, sonst runter
  (`44BA[p]`) → `073E(FFh)`. Feuer (`4894[p]`) gedrückt → `1CD1`, sonst `0548`.
- **`0224` Warten am Start (alle Spieler mit Modus 0Fh):** `0535:0AE1(3Ch)` (Rahmen blinkt). Ist das Bit `08C6[p]` in `3488` gesetzt:
  Feuer und `45D2[p]` = 1 → `0535:0B3F(0)`, Modus 10h, `225F`, nur für einen Menschen (`0840[p]` = 0) `302E[p]` = 3E8h (Doppelwort);
  sonst hoch → `0535:095C`, `0A69:0090(PanelX + 8, PanelY + 27h, 2Ch, Fernzeiger DS:382C, 1, 0Bh)`, Bit in `3488` löschen.
  Ohne Bit: runter → `1DB2`, Bit setzen.
- **`16D2` Schaden:** nur bei `3D1A` mod 6 = 0 (`idiv`); `HitFlash[p]` − 1, solange ≠ 0 nur `22CF`. Sonst **eine** Ziehung
  `random(5)` = k, der laufende Teilindex si beginnt bei k, vor jedem Durchlauf si + 1 (nach 5 wieder 0); bis zu sechs Durchläufe.
  Teil (Byte, **ohne** Vorzeichen gelesen) ≥ 10 → Anteil = `Robot37A6[p]` (mit Vorzeichen), höchstens der Teilwert; beide verlieren
  ihn (Bytes). Hat sich die Stufe des Paars si/2 (`0B02(si/2)`) geändert und ist `Robot2C26[p]` = 0, `1DCF(si/2)`; dann `1DFF(si)`.
  Die Prüfung `Robot37A6[p]` ≤ 0 (mit Vorzeichen) steht am **Ende** des Durchlaufs: der erste Teil wird auch bei `Robot37A6[p]` ≤ 0
  bearbeitet (bei negativem Anteil wächst der Teil). Danach `150F:1B56`; ohne Teil ≥ 10 (`1826`) `1F78` und `1851`, sonst `22CF`.
- **`0623`/`06B0` Drehen:** `40F4` = 1; Zeitgeber `06CC[p]` (links) bzw. `06D4[p]` (rechts) −1; bei 0 Richtung −1 (unter 0 → 0Fh)
  bzw. +1 (über 0Fh → 0), `22CF`, `1FC3` (zwei Ziehungen), Zeitgeber neu aus `06BE[Teil 4 / 10]` (Wort).
- **`073E(way)` Fahren:** `40F4` = 1; `0707[p]` −1, sonst nichts bis 0. Dann `0707[p]` = `06FC[dir mod 4]` · `0700[Teil 5 / 10]`
  (Bytes), rückwärts verdoppelt. Neue Lage = Lage + `06DC/06EC[dir]` (Bytes mit Vorzeichen) · way; Zelle = ((x/10 − 32h)/8,
  (y/10 + 9)/8) (`idiv`). Neue Zelle: Viertel `09C3`; `091F` verweigert → Zelle in `43C6[p]`/`43CA[p]` (Bytes), Ende ohne Bewegung;
  sonst Zelle, `3D14[p]` = Viertel, `45C0[p]` = 0, `4BBA[p]` = FFh. Dann Lage übernehmen, `1FC3`, `2284`.
- **`091F(x, y, q)` Betreten:** v = Feld `48F4[26x + y]`; v/8 < 2 → frei (1). q = `37AA` (Bytevergleich) und Bit 1 von v → 1. v/8 = 3
  → `Robot37A6[p]` + 10, `HitFlash[p]` = 4, `1E7E:08D3(x, y)`, `21A7:0054(0, 3Bh)`, 1. Sonst 0.
- **`1CD1` Feuer gehalten:** `3C98[p]` (Doppelwort) + 1; genau 19h → `1D67(1)`, genau 32h → `1D67(2)`.
- **`0548` Feuer losgelassen:** `3C98[p]` = 0 → nichts. < 19h → `0A37(0)`, < 32h → `0A37(1)` (ohne Vorzeichen, 32 Bit). Sonst auf
  der Startzelle (`4BE2/4BEA[p]` = Byte `0844/0848[p]`) `2333` und Modus 0Fh (Roboter verlässt das Feld), anderswo `09EA`. Dann
  `1D67(0)`, `3C98[p]` = 0.
- **`0A37(w)` Schuss:** nur bei `2EA8[p]` = 0, `3CE8[p]` ≤ 0 (mit Vorzeichen) und Munitionswort `376C + 4p + 2w` ≠ 0. w = 0 (Laser):
  `3478[p]` = dir, `2F28[p]` = `06BA[dir mod 4]` · (Teil 3 / 10 + 1), `3CE8[p]` = 50h, `21A7:0054(0, 3Dh)`. Sonst (Rakete): Ziel
  `1AAC(cellX, cellY, 3E8h)` nach `2C22[p]`, FFh → Ende; `2C2E/2C36[p]` = `070F/071F[dir]` (mit Vorzeichen), `2C3E` + 1,
  `21A7:0054(2, 3Eh)`. Beide: `3748[p]` = w, Schusslage = Roboterlage, `2346`, `3424[p]` = 0, `2EA8[p]` = 1, `2C3F[p]` = 1, Munition
  −1, `1EA8(w)`.
- **`09EA` Feldaktion:** nur bei `377C[p]` ≠ 0 und `1E7E:09FD` = 1: `377C[p]` −1, bei 0 `1F3F`; `21A7:0054(2, 3Ch)`.
- **`1E7E:09FD` Feldanimation starten:** 0 bei `0F88` > 0 oder dir mod 4 ≠ 0. Schritte `54AE`/`54AF` = `0F8A/0F8E[dir/4]`; Planzelle
  (a, b) = ((cellX − 1)/3, (cellY − 1)/3) in `4478[8a + b]`. Ist sie 1, beginnt die Reihe eine Zelle weiter (ohne Grenzprüfung);
  sonst muss die Zelle dahinter in 0…7 liegen und 1 sein. Der Anfang muss 0 sein; `54AA/54AC` = 3·Anfang + 1 (+2 bei Schritt −1).
  Von dort zählen, solange 0; Verlassen von 0…7 oder eine 2 → 0. Dieselben Zellen auf 2; `0F88` = 3·Anzahl, `37C7` |= 1, Rückgabe 1.
- **`1F78` Wrack:** `0A96:013B(10h, 18h, 50h, 3Fh, 10h, 8, RobotX10[p]/10, RobotY10[p]/10)`.
- **`225F`:** `2284`, `21AF:0412(p + 4, dir)`. **`2346`:** `235F`, `21AF:0412(p, 0)`.
- **`21AF:0412(o, f)`** (Objektsystem, hier im Kern auf dem Datensegment): `+18h` = f, Rücksetzsätze `33E8` und `33E4 + 8o` (je
  Doppelwort) = 0, `+0` = 1. Für p außerhalb 0…3 überlappen die Sätze andere Objekte; deshalb macht der Kern die Reihenfolge
  selbst (anders als die R10-Ports, die nur `+0`/`+18h` setzen). Auch für p = 0…3 nötig: im laufenden Kampf halten die Sätze die
  Hintergründe des letzten Bildes, ohne das Löschen weicht die Mehrrundenprobe bei `DS:33F4` ab (#354, R11ZG-3, Gegenprobe g8);
  Test `Show_objects_clear_the_restore_records_of_players_0_to_3` (Sätze gefüllt, p = 0…3).

## Zustand

Gemeinsame Felder in `DgroupLayout.cs` (Abschnitt „robot battle state“), nur von dieser Spur geschriebene und Tabellen in
`src/Traders.Core/Robots/Combat/Moves/CombatMovesLayout.cs`; Liste in `docs/analyse/DATENLAYOUT.md` „Runde 11, Spur `zug`“.

| DS-Offset | Breite | Vorzeichen | Bedeutung | gelesen/geschrieben |
|---|---|---|---|---|
| `37AA` | B | s | Spieler am Zug | L (S über `37A6[4]` in `1851`, `091F`) |
| `44BE`/`43F0`/`439D`/`44BA`/`4894` | B[4] | u | Steuerung rechts/links/hoch/runter/Feuer (`ControlReader`) | L `016D`, `0224` |
| `2C26` | W[4] | u | `Robot2C26` (Tafel-Countdown, vermutet) | L/S `016D`, L `16D2` |
| `37A6` | B[4] | s | `Robot37A6`: ausstehender Schaden | L `016D`; L/S `16D2`, S `091F` |
| `3782` | B[4] | u | `HitFlash` | L/S `16D2`, S `091F` |
| `3D1A` | W | s | `BattleCountdown` | L `16D2` |
| `43CE` | B[4][6] | u | `RobotParts` | L/S `16D2`; L `0623`, `06B0` (Teil 4), `073E` (5), `0A37` (3) |
| `06BE` | W[7] | s | `TurnDelays` (Ladebild: 20, 11, 9, 7, 6, 5, 4) | L `0623`, `06B0` |
| `06CC`/`06D4` | W[4] | s | `TurnLeftTimer`/`TurnRightTimer` (Ladebild 1) | L/S `0623`/`06B0` |
| `40F4` | B | – | `BattleMoved` = 1 | S `0623`, `06B0`, `073E` |
| `43E6` | W[4] | s | `RobotDirection` | L/S `0623`, `06B0`; L `073E`, `0A37`, `225F`, `09FD` |
| `0707` | W[4] | s | `MoveTimer` (Ladebild 1) | L/S `073E` |
| `06FC`, `0700` | B[4], B[7] | u | `MoveFactor` (2, 2, 3, 2), `MoveSpeed` (5, 4, 4, 3, 3, 2, 2) | L `073E` |
| `06DC`/`06EC` | B[16] | s | `StepX`/`StepY` je Richtung (Zehntelpixel) | L `073E` |
| `375C`/`3764`, `4BE2`/`4BEA` | W[4] | s | Lage (Zehntel) und Zelle des Roboters | L/S `073E`; L `0548`, `0A37`, `09FD`, `1F78` |
| `48F4` | B[26][26] | u | Kampffeld | L `091F`, S über `1E7E:08D3` |
| `3D14` | B[4] | u | `RobotIndex`: **Viertel** der Zelle (`0489` schreibt p = Startviertel) | S `073E` |
| `43C6`/`43CA` | B[4] | s | verweigerte Zelle x/y | S `073E` |
| `45C0`, `4BBA` | B[4] | – | `Robot45C0` = 0, `Robot4BBA` = FFh bei neuer Zelle | S `073E` |
| `3C98` | D[4] | u | Haltezähler Feuer | L/S `1CD1`, `0548` |
| `0844`/`0848` | B[4] | u | Startzelle | L `0548` |
| `2EA8`, `3CE8`, `376C` | W[4], W[4], W[4][2] | u, s, u | Schusszustand, Laserpause, Munition | L/S `0A37` |
| `06BA`, `070F`/`071F` | B[4], B[16] | u, s | Laserreichweite, Raketenschritt (Ladebild) | L `0A37` |
| `3478`, `2F28`, `2C22`, `2C2E`/`2C36`, `2C3E`, `3748`, `44E2`/`44EA`, `3424`, `2C3F` | – | – | Schussfelder (`DgroupLayout`) | S `0A37` |
| `377C` | B[4] | u | `Robot377C`: Zahl der Feldaktionen | L/S `09EA` |
| `4478` | B[8][8] | u | Plan (0 leer, 1, 2 belegt/bewegt) | L/S `09FD` |
| `0F88`, `54AA`/`54AC`, `54AE`/`54AF`, `37C7` | – | – | Feldanimation, Kampfmerker Bit 0 | S `09FD` |
| `0F8A`/`0F8E` | B[4] | s | Animationsschritt je dir/4 (Ladebild 0, 1, 0, −1 / −1, 0, 1, 0) | L `09FD` |
| `3488`, `08C6`, `45D2`, `0840`, `302E` | – | – | Kampfbitmaske, Spielerbits, Kampfteilnahme, Computer, Feuerpause | L/S `0224` |
| `382C` | D | – | Fernzeiger auf den Text der Option „verlassen“ (zur Laufzeit gesetzt) | L `0224` |
| `330C`, `33E4` | – | – | Objektsätze, Rücksetzsätze (`21AF:0412`) | S `225F`, `2346` |
| `10D2` | D | – | Zufallszustand | S `16D2` (1×), über `1FC3` (2× je Aufruf) |

## Seiteneffekte in Reihenfolge

- **Zufall:** `16D2` genau 1× `random(5)` (nur nach abgelaufenem `HitFlash`); `0623`/`06B0`/`073E` je 2× über `1FC3`, wenn der
  Zeitgeber abläuft (`073E` nur bei erlaubter Bewegung). `016D` also 0–5 Ziehungen (`16D2` 1, dann `06B0` oder `0623` 2, dann `073E(1)` oder `073E(−1)` 2; #353, R11ZG-1).
- **Grafik** nur als Befehlsliste (`CombatCommand`): Rechtecke, Rahmen, Zahlen, Text (`0A69:0090`), Teilebalken, maskierter Blit
  (`1F78`), Zellblit (`08D3`), bedingte Punkte (`1FC3`). Kein Bild wird gezeigt, kein Warten (Kampfbild: Spur 0).
- **Ton:** `21A7:0054(0, 3Bh)` (Mine), `(0, 3Dh)` (Laser), `(2, 3Eh)` (Rakete), `(2, 3Ch)` (Feldaktion) als Befehl `Sound`; die
  Einbindung an `SoundControl.PlayEffect` macht Spur 0.
- **Objekte:** `225F`/`2346` zeigen Roboter- bzw. Schussobjekt (Befehl `ShowObject`, Datensegment im Kern), `0548`/`1851` blenden aus.
- Keine Eingabe: die Steuerbytes stehen schon im Datensegment (`0E9E:000E` bzw. KI `150F:06E4` vor `00F1`).

## C#-Umsetzung

`src/Traders.Core/Robots/Combat/Moves/CombatMoves.cs` (`FieldMove` `016D`, `WaitMove` `0224`, `Damage`, `TurnLeft`/`TurnRight`,
`Step`, `Enter`, `HoldFire`, `ReleaseFire`, `Fire`, `FieldAction`, `StartFieldAnimation`, `Wreck`, `ShowRobot`, `ShowShot`);
Tabellen und eigene Felder `CombatMovesLayout.cs`; neue Befehle `Frame`, `Number`, `Text`, `Sound`, `ShowObject` in
`Helpers/CombatCommand.cs`, Übernahme der R10-Tafelroutinen über `PanelCommands` (`CombatHelpers.cs`).

## Prüfung

`tests/Traders.Tests/Robots/Combat/Moves/CombatMovesDifferentialTests.cs` mit `CombatHelpersHarness` (Teil 1, erweitert: Nachspielen
von `0A96:0481`/`057A`, `0A69:0090`, `21A7:0054`; Teilebalken mit der Stufe des Befehls, weil `16D2` Teile nach dem Balken weiter
ändert): je Routine 200–1500 Fälle mit eigenem Startwert, Spieler −4…7, Zustände um alle gelesenen Felder; verglichen werden
Datensegment bis `DgroupLayout.Size` (Spielzustand, Befehlsliste, `DS:10D2`), Zahl der Ziehungen, Tonaufrufe `21A7:0054` mit
Argumenten (Haken im Original; ohne Musik ändert der Aufruf das Datensegment nicht) und AL (`091F`, `09FD`).
Gegenprobe (lokal, je rot): Ton `3Bh` in `091F` fehlt, `3488`-Bit in `0224` nicht gelöscht, Zellwechsel nur bei neuem x in `073E`,
`random(4)` statt `random(5)` in `16D2`.
Zweigzähler je Test (z. B. `016D` mit 0–3+ Ziehungen, `0224` Mensch/Computer/verlassen/zurück, `16D2` Wrack/Balken,
`0548` Laser/Rakete/verlassen/Feldaktion, `09FD` Reihen der Länge 1–3+ und Abweisung). Aufrufe des Originals mit Befehlsbudget,
`09FD` im Port mit `PortTimeLimit` (Schleife endet nur über den Plan).

Mehrrundenprobe `CombatMovesGameDifferentialTests.cs`: Standardpartie (vier Computer) mit ROBOT BATTLE ab Woche 0 wie
`RobotFieldStates`, aber mit ihren Kämpfen gespielt; in jeder Roboterwoche Zustände am Einsprung von `016D`/`0224` (jeder 37. –
teilerfremd zu vier Spielern je Durchlauf –, höchstens 200 je Kampf; danach Esc gehalten, `3D48` = 1, der Kampf endet wie per
Taste), bis vier Kämpfe Züge im Feld hatten (Lauf 02.12.2026: Wochen 4, 5, 8 und 11; die Wochen 1–3, 6, 7, 9 und 10 je vier Einsprünge, keiner im Feld; #353, R11ZG-2). Jeder Zustand als Computer und
als Mensch (`0840[p]` = 0). Alle Kämpfe in Zyklus 1 (`08EC`); Zyklus 2 nicht erreicht.
