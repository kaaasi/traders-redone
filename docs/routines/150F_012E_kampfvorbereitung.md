# 150F:012E / 150F:02C2 / 150F:0331 / 150F:0406 / 150F:0438 / 150F:04D1 / 150F:05BB / 150F:065A – Kampfvorbereitung der KI (Segment `150F`)

- **Ladebild-Adresse:** Segment `150F`; `012E` bis `06E3` (R10-Teil), übriges Segment Kampf-KI (R11).
- **Aufgabe:** Für jeden Spieler eine Wegkarte über den 8×8-Geländeplan `DS:4478` (aus `1E7E:0132`) füllen und daraus die
  Erreichbarkeit der Startfelder der anderen Spieler ableiten (`DS:37B3`).
- **Aufgerufen von / Phase:** `1C68:000B` (Aufruf 18) direkt nach `1E7E:0004`; in R11 erneut aus `0EDE:0362` (`012E`) und
  `150F:100B` (`0406`).
- **Parameter / Rückgabe:** `012E` keine; Hilfen siehe unten. Kein Zufall, kein Bild, keine Eingabe, kein Ton.

## Wegkarte

`DS:4804` ist W[8][8], Wort der Planzelle (i, j) bei `4804 + 16·i + 2·j`; je Spieler p ein Halbbyte (Teiler `07D8[p]` = 1, 10h,
100h, 1000h, Maske `07E8[p]`, Faktor `07E0[p]`). Wert 8 = nicht erreicht, 0…7 = Richtung zurück (`07D0[k]` = (k + 4) mod 8 für
die Richtung k mit Versatz `0878[k]`/`0880[k]`). Planzelle eines Feldpunkts: (Byte − 1) / 3 (16 Bit vorzeichenbehaftet, 0 → 0).

## Ablauf

1. `012E`: `37B3` (B[4][4]) auf 0, alle Wörter der Karte 8888h. Für p = 0…3 (`DS:37AA`): `4BB5` = 0, `4109` = 1, Planzelle des
   Roboters ((`084C[p]` − 1)/3, (`0850[p]` − 1)/3) mit Wert 0 (`0438`), als einziger Eintrag in Schlange 0 (`4BB4` = 0), dann
   `02C2` und `065A(2)`. Danach je p: `4BB4` = −1, `04D1`, `02C2`, `065A(1)`. Zuletzt für p, q = 0…3 in dieser Reihenfolge
   `37B3[4p + q]` = min(`37B3[4p + q]`, `37B3[4q + p]`) (vorzeichenbehaftet), `37C7` &= FEh. `37AA` bleibt 4.
2. `02C2` (Breitensuche): solange `4BB4` ≥ 0 (vorzeichenbehaftet): `4108` = −1, für Durchgang 0 und 1 jeden Eintrag 0…`4BB4` der
   Leseschlange `4BB5` mit `0331(x, y, Durchgang)` erweitern; dann `4BB4` = `4108`, `4BB5` ^= 1, `4109` ^= 1.
3. `0331(x, y, k0)`: Richtungen k = k0, k0 + 2, … ≤ 7 (erst gerade, dann ungerade): Nachbar innerhalb 0…7, für den Spieler noch 8
   (`0406`) und im Plan fest (≠ 0) → Wert `07D0[k]` (`0438`), `4108` + 1 und, solange `4108` < 1Eh (vorzeichenbehaftet), in die
   Schreibschlange `4109`. Mehr als 30 Einträge je Welle gehen verloren (Zelle markiert, nicht eingereiht).
4. `0406(x, y, p)`: Wort / `07D8[p]` (vorzeichenlos), AL ∧ 0Fh. `0438(x, y, v)`: Wort ∧= `07E8[p]`, Wort += `07E0[p]`·v, p = `37AA`.
   Argumente als Bytes, Index `16·x + 2·y` ohne Grenzprüfung.
5. `04D1`: von der Planzelle (a, b) mit den Eckschritten c = `07F0[p]`, e = `07F4[p]` (±1) vier Linien `05BB`: (a + c, b) und
   (a + c, b + e) längs x mit `07F8[p]`, (a + c, b + e) und (a, b + e) längs y mit `07FC[p]`. `05BB(x, y, dx, dy, v)`: bis zu
   sechs Schritte **ohne Grenzprüfung**; die erste im Plan feste (Index 8·x + y vorzeichenbehaftet), noch nicht erreichte Zelle
   bekommt v und wird in die Leseschlange gestellt (`4BB4` + 1), dann Ende der Linie.
