# 1C68:000B / 1C68:006B / 1C68:00A5 / 1C68:00FC / 1C68:01A8 / 1C68:02ED / 1C68:03C8 / 1C68:04A9 / 1C68:0515 / 1C68:0641 / 1C68:0681 / 1C68:0812 / 1C68:099D / 1C68:0B51 / 1C68:0B75 / 1C68:0D8C / 1C68:0DEA / 1C68:0E67 / 1C68:0E87 / 1C68:0EF6 / 1C68:0F41 / 1C68:0FA3 / 1C68:0FE9 / 1C68:1061 / 1C68:10A3 / 1C68:10DC / 1C68:129F / 1C68:1372 / 1C68:1422 / 1C68:14B9 / 1C68:14D7 / 1C68:152E / 1C68:15BB / 1C68:1617 / 1C68:16F4 / 1C68:177F / 1C68:17FE / 1C68:1824 / 0EDE:0322 / 0EDE:1826 – Roboterphase: Steuerung und Roboterkauf

- **Ladebild-Adresse:** Segment `1C68` (Dateioffset `0x1FC80`, Größe `0x1870`); `0EDE:0322`/`1826` im Segment `0EDE`.
- **Aufgabe:** Aufruf 18 der Wochenschleife. `000B` prüft die Bedingung, ruft den Kauf `00A5`, fragt mit `006B`, ob jemand
  kämpft, und ruft dann Feld, Kampfvorbereitung, Aufstellung, Kampf und Nachlauf. `00A5` ist der ganze Kaufbildschirm mit
  Mensch- und Computerkauf.
- **Aufgerufen von / Phase:** `000B` aus der Wochenschleife (Aufruf 18); alle anderen nur aus `000B` abwärts. `0EDE:0322`/`1826`
  ruft in R11 auch der Kampf.
- **Parameter / Rückgabe:** `006B` und `0EDE:1826` liefern AL (0/1); `0EDE:0322` hat keine Rückgabe (AL = Spielernummer).
- **Hülle** (`tools/callgraph.py` auf `T.EXE`, transitive Hülle ab `00A5`/`006B` in `1C68` plus `0EDE:0322`/`1826`): 43
  Routinen ≈ 6 400 Byte. Davon gehören `0A28`/`0AB0`/`0B02` (Preise, Teileart) und die Kauf-KI `16D6` der Spur `kauf-ki`; nach
  außen gehen nur schon portierte Routinen (`0825:0813`, `0A96`, `0E9E:000E`, `186C:0002`, `21A7:0054`, `21AF`, `21FD`, `23CD`,
  Laufzeit `0000:4F4E`/`4F89`).
- **Indizierte Schreibziele** (R8PL-3, aus dem Disassembly, vom Aufrufgraphen nicht gezählt): `[bx+…]` auf `45D2`, `4BF4`/`4BF6`,
  `3CB7`, `44C2`, `2F01`, `3CBC`/`3CBE`, `443E`, `3320`/`3322`, `330E`, `3786`/`3788`, `302E`/`3030`, `43B2`, `48A4`…`48B2`,
  Felder 18–25 (`43CE`/`43CF`, `376C`, `376E`, `2EF8`, `377C`, `40EC`, `33DC`, `3016`). Direkt: `37AA`, `547A`, `0E72`, `0F0A`,
  `5470`–`5478`. Bedeutungen: `docs/analyse/DATENLAYOUT.md`, Abschnitt „Runde 10, Spur `kauf`“.

## Ablauf (eigene Worte)

- **`000B`** (Spur `roboter`): `411A` = 0 → Ende; sonst `4B9A` mod `08EC` mit Vorzeichen (`cwd`/`idiv`) ≠ 0 → Ende. Dann `00A5`,
  `006B`; AL = 0 → Ende. Sonst `21FD:037D(47h)`, `1E7E:0004`, `150F:012E`, `12C8:000B`, `0535:078A`, `0535:08ED`, `0535:000A`,
  `0EDE:0009`, `0535:06CE`.
