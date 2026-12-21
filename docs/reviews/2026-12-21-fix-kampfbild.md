# Review PR #469 – `fix/kampfbild` (Fixlauf #468: Roboterkampf P3-1, Zwischenbilder des Wischers)

- **Head:** `b8bf34bc6e1f8501947d1d05b91c526dd209de45` · **Base:** `d14e84e` · Erstreview, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`f9c2ca6`).
  Maßstab: Nutzer 11.–15.12. und 21.12.2026 (RefEmu ±2, nicht schneller; bei Schwankung über die Interruptphase die Spanne des Originals ±2).

## 1. Merge-Empfehlung: **ja** für genau diesen Head

- `tools/pruefen.sh`, alle drei Läufe auf dem Head: `rc=0`, „Ergebnis: grün“ (§3). Der rote Lauf der Spur (veraltete `STATUS.md`) ist
  damit ersetzt. CI auf dem Head grün (`linux` success, Zählprüfung 1910 = 1910).
- **Entscheidung zu `beleg-strittig`: P3-1 ist kein Port-Fehler.** Die Arbeit ist nicht zu kurz gezählt; eigener Beleg in §2.
- Alle drei Gegenbeispiele des Aufrufs sind rot, dazu eine eigene Mutation (§3).
- Spielverhalten unverändert: In `src/` kommt nur die Diagnose `ComputingTime.ShownWritten` hinzu (7 Zeilen, ohne Zuweisung wirkungslos,
  nur Tests setzen sie). Der Head ist also im Code nicht gleich `d14e84e`, wohl aber in der Ausgabe: Bildwechsel, Ereignisse und
  OPL-Folge des Ports sind in `roboterwochen` und `h2-h6-partie` byteweise gleich (`cmp`, selbst erzeugt).

## 2. Befunde: keine (P0–P3)

**P3-1 (`w7c18k`, Bild `C1068…`), unabhängig nachgerechnet** mit eigener Probe (Hooks `0EDE:0058`, `21FD:051F`, `23CD:30E9`,
`0D73:00D3`/`00F7`, `InterruptEnded`; nicht eingecheckt):
1. **Arbeit gleich:** RefEmu 4 265 eigene Befehle vom Ende des Wartens bis zum nächsten Warten, Port `LastWork` 4 265.
2. **Ursache im Original:** Die Startadresse wird zwischen 4 238 und 4 259 eigenen Befehlen gesetzt. Ohne Interrupt läge das rund
   40 Befehle vor dem Ende des Rücklaufs. Im Lauf fällt ein Interrupt von 195 Befehlen davor (Ende bei 3 392 eigenen Befehlen),
   der Wechsel liegt dann gut 100 Befehle im nächsten Bild. Im Port kommt in dieser Arbeit kein Interrupt (der nächste erst nach 5 768).
3. **Spanne des Originals:** 64 Phasen ab eigenen, 55–57 Bilder früheren Momentaufnahmen. Die ungeschobene Wiederholung trifft in
   allen vier Fenstern jedes Bild des Laufs (24–40 Bildwechsel je Fenster, Bild und Hash gleich).

   | Bild | Original im Lauf | Original über 64 Phasen | Port |
   |---|---:|---|---:|
   | `38671` (W2) | 5 | 5 (27×), 6 (37×) | 6 |
   | `53073` (W3) | 5 | 5 (28×), 6 (36×) | 6 |
   | `123463` (W7, `C1068…`) | 2 | 1 (57×), 2 (7×) | 1 |
   | `123475` (W7, Folgebild) | 12 | 13 (57×), 12 (7×) | 13 |
   | `145503` (W8) | 5 | 5 (28×), 6 (36×) | 6 |

4. **Gegenprobe im Port:** Nur der nächste Interrupt vor diesem Durchlauf wurde verschoben (`_nextTimer`). Bei 300 und 4 000 (vor dem
   Wechsel) zeigt der Port die Abstände 2/12 wie der Lauf des Originals, bei 4 600 (danach) wieder 1/13. Port und Original verhalten
   sich bei gleicher Phase gleich.
   Der Port liegt damit in der Spanne des Originals (A066, Nutzer 12.12.2026); der Verdacht aus dem Review zu #462 ist widerlegt.

