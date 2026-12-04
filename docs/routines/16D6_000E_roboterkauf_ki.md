# 16D6:000E, 16D6:0067, 16D6:01ED, 16D6:02F7, 16D6:037C, 16D6:0499, 16D6:057C, 16D6:05DB, 16D6:06F6, 16D6:074B, 16D6:0823, 16D6:08D6 – Kauf-KI der Roboterphase (Sammelbefund)

- **Ladebild-Adresse:** Segment `16D6` (Dateioffset `0x1A360`, Größe `0xA10`); `000E` bei `0x1A36E`, `06F6` bei `0x1AA56`. Der
  letzte Befehl von `08D6` (`16D6:0A0D`–`0A1A`) läuft über das Segmentende in die Bytes, die die Disassemblierung als `1777:0000`
  zeigt (`cbw`, `mov byte [bx+37C3],4`, Rücksprung).
- **Aufgabe:** plant für jeden Computerspieler, was er im Roboterladen kauft (Einkaufsliste), und steuert ihn danach Bild für
  Bild durch den Laden (Steuerbits `DS:37C3`). Bedeutung der Posten, Teile und Ladentheken ist **vermutet** (Namen wie Spur
  `kauf`, PR #294).
- **Aufgerufen von / Phase:** Aufruf 18 der Woche (Roboterkauf `1C68:00A5`). `000E` einmal an `1C68:00CB` (nach dem Aufbau,
  vor dem Laden), `06F6` in jedem Durchlauf der Ladenschleife `1C68:00FC` an `1C68:0127` (vor der Eingabe `0E9E:000E`).
  `tools/callgraph.py`: 13 Routinen, `000E` → `0825:06CB`, `0067`, `05DB`; `0067` → `1C68:0A28`, `150F:1B56`, `21FD:01BA`,
  `037C`, `01ED`; `01ED` → `0499`, `02F7`; `037C` → `0499`, `057C`; `05DB` → `0823`; `06F6` → `074B`, `08D6`; `074B` → `0823`;
  `0823` → `1C68:0B02`. Alle Aufrufe nach außen sind portiert (`Ranking`, `RobotHelpers`, `OriginalRandom`).
- **Parameter / Rückgabe:** `000E`, `0067`, `05DB`, `06F6`, `074B`, `08D6` ohne; `01ED(long Geld)`, `037C(long Geld)` → `DX:AX` =
  Restgeld; `0499(Posten, Anzahl)`, `02F7(Paar, Stufe)`, `057C(Typ)`, `0823(Posten)` → `AL` 0/1. `01ED` liefert kein nutzbares `AL`.
- **Zufall:** genau eine Aufrufstelle `16D6:0196` in `0067`: `random(Rank[p] + 1)`, nur wenn `BattleLevel[p] > 3` (mit Vorzeichen),
  also höchstens eine Ziehung je Computer und Woche, in Spielerreihenfolge 0–3 nach der Rangliste.

## Ablauf (eigene Worte)

Spieler `p = DS:37AA` (Byte mit Vorzeichen), alle Indizes 16 Bit. Geld `M` = Doppelwort `DS:2E8A`.

- **`000E`:** Rangliste `0825:06CB`; Schleife `37AA` = 0–3 (im Speicher): nur `IsComputer[p] = 1` → `0067`, `05DB`,
  `ListIndex[p] = 0`, `TargetItem[p] = ShoppingList[p·12]`. `37AA` bleibt 4.
- **`0067` Plan:** `PlanCount[p][0..7] = 0`, `PlanPartLevel[p][0..2] = 0`, `PlanType[p] = FFh`; `PlanCredit[1..7]` = Felder 19–25
  (`376C`, `376E` Wort mit Schritt 4, `2EF8` Wort, `377C` Byte ohne Vorzeichen, `40EC`, `33DC`, `3016` Wort); `PlanPrice[i] =
  0A28(i)` für 0–7. Rücklage `R = RobotBudget[p]`; `150F:1B56`; ist `BattleLevel[p] > 1`: `R = R / 2` (LDIV); ist `> 3`:
  `random(Rank[p] + 1) = 0` → `R = 0`. Dann `R += 037C(RobotBudget[p] − R)` und `01ED(R)`.
- **`0499(i, n)` Lagerposten kaufen:** `höchst = PlanCredit[i] + M / PlanPrice[i]` (LDIV, unteres Wort); ist
  `PlanCount[p][i] + höchst > Limit[i]` (**ohne** Vorzeichen), `höchst = Limit[i] − PlanCount`. `n = min(n, höchst)` (mit Vorzeichen).
  Erst aus `PlanCredit[i]`, Rest bezahlt: `M −= (int16)(Preis · (n − Credit))` (Produkt 16 Bit, mit `cwd` erweitert),
  `PlanCredit[i] = 0`. `PlanCount += n`. Rückgabe 0, wenn `n = höchst`, sonst 1.
- **`02F7(s, l)` Teilepaar:** Preis `q = 0A28(s·7 + l + 12)`; `q ≤ 0` → 1. Ist `q > M + PartCredit[s]` (32 Bit, mit Vorzeichen) → 0.
  Sonst `PlanPartLevel[p][s] = l`, `M −= q − PartCredit[s]`, `PartCredit[s] = q`, 1.
- **`057C(t)` Robotertyp:** Preis `q = 0A28(t + 8)` (16 Bit mit Vorzeichen); `q > M + TypeCredit` → 0, der Vergleich in 32 Bit mit
  Vorzeichen (`q` und `TypeCredit` per `cwd` erweitert; Gleichheit kauft); sonst `PlanType[p] = t`, `M −= q − TypeCredit` (die
  Differenz in 16 Bit gebildet, dann per `cwd` auf 32 Bit erweitert), `TypeCredit = q`, 1. Grenzfälle: `tests/Traders.Tests/Ai/RobotPurchaseDifferentialTests.cs`
  (`BuyType_at_the_purchase_edge_matches_the_original`).
- **`037C(M)`:** `TypeCredit = 0`; `0499(6, 27)`; Runde 0–6: `0499(7,1)`, `0499(3,20)`, `0499(5,16)` – beim ersten Ergebnis ≠ 1
  Ende –, in Runde 2–5 `057C(Runde − 2)`; ist `PlanCount[p][7] = 7`: vier Runden mit je bis zu sieben `0499(3,6)`, `0499(5,8)`
  (Abbruch der inneren Runde beim ersten ≠ 1); `0499(6, 108)`; `0499(3,6)`, `0499(5,8)` bis eines ≠ 1. Rückgabe `M`.
- **`01ED(M)`:** `PartCredit[0..2] = 0`; `0499(1, 20)`; Stufe 0–8: ab Stufe 2 und `Rank[p] ≠ 0` `02F7(0, Stufe − 2)`, `0499(1, 3)`;
  bis Stufe 6 `02F7(1, Stufe)`, `02F7(2, Stufe)`; `0499(2, 1)`; bei Stufe 4 `0499(4, 1)`. Dann `0499(2,1)` und `0499(1,10)`,
  solange Letzteres 1 liefert; `0499(3, 1000)`; bei `Rank[p] = 0` `02F7(0, 1..6)`.
- **`0823(i)` schon erfüllt?** `i < 8`: `RobotStock[p][i] ≥ PlanCount[p][i]` (ohne Vorzeichen); `i < 12`: `RobotType[p] =
  PlanType[p]`; sonst Paar `s` = unteres Byte von `(i − 12) / 7`: `0B02(s) ≥ (sbyte) PlanPartLevel[p][s]`.
- **`05DB` Einkaufsliste:** Lagerposten 0–7, deren `0823` ≠ 1; ist `PlanType ≠ FFh` der Posten `PlanType + 8` (Byte), wenn `0823 = 0`;
  je Paar mit `PlanPartLevel ≠ 0` der Posten `s·7 + Stufe + 12` (Byte), wenn `0823 = 0`; Abschluss 0. Zähler Byte mit Vorzeichen.
- **`06F6`:** Schleife `37AA` = 0–3: nur Computer: `ControlBits[p] = 0`; `RobotPhaseMode[p]` 0Bh → `08D6`, 0Ch → `074B`.
- **`074B` an der Theke:** nur wenn `p = RobotDrawPlayer` (Wort `0E72`). Mit Ziel `t = TargetItem[p]` und Theke `k = RobotShop[p]`
  (beide mit Vorzeichen): `First[k] > t` oder `Last[k] < t` → Bit 8; `RobotItem[p] ≠ t` → Bit 1; `t = 0` → nichts; `0823(t) = 0` →
  Bit 10h; sonst `ListIndex[p]` +1 (Byte) und `TargetItem[p] = ShoppingList[p·12 + ListIndex]`.
- **`08D6` unterwegs:** ist `RobotStep[p] ≠ 0`: Bit 4, wenn `ObjectX[p·26] = TargetX[p]`. Sonst erste Theke `c` 0–4 mit
  `First[c] ≤ t ≤ Last[c]` (5, wenn keine), `TargetShop[p] = c`, `TargetX[p] = (Left[c] + (Right[c] − Left[c]) / 5 · (p + 1)) & FFFEh`
  (`idiv`, `imul` unteres Wort); x rechts davon → Bit 2, links → Bit 1.

## Zustand

| DS-Offset | Breite | Vorzeichen | Bedeutung (vermutet) | gelesen/geschrieben |
|---|---|---|---|---|
| `37AA` | B | s | Spieler am Zug, Schleifenvariable von `000E`/`06F6` | L/S |
| `0840` | B[4] | u | `IsComputer` | L |
| `3D42` | B[4] | u | `Rank` (aus `0825:06CB`) | L |
| `4BF4` | D[4] | s | `RobotBudget` | L |
| `376C`, `376E`, `2EF8`, `377C`, `40EC`, `33DC`, `3016` | – | – | Roboterfelder 19–25 (Spur `kauf`) | L |
| `43CE` | B[4·6] | u | `RobotParts` (über `0B02`, `1B56`) | L |
| `40E7` | B[4] | s | `BattleLevel` (`150F:1B56`) | L/S |
| `2F01` | B[4] | s | `RobotType`/`OwnedUpgrade` | L |
| `48A4` | W[4][8] | u | `RobotStock`, Schritt 16 | L |
| `08A2` | W[8] | u | `RobotItemLimit` (initialisierte Daten) | L |
| `0898`, `089D` | B[5] | s | erster/letzter Posten je Theke (initialisierte Daten) | L |
| `08B2`, `08B4` | W[5] Schritt 4 | s | linke/rechte x-Grenze je Theke (initialisierte Daten) | L |
| `0E72` | W | s | `RobotDrawPlayer` | L |
| `3CB7`, `44C2`, `443E`, `43B2` | B[4] | s/u | Theke, gewählter Posten, Schritt, Modus (Spur `kauf`) | L |
| `3320` | W, Schritt 26 | s | `ObjectX` (Zeiger des Spielers) | L |
| `4610` | W[4][8] | s/u | `PlanCount`, Schritt 16 | S (indiziert) |
| `2E7E` | B[4][3] | s | `PlanPartLevel` | S (indiziert) |
| `3D1E` | B[4] | s | `PlanType`, FFh keiner | S (indiziert) |
| `2E5C` | W[8] | s | `PlanPrice` | S (indiziert) |
| `2E6C` | W[8] | s | `PlanCredit` (Einträge 1–7) | S (indiziert) |
| `2E56` | W[3] | s | `PartCredit` | S (indiziert) |
| `2E7C` | W | s | `TypeCredit` | S |
| `2E8A` | D | s | `PlanMoney` | S |
| `458A` | B[4][12] | s | `ShoppingList` | S (indiziert) |
| `301E` | B[4] | u | `ListIndex` | S (indiziert) |
| `3009` | B[4] | s | `TargetItem` | S (indiziert) |
| `451A` | B[4] | u | `TargetShop` | S (indiziert) |
| `2E4E` | W[4] | s | `TargetX` | S (indiziert) |
| `37C3` | B[4] | u | `ControlBits` der Computer | S (indiziert) |

Daneben schreibt `0825:06CB` seine Felder (`2F06`, `3D42`, `302A`).

## Seiteneffekte in Reihenfolge

Rangliste `0825:06CB` (schreibt nur DS), höchstens eine Ziehung `21FD:01BA` je Computer in `0067` (nach `150F:1B56`), sonst nur
DS-Schreibzugriffe; keine Grafik, keine Eingabe, kein Ton, kein Warten. LDIV durch `PlanPrice[i] = 0` wäre ein Teilungsfehler
(im Original nie: Grundpreise 1–7 positiv); der Port wirft dann `DivideByZeroException`.

## C#-Umsetzung

`src/Traders.Core/Ai/RobotPurchase.cs`: `Plan` = `000E`, `PlanPlayer` = `0067`, `BuyParts` = `01ED`, `BuyPart` = `02F7`,
`BuyStock` = `037C`, `BuyItem` = `0499`, `BuyType` = `057C`, `BuildList` = `05DB`, `Done` = `0823`, `Control` = `06F6`, `AtShop` =
`074B`, `Walk` = `08D6`; `public static` auf `Dgroup` + `OriginalRandom`, ohne Bild (Schnittstelle R10). Namen in
`RobotPurchaseLayout.cs`; Adressen, die Spur `kauf` in `DgroupLayout` benennt (PR #294, nicht gemergt), stehen dort vorerst
doppelt mit gleichem Namen.

## Prüfung

- `tests/Traders.Tests/Ai/RobotPurchaseDifferentialTests.cs`: jede der 12 Routinen einzeln (RefEmu `LoadOnly`, direkter Far-Call),
  ganzes DGROUP, `DS:10D2`, Zahl der Ziehungen, `AL`; Eingänge aus den initialisierten Daten mit Zufallsänderungen (Geld knapp,
  negativ, reichlich; Ränge auch > 3; Teile bis 255; Limits auch ≥ 8000h für den vorzeichenlosen Vergleich; Posten an den Kanten
  7/8, 11/12, 18/19, 25/26, 32/33 und negativ; Thekenränder). Alle erreichbaren Befehle von `16D6:000E`–`0A0F` liefen (lokal per
  Befehlshaken gemessen; nicht erreicht nur die toten Sprünge `0570`, `0861`, `0867`, `088A`, `0890`, `08CB`).
- `tests/Traders.Tests/Ai/RobotPurchaseGameDifferentialTests.cs` mit `RobotPurchaseGame.cs`: Standardpartie (vier Computer,
  ROBOT BATTLE an), Gleichschritt an `1C68:00D0` und `1C68:012C` über vier Roboterwochen – Zyklus 1 (Wochen 0–3) und Zyklus 2 mit
  IQ DIM (Wochen 0, 2, 4, 6); Kampf übersprungen (`1C68:002C` → `0069`). Dazu Abwandlungen der Eingangszustände (Mensch auf
  Platz 0 bzw. 1 und 3, Geld knapp, kein Geld, reichlich, alles gekauft) im Original per Direktaufruf. In beiden Partien zieht
  `0067` keine Zahl (Kampfstufe ≤ 3 ohne Kämpfe); die Ziehung prüfen die Abwandlung „alles gekauft“ und die Einzeltests.
- Level und IQ liest `16D6` nicht (kein Zugriff auf `08EA`/`2E8E`); sie wirken nur über den Spielverlauf.
- Gegenprobe (lokal ausgeführt): Ziehung ausgelassen, Limitvergleich mit Vorzeichen, Spielerschleife ab 1, `0823` mit
  Vorzeichen → jeweils rot.