- **`006B`:** Merker = 0; `37AA` = 0…3: `0EDE:0322`, bei `45D2[p]` = 1 Merker = 1. AL = Merker, `37AA` bleibt 4.
- **`0EDE:0322`:** `45D2[p]` = 0, wenn `1826` = 1; sonst 1, wenn das Wort `376C + 4p` ≠ 0 (nur das untere Wort), sonst 0.
- **`0EDE:1826`:** si = 0…5: Byte `43CE + 6p + si` ≥ 10 (vorzeichenlos, `jc`) → AL = 0; alle kleiner → AL = 1.
- **`00A5`** (Kauf): Bild `186C:0002([08DE])`, `177F` (Zeigerobjekte: Höhe `330E` = 0Bh, `21AF:022B`/`00CA`), `01A8`,
  `21FD:037D(553h)`, `0B75` (Laden zeichnen), Kauf-KI `16D6:000E`, `17FE` (`21AF:0412` je Spieler), Palette
  `21FD:026C(DS:0E4C)`, `21FD:0329`, `0A96:001B`, `00FC`, `21AF:0472`, `03C8`.
- **`00FC`** (Bildschleife, endet bei `547A` = 4): `21FD:051F`, `23CD:071C([082E])`, `0A96:06A8`, `0A96:001B`; `21FD:0245`, Kauf-KI
  `16D6:06F6` (Steuerbits der Computer), `0E9E:000E`; je Spieler nach `43B2`: 0Bh → `04A9` und `0641`, 0Ch → `0681`; dann `1824`
  (Laufgeräusch), `14B9` (Animationen), `0B51` (Tafel von Spieler `0E72`), `0A96:06A8`, `23CD:06E9([082E])`; `0E72` + 1, über 3 →
  0. Nach der Schleife `21FD:0665`.
- **`01A8`:** `547A` = 0; je Spieler (`37AA`): Geld = `0825:0813` / 10 (LDIV), mindestens 500, höchstens 2000 (32 Bit mit
  Vorzeichen); Computer (`0840` = 1, nicht ≠ 0) + (Geld / 100) · (`2E8E`·12, `imul` und `cwd` des unteren Worts) (LXMUL);
  `4BF4[p]`; `3CB7`, `44C2`, `2F01` = FFh; `3320` = 6p + 8Ch, `3322` = p + 6Eh; `443E` = 0; `3786` = 0 (Dword); `43B2` = 0Bh;
  `02ED`.
- **`02ED`:** `48A4 + 16p` = 0, `48A6`…`48B2` = Felder 19–25 (`377C` vorzeichenlos zum Wort).
- **`03C8`:** je Spieler (`37AA` = 0…3, bleibt 4) Felder 19–25 = `48A6`…`48B2` (`377C` nur das untere Byte); Posten 0 verfällt.
- **`04A9`** (Laufen): rechts (`44BE`) → `443E` = 2, sonst links (`43F0`) → −2; hoch (`439D`) → `0515`; danach beim Menschen
  `3786` = 1000.
- **`0515`** (Theke betreten): `443E` = 0, Ton (0, 32h); si = 0…4: x des Zeigers in `[08B2 + 4si, 08B4 + 4si]` → `43B2` = 0Ch,
  `3CB7` = `0E85[si]`, `44C2` = `0E8A[si]`, `3CBC` = `0A28(44C2)` (mit `cwd`); Theke 1 zeichnet Rahmen und Typ (`0D8C`, `0DEA`,
  `1422(0)`), Theke 0 (Ausgang) zählt `547A` hoch.
- **`0641`:** x = `3320` + `443E` (16 Bit, Schritt mit Vorzeichen); nur bei 0 ≤ x < 12Dh gespeichert.
- **`0681`** (an der Theke): runter (`44BA`) → verlassen (Theke 0: `547A` − 1; `44C2`, `3CB7` = FFh, `43B2` = 0Bh, Tafel `1061`,
  Ton 33h); links (`43F0`) → Posten − 1 (unter `0898[Theke]` auf `089D[Theke]`), rechts (`44BE`) → + 1 (über `089D` auf `0898`),
  je `3CBC` neu, Ton 34h/35h, `3786` = 3; sonst Feuer (`4894`) oder hoch (`439D`) → `0812`.
- **`0812`** (kaufen): Posten k < 8 und `48A4 + 16p + 2k` ≥ `08A2[k]` (vorzeichenlos) → nichts; Geld − Preis < 0 → nichts; sonst
  `4BF4` −= Preis, `0EF6` (Geld zeigen); k = 0 → nur Ton und Verzögerung (kein Vorrat); k = 1…7 → Vorrat + 1 und `0F41`; k = 8…11 → `2F01` = k − 8, `0FE9`, Preis neu; k ≥ 12 →
  `099D(k − 12)`, Preis neu; Ton (1, 36h); beim Menschen `302E` = 10000 (k ≥ 8) bzw. 7 und `3786` = 10000 bzw. 3.
