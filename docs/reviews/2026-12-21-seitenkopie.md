# Review PR #456 – `seitenkopie` (Fixlauf #454 P3-1, P3-2: Fenster der angezeigten Seite, Farbregister mit Zeit)

- **Head:** `75c29f2b80836142a5e2b0e5968baea69475a60f` · **Base:** `c75b583` · Erstreview, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`6015890`).
  Maßstab: Nutzer 11.–15.12.2026 (RefEmu 3 000 000 Befehle/s, ±2 Bilder, nicht schneller; Ziel: keine Verschlechterung gegen `360ebd5`).

## 1. Merge-Empfehlung: **ja** für genau diesen Head

- `tools/pruefen.sh` (alle drei Läufe) grün, Zahlen gleich der PR-Beschreibung; CI auf dem Head grün, längster Teil 18,5 min (< 40).
- P3-1 aus #448 behoben und belegt: Fenster j Bilder + ein Rücklauf; alle 5 verglichenen Kopien im selben Bild der Arbeit wie
  der RefEmu, Aufdeckungen absolut genau (meiste Bilder 0 vom Warteende, alle ±1). Beide Gegenbeispiele erneut ausgeführt (§3).
- `vergleich.py ablaeufe` für `360ebd5`, `c75b583` und Head selbst nachgerechnet: alle Zahlen der §7.13-Tabellen gleich.
  Spielablauf, Zufall `DS:10D2`, DGROUP je Woche und Tonfolge unverändert (mit/ohne Rechenzeit, gegen `main`).
- Roboterphase −9: 9 zusätzlich gezeigte RefEmu-Bilder, je ±1 (P3-1); Begründung in §7.13 ungenau. Nur P3, nicht blockierend.

## 2. Befunde

