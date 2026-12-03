# 0EDE:0009 / 0EDE:00F1 / 0EDE:20AC / 0EDE:0388 / 0EDE:051C / 0EDE:1CBB / 0EDE:0362 / 0EDE:1D7E / 0EDE:23BA / 0EDE:1C2D / 1E7E:0BCA / 1E7E:0C87 / 0535:06CE – Kampfablauf und Nachlauf

- **Ladebild-Adresse:** `0EDE:0009` (Segment `0EDE` ab Dateioffset `0x123E0`), `1E7E:0BCA`/`0C87`, `0535:06CE`
- **Aufgabe:** Der Roboterkampf von Aufruf 18 der Woche: Kopf (Ausblenden, Objekte, Kampfbeginn der KI, Start und Tafel jedes
  Roboters, Kampfzustand, Palette, Einblenden), die Kampfschleife (ein Durchlauf je Bild), Ausklang (letztes Bild, Roboter und
  Schuss aus, Beute) und der Nachlauf `0535:06CE` (Teile auf dem Feld zählen).
- **Aufgerufen von / Phase:** `1C68:000B` (Aufruf 18) mit Far-Call an `005F` (`0009`) und `0064` (`0535:06CE`), danach `006A`.
- **Parameter / Rückgabe:** keine; Spielerschleifen über `DS:37AA` (bei jedem Zugriff neu gelesen).

## Ablauf `0009`

1. **Kopf:** `21FD:03B4(0)` (Ausblenden, acht Stufen `03EB` + `0185(2)`), `20AC`, `150F:004C`, `0388`; `37C7` = 0, `3488` = 0Fh,
   `3D1A` = 1 (Wort), `2C3E` = 0; `1CBB`; `21FD:0353` (Einblenden, acht Stufen `03EB` + `0185(1)`); `0A96:001B`.
2. **Schleife**, Bedingung zuerst (`00B4`): weiter, solange `3488`, `37C7` oder `2C3E` ≠ 0. Je Durchlauf (`004A`): `3D48` (Esc) ≠ 0
   → Ende ohne Bild; sonst `21FD:051F` (Seitenwechsel), `23CD:071C([082E])`, `0A96:06A8`, `0A96:001B`, `3D1A` − 1 (0 → 2710h),
   `21FD:0245` (Pause), `0362`, `150F:06E4`, `0E9E:000E`, `40F4` = 0, `00F1`, `23BA`, `1E7E:0BCA`, `0A96:06A8`,
   `23CD:06E9([082E])`.
3. **Ausklang:** `21FD:0665` (Seitenwechsel mit Liste und Objekten), dann für `37AA` = 0…3: `2333`, `23AA`, `1C2D`.

**Bilder** (Rückläufe `0D73:00D3`, VGA `090E` = 1): Ausblenden 24, je Spieler in `051C` ein `21FD:060D` (ein Seitenwechsel,
zwei Rückläufe ohne Nummernblock-Plus), Einblenden 16; je Durchlauf der Seitenwechsel (zwei Rückläufe) und nur bei gesetztem
Bit 1 von `37C7` ein weiterer im Blitz `1D7E` (`21FD:03EB` wartet auf VGA einen Rücklauf über `2295:00C5`) – das ist das einzige
eigene Warten unter der Schleife außer der Pause `21FD:0245`; Ausklang zwei. `00F1`, `150F:06E4` und `1E7E:0BCA` haben kein Bild.

## Teilroutinen

- **`00F1`:** für `37AA` = 0…3: Modus `43B2[p]` 0Fh → `0224`, 10h → `016D`; `2EA8[p]` 1 → `0BEF`, 2 → `0FA1`; `3CE8[p]` ≠ 0 →
  `1D26`; immer `189C`.
- **`20AC`:** je Spieler Objekt p + 4 (Roboter) mit Ebene (+2) = 9, `21AF:022B(p + 4, 20h·p, D0h, 20h·p, D9h)` und die Bilder
  `21AF:00CA(p + 4, i, 10h·i + 40h, 9p + 7Ch, 10h·i, 5Fh)` (i = 0…0Fh), `(p + 4, i + 10h, 10h·i + 90h, 0, 10h·i, 3Fh)` (i = 0…2),
  `(p + 4, i + 13h, 10h·p + 80h, 9i + 1Dh, 10h·i + 100h, 5Fh)` (i = 0…1); Objekt p (Schuss) mit Ebene 9,
  `21AF:022B(p, 20h·p, E2h, 20h·p, EBh)`, Bilder `(p, i, 10h·i + 90h, 9, 10h·i, 48h)` (i = 0…3), `(p, i + 4, 10h·i + C0h, 0,
  10h·i + 30h, 3Fh)` (i = 0…1).