- **`099D(k)`:** Paar si = k / 7, Wert = (k mod 7)·10 + 9 in `43CE + 6p + 2si` und `+1`; Bild `0E87` und `1372(si)`.
- **Zeichnen** (alle über `0A96`, Teil 3): `0B75` Laden und je Spieler Tafel (`0E67`, `0EF6`, `0D8C`, `0DEA`, `1372`), `0D8C`/`0DEA`
  Rahmen und Typbild, `0E67`/`0E87` Teile (mit `0B02`), `0EF6` Geld (`0A96:05FB`), `0F41` Vorrat (`0A96:057A`), `0FA3`/`0FE9` Texte
  (`0A96:0525`), `1061`/`10A3` Tafel löschen, `0B51` → `10A3` (kein Posten) oder `10DC` (Posten mit Bild, Preis `129F`), `1372`/`1422`
  Teilebalken, `14B9` mit `14D7`/`152E`/`15BB`/`1617`/`16F4` Ladenanimationen über `5470`–`5478`.
- **`1824`:** läuft ein Zeiger (`443E[0…3]` ≠ 0) und `0F0A` = 0 → Ton (2, 37h), `0F0A` = 1; steht alles und `0F0A` = 1 → Ton (2, 0) und
  `0F0A` = 0. Die Routine reicht über das Segmentende von `1C68` hinaus (endet bei `0x187B`).

## Zustand

| DS-Offset | Breite | Vorzeichen | Bedeutung | gelesen/geschrieben |
|---|---|---|---|---|
| `37AA` | B | s | Spielerschleife, bleibt nach `006B`, `01A8`, `03C8` auf 4 | L/S |
| `43CE + 6p` | B[6] | u | Teile (Paare, 10·Stufe + 9; < 10 nicht gekauft) | L `1826`; S `099D` |
| `376C + 4p` | W | u | Posten 1 (Feld 19); ≠ 0 nötig zum Kämpfen | L `0322`, `02ED`; S `03C8` |
| `376E`, `2EF8`, `377C`, `40EC`, `33DC`, `3016` | W/B | u | Posten 2–7 (Felder 20–25) | L `02ED`; S `03C8` |
| `45D2` | B[4] | u | kämpft | S `0322` |
| `4BF4` | D[4] | s | Kaufgeld | S `01A8`, `0812` |
| `0840`, `2E8E` | B[4], W | u, s | Computer, IQ | L `01A8` |
| `48A4 + 16p` | W[8] | u | Einkaufskopie der Posten 0–7 | S `02ED`, `0812`; L `03C8` |
| `3CB7`, `44C2`, `2F01`, `443E`, `43B2`, `3320`/`3322`, `3786` | s. DATENLAYOUT | | Kaufzustand je Spieler | S `01A8` u. a. |
| `547A` | W | s | Spieler fertig | S `01A8`, `0515`, `0681`; L `00FC` |

## Seiteneffekte in Reihenfolge

`006B`, `0322`, `1826`, `01A8`, `02ED`, `03C8`, `0641`: keine (kein Zufall, keine Uhr, keine Ausgabe). Im Kauf zieht nur die Kauf-KI
(`16D6`, eine Aufrufstelle von `random`); Ton nur über `21A7:0054` (`0515`, `0681`, `0812`, `1824`), Eingabe über `0E9E:000E`.

## C#-Umsetzung

