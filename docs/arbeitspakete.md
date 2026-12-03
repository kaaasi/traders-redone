# Arbeitspakete

Die Portierung läuft in **Runden**; je Runde arbeiten mehrere **Spuren** parallel, jede auf einem Branch `paket/<spur>` mit
einem PR, eigenen Dateien und klarer Abnahme. Regeln: [AGENTS.md](../AGENTS.md), Ablauf:
[prozess/zusammenarbeit.md](prozess/zusammenarbeit.md). Den Status pflegt jede Spur nur in ihrem eigenen Abschnitt; Plan-
abschnitte ändert die Leitstelle. Abgeschlossene Runden stehen in [archiv/](archiv/) (Paketphase AP1–AP5: [archiv/runde-0.md](archiv/runde-0.md), Runde 1: [archiv/runde-1.md](archiv/runde-1.md), Runde 2: [archiv/runde-2.md](archiv/runde-2.md), Runde 3: [archiv/runde-3.md](archiv/runde-3.md), Runde 4: [archiv/runde-4.md](archiv/runde-4.md), Runde 5: [archiv/runde-5.md](archiv/runde-5.md), Runde 6: [archiv/runde-6.md](archiv/runde-6.md), Runde 7: [archiv/runde-7.md](archiv/runde-7.md), Runde 8: [archiv/runde-8.md](archiv/runde-8.md), Runde 9: [archiv/runde-9.md](archiv/runde-9.md), Runde 10: [archiv/runde-10.md](archiv/runde-10.md)).

## Aktuelle Runde: 11 – Roboterkampf mit KI, Nachlauf, Einbindung (Plan Leitstelle 01.12.2026, Go Nutzer 01.12.2026)

**Ziel:** M12 vollständig. Aufruf 18 der Woche läuft im Kern originalgetreu **ganz**: Kampf `0EDE:0009` mit Kampf-KI (Rest von
`150F`), Rest von `1E7E` und Nachlauf `0535:06CE`; danach Ende der Überspringung im Host und **Gesamtpartie mit Roboterkampf** Bild
für Bild gleich dem RefEmu. Dazu P3 #307, #313, #321, #327, #328. Ergebnis: Kampf je Bild (Datensegment, `DS:10D2`, Bildzähler,
Bild) gleich dem RefEmu; Host spielt Woche für Woche mit Roboterphase bis zum Ende.

**Leitstelle R11:** Claude (Sitzung vom 01.12.2026). **Modell** (`prozess/zusammenarbeit.md` §5): Spuren 0–3 Claude Opus
(Disassembly, Spielkern, Zufall, KI, Differenztests), Spur 4 Claude Sonnet (Testergänzungen, Werkzeug); Erstreviews und Plan-Review
Opus. **Base:** `main` `e7c6540` (letzter Code `0596d83`). Namen der Läufe: `Traders R11 <spur>`.
**Starts zeitversetzt** (Nutzungslimit): 1, 2 und 4 sofort nach dem Go, 3 eine Stunde später; 0 nach Merge von 1–3.
Spur 3 Teil 2 erst nach Merge von Spur 1 Teil 1 und Spur 2 Teil 1 (Vorab-PRs, unten). **Nachschau** (Erfahrung R10): die
Leitstelle prüft nach jedem Start und jedem Merge die Labels und `list_triggers` und legt fällige Läufe sofort an.

**Schnitt** (Leitstelle 01.12.2026, `tools/callgraph.py` auf `T.EXE`, transitive Hülle ab `0EDE:0009` und `0535:06CE` innerhalb der
sieben Robotersegmente; Aufrufe nach außen sind alle portiert; Größen in Byte): Hülle 115 Routinen, davon 23 schon portiert (R10:
`0535:095C`/`0AE1`/`0B3F`/`0B8D`, `0EDE:0322`/`1826`/`1EA8`/`1F3F`, `150F:012E` mit Zweig, `150F:1B56`, `1C68:0B02`/`0E87`,
`1E7E:083F`/`088D`/`08F1`/`0DB3`) – sie werden gerufen, nicht nachgebaut. **Neu: 92 Routinen ≈ 15 800, 14 Aufrufstellen von
`random`:** Kampf-KI `150F` 33 ≈ 5 650 (7), gemeinsame Kampfhilfen 16 ≈ 1 360 (3), Zug 15 ≈ 3 120 (1), Treffer 15 ≈ 3 580 (3),
Ablauf 13 ≈ 2 090 (0).