- **`0388`:** je Spieler `1D67(0)`, `0489`, `43E6[p]` = 0, `051C`, `43B2[p]` = 0Fh, `2EA8[p]` = 0, `37A6[p]` = 0, `3782[p]` = 0,
  `3C98`/`3C9A[4p]` = 0, `302E`/`3030[4p]` = 0, `3D22[8p + 2w]` = 0 für `45D0` = w = 0…3 (bleibt 4), `4BDA[p]` = 0. Danach für
  jeden Computer (`0840[p]` = 1) `150F:000B(p)` und `150F:18A0`.
- **`051C`:** `0A96:001B`, `1DB2`, `1DFF(0…5)`, `150F:1B56`, `21FD:060D`.
- **`1CBB`:** `21FD:026C(DS:0E4C)`, `0535:0B8D`.
- **`0362`:** nichts bei `37C7` = 0; Bit 0 → `150F:012E` (löscht das Bit); Bit 1 → `1D7E`.
- **`1D7E`:** `21FD:03EB(777h, 075D / 3)` (Vorzeichen, `idiv`), dann `075D` − 1; unter 0 (Byte mit Vorzeichen) Bit 1 von `37C7`
  gelöscht und `075D` = 15h.
- **`23BA`:** `40F4` = 0 und `077E` = 1 → `21A7:0054(1, 0)`; `40F4` ≠ 0 und `077E` = 0 → `21A7:0054(1, 47h)`; danach `077E` = `40F4`.
  Das Ende ab `23F1` liegt jenseits der Segmentgröße des Listings (`segments.md`), gelesen mit `ndisasm` aus `T.EXE`; ohne diese
  Zuweisung wird der Differenztest rot (`077E`).
- **`1C2D`:** für `45D0` = w = 0…3: `3CF4[8p + 2w]` += `3D22[8p + 2w]`, höchstens 3E7h (mit Vorzeichen); `3CD2[4p]` (Doppelwort)
  += `4BDA[2p]` (vorzeichenerweitert).
- **`1E7E:0BCA`:** nichts bei `0F88` = 0; `0F92` − 1, nichts solange ≠ 0. `54AF` = 0: `0C87(x, y, 0)`, `(x, y + 1, 4)`,
  `(x, y + 2, 1)`, x += `54AE` (Byte mit Vorzeichen); sonst `(x, y, 2)`, `(x + 1, y, 5)`, `(x + 2, y, 3)`, y += `54AF`. Dann `0F88`
  − 1, `0F92` = 0Ah (x, y = `54AA`/`54AC`).
- **`1E7E:0C87(x, y, s)`:** v = `48F4[26x + y]` / 8; nichts bei v = 2, 3, 4 oder 7…0Ch. s = 4 → `1E7E:0DB3(50h, 10h, x, y, 0)`,
  s = 5 → `(68h, 10h, x, y, 0)`; sonst Reihe k = 3 (v = 0), 0 (v = 6) oder `0FB7[12s + v]`, dann
  `0DB3(0F94[4k + s], 0FA4[4k + s], x, y, 0FB4[4k + s]·8)`.
- **`0535:06CE`:** für jede Zelle (y außen, x innen, 0…19h; Zähler auf dem Stapel) v = `48F4[26x + y]` / 8, `37AA` = `09C3(x, y)`;
  v = 4 → `3016[q]` + 1, v = 3 → `33DC[q]` + 1, v = 7…0Ch → `40EC[q]` + v − 6.

## Kampfende unter Computern (#344, Aufgabe c)