`src/Traders.Core/Robots/Purchase/RobotPurchaseRules.cs` (`Setup` = `01A8` mit `SaveStock` = `02ED`, `Commit` = `03C8`,
`MovePointer` = `0641`), `RobotReadiness.cs` (`AnyoneFights` = `006B`, `UpdateFights` = `0EDE:0322`, `HasNoParts` = `0EDE:1826`).
**Teil 2:** `RobotShop.cs` – `Run` = `00A5` mit `006B` (Ergebnis an den Aufrufer), `Loop` = `00FC`, `Walk` = `04A9`, `EnterCounter` =
`0515`, `AtCounter` = `0681`, `Buy` = `0812`, `BuyPart` = `099D`, `WalkSound` = `1824`, `Animate` = `14B9` mit `14D7`…`16F4`,
`SetUpObjects` = `177F`, `ShowObjects` = `17FE`, `DrawPanel` = `0B51` (Kernteil `37AA` = `0E72`), Kernteile von `0B75` (`37AA` = 4)
und `21AF:0412`/`0472`. `RobotPurchaseStep.cs` bindet das als Schritt der Phasenmaschine (Ende im Bild der Rückkehr von `006B`,
AL als Ergebnis). Ausgaben als `PurchaseEvent` in Originalreihenfolge (`PurchaseEvent.cs`): Aufrufe der Ausgabeschichten mit
Argumenten; die reinen Zeichenroutinen von `1C68` (`0B75`, `0D8C`, `0DEA`, `0E87`, `0EF6`, `0F41`, `0FE9`, `1061`, `10A3`, `10DC`,
`1372`, `1422`) als je ein Ereignis, das die Szene (Teil 3) mit dem DS dieses Augenblicks ausführt – sie schreiben laut Disassembly
nichts außer der Befehlsliste (`0B75` nur `37AA`, Kernteil). `23CD:071C`/`06E9` ohne Seitenargument (`DS:082E` gehört der
Ausgabe). Bilder: je Wartezeit auf den Strahlrücklauf ein `FieldWait.Retrace` (`21FD:051F`/`0665` über `Planting.Flip`,
Blenden `21FD:037D`/`0329` über `Planting.Fade`), Pause `21FD:0245` als `Poll`. Einen Verkauf gibt es im Kaufbildschirm nicht
(`0681`: nur runter, links, rechts, Feuer/hoch).

**Spur `roboter` (`000B`):** `src/Traders.Core/Robots/Phase/RobotPhaseStep.cs` – `ReturnsAtOnce` = `000E`–`0025` (Byte `411A`,
`08EC` mit `cbw`, Woche mit `cwd`, Rest über `Int16Math.Mod`; Zyklus 0 bzw. Woche 8000h mit Zyklus −1 lösen wie `idiv` eine
Ausnahme aus), danach die Teil-Handler der Spuren `kauf` (`RobotPurchaseStep`, mit `006B`), `feld` (`BattleFieldStep`,
`RobotBattlePreparationStep`) und `aufstellung` (`LineupStep`) in der Reihenfolge der Far-Calls; zwischen zwei Far-Calls wartet
`000B` kein Bild, der nächste Teil beginnt im Bild, in dem der vorige zurückkehrt. `21FD:037D(47h)` an `0037` als Ausgabe
`FadeOut(47h)` mit den Rückläufen von `Planting.Fade(4)` (40 bei VGA). Der Rest `0EDE:0009`/`0535:06CE` (R11) ist ein übergebener
Handler; ohne ihn hält der Schritt am Einsprung `0EDE:0009` (`IHaltingWeekStepHandler.Halted`), die Phasenmaschine ist dort blockiert
(`StepPending` mit Wert 1). Bindung: `WeekScreens.RobotPhase(battle)` als `robots` von `WeekScreens.Week` (Ausgaben
`WeekScreenOutputs.RobotPurchase`, `RobotField`, `Lineup`, `RobotShared`; Ton der Kaufausgabe über `SoundRequests.RobotPurchase`).

## Abweichung im Host: laufen nur bei gehaltener Taste (#511)

Nach dem Disassembly löscht im Laufzustand (`43B2` = 0Bh) nichts den Schritt `443E`: `04A9` setzt ihn nur (rechts +2, links −2), erst hoch (`0515`)
macht ihn 0. Im Original läuft der Zeiger nach einem Tastendruck also bis zum Rand oder bis zur Theke weiter. Der Host weicht davon ab
(Nutzer 26.12.2026): `src/Traders.App/Deviations/WalkWhileHeld.cs` setzt vor jedem Rücklauf des Ladens den Schritt eines Menschen im Laufzustand auf 0,
wenn weder links noch rechts gehalten wird. Der Kern bleibt unverändert; `--original-laufen` schaltet ab.

