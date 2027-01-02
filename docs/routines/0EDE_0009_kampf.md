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
`18F1` nur mit Munition `376C[4c]` ≥ 20, nach dem Tor `150F:1917–1941` (für beide Zweige: Ende, wenn `3D42[c]` = 0, `4BB6[c]` = 0 und
`1AD8(c)` < 3; siehe [150F_0000_kampf_ki.md](150F_0000_kampf_ki.md)) und – ohne gemeinsames Ziel (`2DD4` = FFh) – Teilen 0 und 1 (je / 10) mit Summe ≥ 4 und
einem erreichbaren, nicht übermächtigen Gegner (Computer als Gegner nur bei geradem Geld). Bei gemeinsamem Ziel (`2DD4` ≠ FFh)
springt `150F:194B` über Teilesumme und Geldprüfung: Ziel ist `2DD4`, sofern es nicht c selbst ist und `1A8E(2DD4)` = 1 (#359). In den
frühen Wochen der Probepartien findet so kein Computer ein Ziel. Belegt im Gleichschritt
`CombatSceneDifferentialTests.Battle_matches_the_original_picture("computers", "3488")` (Zyklus 2, Woche 2: Kopf 48 Rückläufe, ein
Durchlauf, Ausklang; #357).
Wie im Original; keine Abweichung.

## Kampf ohne Ende (Fehler des Originals, #557, #559)

Die Schleife endet erst, wenn alle Roboter den Kampf verlassen haben (`3488` = 0) oder jemand Esc drückt. In seltenen Fällen kommt ein Computerroboter nie nach Hause, und im
Original endet der Kampf dann nur mit Esc:

- **Im Kreis (#559):** Der Roboter stößt auf dem Weg zum Ziel `48E4` an, `150F:0844` macht eine freie Nachbarzelle zum Zwischenziel `3480`, und von dort steuert `0AB4` wieder dieselbe
  Ecke an. Keine der Routinen merkt sich den letzten Versuch, kein Zufallswert entscheidet. Das gibt es auch mit zwei Robotern zugleich: Der eine kreist, der andere wartet auf ihn.
- **An einer Lücke (#559, KK-1):** Der Roboter will über eine Lücke im Plan, hat aber keine Brückenteile mehr (`377C` = 0). Er hält Feuer, lässt los und beginnt alle 53 Durchläufe von vorn.
  Dabei zieht `150F:11E9` für einen Umweg, aber beide Nachbarrichtungen sind gesperrt: Der Zufall wird gezogen und ändert nichts.
- **Stehen (#557):** `150F:0C7E` hält Feuer auf einen Gegner, der schon fort ist; Ursache und Behebung (`LostThreat`, `[APPROX]` A186) in
  [150F_0000_kampf_ki.md](150F_0000_kampf_ki.md), „Endloses Stehen“.

**Absicherung (`[APPROX]` A190, `Robots/Combat/BattleCycle.cs`, `BattleForecast.cs`):** Ist vor einem Durchlauf bewiesen, dass sich der Kampf für immer wiederholt, endet die Schleife an derselben Stelle wie mit Esc
(K, #517): Ausklang und Beute `1C2D` laufen normal. Sie gilt immer und hängt nicht von der Ursache ab; was sie nicht oder zu spät beweist, steht unten. Eine Zeitgrenze gibt es nicht. Der Beweis:

- **Derselbe Zustand ein zweites Mal:** Verglichen wird das ganze Datensegment bis auf das unten Genannte, also Ort, Richtung, Modus, Aufträge, Zwischenziele, Munition, Teile und
  Feld aller vier Roboter. Ein Durchlauf hängt nur davon ab; kommt ein Zustand wieder, folgen dieselben Durchläufe noch einmal. Fehlte in der Liste der Ausnahmen etwas, bliebe nur der
  Beweis aus; einen Kampf mit Ende träfe es nie.
- **Kein Zufallswert hat entschieden:** `OriginalRandom.Decisions` zählt alle Ziehungen außer denen, von denen kein Zustand abhängt: Funken (`1FC3`), Trümmer (`1E7E:0E21`) und der
  Anfang der Zielsuche `150F:18F1`, wenn sie kein Ziel findet (sie prüft stets alle vier Spieler), und der Umweg `150F:11E9`, wenn beide Nachbarrichtungen gesperrt sind (außerhalb
  0…7 oder Plan = 0). Ist eine offen, zählt die Ziehung immer, gleich was gezogen wird. Die Ziehungen selbst sind unverändert.
- **Nur Computer im Kampf:** kein Mensch mit Bit in `3488` oder im Feld, auch keiner, der am Start wartet. Wer den Kampf verlassen hat, zählt nur, solange er „runter“ hält (`0224`).
  Die Zahl der Computerroboter ist egal, der Beweis ist derselbe.
- **Nichts unterwegs, in keinem der Durchläufe:** kein Schuss, keine Rakete, kein offener Schaden, keine laufende Mine, keine Feldanimation, kein Bit in `37C7`.

Nicht verglichen werden:

| Daten | Warum sie den Ablauf nicht ändern |
|---|---|
| `10D2` Zufall | wird durch die Funken nie gleich; siehe oben |
| `3D1A` Kampfzähler | gelesen nur modulo 6 (`16D2` offener Schaden, `0FA1` Explosion: beides ausgeschlossen) und modulo 50 (`06E4`, Zielsuche eines wartenden Computers, der noch kämpfen kann). Die Zielsuche wird in jedem Durchlauf der Runde probiert; fände sie irgendwo etwas, muss auch modulo 50 übereinstimmen. Der Sprung 0 → 10.000 stört diesen Takt nicht |
| `0749`, `0751` Minenuhren | laufen für sich (`189C`) und zählen nur, wenn eine Mine gerade dann sucht, wenn ein Roboter in ihrer Reichweite ist. Die Absicherung rechnet alle Zusammentreffen von Mine und Platz in der Runde durch; gibt es eines, müssen auch die Uhren gleich sein |
| `157A` Blinken, `33E4` Rücksetzsätze | nur Bild (`0535:0AE1`, `23CD:071C`) |
| `3D47` Tasten, Steuerfelder und Wartezeiten der Menschen | wirken nur auf Menschen; die sind nicht im Kampf |

- **Vorausschau (`BattleForecast`):** Kreisen zwei Roboter, ist die gemeinsame Runde oft hundertmal so lang wie die einzelne. Deshalb läuft eine Kopie dem Kampf voraus, 256 Durchläufe je
  Durchlauf, bis etwas geschieht, das nicht feststeht (Zufall entscheidet, Schuss, Mine), der Kampf endet oder der Beweis gelingt. Bis dahin liegt nichts Ungewisses, also gilt er auch für den
  Kampf. Beendet wird, sobald die Roboter, die noch nach Hause kommen, fort sind. Kommt ein Mensch zurück, ist die Vorausschau hinfällig.
- **Kosten:** rund 1 µs je Durchlauf der Kopie, also höchstens etwa 0,3 ms je Durchlauf des Kampfs (rund 28 ms), und nur, solange nichts unterwegs ist. Im Beweis ein Vergleich der Plätze, erst bei
  gleichem Platz der des Segments; gemerkt wird ein Zustand nach 1, 2, 4 … Durchläufen (Brent). Keine gezählte Rechenzeit, kein Bild, kein Zufall des Spiels, keine Uhr.
- **Häufigkeit:** In der Probe (1.080 ganze Partien mit 60.607 Kämpfen) endete 1 Kampf so, und alle Partien liefen bis zum Ende; dazu 42 von 1.065.000 Kämpfen, die mit anderen Zufallswerten
  nachgespielt wurden (ohne die Behebung aus #557: 44 von 266.000). Nach jedem beendeten Kampf liefen zur Gegenprobe zweimal 25.000 Durchläufe weiter: keiner endete, kein Zufallswert entschied. Vom letzten Ereignis bis zum Ende vergingen
  höchstens 619 Durchläufe (rund 18 s).
- **Nachtrag KK-1:** Die Zahlen oben stammen von vor der Ausnahme für `150F:11E9`. Aus dem Anfang von Woche 96 der Partie im Test blieben zuvor alle Stillstände an der Lücke unerkannt; jetzt werden
  sie beendet (124 von 1.500 nachgespielten Kämpfen, jeder zur Gegenprobe zweimal 60.000 Durchläufe weitergespielt: keiner endete, kein Zufallswert entschied).
- **Dauert zu lange (KK-2, Restlücke):** Kreisen drei oder vier Roboter unabhängig voneinander, ist die gemeinsame Runde das kleinste gemeinsame Vielfache der einzelnen (379, 217 und 166
  Durchläufe: rund 13,7 Millionen), und der Beweis dauert trotz Vorausschau 25 Minuten und mehr. Gesehen nur auf künstlich veränderten Spielfeldern (43 von 105.682 Kämpfen), nie auf
  Feldern aus echten Partien. Esc hilft wie im Original.
- **Nicht erfasst (#563, bleibt so nach Entscheidung des Nutzers vom 01.01.2027):** Kämpfe, in denen zwischendurch doch ein Zufallswert entscheidet, aber jeder Ausgang wieder in dasselbe Hin und Her führt (1 Fall in rund 3 Millionen nachgespielten
  Kämpfen, anders als an der Lücke ändert der Zufallswert dort den Weg). Esc hilft dort wie im Original.
- **`--original-kampf`** schaltet nur den Hinweis und die Taste K ab (Host). Die Absicherung gilt dort auch: Sie betrifft nur Kämpfe, die sonst nie enden, und jeder andere bleibt gleich dem Original.
- **Zusammen mit #557:** `LostThreat` lässt den Roboter weiterspielen, statt den Kampf zu beenden, und greift früher. Ohne diese Behebung fände die Absicherung den Stillstand ebenfalls.
- **Prüfung:** `App/RepeatingBattleSessionTests` (ganze Partie aus #559, Einzelkämpfe, Stillstand an der Lücke, beides auch im RefEmu, Mensch als letzter Spieler), `Robots/Combat/BattleCycleTests` (jede Bedingung für sich).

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

## Abweichung im Host: K beendet den Kampf beim letzten Roboter (#517)

Im Original wartet jeder, bis der letzte Roboter zurück ist oder jemand Esc drückt; ein Hinweis darauf fehlt. Bewusste Abweichung (Nutzer
27.12.2026): `src/Traders.App/Deviations/EndBattleKey.cs`, Kern und Szenen unverändert, abschaltbar mit `--original-kampf`.

- **Bedingung** für Hinweis und Taste, nach jedem Rücklauf aus dem Kern gelesen: Aufruf 18, Teil Kampf, Schleife noch nicht beendet; `3488` hat
  genau ein Bit, dessen Spieler `43B2` = 10h; `37C7` = 0, `2C3E` = 0, alle vier `2EA8` = 0. Ein Roboter am Start zählt noch als im Kampf.
- **Wirkung:** Ein neuer Druck auf K (25h), solange der Hinweis steht, lässt den Host dem Kern Esc (`3D48`) melden, bis die Schleife geendet
  hat (Anforderung des Schlussbilds `21FD:0665`). Ein Bild genügt nicht: Die Schleife liest `3D48` einmal je Durchlauf, also höchstens jeden
  zweiten Rücklauf. Während der beiden Rückläufe des Schlussbilds sieht der Kern schon kein Esc mehr, die Endprüfung danach also auch nicht. Das
  Esc zählt nicht in `115D`.
- **Reste:** `3488` behält sein Bit nach einem Abbruch bis hinter den Kopf des nächsten Kampfs. Dort hält `43B2` den Hinweis fern: Die
  Aufstellung hinterlässt 6 (fertig), `0388` setzt 0Fh.
- Ein einzelner Roboter im Feld kann keine Rakete abschießen (kein Ziel, `0A37`); `2C3E` ≠ 0 mit einem Bit in `3488` gibt es nur, wenn der
  Beschossene inzwischen ausgestiegen ist.
- **Prüfung:** `BattleFrameDifferentialTests.K_ends_the_battle_where_Esc_ends_it_in_the_original` – K im Port über die Abweichung, Esc im RefEmu im
  selben Bild, Bild für Bild bis zur Rückkehr von `0535:06CE` gleich (DS ohne Tastentabelle, `10D2`, Bild); die Beute (`3D22`, `4BDA`, als
  Orakelzustand gesetzt) steht danach in `3CF4` und `3CD2`. Fälle: letzter ein Mensch, letzter ein Computer, Druck auf jedem der beiden
  Rückläufe eines Durchlaufs. `EndBattleKeyTests` – Bedingung, Tasten, Pause, F12, zwei Partien mit Rückkehr ins Menü und Laden; Maßstab ist das
  Programm mit `--original-kampf`.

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
- **Bedingte Pfade Bild für Bild** (Spur `kampfbild`, #360; `tests/Traders.Tests/Robots/Combat/Frames/`): `BattleFrameHarness` lässt
  den Kampf ab dem Einsprung `0009` der Standardpartie bis zur Rückkehr von `0535:06CE` im Gleichschritt laufen (DS, `DS:10D2`, Zahl der
  Ziehungen, Bildzähler, Bild an jedem Rücklauf) und zählt im Original die `random`-Aufrufstellen (Rücksprungadresse am Eintritt
  `21FD:01BA`). Die 14 Stellen der R11-Routinen: `150F:00CC`/`00DA` (`004C`), `0D27` (`0C7E`), `1242`/`1250` (`11E9`), `184C` (`1774`),
  `198C` (`18F1`), `0EDE:1712` (`16D2`), `2006`/`2058` (`1FC3`), `1E7E:0E29` (`0E21`), `0EDE:1B99`/`1BF3`/`1C0B` (`1B83`).
  `BattleFrameDifferentialTests.Random_order_matches_the_original_on_every_path`: ein Mensch (Steuerung 4) jagt die Computer
  (`Hunter`: nächsten Roboter anpeilen, Laser aus der Nähe, danach 300 Bilder Flucht), alle Roboter stark (Teile 59, 100 Schuss,
  Computer ohne Raketen), je Spieler 20 Minen und sieben Marken als Orakelzustand am Einsprung. „hunt“ (Zyklus 1, Woche 1, Esc bei
  Bild 1850) erreicht alle Stellen außer `00DA`; „target“ (Zyklus 2, Woche 2, Ziel `08F4` = 0, damit `004C` ohne `random(4)` das
  gemeinsame Ziel zieht, Esc bei 1000) erreicht `00DA`. Bedingungen der zuvor nicht erreichten Stellen (aus `T.EXE`): `0C7E` zieht
  nur, wenn der bedrohte Computer `0800` abgezählt hat und sein letzter Schuss ins Leere ging (`4BBA` = 0: Rand `1007`, Halt `11DA`,
  Reichweite `12E8`) – ohne Raketen (`376E` = 0) und bei gleicher Stufe; `1774` zieht `random(3)`, wenn ein Computer mit anderem Ziel
  (`455C` = 0, `3CE2` ≠ Schütze) von einem Menschen aus der Nähe (`3424` ≤ Grenze) getroffen wird; `18F1` erst mit Munition ≥ 20, dem Tor `150F:1917–1941` und
  Teilesumme ≥ 4 ohne gemeinsames Ziel; `16D2` nach abgelaufener Trefferanzeige; `1B83` nur mit Minen `2EF8` > 0 und Marken `43FE`
  (die Computer der Probepartien kaufen keine).
- `Pause_matches_the_original`: Taste P (`21FD:0245`) im laufenden Kampf; die Warteschleifen ohne Rücklauf zählen als Bilder (je
  Durchlauf der Schleife, die weiterläuft, `FieldWait.Poll`), 34 im Fall. `Field_action_matches_the_original`: Feldvorgang im regulären
  Spiel (Zyklus 2, Woche 3 hat Löcher im Plan `4478`): Spieler 0 (drei Feldvorgänge `377C`) fährt eine Zelle nach unten in Block
  (0, 1), blickt nach unten und hält Feuer 55 Durchläufe; `1E7E:09FD` füllt die Löcher (0, 2…4), `37C7` Bit 0, Feldanimation `0BCA`.
  Gegenproben `Mutations_are_caught`: die beiden Ziehungen von `1B83` vertauscht verwendet (Original) → Bild rot (Bild 364); Pause
  ohne Wirkung (Port) → Bildzähler rot.
- `Flash_end_matches_the_original`: Kampfende über `37C7` im regulären Spiel (Zyklus 2, Woche 2). Bit 1 setzt nur `136C`: ein
  Laser tritt innerhalb von 16 Schritten (`3424` ≤ 10h, sonst hält `11DA` an jeder belegten Zelle) in eine Basiszelle (Wert 5)
  eines anderen Spielers. Der Schütze verlässt den Kampf vor Ende des Blitzes (22 Durchläufe), weil sein letzter Schuss ihn
  zurückschickt: `0C0D` ruft bei Halt ohne Laserschuss (`376C` = 0) `1851` (Roboter auf die Startzelle, Modus 0Fh), danach
  „hoch“ in `0224` (ohne 50 Durchläufe Feuer). Fall: Spieler 0 mit einem Schuss (Orakelzustand am Einsprung, wie die
  Munition der übrigen Fälle) fährt auf die Startzelle (3, 22) von Spieler 3 bis x + y = 248 Pixel und schießt nach links
  unten; der Schuss läuft über die Zellecke (3, 22) → (2, 23) in dessen Basis (Schritt 4). Spieler 3 ist ein zweiter Mensch,
  der sofort geht – ein Computer als Besitzer antwortet auf den Eindringling in seinem Viertel (`150F:06E4` alle 50 Durchläufe,
  `18A0` → `1BFE`; `40E7` ist bei höchstens fünf Schuss 0) und bleibt im Feld. Die Computer gehen im ersten Durchlauf (kein
  Ziel). `3488` wird im Blitz 0, die Schleife endet über `37C7` (1482 Rückläufe).