Ein Kampf nur unter Computern endet im Original oft nach einem Durchlauf. Ursache (Code, `150F:06E4` und `0EDE:0224`): Ein Computer
im Modus 0Fh, dessen Roboter im Kampf ist (`3488 & 08C6[p]`), bekommt ohne Ziel (`455C[p]` = 2, kein Angriffsziel `18F1` und keine
Bedrohung `1BFE`) die Steuerbits 4 (hoch); `0224` liest „hoch“ als Verlassen des Kampfes und löscht sein Bit in `3488`. Haben alle
vier kein Ziel, ist `3488` nach dem ersten `00F1` null, `37C7` und `2C3E` sind es ohnehin, und die Schleife endet. Ein Ziel findet
`18F1` nur mit Munition `376C[4c]` ≥ 20, Teilen 0 und 1 (je / 10) mit Summe ≥ 4 und einem erreichbaren, nicht übermächtigen Gegner
(Computer als Gegner nur bei geradem Geld); in den frühen Wochen der Probepartien trifft das für keinen Computer zu. Belegt im
Gleichschritt `Computers_with_the_ported_battle_match_the_original` (Zyklus 2, Woche 2: Kopf 48 Rückläufe, ein Durchlauf, Ausklang).
Wie im Original; keine Abweichung.

## Zustand

| DS-Offset | Breite | Vorzeichen | Bedeutung | gelesen/geschrieben |
|---|---|---|---|---|
| `37AA` | B | s | Spielerschleife (`0009`, `00F1`, `0388`, `20AC`), Viertel in `06CE` | L/S |
| `37C7`, `3488`, `2C3E` | B | – | Schleifenbedingung; `0009` setzt 0, 0Fh, 0 | L/S |
| `3D48` | B | – | Esc in der Tastentabelle: Ende ohne Bild | L |
| `3D1A` | W | s | Kampfzähler: 1, je Durchlauf − 1, 0 → 2710h | L/S |
| `40F4` | B | – | `0009` setzt 0 vor `00F1`; `23BA` liest | L/S |
| `077E` | B | – | `40F4` des vorigen Durchlaufs (`23BA`) | L/S |
| `075D` | B | s | Blitzzähler (`1D7E`) | L/S |
| `43B2`, `2EA8`, `3CE8` | B[4], W[4], W[4] | – | Verteiler `00F1` | L |
| `43E6`, `2EA8`, `37A6`, `3782`, `3C98`, `302E`, `3D22`, `4BDA` | | | Startwerte (`0388`) | S |
| `3CF4`, `3CD2` | W[4][4], D[4] | s | Beute (`1C2D`) | L/S |
| `45D0` | W | s | Schleife über Waren (`0388`, `1C2D`), bleibt 4 | S |
| `0F88`, `0F92`, `54AA`–`54AF` | | | Feldanimation (`1E7E:0BCA`) | L/S |
| `48F4` | B[26][26] | – | Feld (`0C87` über `0DB3`, `06CE` liest) | L/S |
| `3016`, `33DC`, `40EC` | W[4] | – | Teile im Viertel nach dem Kampf (`06CE`) | L/S |
| `330E + 1Ah·o` | W | – | Ebene der Objekte (`20AC`) | S |
| `090E` | W | – | Kartenart: nur bei 1 wartet `03EB` einen Rücklauf | L |

## Seiteneffekte in Reihenfolge

- **Zufall:** nur in den gerufenen Routinen: `150F:004C` (2), `150F:18A0` (über `18F1`), `150F:06E4`, `016D`, `0BEF`, `189C`
  (Spuren `kampf-ki`, `zug`, `treffer`); `0009`, `00F1` und die Ablaufroutinen selbst ziehen nicht.
- **Grafik:** Liste, Seiten, Objekte, Palette als `FieldEvent`, Ausblenden/Einblenden/Blitz als `CombatEvent`, die Befehlslisten
  der Spuren `zug` und `treffer` und die Zellen der Feldanimation unverändert als `CombatEvent` in der Reihenfolge des Originals.
- **Eingabe:** `0E9E:000E` (`ControlReader.ReadAll`) über den Gastgeber, Pause `21FD:0245`, Esc `3D48` aus der Tastentabelle.
- **Ton:** `23BA` als `FieldEvent` `Sound(1, 0)` bzw. `Sound(1, 47h)`; die Töne der Spuren in ihren Befehlslisten.

## C#-Umsetzung