- **Reihenfolge:** `00FC` liest die Tasten (`0E9E:000E`), dann je Spieler `04A9`, `0641`, danach `1824`. Der Host greift vor dem Durchgang mit denselben Tasten
  ein, die der Durchgang liest. Gehalten setzt `04A9` den Schritt im selben Durchgang wieder; losgelassen steht der Zeiger schon in diesem Durchgang, und `1824`
  beendet das Geräusch, sobald alle stehen.
- **Verzögerung `3786`:** Maßgeblich ist die gehaltene Taste, nicht der Merker `44BE`/`43F0`, den `0E9E:0264` bei laufender Verzögerung löscht. Solange ein Spieler
  eine Richtung hält, ist alles wie im Original – auch, dass hoch neben einer Theke anhält und `3786` = 1000 setzt: Die Richtung zählt dann erst nach dem Loslassen wieder.
- **Kurzer Druck:** Ein Durchgang dauert mindestens zwei Rückläufe (`21FD:051F`) und liest die Tasten einmal. Wird eine Richtung dazwischen gedrückt und
  losgelassen, gibt der Host sie dem nächsten Durchgang mit (nur für einen Menschen im Laufzustand, der gerade keine Richtung hält): Jeder Druck bewegt mindestens einen Schritt.
- **Computer** bekommen ihre Steuerbits von `16D6:06F6` und laufen unverändert; Zufall zieht hier niemand.
- **Andere Phasen** haben das nicht (Durchsicht aller Leser von `37C3`, der Merker und `3308` am 26.12.2026): Anbau, Zusatzphase und Einkauf gehen je Druck ein Feld bzw. einen Laden weiter und
  beenden nur diesen Schritt (`3022`), Aufstellung, Stationswahl und Kampf bewegen nur bei gesetztem Merker. In der Ernte schaltet Feuer absichtlich auf selbsttätig (`22A3:04DA`).
- **Prüfung:** `tests/Traders.Tests/App/WalkWhileHeldTests.cs`; Maßstab ist das Programm mit `--original-laufen`.

## Prüfung

`tests/Traders.Tests/Robots/Purchase/RobotPurchaseRulesDifferentialTests.cs` (`RulesHarness`: Original über `LoadOnly`/`Call` auf
vorbereitetem DS, ganzes DS einschließlich `DS:10D2` gleich, keine Ziehung, kein Hostereignis; AL getrennt verglichen):
viele Zustände je Routine, dazu Grenzfälle – Vermögen 4999/5000/20009/20010, negativ, `int.MinValue`/`MaxValue`; IQ 0…3, 0AABh
(Produkt 8004h mit Vorzeichen) und −1; `0840` = 0/1/2; Zeiger x 0/1/2, 12Ah–12Dh, −1, −3, 7FFFh mit Schritten ±2, −128, 127; Teile
9/10/FFh je Paar, `376C` = 0 bei gesetztem `376E`, 8000h. Gegenproben (lokal, je einzeln rot): `≥ 10` als `> 10`, Merker in `006B`
vergessen, Computer `≠ 0` statt `= 1`, IQ·12 ohne 16-Bit-Schnitt, Obergrenze 2000 fehlt, `≤ 12Dh`, `377C` als Wort zurück.

**Teil 2** (`tests/Traders.Tests/Robots/Purchase/RobotShopFrameHarness.cs`, `RobotShopFrameDifferentialTests.cs`): Gleichschritt
Bild für Bild in echten Partien (Standardpartie, vier Computer, ROBOT BATTLE an; Abzug am Einsprung `1C68:00A5` je Roboterwoche,
Kampfteil übersprungen): je Strahlrücklauf (Einsprung `0D73:00D3`) ganzes DS außerhalb der Ausgabe- und Interruptbytes
(`Owned`, dazu die Bildablage `186C` ab `4C00`), Zahl der Ziehungen, Zahl der Ausgaben; bei der Rückkehr von `006B` (`1C68:0031`)
zusätzlich AL und die ganze Ausgabeliste (Routine und Argumente, nur Aufrufe direkt aus dem Kaufcode). Menschen (Steuerung 4) spielt
ein Skript, das am Ende jedes Rücklaufs das DS des Originals ansieht und die Tastentabelle schreibt; der Port bekommt dieselben
Tasten. Fälle: Computer allein über vier Roboterwochen (Zyklus 1); Mensch kauft Vorrat, Typ und Teile, bis das Geld knapp wird;
Mensch geht sofort; Mensch am Vorratslimit (Posten 1 = FFFFh) und Postenwechsel links über den ersten Posten; zwei Menschen über vier
Roboterwochen mit Zyklus 2 und IQ DIM. Gegenproben (Test): ein Bild doppelt verarbeitet, eine Eingabe des Menschen doppelt → rot.
`Owned` enthält keine Kaufadresse (eigener Test).

