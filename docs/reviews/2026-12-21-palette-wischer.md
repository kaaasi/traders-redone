# Review PR #462 – `palette-wischer` (Fixlauf #461: Farbregister, Seitenwechsel, letztes Bild mit Zeit; Wischer)

- **Head:** `4731b1b683509bc0be2769e32cb5d6c581e92669` · **Base:** `9aefd1a` · Erstreview, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`6015890`).
  Maßstab: Nutzer 11.–15.12. und 21.12.2026 (RefEmu 3 000 000 Befehle/s, ±2, nicht schneller; Verschlechterung gegen `360ebd5`/`9aefd1a` = Befund).

## 1. Merge-Empfehlung: **ja** für genau diesen Head

- `tools/pruefen.sh` (alle drei Läufe) grün, Zahlen gleich der PR-Beschreibung; CI Head grün (`linux` success), Teile 11–24 min (< 40).
- Beide Befunde aus `2026-12-21-seitenkopie.md` behoben und belegt: halb geschriebene Blendstufen (`roboter` `w1c18`: alle
  192-Zeilen-Bilder 19449 … 19474 im Port 16287 … 16312, gleiche Abstände; `9aefd1a`: keines), Wischer `w0c3` erstes Bild
  `6F1F…` gleich, `446A…` 12 Bilder danach wie im RefEmu. Alle Gegenbeispiele des Aufrufs erneut ausgeführt und rot (§3).
- `vergleich.py ablaeufe` für `360ebd5`, `9aefd1a` und Head selbst nachgerechnet: alle Zellen der §7.14-Tabellen gleich
  (`9aefd1a` = Spalte `main d74c230`). Spielablauf, Zufall, DGROUP je Woche, Tonfolge, OPL unverändert (P-2, §3).
- Die drei „anders als vorher“-Stellen untersucht (P3-1 unten): zwei sind andere Paarung bzw. Verbesserung, eine ist eine echte
  lokale Verschlechterung um 1 Bild an einem einzelnen Bild (P3, kein Merge-Hindernis, Entscheidung Leitstelle).

## 2. Befunde

**P3-1 – Roboterkampf: ein Bild 1 Bild früh gegen `9aefd1a` (neu).** `roboter` W7 `w7c18k`, Probe `DosboxProbeRuns` (§3):
- Versatz RefEmu − Port je Bild (gleicher Hash): Head `123445…123461` 12260, **`123463` (`C1068…`, 5 Zeilen 14–21) 12261**,
  `123475` 12260 → Abstände 2/1 und 12/13. `9aefd1a`: alle 12261 (2/2, 12/12). Das Bild davor (`33976…`, Ende einer Arbeit) liegt
  jetzt wie alle Nachbarn 1 Bild später als in `9aefd1a`, das zeitgenau gezeigte `C106…` nicht – es kommt damit 1 Bild vor dem
  RefEmu. Das ist die Quelle von „Roboterkampf größte Drift 1“. Verdacht (ohne Beleg): die Arbeit vor diesem Zeichnen auf die
  angezeigte Seite ist im Port zu kurz gezählt (A061), bisher vom ganzen letzten Bild verdeckt. Behebbar: die Routine finden
  (RefEmu-Hook an `0D73:00F7` um Bild 123461–123463) und ihre Befehle zählen; Aufwand klein bis mittel. Vorschlag: Issue P3.
- Die übrigen Stellen (gleiche Läufe, Versatz je Bild): Roboterkampf `38671`, `53073`, `145503` Pausen ±1 beim Einstieg in den
  Kampf, in `9aefd1a` an derselben Stelle 2 Bilder Übergang bzw. gleiche Stufe → andere Paarung. **Wochenereignisse** (W2 `34832`,
  W4 `65158`, je 7/8 und 5/4): erste Ausblendstufe `23B0…` (`IncidentScene.FadeOutSteps`) liegt in Head und `9aefd1a` gleich
  1 Bild spät gegen die Bilder davor; in `9aefd1a` lagen auch alle folgenden Stufen 1 Bild spät, jetzt richtig → Verbesserung,
  nicht Verschlechterung (die PR-Begründung „jetzt gezeigtes Zwischenbild“ trifft nicht zu: `6085…` zeigte auch `9aefd1a`).
  **Roboterphase** Bewegung ab `37546` (Drift 2): wie in `9aefd1a` Stufe +1 bei `37656`, dann im Head ein einzelnes Bild `37782`
  +1 (3/2, 2/3); `9aefd1a` hatte im selben Bereich 22 statt 6 einzelne ±1-Bilder, die Pausen `37546`/`38010` teilten dort die
  Bewegung → andere Paarung, keine Verschlechterung.

**Hinweis (kein Befund):** Wischer `w0c3`: Zwischenbilder 2233–2243 haben im Port dieselbe Zeilenzahl, aber andere Hashes als im
RefEmu (z. B. `29CF…`/`36B3…`); `Report_wipe_…` vergleicht nur gemeinsame Bilder relativ zum ersten. `9aefd1a` zeigte keines davon.