`src/Traders.Core/Robots/Combat/Battle.cs` (`Run` = `0009` als Folge von `FieldWait`, `PassFrames`, `MovesAndHits` = `00F1`,
`Objects`, `Start`, `Panel`, `Palette`, `Flags`, `Flash`, `MoveSound`, `FieldAnimation`/`AnimationPiece`, `Payout`,
`CountPieces`), `BattleStep.cs` (Teilschritt „Kampf“ von `RobotPhaseStep`: `0009` Bild für Bild, dann `0535:06CE` ohne Bild),
`CombatEvents.cs` (Ausgabe, Gastgeber `CombatHost`), `BattleLayout.cs`. Gerufen, nicht nachgebaut: `CombatAi` (`150F`),
`CombatHelpers`, `CombatMoves`, `CombatHits`, `RobotBattlePreparation` (`150F:012E`), `RobotHelpers.UpdateBattleLevel`
(`150F:1B56`), `Lineup.WeatherColours` (`0535:0B8D`), `FieldCells.Cell` (`1E7E:0DB3`), `Planting.Flip`/`Fade`/`Pause`.

**Szene** (Teil 2): `src/Traders.Presentation/Robots/Combat/CombatScene.cs` spielt die Anforderungen in Originalreihenfolge –
gemeinsame `FieldEvent`s und die `0535`-Tafeln über die Ausgabeseite der Feldschicht (wie `LineupScene`), `FadeOut`/`FadeIn` als
`21FD:03B4`/`0353` (Schritte der Grafikschichten, `0185(2)` bzw. `0185(1)`), `PaletteStep` als `21FD:03EB` mit dem Rücklauf
`2295:00C5` (DAC erst nach dem Rücklauf sichtbar), die Befehlslisten der Spuren `zug`/`treffer` als Einträge der Befehlsliste
(`0A96:04D7`/`013B`/`0311`/`0481`/`057A`/`05FB`/`0525`, `0A69:0090`, `1C68:0E87`; `23CD:06DE` liest das Pixel der Zeichenseite im
Augenblick des Aufrufs, `0A96:03FB`), `ShowObject` (`21AF:0412`) auf die Objektkopie der Schichten und die Zellen von `0BCA` über die
Feldszene `1E7E`. Ton spielt die Szene nicht: `SoundRequests.Combat` gibt die `21A7:0054` der Befehlslisten in Listenreihenfolge an
die Tonsteuerung, den Fahrton `23BA` (gemeinsames `FieldEvent`) `SoundRequests.Field` (Aufgabe b). `WeekScreens.Battle()` baut den
`BattleStep` auf den Empfängern `Combat`/`CombatShared`/`CombatPanels` (Bindung für Teil 3).

**Host und Gesamtpartie** (Teil 3): `ProgramHost` spielt Aufruf 18 standardmäßig im Kern (F1 = A, `--ohne-roboter` überspringt).
Befund der Gesamtpartie: `1E7E:0004` kopiert die Spielseite mit `0A96:0C3F([082E])`; `DS:082E` gehört den Ausgabeschichten
(`21FD:051F`/`0665` des Kaufs laufen dort), im Kern des Hosts steht ein veralteter Wert. Mit falscher Parität kopierte der Host die
leere Seite über das gezeichnete Feld (Woche 1, Bild 474 von Aufruf 18, ganzes Bild anders). `RobotPhaseStep` übernimmt deshalb den
Seitenzustand (`WeekScreens.PageState`) der Ausgabe zu Beginn des Teils „Feld“ – wie die Aufrufe 4, 9 und 11 (`[APPROX]` von
`WeekScreens.MirrorPages`, Hosteingabe). Tests mit dem Datensegment des Originals (`OutputPages` = null) bleiben unverändert.

## Prüfung

- `BattleDifferentialTests` (Zustand des Kampfbeginns der Standardpartie, Zyklus 2, Woche 2, im RefEmu; je Fall eigener
  Startwert): `1C2D` (300 Fälle, Lager um 3E7h und negativ, Geld mit Übertrag, Spieler −1…4), `06CE` (60 Zufallsfelder, Zähler
  an der Wortgrenze), `0BCA`/`0C87` (400 Fälle, alle Werte / 8, Rand, Schritte ±1, Verzögerung 0…2; Zellblitze `0A96:0311` mit
  Argumenten), `0362`/`1D7E` (160 Fälle, Bits 0…3, Zähler −2…16h, `090E` 1/2; Rückläufe gezählt), `23BA` (16 Fälle `40F4` ×
  `077E`), `20AC` (Spieler −3…7), `1CBB` (Wetter 0…6), `0388`/`051C` (40 Fälle, Menschen/Computer gemischt, Teile, Munition und
  gemeinsames Ziel abgewandelt; Rückläufe und Ziehungen), `00F1` (200 Fälle, Modi, Schusszustände, Abkühlung, Steuerbits).
  Verglichen: DS bis `Size` außer den Bytes der Ausgabeschichten (`RobotPhaseFrameHarness.Owned`), `DS:10D2` und Zahl der
  Ziehungen, Rückläufe, Argumente der Ausgabeaufrufe (Ton, Palette, Objekte, Zellblitze, Seitenwechsel).