**Teil 3** (Szene `src/Traders.Presentation/Robots/PurchaseShopScene.cs`): spielt die `PurchaseEvent`s in Originalreihenfolge.
Aufrufe der gemeinsamen Ausgabeschichten (Bild, Objekte, Palette, Blenden, Seiten, Liste, letztes Bild) über die Ausgabe der
Anbauszene (`Presentation/Field/FieldScene.Output.cs`), Bild für Bild im Takt der Kern-Rückläufe; `21FD:026C` übernimmt
unabhängig vom Argument die geladene Palette `5017`. Die Blits der Ladenanimationen (`0030`, `0311`, `035F`) und die zwölf
Zeichenroutinen als Befehlsliste `0A96` mit den Werten, die sie im Augenblick der Meldung aus dem DS lesen:

- **`0B75`:** Liste leeren, Rechteck (0, 7Bh) 140h × 4Dh Farbe 0, Atlas (0, D0h) 140h × 30h nach (0, 4Bh), (0, 80h) 20h × 4Bh nach
  (90h, 0), ausführen; je Spieler p (`37AA` = 0…3, Tafel (x, y) = (`0888[p]`, `0890[p]`)): leeren, Rahmen 90h × 4Bh Farbe 0Bh,
  Rechteck in Tafelfarbe `0864[p]`, Bildfeld und Typfeld (je Rechteck 0Bh und Rahmen 1), `0E67` (= `0E87` für Paar 0…2), Geld
  `0EF6`, je k = 0…2 `0D8C`, `0DEA(k)`, `1372(k)`; ausführen. Zuletzt `0A96:0C3F([082E])`.
- **`0D8C(x, y)`** zwei Rechtecke 1Ah × 5 mit Rahmen; **`0DEA(x, y, n)`** Rechteck Fh × Fh in Tafelfarbe, zwei Masken
  (n·32 + D0h/E0h, 44h) Fh × 7 in Farbe 0Bh (`0A96:01AA`); **`0E87(x, y, pair)`** Stufe = `0B02(pair)` (Spur `kauf-ki`), fünf
  8-Pixel-Blits (`02D6`) aus (`0E74[Stufe]`, `0E82[pair]`), Höhe `0EAA[pair]`, y + `0EA7[pair]`; bei Stufe 0 dazu `0311` aus
  (100h, A0h).
- **`0EF6`** Geld `4BF4[p]` mit „$“ (`05FB`), 5 Stellen; **`0F41`** Vorrat `48A4[16p + 2·Posten]` (`057A`, 3 Stellen, Posten mit
  Vorzeichen); **`0FA3`** Text far `3B58`; **`0FE9`** Typtext (`2F01` = −1: `0F1B`, sonst far `0EAD[Typ]`); **`1061`**,
  **`10A3`** Rechtecke (Tafelfarbe bzw. 0Bh).
- **`10DC`** (Posten = `44C2[p]` vorzeichenlos): < 0Ch → Text (0: `0FA3`, < 8: `0F41`, sonst `0FE9`), Bild `03AD` aus
  (`0EBD[Posten]`, `0ED5[Posten]`) und `0311` daneben; sonst Paar t (< 13h: 0, < 1Ah: 1, sonst 2), Stufe r = (Posten − 12) mod 7
  (`idiv`): `03AD` aus (`0E74[r]`, `0E82[t]`), daneben `0311` (r = 0: aus (100h, A0h)), bei t = 2 Rechteck 28h × 4, `0DEA(t)`,
  `1422(Posten − 12)`. Zuletzt **`129F`**: Preis `3CBC[p]`, Farbe 6, wenn Geld ≥ Preis (32 Bit mit Vorzeichen), sonst 8; Betrag
  |unteres Wort| (mit Vorzeichen erweitert) und bei negativem oberem Wort der Text `0F1F`.