**Geprüft ohne Befund (Besonders prüfen):**
1. Bildzuordnung: Erwartungswerte der neuen Tests aus dem RefEmu (`PcMachine.FrameNumber` am Hook `0D73:00F7` nach `2295:00C5`,
   `OriginalChanges`), nicht aus dem Port. Letztes Bild ([`ComputingTime.cs:351`](https://github.com/kaaasi/traders-redone/blob/4731b1b683509bc0be2769e32cb5d6c581e92669/src/Traders.App/Timing/ComputingTime.cs#L351))
   zeigt nur noch Zugriffe bis Ende seines Rücklaufs; ganzes Bild mit dem nächsten Rücklauf – passt zu 171/184 halben Stufen.
2. Siehe P3-1.
3. Farbregister nach Warten: `_carriedDac` (Z. 300/319) trägt nur DAC-Zugriffe nach `end` in die nächste Arbeit, ihre Zeit
   `Instructions − workStart` bleibt positiv (workStart = voriges `end`). Fünf Szenen mit `Dac.Load(before)`/`yield`/`Load(after)`:
   im Fenster erst die Blendwerte über 6 671 Befehle (halb), dann `before`+`after` bei Ende → nächstes Bild ganz. `[APPROX]`
   `ShowPage` (Z. 272) begründet (Seite wie die Arbeit sie verlässt; Wechsel `0B67:0196/01B5` direkt vor dem Warten); `[APPROX]`
   „letztes Bild ganz“ vollständig entfernt (kein `Showing`/`_liveFrom` mehr, Kommentare in Tests nachgezogen).
4. `Report.WipePass` ([`Report.cs:180`](https://github.com/kaaasi/traders-redone/blob/4731b1b683509bc0be2769e32cb5d6c581e92669/src/Traders.Core/Week/Report.cs#L180)):
   Ruf an `ReportScene.WipePass`, zeichnet nur über `_gfx` (VGA-Liste), schreibt keinen Kernzustand, zieht keinen Zufall;
   Kosten des Kerns unverändert (`WipeBeforeStep`/`WipeAfterStep`). P-2 mit/ohne Rechenzeit gleich (§3).
5. Endbilder: `End_screens_reveal_…` und `End_screens_count_…` grün (auch unter beiden Mutationen); Seitenkopien jetzt 11 verglichen
   (vorher 5–7), alle im Bild des RefEmu.

## 3. Ausgeführte Prüfungen

**`tools/pruefen.sh`** (alle drei Läufe, Hintergrund, 1 h 28 min auf 2 Kernen neben Proben, `ENDE-MARKER rc=0`, „Ergebnis: grün“):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1899 | 0 | 9 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 673 | 0 | 800 |
| Pflichtlauf ohne Daten (muss scheitern) | 673 | 1226 | 9 |

Marker 1763 `[ORIGINAL]`, 74 `[APPROX]`. **CI** Head: `tests (1)`–`(4)`, `ohne-daten`, `linux` success (11, 14, 21, 24, 1 min).

**Gegenbeispiele** (temporäre Worktrees): (a) Tests des Heads auf Code `d74c230` → **rot**: `Report_wipe_…` (W0/W1 `446A`/`1F0F`
12/11), `Palette_steps_…` (11 von 184), `Page_copies_…` (9 verglichen), `Writes_to_the_page_shown_…`, `Colour_registers_…`;
`End_screens_*` grün. (b) Head mit `ShowPage` weggelassen → `Page_copies_…` **rot** „w0c29 copy at frame 12177: port 8 …, original 7“
(Einkauf W0); Modelltests grün, `Palette_steps_…` ebenfalls rot (Endbild-Stufe bei 18433).

**`vergleich.py ablaeufe`** (`DosboxProbeRuns` `h2-h6-partie`, `roboter` 2500 s, Tasten §7; Port von `360ebd5`/`9aefd1a` mit
Uhrwert und Menütoren aus dem RefEmu-Lauf des Heads; RefEmu-CSV je einmal): alle Zellen beider §7.14-Tabellen gleich; `--details`
s. P3-1.

**P-2** (temporärer Patch der Probe, nicht eingecheckt: `--ohne-rechenzeit` per Umgebung, je Wochenwechsel `DS:10D2` und SHA-256
des DGROUP): Head, Head ohne Rechenzeit, `9aefd1a`, `360ebd5`. `h2-h6-partie` W0–2 gleich (W2 `rng E850D3A7`), Ton 1 244 = 1 244.
`roboter` W0–11 gleich in allen vier (W11 `rng 20DE886A`); Ton Head 14 317, ohne Rechenzeit 14 412 (läuft weiter, gemeinsamer Teil
gleich, Status ebenso). Port-Ereignisse und OPL Head = `9aefd1a` = `360ebd5` byteweise.

**Akzeptierte `[APPROX]`:** neu `ComputingTime.ShowPage`; A064, A066. **Annahmen:** Ursache von P3-1 nicht belegt.