- `CombatSceneDifferentialTests.Battle_matches_the_original_picture` (Teil 2): Aufruf 18 mit dem portierten Kampf im Gleichschritt
  Bild für Bild (DS, Zufall, Bildzähler, Teile) bis zur Rückkehr von `1C68:000B`, ab dem Einsprung `0009` zusätzlich das Bild (vier
  VRAM-Ebenen, DAC, CRTC-Start) an jedem Rücklauf und am Ende; die Ausgabeschichten des Ports werden am Einsprung `0009` aus dem
  Original übernommen. Fälle: vier Computer (Zyklus 2, Ende `3488`), ein Mensch fährt und schießt zufällig (Zyklus 2, Esc), zwei
  Menschen (Zyklus 1, Treffer, Esc), Esc kurz nach dem Einstieg, zwei Menschen schießen je eine Rakete und verlassen das Feld
  (Ende `2C3E`), ein Mensch verlässt das Feld mit Feldanimation und Blitz als Orakelzustand (Ende `37C7`, 16h Palettenschritte).
  Die Menschen bekommen am Einsprung einen Roboter (Teile 59, Munition 100/5) und spielen mit festen Tasten
  (`RobotPhaseFrameHarness.Fighter`). Gegenproben `Mutations_of_the_scene_are_caught`: Befehlslisten, Treffer, Zellen,
  Palettenschritt bzw. `21FD:060D` weggelassen → rot.
- `CombatSoundRequestsTests`: Töne der Befehlslisten (Spuren `zug`, `treffer`) und der Fahrton erreichen die Tonsteuerung in
  Reihenfolge.
- Ausnahmeliste `RobotPhaseFrameHarness.Owned` – Test: `Owned_list_leaves_the_battle_state_compared` (Liste der Spur `kauf`, unverändert übernommen)
- Gesamtpartie (Teil 3, `HostWholeGameFrameDifferentialTests`): Host und RefEmu vom Programmstart über das Hauptmenü bis zum
  Programmende Bild für Bild (Woche, `DS:10D2`, Datensegment, Bild, Tonbefehle an jedem Rücklauf), ROBOT BATTLE im Menü gewählt
  (Stufe 4 über F6/F1, `192D:0592`), kein Aufruf 18 übersprungen. (1) Vier Computer, Zyklus 1, Wochen 0–3 (drei Kämpfe, Ende über
  das Ziel nach Woche 2). (2) Zyklus 2 über die Einstellungen (F7/F6, `192D:0CE7`), Wochen 0–4; ab dem Kampf übernimmt ein Mensch
  Spieler 1 (Pfeiltasten, beide Seiten am Ende des Rücklaufs, in dem `0009` beginnt) und fährt den vom Computer gekauften und
  aufgestellten Roboter; im Kampf von Woche 4 nehmen ihn die Computer als Ziel, `150F:07C2` läuft dort 1476-mal (#350; Woche 2:
  kein Ziel). Tasten der Roboterphase schreibt die Probe wie der Tastaturhandler `27C6:0043` am Ende des Rücklaufs (Tabelle,
  `1158`, `115D`), je Bild höchstens eine; Esc ab Kampfbild 1500 bis zum Schleifenende `0EDE:00C9`. Gegenproben lokal: Seitenzustand nicht übernommen → rot
  (Woche 1, Bild); Effektnummern des Roboterkaufs `^ 1` → rot (Woche 0, Aufruf 18, Tonbefehl, #327).
- Kampfende `37C7` und Feldanimation entstehen in den Probepartien nicht von selbst (kein Mensch trifft einen Roboter, kein
  Feldvorgang `1E7E:09FD` gelingt); sie kommen als Orakelzustand (`Script.Inject`, beide Seiten am Ende eines Rücklaufs).
  Pause `21FD:0245` (Taste P) bleibt ungeprüft.