- **`1372(pair)`/`1422(n)`** je zwei Balken 18h × 3 Farbe 1, darüber (Teil/10)·4 bzw. (n mod 7)·4 in Farbe `0E6C[2·Paar + h]`.

`0B75` läuft über `37AA`: den Kernteil (`37AA` = 0…3 für `0B02`, danach 4) führt der Kern aus und gibt die zwölf Stufen `0B02` mit dem Ereignis an die Szene (`PurchaseEvent.Levels`); die Szene liest nur.
Ton ist nicht Sache der Szene. **Prüfung:** `RobotShopFrameHarness` vergleicht in allen Läufen (Teil 2 und
`tests/Traders.Tests/Presentation/Robots/PurchaseShopSceneDifferentialTests.cs`) je Strahlrücklauf und bei der Rückkehr von
`006B` VRAM, Bildstart, DAC und die Befehlsliste mit dem Original; die Szene wartet genau die Rückläufe des Kerns. Eigener Lauf:
Mensch an allen Theken (Vorrat, Typ, Teile aller drei Paare, Posten 0). Gegenproben: Tafel `10DC` ausgelassen, Typbild `0DEA`
des nächsten Typs, Balken `1372` des Paars davor → rot.

**Spur `roboter` (`000B`):** `tests/Traders.Tests/Robots/Phase/RobotPhaseConditionDifferentialTests.cs` – das Original `000B` auf
dem geladenen Programm mit `00A5` als `retf` (Aufruf gezählt) und `006B` als `mov al,0; retf`: Schalter 0/1/2/80h/FFh × Zyklus
1–5, 7Fh, 80h, FCh–FFh × 23 Wochen (0…13, negative, 7FFEh/7FFFh, 8000h–8003h; 8000h mit FFh ausgelassen, `idiv`-Überlauf); Kauf
gerufen ⇔ Port `ReturnsAtOnce` falsch; bei sofortiger Rückkehr ganzes DS einschließlich `10D2` unverändert, im Port als Aufruf 18
einer Phasenmaschine im ersten Bild fertig, kein Teil, keine Ziehung. Grenzfall R10PL-3 eigens: Woche 8001h, Zyklus 3 → Rückkehr
(vorzeichenlos wäre der Rest 0), Woche FFFDh → Kauf. Gegenprobe (lokal): Rest vorzeichenlos → beide Tests rot.
`RobotPhaseFrameHarness.cs`/`RobotPhaseFrameDifferentialTests.cs`: Gleichschritt Bild für Bild in echten Partien (vier Computer,
ROBOT BATTLE an, Zyklus 1 bzw. 2, jede Roboterphase des Originals ganz einschließlich Kampf; Abzug am Einsprung `000B` je Woche):
je Rücklauf DS außerhalb `RobotShopFrameHarness.Owned`, `10D2`, Zahl der Ziehungen und Bildzähler des Schritts; an jedem Far-Call
`0027`…`005F` muss der Port denselben Teil beim selben Bildzähler beginnen; Ende am Einsprung `0EDE:0009` (Port hält, Maschine
blockiert, DS gleich) oder an der Rückkehr in die Wochenschleife. Fälle: Woche 0 (Computer kaufen, niemand kämpft, Aufruf 18
vollständig), Wochen 1 und 2 bis vor den Kampf, ein Mensch (geht im Laden sofort zum Ausgang, stellt in der Aufstellung nichts
auf: Zeiger auf die Startzelle, Feuer, „fertig“) mit drei Computern bis vor den Kampf (Zyklus 2, Woche 2), vier Computer mit Kampf
und Nachlauf aus dem Orakel bis zur Rückkehr (Zyklus 2, Woche 2), vier Menschen ohne Kampf, Zyklus 2 Woche 1 (sofort zurück),
Ziehung `16D6:0067` (#314) in Woche 3 mit auf 59 gehobenen Teilen 2–5 (Kampfstufe 5; in den ersten Wochen der Partien bleibt die
Stufe ≤ 3, die Kämpfe beschädigen die Teile wieder), ein Bild doppelt → rot. Mehrrundenprobe: `MultiWeekRound7DifferentialTests`
mit Aufruf 18 im Kern (vier Wochen, Schalter und Zyklus je Woche am Aufrufort, Spieler 0 nur in Aufruf 18 Computer, Kampf aus dem
Orakel über `RefEmuWeekOracle.RestOfCall`).