**Gemeinsame Vorgaben** (wie R10):

- Branch `paket/<spur>` von aktuellem `main`, ein Draft-PR, Teile als Aufgabenliste (`spur-start.md` „Teile und Fortsetzung“).
  **Vorab-PR:** Spur 1 Teil 1 und Spur 2 Teil 1 auf `paket/<spur>`, Review und Merge vor den übrigen Teilen; die Fortsetzung arbeitet
  auf `paket/<spur>-2` (Erfahrung R7, #185).
- Je portierter Originalroutine Befund in `docs/routines/` (Sammelbefund erlaubt; Sammelmarker nur in Listenform
  `[ORIGINAL] XXXX:YYYY, XXXX:YYYY`), `[DIFFERENTIAL]`-Test gegen den RefEmu mit Grenzfällen und Zufallszustand `DS:10D2` danach;
  Erwartungswerte nie aus dem Port. Teil 1 jeder Code-Spur prüft ihre Routinenliste mit `tools/callgraph.py` nach und ergänzt
  **indizierte Schreibziele** aus dem Disassembly (`[bx+…]`, `[si+…]`, R8PL-3). Was einer anderen Spur gehört oder schon portiert ist,
  wird gerufen, nicht nachgebaut. Ausnahmelisten im Befund bekommen einen eigenen Test im Gleichschritt (`routines/_vorlage.md`).
  Endet das Original nur unter einer Bedingung (Eingabe, Kampfende, Verwerfungsschleife), Machbarkeitsprüfung oder Abbruchzähler im
  Testaufbau, eigener Startwert je Fall (`new Random(seed + n)`), Zeitlimit 20 min je Test.
- **Kern und Szene getrennt** (`AGENTS.md` §4): Ablauf, Buchungen, Zufall im Kern; Szenen lesen nur. Die Kampfschleife `0EDE:0009`
  (`004A`–`00C7`) wechselt **einmal je Durchlauf das Bild** (`21FD:051F`, `23CD:071C`/`06E9([082E])`, `0A96:06A8`); weitere Bilder
  nur im Kopf und Ausklang von `0009` (Zeile „Kampfbild“, R11PL-2, alle in Spur 0); alles unter `00F1`, `150F:06E4` und `1E7E:0BCA`
  ist eine Funktion ohne eigenes Bild. Findet eine Spur dort doch ein eigenes Warten auf ein Bild, meldet sie es
  im PR, statt es nachzubauen (Spur 0 entscheidet mit der Leitstelle). Eingaben des Menschen nur über `0E9E:000E` als Steuerbefehl
  an den Kern (wie R10); Ton (`21A7:0054`, `21AF:*`) nur als Tonbefehl über `SoundControl`; Zeichnen (`0A96:*`, `0A69:0090`,
  `21FD:026C`/`02C9`/`03B4`/`03EB`) als **Befehlsliste**, die an den Aufrufer zurückgeht (wie die Feld-Hilfen in R10).
- Regeln auf `Dgroup` mit Offsets aus `DgroupLayout.cs` (nur additiv); `GameState`/`GameStateMapper.cs` nur additiv (`partial`).
  Neue DGROUP-Adressen mit Beleg in `docs/analyse/DATENLAYOUT.md` (je Spur eigener Unterabschnitt „R11 <spur>“).
- **Namensräume je Spur** (Erfahrung R10, Klassennamen nur dort, keine gleichnamigen Klassen in einem Namensraum): Spur 0
  `Traders.Core.Robots.Combat` (`src/Traders.Core/Robots/Combat/*.cs`) und `Traders.Presentation.Robots.Combat`; Spur 1
  `Traders.Core.Ai.Combat` (`src/Traders.Core/Ai/Combat/`); Spur 2 `Traders.Core.Robots.Combat.Helpers` und `…Combat.Moves` (nicht `…Combat.Shared`: Verwechslung mit `Robots.Shared`, R11PL-6);
  Spur 3 `Traders.Core.Robots.Combat.Hits`. Testnamensräume entsprechend unter `tests/Traders.Tests/…`.
- **Mehrrundenprobe** (`AGENTS.md` §5, KI und Geld berührt): Spuren 1–3 über Orakelzustände am Einsprung ihrer Routinen aus echten
  Partien (mindestens vier Kämpfe, Mensch und Computer, Zyklus 1 und 2); Spur 0 durchgehend über die ganze Partie.
- Nur VGA. `STATUS.md`: nur der erzeugte Block per `tools/abdeckung.py --write`; nach jedem Merge Abgleichlauf der nächsten Spur.
  Keine neuen NuGet-Pakete.

**Schnittstellen zwischen den Spuren** (vollständig festgelegt, Erfahrung R9):

| Was | Einheit, Nullpunkt, Phase | zuständig |
|---|---|---|
| Kampf als Teilschritt von Aufruf 18 | ein `IWeekStepHandler` „Kampf“, beginnt im Bild des Far-Calls `1C68:000B` → `0EDE:0009` und endet in dem Bild, in dem `0535:06CE` sein `retf` erreicht; wird `RobotPhaseStep` als Parameter `battle` übergeben (bisher `null` = Halt) | Spur 0 |
| Kampfbild | Bildzähler = Bilder (Rückläufe) seit Beginn von Aufruf 18 (wie R10). **Kopf** (R11PL-2): `21FD:03B4(0)` (8 Rückläufe), `20AC`, `150F:004C`, `0388` mit viermal `051C` → `21FD:060D` (je ein Seitenwechsel), `1CBB`, `21FD:0353` (8 Rückläufe). **Durchlauf** `004A`–`00C7` = ein Bildwechsel: bei `3D48` ≠ 0 Ende ohne Bild (R11PL-4), sonst `21FD:051F`, `23CD:071C`, `0A96:06A8`, `3D1A`, `21FD:0245`, `0362`, `150F:06E4`, `0E9E:000E`, `40F4` = 0, `00F1`, `23BA`, `1E7E:0BCA`, `0A96:06A8`, `23CD:06E9`; weiter, solange `3488`, `37C7` oder `2C3E` ≠ 0. **Ausklang** `21FD:0665` (ein Bildwechsel), `37AA` = 0, je Spieler `2333`/`23AA`/`1C2D` | Spur 0 |
| Kampfzustand | direkt `DS:37C7`, `3488` (Bitmaske über `08C6[p]`), `3D1A` (Wort, zählt je Durchlauf ab 1 abwärts, 0 → 2710h), `2C3E`, `3D48` (nur gelesen), `40F4`, `37AA` (Spielerschleife 0–3); je Spieler `43B2` (Modus 0Fh/10h), `2EA8` (Wort, Zustand 1/2), `3CE8` (Wort). **Spur 2 legt im Vorab-PR alle Felder des Kampfes an, die mehr als eine Spur schreibt** (R11PL-3, Untergrenze laut Plan-Review, in Teil 1 per Disassembly vervollständigt, auch `[bx+si+…]`, `stos`): die direkten oben sowie indiziert `37A6`, `3782`, `4BBA`, `2C26`, `44E2`/`44EA`, `2F28`, `3424`, `2C2E`/`2C36`/`2C3F`, `43C6`, `45C0`, `3D22`, `4BDA`, `3C98`/`3C9A`, `43E6`; vorhandene Namen (`43B2`, `302E`, `3CD2`, `3CF4` …) werden genutzt, nicht neu angelegt. Andere Spuren ergänzen nur Felder, die ausschließlich sie schreiben | Spur 2 |
| Kampfhilfen `0EDE:0489`/`09C3`/`1851`/`1AAC`/`1D67`/`1DB2`/`1DCF`/`1DFF`/`1FC3`/`2284`/`22CF`/`2333`/`235F`/`23AA`, `1E7E:08D3`/`0E21` | `public static` auf `Dgroup` (+ `OriginalRandom` bei `1FC3` 2×, `0E21` 1×), ohne Bild, Zeichen-/Tonanteile als Befehlsliste; in `src/Traders.Core/Robots/Combat/Helpers/` (Vorab-PR Spur 2); gerufen von Spur 0 (`0388`, `0009`, `0535:06CE`), Spur 2 und Spur 3 (`0C0D`, `0DC7`, `0FA1`, `11DA`, `12E8`, `1B83`, `189C`, `1D26`) | Spur 2 |
| KI-Einsprünge für andere Spuren `150F:000B`, `18A0` (mit `18F1`/`1A8E`/`1AD8`/`1BFE`), `1736`, `1774` | `public static` auf `Dgroup` + `OriginalRandom` (`18F1` 1×, `1774` 1×), ohne Bild, in `src/Traders.Core/Ai/Combat/` (Vorab-PR Spur 1); gerufen von `0EDE:0388` (Spur 0), `0EDE:136C`/`1039` (Spur 3) und `150F` selbst | Spur 1 |
| KI-Zugwahl `150F:06E4`, Kampfbeginn `150F:004C` | `public static`, ohne Bild; `004C` zieht 2× `random` und ruft `0825:06CB`; `06E4` je Kampfbild aus der Schleife (Spur 0) | Spur 1 |
| Zug `0EDE:0224` (Modus 0Fh: warten/einsteigen, **alle** Spieler; setzt bei `4894[p]` ≠ 0 und `45D2[p]` = 1 Modus 10h, pflegt `3488`; nur der Zweig `0840[p]` = 0 (Mensch) schreibt `302E`/`3030`), `016D` (Modus 10h, im Feld, mit `16D2`); andere Modi kein Zug (R11PL-1) | `public static` je Spieler `37AA`, ohne Bild, Rückgabe Befehlsliste; gerufen aus `00F1` | Spur 2 |
| Treffer `0EDE:0BEF` (`2EA8` = 1), `0FA1` (`2EA8` = 2), `1D26` (`3CE8` ≠ 0), `189C` (immer) | wie Zug; `00F1` arbeitet **je Spieler** (`37AA` 0–3) die Folge Zug → `0BEF`/`0FA1` → `1D26` → `189C` ab, dann den nächsten Spieler (Zug und Treffer wechseln sich ab, R11PL-5) | Spur 3 |
| Feld neu zeichnen `1E7E:0BCA`/`0C87`, Nachlauf `0535:06CE` | `0BCA` je Kampfbild als Befehlsliste; nach der Schleife in `0009` Ausklang `21FD:0665` und je Spieler (`37AA` = 0–3) `2333`/`23AA`/`1C2D`; `0535:06CE` (ruft `09C3`) ist der nächste Far-Call aus `1C68:000B` nach `0009` | Spur 0 |
| Zufall | nur `OriginalRandom` auf `DS:10D2`; Tests prüfen Zahl und Reihenfolge der Ziehungen je Routine; die Reihenfolge im ganzen Kampfbild prüft Spur 0 | alle |

**Zuständigkeit gemeinsamer Dateien:** `RobotPhaseStep.cs`, `WeekSteps.cs`/`WeekScreens.cs` und `src/Traders.App/**` nur Spur 0;
`DgroupLayout.cs`, `GameState*.cs`, `OriginalProgram.cs`, `DATENLAYOUT.md` additiv durch alle mit Begründung im PR.
**Integrationsfolge:** 1 Teil 1, 2 Teil 1 (vorab) → 4 → 1, 2 → 3 → 0.

## 0 `kampf` – Kampfablauf `0EDE:0009`, Nachlauf, Einbindung, Host, Gesamtpartie

- **Teile:** (1) **Befund** `0EDE_0009_kampf.md` (Ablauf, Schleife, Ende über `3488`/`37C7`/`2C3E`, Ende `21FD:0665`, Schleife
  `2333`/`23AA`/`1C2D`) und Port von `0009`, `00F1` (Verteiler), `20AC`, `0388`, `051C` (mit Seitenwechsel `21FD:060D`, R11PL-2), `1CBB`, `0362`, `1D7E`, `23BA`, `1C2D`,
  `1E7E:0BCA`/`0C87`, `0535:06CE` als Kampf-Handler Bild für Bild (`src/Traders.Core/Robots/Combat/`); Übergabe an `RobotPhaseStep`
  statt Halt. (2) **Probe:** Gleichschritt Bild für Bild (Datensegment, `DS:10D2`, Bildzähler) über vier Kämpfe, Zyklus 1 und 2,
  Mensch und drei Computer, Kampfende auf jedem Weg (zuletzt null werdendes Feld `3488`, `37C7` oder `2C3E`; Abbruch über `3D48` ≠ 0 als Orakelzustand, R11PL-4); Szene `src/Traders.Presentation/Robots/Combat/`
  pixelgenau je Bild gegen den RefEmu; `MultiWeekRound7DifferentialTests` und `RobotPhaseFrameDifferentialTests` erweitern statt
  verdoppeln. (3) **Host nach F1** und **Gesamtpartie mit Roboterkampf:** Host/RefEmu-Partie mit Roboterphase vom Hauptmenü bis zum
  Ende Bild für Bild (wie #275, Startwert und Eingaben dokumentiert, Laufzeit begrenzt); #327 (Effektnummern im Roboterkauf, Host).
- **Dateigrenzen:** `src/Traders.Core/Robots/Combat/*.cs` (ohne Unterordner), `tests/Traders.Tests/Robots/Combat/*.cs`,
  `src/Traders.Core/Robots/Phase/**`, `tests/Traders.Tests/Robots/Phase/**`, `src/Traders.Core/Phases/**` (nur Bindung),
  `tests/Traders.Tests/Phases/**`, `src/Traders.Presentation/Robots/Combat/**`, `tests/Traders.Tests/Presentation/Robots/Combat/**`,
  `src/Traders.App/**`, `tests/Traders.Tests/App/**` außer den Dateien der Spur 4, `docs/routines/0EDE_0009_*`,
  `docs/routines/0535_06CE_*`, `docs/routines/1E7E_0BCA_*`, `docs/routines/0EDE_051C_*`, `src/Traders.RefEmu/OriginalProgram.cs` (additiv).
- **Abnahme:** alle drei Läufe grün; Kampf und Aufruf 18 vollständig im Gleichschritt, Szene pixelgenau, Gesamtpartie mit
  Roboterkampf gleich dem RefEmu; Gegenprobe im Review (`3D1A` ohne Umlauf auf 2710h, `0E9E` vor `06E4`, `1E7E:0BCA` fehlt in
  einem Bild, Seitenwechsel in `051C` fehlt, Nachlauf übersprungen, ein Bild doppelt → rot); Host nach F1; `check-architecture.py` grün.
- **Abhängigkeiten:** Start nach Merge von 1–3. Größe ≈ 2 090 Byte plus Einbindung und Gesamtpartie.
- **Status:** PR #355 (`paket/kampf`, Läufe 1–3 von 5, 02.12.2026): **Teil 1 fertig** – `Battle` (`0009`, `00F1`, `20AC`, `0388`, `051C`, `1CBB`, `0362`, `1D7E`, `23BA`, `1C2D`, `1E7E:0BCA`/`0C87`, `0535:06CE`) und `BattleStep` als Rest von Aufruf 18, Differenztests je Routine. **Teil 2 fertig** – Szene `CombatScene` pixelgenau je Rücklauf gegen den RefEmu in sechs Kämpfen (vier Computer; Menschen in Zyklus 1 und 2; Kampfende `3488`, `37C7`, `2C3E`, Esc; `37C7` und Feldanimation als Orakelzustand), Gegenproben der Szene; (b) Töne der Befehlslisten über `SoundRequests.Combat`. Mitnahmen (a) #346, (c), (e) #349/#351/#353, #354 erledigt. **Teil 3 begonnen:** Host F1 = A (Standard spielt Aufruf 18 mit Kampf, `--ohne-roboter` überspringt), Hosttest Partie mit Roboterkampf in Woche 1 bis zum Abbau gleich dem Original. **Teil 3 fertig (Lauf 3):** Gesamtpartie mit Roboterkampf (ROBOT BATTLE im Menü gewählt) Bild für Bild bis zum Programmende in zwei Partien (vier Computer, Zyklus 1, Wochen 0–3; Zyklus 2, Wochen 0–4, Mensch übernimmt Spieler 1 im Kampf); Befund: Seitenzustand `DS:082E` für `1E7E:0004` aus der Ausgabe übernommen (sonst Feld im Host überschrieben). #327 (Tonbefehle des Roboterkaufs je Bild verglichen, Mutation `^ 1` rot) und #350 (`150F:07C2` 1476-mal im Kampf von Woche 4 mit dem Menschen) erledigt.

## 1 `kampf-ki` – Kampf-KI `150F` (Rest)

- **Teile:** (1) **Vorab-PR:** Befund `150F_0000_kampf_ki.md` (ganzes Segment kurz, R11-Teil ausführlich) und Port der Einsprünge
  für andere Spuren `000B`, `18A0` mit `18F1`/`1A8E`/`1AD8`/`1BFE`, `1736`, `1774` (Schnittstelle oben) mit Differenztests.
  (2) **Kampfbeginn** `004C` (2× `random`, `0825:06CB`) und **Zugwahl** `06E4` mit `07C2`, `0844`/`15F2`, `0964`, `09CA`/`0BB6`/`1629`/
  `12CF`, `0C60`/`0DEC`/`0FA3`/`0C0B`/`1644`/`0C7E`/`0DCC`, `0AB4`/`15E2`, `0FD4`, `100B`/`13C6`/`15AB`/`140E`/`11E9` (5 Aufrufstellen
  von `random` mit den Vorab-Teilen 7); Differenztests je Computerspieler über Orakelzustände (verschiedene Level/IQ, Roboter
  beschädigt, Rand des Feldes). (3) Mehrrundenprobe der KI allein (Zustand nach `06E4` je Kampfbild über vier Kämpfe).
- **Dateigrenzen:** `src/Traders.Core/Ai/Combat/**`, `tests/Traders.Tests/Ai/Combat/**`, `docs/routines/150F_0000_*` (neu); nicht
  `Ai/RobotBattle*` (R10).
- **Abnahme:** alle drei Läufe grün; Gegenprobe im Review (Ziehung ausgelassen, Vergleich vorzeichenlos statt mit Vorzeichen,
  Spielerschleife ab 1 statt 0, Feldgrenze 25 statt 26 → rot).
- **Abhängigkeiten:** keine. Größe ≈ 5 650 Byte (größte Spur, siehe F2).
- **Status:** Teil 1 (Vorab-PR #334) fertig zum Review: Befund `150F_0000_kampf_ki.md`, `CombatAi` (`000B`, `1736`, `1774`,
  `18A0`, `18F1`, `1A8E`, `1AD8`, `1BFE`) mit Differenztests. Teile 2–3 (PR #344, `paket/kampf-ki-2`) fertig zum Review: `CombatAi` um `004C`, `06E4`, `07C2` und 22 Unterroutinen erweitert
  (`CombatAiMoves.cs`), Differenztests mit Zufalls- und Orakelzuständen, Mehrrundenprobe über sieben Kämpfe zweier Partien (je 1200
  Bilder, Mensch und Computer, Zyklus 1 und 2); Gegenprobe Feldgrenze 25/26 (#340) rot.

## 2 `zug` – gemeinsame Kampfhilfen und Zug `0EDE`

- **Teile:** (1) **Vorab-PR:** Befund `0EDE_1D67_kampfhilfen.md`, Kampfzustand in `DgroupLayout.cs`/`DATENLAYOUT.md` (Schnittstelle
  oben) und Port der Kampfhilfen `0EDE:0489`/`09C3`/`1851`/`1AAC`/`1D67`/`1DB2`/`1DCF`/`1DFF`/`1FC3`/`2284`/`22CF`/`2333`/`235F`/
  `23AA`, `1E7E:08D3`/`0E21` mit Differenztests. (2) **Zug** `016D` mit `16D2` (1× `random`), `06B0`, `0623`, `073E`/`091F`, `1CD1`,
  `0548`/`0A37`/`2346`/`09EA`, `1F78`, `1E7E:09FD` sowie `0224` (Modus 0Fh, alle Spieler, R11PL-1) mit `225F` (Befund `0EDE_016D_zug.md`), Differenztests je
  Spieler über Orakelzustände, Befehlslisten gleich.
- **Dateigrenzen:** `src/Traders.Core/Robots/Combat/Helpers/**`, `src/Traders.Core/Robots/Combat/Moves/**`, entsprechende
  `tests/Traders.Tests/Robots/Combat/Helpers/**`, `…/Moves/**`, `docs/routines/0EDE_1D67_*`, `docs/routines/0EDE_016D_*`,
  `docs/routines/1E7E_09FD_*`.
- **Abnahme:** alle drei Läufe grün; Gegenprobe im Review (`1FC3` Ziehungen vertauscht, Zug ohne Feldgrenze, `016D` bei Modus
  0Fh gerufen, `3488`-Bit in `0224` nicht gelöscht, Effekt `21A7:0054` fehlt → rot).
- **Abhängigkeiten:** keine. Größe ≈ 1 360 + 3 120 Byte.
- **Status:** Teil 1 (Vorab-PR) gemergt (#333). Teil 2 auf `paket/zug-2`, PR #345 (Fortsetzung 1, 02.12.2026): 15 Routinen portiert mit Differenztests und Mehrrundenprobe aus echten Kämpfen; P3 #343 erledigt.

## 3 `treffer` – Schüsse, Treffer und Explosion `0EDE`

- **Teile:** (1) **Befund** `0EDE_0BEF_treffer.md` mit geschriebenen Adressen (direkt und indiziert) und Routinenliste nach
  `tools/callgraph.py`. (2) **Port** (nach Merge von Spur 1 Teil 1 und Spur 2 Teil 1): `0BEF`/`0C0D`/`0DC7`/`1007`/`1039` (ruft
  `150F:1774`), `11DA`/`136C` (ruft `150F:1736`, `1E7E:08F1`)/`141A`/`167B`, `12E8`, `0FA1`, `1D26`, `189C`/`1B83` (3× `random`)/
  `1E7E:08B5`; Differenztests je Routine über Orakelzustände (Treffer, Fehlschuss, Roboter zerstört, letzter Roboter, Rand).
- **Dateigrenzen:** `src/Traders.Core/Robots/Combat/Hits/**`, `tests/Traders.Tests/Robots/Combat/Hits/**`,
  `docs/routines/0EDE_0BEF_*`, `docs/routines/1E7E_08B5_*`.
- **Abnahme:** alle drei Läufe grün; Gegenprobe im Review (Schaden ohne Untergrenze, `189C` vor `1D26`, Ziehung in `1B83` ausgelassen,
  Kampfende-Merker nicht gesetzt → rot).
- **Abhängigkeiten:** Teil 2 nach Merge von Spur 1 Teil 1 und Spur 2 Teil 1. Größe ≈ 3 580 Byte.
- **Status:** Teil 1 (Befund) und Teil 2 (Port `CombatHits` mit Differenztests je Routine und Mehrrundenprobe über vier
  echte Kämpfe, auch mit Menschen) fertig, PR #336 (Fortsetzung 1, 02.12.2026).

## 4 `sammel` – P3 und Werkzeuge

- **Teile:** (1) **#307:** `HostSettingsNewGameDifferentialTests` erkennt den Rücklauftakt genau (Mutationen M1/M2 aus dem Review
  werden rot). (2) **#313:** Klickfilter der Stummel-Tests `0A69:0288` prüft Argumente und Zeichen. (3) **#321:** `tools/abdeckung.py`
  zählt nur Testmethoden (`[Fact]`/`[Theory]`/`[GameData*]`) für Ausnahmelisten. (4) **#328:** `tools/pruefen.sh --stand` zählt
  Testergebnisse, nicht Konsolenzeilen (PulseAudio-Meldung kein Fehlschlag).
- **Dateigrenzen:** `tests/Traders.Tests/App/HostSettings*`, `tests/Traders.Tests/Disasters/**`, `tools/abdeckung.py`,
  `tools/pruefen.sh`.
- **Abnahme:** alle drei Läufe grün (Test-Infrastruktur); Gegenprobe im Review (M1/M2 aus #307, Klick mit falschem Zeichen, Hilfsmethode
  als Test, PulseAudio-Zeile → jeweils erkannt).
- **Abhängigkeiten:** keine; vor Spur 0 mergen (Spur 0 erweitert `App/**`).
- **Status:** Teile 1–4 fertig (Claude Sonnet, Lauf 01.12.2026), PR #335, alle drei Läufe grün auf `4b3a2aa`; wartet auf Erstreview. #307: Rücklaufzahl je Hauptmenü-Durchlauf exakt, Wartebild ohne Rücklauf und ohne Taste verboten (M1/M2 rot); #313: `TypewriterProbe` prüft Zeichen und Klick `Sound(1, 16h)`; #321: `TEST_METHOD` in `abdeckung.py`; #328: `--stand` zählt nur Ergebniszeilen.

## Offene Fragen an den Nutzer (Runde 11)

- **G1:** Go für Runde 11 nach diesem Plan (nach Vorliegen des Plan-Reviews)?
- **F1 – Host nach R11:** **A** (Empfehlung, Fahrplan „Ende der Überspringung“): Host spielt die Roboterphase standardmäßig original;
  die Überspringung bleibt als abschaltbare Abweichung (`--ohne-roboter`), `--original-roboter` entfällt oder bleibt als Synonym.
  **B:** Überspringen bleibt Standard; `--original-roboter` spielt den Kampf ganz.
- **F2 – Fortsetzungen:** Spuren 1 `kampf-ki` (≈ 5 650 Byte) und 0 `kampf` (Einbindung und Gesamtpartie) je bis zu zwei Fortsetzungen
  über das Limit von 3? (Empfehlung: ja)
- **F3 – Läufe:** Wie in R10 (Freigabe 29.11.2026) legt die Leitstelle alle Läufe der Runde 11 (Fortsetzungen, Fixläufe, Reviews,
  Nachschauen) selbständig an? (Empfehlung: ja)

## Plan-Review

[reviews/2026-12-01-r11-plan.md](reviews/2026-12-01-r11-plan.md) („Nein“ auf `40f24f3`): R11PL-1–6 eingearbeitet
(Zug-Modi, Bilder in Kopf/Ausklang und `051C` zu Spur 0, gemeinsamer Kampfzustand, `3D48`, Reihenfolge je Spieler, Namensraum
`Combat.Helpers`); Delta-Prüfung Leitstelle (nur Plantext, wie R10).

## Entscheidungen des Nutzers (Runde 11, 01.12.2026)

- **G1 = Go** (nach Vorliegen des Plan-Reviews).
- **F1 = A:** Host spielt die Roboterphase standardmäßig original; Überspringen bleibt abschaltbar (`--ohne-roboter`) (Spur 0 Teil 3).
- **F2 = ja:** Spuren `kampf-ki` und `kampf` je bis zu zwei Fortsetzungen über das Limit von 3.
- **F3 = ja:** Die Leitstelle legt alle Läufe der Runde 11 (Fortsetzungen, Fixläufe, Reviews, Nachschauen) selbständig an.

Nicht in R11: Ton-Befunde #285–#287 und #262 → R12 (Leitstelle 28.11.2026).

## Fahrplan

Nach Runde 2, je Runde 2–4 Spuren; Vorschlag nach BESTAND §3.2 (Leitstelle 11.11.2026), jede Runde mit eigenem Plan und Go:

| Runde | Themen | Segmente |
|---|---|---|
| R3 | Phasenmaschine mit Takt und Zufallsereignissen (F3 = A) · Wochenregeln ohne Bildschirm · Grafikschichten · App-Host mit Eingabe · Ton-Analyse | `1777`, Teile von `0825`/`0609`/`22A3`/`08CF`/`0B9F`; `0A96`, `0A69`, `0B67`, `21AF`, `21FD`-Paletten; `0E9E`/`27C6` |
| R4 | Menüs · neue Partie · Start/Code-Abfrage · Spielfeldschicht | `192D`, `0E31`, `0DFD`, `21FD:0687`, Teile von `0609` |
| R5 | Anbau · Anbau-KI und Wochenplanung · Wochenbilanz | `0609`, `135D`, `11A3`, `0825` |
| R6 | Produktion/Ernte/Wetter · Katastrophen · Wochenereignisse | `22A3`, `111D`, `17CB` |
| R7 | Stationen/Rakete/Piraten – in R6 vorgezogen (F1 = B); dafür jetzt Endprüfung (Aufruf 19) · Handel · Handels-KI · Zusatzphase; Roboterphase im Host übersprungen (Abweichung, Nutzer 16.11.2026) | `20B3:0005`, `0B9F`, `0C29`, `141D`, `1DEF` |
| R8 | Fat Mike und Wettbewerb · Einkauf | `1F63`, `08CF` |
| R9 | Ende/Abend (Rest `20B3`) · Ton (Steuerung, Effekte, CMF-Musik, OPL2-Synthese, Ausgabe im Host) · **Gesamtpartie ohne Roboterkampf** (Zwischenziel) | `20B3`, `218B`, `21A7`, `0000:06FE`–`131F`, `FXDRIVER` |
| R10 | Roboterphase bis vor den Kampf: Steuerung, Kauf mit KI, Kampffeld, Kampfvorbereitung der KI, Aufstellung mit KI (Plan 28.11.2026) | `1C68`, `16D6`, `1E7E:0004`, `150F:012E`, `12C8`, `0535` (ohne `06CE`) |
| R11 | Kampf mit KI, Nachlauf `0535:06CE`, Einbindung Aufruf 18 im Host (Ende der Überspringung), Gesamtpartie mit Roboterkampf; M12 | `0EDE`, `150F` (Rest), `1E7E` (Rest), `0535:06CE` |
| R12 | Gesamtpartie v1.0; vorher Ton-Befunde #285–#287 (Tonausgabe zurückgestellt, Nutzer 28.11.2026); als letzter Schritt vor v1.0 **Aufräumen** (Nutzer 17.11.2026): Quelltext nach Thema zusammenführen, Leichen entfernen, #262 · Testdateien nach Thema bündeln · veraltete Analysen und Reviews verdichten oder archivieren, Verweise prüfen · ungenutzte Skripte entfernen | – |

Danach Erweiterungen ([PORTIERUNGSPLAN.md](PORTIERUNGSPLAN.md)).