**P3-1 – §7.13-Nachtrag: Ursache „Roboterphase 9 Abstände schlechter“ ungenau beschrieben.**
[`DOSBOX-VERGLEICH.md:823`](https://github.com/kaaasi/traders-redone/blob/75c29f2b80836142a5e2b0e5968baea69475a60f/docs/analyse/DOSBOX-VERGLEICH.md#L823)
- `roboter` W1: RefEmu `19475 →30→ 19505 →6→ 19511`, Head `16312 →31→ 16343 →5→ 16348`, `360ebd5` `16312 →36→ 16348`. Gepaart
  4 915 → **4 924**: die 9 Paare (30/31·6/5, 38/39·5/4 …) sind Kopie-Bilder, die `360ebd5` nicht zeigte; Summe je Paar gleich.
- Die Kopie liegt nicht „am Ende des Ladens“, sondern im Aufbau des Kampffelds (`w1c18` Warten 474, 33/33 Bilder, Arbeit
  1 397 592 / 1 391 853, keine Ladepause). `ComputingTimeProbe` (`RETRACE_PROBE_SCENARIO=roboter`, Ruf 18): alle 7 532 Warten von
  `w1c18` außer Warten 0 (Laden 117/1) gleich viele Bilder → im Lauf der Probe kein zusätzlicher Rücklauf.
- Verdacht (Ursache des +1): Der RefEmu zeigt jede Blendstufe erst mit halb geschriebener Palette (192-Zeilen-Bilder 19444, 19449 …
  19474) und 1 Bild später vollständig – `2295:00C5` braucht 6 671 Befehle, der Rücklauf 4 296. Der Port zeigt in Arbeiten von
  1 Bild (`_shownWrites.Clear()`) die volle Palette schon im Bild des Rücklaufs (1 früh). Dass die Blendbilder trotzdem im gleichen
  Abstand zum Kampfbild davor liegen (Versatz 3 163 konstant bis 19475), passt zu einem zusätzlichen Rücklauf des Ports davor
  im HostGame-Lauf (Interruptphase A066), den die frühe Palette ausgleicht; die richtig liegende Kopie fällt dann +1 auf.
- Behebbar? Teilweise: DAC-Zugriffe auch in Arbeiten von 1 Bild mit Zeit zeigen (Bild des Rücklaufs: VRAM live, DAC bis
  `RetraceInstructions`) – Aufwand mittel (eigener DAC-Puffer, alle Blenden neu messen); er brächte die Zwischenbilder aller
  Blenden, deckte aber den +1 davor auf (A066, nicht mit vertretbarem Aufwand). Drift sicher ≤ 2: die Paare sind Pausen (±1,
  Summe 0); die drei Bewegungen mit Drift 2 sind dieselben wie in `360ebd5` (293→294, 60, 60 Abstände). Vorschlag: §7.13
  richtigstellen (Aufbau Kampffeld, Bilder neu gezeigt); Issue „DAC in Arbeiten von 1 Bild“ (Entscheidung Leitstelle).

**P3-2 – Wischer der Wochenbilanz: erstes RefEmu-Bild fehlt im Port (offen, wie `c75b583`).** Gemessen `h2-h6-partie`:
- `w0c3` RefEmu `2232 (18 Zeilen) →1→ 2233 (101) → … 2244 (446A96497F98)`; Head `925 (93) →1→ 926 (145) … 936 (446A96497F98)`;
  `w1c3` ebenso (RefEmu 4 → 82 Zeilen, Port 73). Vom gleichen Bild `446A…` an identisch, also nicht langsamer, nur das erste
  Bild fehlt (Port beginnt 11 statt 12 Bilder davor; erstes Port-Bild liegt zwischen RefEmu 1 und 2). `c75b583` zeigt dieselbe
  Folge (`924 (93) …`), `360ebd5` keine Zwischenbilder (3er-Schritte). Ursache (7 900 statt 97 Befehle) nicht untersucht. Keine
  Verschlechterung, ±1 im Maß; Kandidat für ein eigenes Issue.

**Geprüft ohne Befund (Besonders prüfen):**
1. Bildzuordnung: RefEmu-Bild `N+1` zeigt Zugriffe bis Ende des Rücklaufs in Bild `N`; Port `V+j` ↔ RefEmu `Warteende+1+j`.
   Ernte W0: Kopie 288 282 Befehle → `FrameNumber` 5543 = Warteende 5536 + 7, Bild 5544; Port `⌈(288 371−4 296)/42 857⌉ = 7` →
   3849 = 3842 + 7. Letztes Bild ganz (`[APPROX]`) passt: RefEmu-Bild des nächsten Warteendes zeigt die geblätterte Seite.
2. Farbregister: `VgaDac.Write`/`Load` melden nach dem Schreiben, Wert aus `_liveDac`; Offsets `−1−i` kollidieren nicht mit
   VRAM; `2295:00C5` 10 + 256·26 + 5 = 6 671 wie vorher. Die fünf Szenen: `Load(before)` nach `Blend` am selben Zeitpunkt →
   im Fenster netto `before`; Zugriffe nach dem Warten (`> end`) verworfen. Andere `Registers`-Schreiber: nur `DemoPicture`, Host.
3. `[APPROX]` `Retrace` (Z. 313) begründet, gemessen, Zustand wie `360ebd5`. Endbilder: 65/73, 72/77, 73/75, 66/83, 124/134
   gleiche Bilder, Drift ≤ 1, absolut 0 – wie #448.

## 3. Ausgeführte Prüfungen

**`tools/pruefen.sh`** (alle drei Läufe, Hintergrund, 1 h 54 min auf 2 Kernen, `ENDE-MARKER rc=0`, „Ergebnis: grün“):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1857 | 0 | 9 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 633 | 0 | 798 |
| Pflichtlauf ohne Daten (muss scheitern) | 633 | 1224 | 9 |

Marker 1760 `[ORIGINAL]`, 71 `[APPROX]`. **CI** Head: Teile 1–4, ohne Daten, `linux` `success` (Teile 11,5–18,5 min).

**Gegenbeispiele** (temporärer Worktree): P3-1 `+ 1` in `ShowDrawnSoFar` → `Page_copies_…` **rot** (Stationen 5/6, Ernte 6/7
und 7/8, Fat Mike 3/4, Endbild 4/5) und `End_screens_reveal_…` **rot** (alle 5 Aufdeckungen −1). P3-2 `ShowDrawnSoFar()` im
Rücklauf entfernt → Modelltest `Writes_to_the_page_shown_…` **rot**, Aufdeckungen und Kopien grün. Bewertung: ausreichend – mit
dem richtigen Fenster zeigt das Bild des Rücklaufs nur 4 296 Befehle, keine Zelle und keine Kopie liegt darin; was dort zählt
(DAC des Wischers), prüft der Modelltest, die Wirkung zeigt `vergleich.py` (Wochenbilanz). Anmerkung: `Page_copies` vergleicht
genau 5 (Assert ≥ 5); der Ausschluss Fat Mike/Endbild hängt am Port-Bild (`i < 0`, unter der Mutation werden beide verglichen).

**`vergleich.py ablaeufe`** (`DosboxProbeRuns` `h2-h6-partie`, `roboter` 2500 s mit Tasten aus §7, je Stand; RefEmu-CSV byteweise
gleich): alle Zellen der §7.13-Tabellen für `360ebd5`, `c75b583`, Head nachgerechnet und gleich. `--details`: Roboterphase s. P3-1.

**P-2** (temporärer Patch der Probe, nicht eingecheckt: `--ohne-rechenzeit` per Umgebung, je Wochenwechsel `DS:10D2` und SHA-256
des DGROUP): Head, Head ohne Rechenzeit, `main` `c75b583`. `h2-h6-partie` W0–2 gleich (W2 `rng E850D3A7`), Ton 1 244 = 1 244.
`roboter` W0–11 gleich in allen drei (W11 `rng 20DE886A`); Ton Head 14 317 = `main`, ohne Rechenzeit 14 412 (läuft weiter,
gemeinsamer Teil gleich); Statusfolge gemeinsamer Teil gleich. Port-Ereignisse und OPL Head = `c75b583` = `360ebd5` byteweise.

**Akzeptierte `[APPROX]`:** neu `ComputingTime.Retrace` (letztes Bild ganz); A064, A066. **Annahmen:** Zerlegung des +1 in P3-1 nicht einzeln belegt.