6. `065A(v)`: für q ≠ p mit `37B3[4q + p]` = 0: ist die Startplanzelle von q ((`0844[q]` − 1)/3, (`0848[q]` − 1)/3) in p's Karte
   erreicht (< 8), dann `37B3[4q + p]` = v.

## Zustand
| DS-Offset | Breite | Vorzeichen | Bedeutung | gelesen/geschrieben |
|---|---|---|---|---|
| `37B3` | B[4][4] | s | Erreichbarkeit (1 = über Ecklinien, 2 = vom Roboter, 0 = nicht), symmetrisch per Minimum | s |
| `4804` | W[8][8] | u | Wegkarte, ein Halbbyte je Spieler | s |
| `2DD5` / `2E11` | B[2][30] | s | Schlangen x / y | s |
| `4108` / `4109` | B | s | letzter Index / Nummer der Schreibschlange | s |
| `4BB4` / `4BB5` | B | s | letzter Index / Nummer der Leseschlange | s |
| `37C7` | B | – | Bit 0 gelöscht | s |
| `37AA` | B | s | Spieler (Schleife) | s |
| `4478` | B[8][8] | u | Geländeplan (`1E7E:0132`) | g |
| `084C`/`0850`, `0844`/`0848` | B[4] | u | Roboter- / Startfeld je Spieler | g |
| `07D0`, `07D8`, `07E0`, `07E8`, `07F0`–`07FC`, `0878`/`0880` | – | – | Tabellen des Ladebilds (Werte oben) | g |

Indizierte Schreibziele laut Disassembly: `[bx+si+37B3]`, `[bx+4804]`, `[bx+2DD5]`, `[bx+2E11]`; sonst nur feste Adressen.
`tools/callgraph.py`: Aufrufe nur innerhalb von `150F`, kein Zufall. `150F:04A8` (ohne Aufrufer) liegt dazwischen, nicht portiert.

## Seiteneffekte in Reihenfolge
Nur DS. Kein Zufall, keine Uhr, keine Eingabe, kein Ton, kein Bild; `012E` endet im Bild seines Aufrufs (Teilschritt ohne Warten).

## C#-Umsetzung
`src/Traders.Core/Ai/RobotBattlePreparation.cs` (`Prepare` = `012E`, `Steps` = `0406` öffentlich für R11, übrige `internal`),
Teilschritt `src/Traders.Core/Ai/RobotBattlePreparationStep.cs` (`Begin` endet sofort). Ein Teiler 0 in `0406` wäre im Original
ein DOS-Divisionsfehler; der Port wirft dann.

## Prüfung
`tests/Traders.Tests/Ai/RobotBattlePreparationDifferentialTests.cs`:
- `Preparation_of_four_robot_weeks_matches_the_original_in_the_running_game` – Einsprungzustände aus vier Roboterwochen
  (`RobotFieldStates`), im laufenden Spiel bis `12C8:000B` und als Direktaufruf, auch mit Spielern 0 und 2 als Mensch.
- `Preparation_matches_the_original_for_prepared_plans_and_cells` – 300 Pläne (fest, löchrig, Werte ≠ 0/1), Roboter- und
  Startfelder 1…24 und Ränder 0, 25, 26, 255 (Linien und Karte außerhalb von 8×8), Müll in Schlangen und Matrix.
- `Steps_match_the_original_for_all_players_and_cells` – `0406` mit beliebigen Wörtern, Zellen außerhalb, Hochbytes der Argumente.
- `Queue_overflow_of_a_wave_matches_the_original` – geänderte Richtungstabellen (Welle mit 37 Zellen): der Überlauf von `0331`
  (markiert, nicht eingereiht). Mit den Tabellen des Ladebilds hat eine Welle im 8×8-Plan höchstens 24 Zellen, der Zweig ist im
  Spiel nicht erreichbar.

Gegenprobe (lokal, nicht eingecheckt): `4108 ≥ 1Eh` → `> 1Eh` (nur der Überlauftest rot), Richtungen `k < 7` statt `≤ 7`, Minimum
nur für Werte > 0 → jeweils rot.