**Wischer, Toleranz `LineWriteLag` 0–30: begründet.** Je Woche 88 200 Pixel in gleicher Reihenfolge an gleicher Stelle; Verzug in W0:
21 (2×), 23 (3 170×), 24 (16×), 25 (84 390×), 26 (622×).
- Herkunft in `T.EXE`: Der Port zählt je Pixel die ganze Schleife vor dem Schreiben, das Original schreibt bei `23CD:3827`/`384E` am
  Anfang der Schleife; der Ausgang `386C`–`387A` kommt im Original erst nach der Linie. Die vier Hook-Adressen des Tests sind die
  Schreibbefehle aller vier Schleifen von `378B`.
- Der Verzug wächst nicht an. Die Toleranz lässt nur 4 Befehle über dem Größtwert, ein Zählfehler summiert sich dagegen: Schon
  1 Befehl mehr **je Linie** ist rot (Mutation d).
- Hashes der Zwischenbilder: Der Port erzeugt sie mit Interrupts von 189/192 statt 168/171 Befehlen (Effekt 1 läuft noch, A064;
  beides gemessen). Mit Länge **und** Phase des Originals zeigt der unveränderte Port in den Bildern 1, 3, 4, 8 und 9 nach `6F1F…` genau
  die Bilder des Originals. Zieht man zusätzlich 4 bzw. 16 Befehle Verzug ab, auch 2, 5, 6 und 7. Bild 10 und 11 trafen bei den geprüften
  Abzügen (4, 16, 25, 30, 35) nicht; vermutet wird derselbe Rest von wenigen Pixeln. Auch das Original zeigt hier 2–3 Varianten je Bild (32 Phasen).

**Bestätigt offen:** ±1 im Roboterkampf (A066), Zwischenbilder des Wischers mit anderem Hash (A066/A064).

## 3. Ausgeführte Prüfungen

**`tools/pruefen.sh`** (alle drei Läufe, Hintergrund, 2 Kerne, zeitweise neben Proben, `ENDE-MARKER rc=0`):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1901 | 0 | 9 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 673 | 0 | 802 |
| Pflichtlauf ohne Daten (muss scheitern) | 673 | 1228 | 9 |

Marker 1763 `[ORIGINAL]`, 74 `[APPROX]`; „Abdeckung aktuell“.

**Gegenbeispiele** (temporäre Worktrees des Heads, je nur diese Änderung):
- (a) `RetraceInstructions` + 300 → `Robot_battle_pictures_…` **rot**: „54 pictures of the original with another picture in the port“.
- (b) `Battle.cs:112` `? 2 :` → `? 3 :` → **rot**: „8004 battle waits differ in the counted work“.
- (c) `ModeXLines.cs` flache Linie `solid ? 8` → `9` → `Report_wipe_draws_every_pixel_…` **rot**: „88137 pixels differ“.
- (d) eigene: Grundkosten der schrägen Linie `solid ? 67` → `68` → **rot**: „80224 pixels differ“.

**Laufzeit CI:** Teile 1–4 in 19, 21, 19 und 19 min, `ohne-daten` 1 min (alle < 40). Der neue Kampftest kostet im gemeinsamen Lauf
nur 8 s, weil er den Lauf `roboterwochen` mit `Robot_phase_…` teilt; allein gestartet dauert er mehrere Minuten.

**Tests gelesen:** Erwartungswerte aus dem RefEmu, nicht aus dem Port. Abweichungen außerhalb der vier festen Fenster machen den Test rot;
die Spanne wird ohne die erlaubten ±2 geprüft, also strenger als der Maßstab.
**`main`:** #466 berührt ebenfalls `tools/pruefen.sh`; `git merge-tree` meldet keinen Konflikt. Der zusammengeführte Stand wurde nicht getestet.
**Nicht nachgerechnet:** Tabellen `vergleich.py ablaeufe` samt `360ebd5` und Probe P-2 der PR-Beschreibung (die Ausgabe des Ports ist
gleich `d14e84e`, dort bereits geprüft). **Neue `[APPROX]`:** keine; akzeptiert bleiben A064 und A066.
