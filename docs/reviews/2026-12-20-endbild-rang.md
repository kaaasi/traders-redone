# Review PR #448 – `endbild-rang` (Zeichnen auf die angezeigte Seite während der Rechenzeit, #445; `/tmp` in Tests, #446)

- **Head:** `114790cfe2c92d42196d11b2b81e4bc3eff75865` · **Base:** `9db919f` (+ `main` `360ebd5` per Merge-Commit) · Erstreview, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`6015890`).
  Maßstab: Nutzer 11.–15.12.2026 (RefEmu 3 000 000 Befehle/s, ±2 Bilder; Verschlechterung gegen `main` = Befund).

## 1. Merge-Empfehlung: **ja** für genau diesen Head

- `tools/pruefen.sh` (alle drei Läufe) grün („Ergebnis: grün“), Zahlen gleich der PR-Beschreibung; CI `Build` auf dem Head grün, längster Teil 20 min (< 40).
- #445 belegt: Rangzeilen Zelle für Zelle wie RefEmu (eigener Lauf: 5 Aufdeckungen, Bilder 37/37 … 38/37, Drift ≤ 1, 79–97 % der
  Bilder gleich). Wochenbilanz-Wischer und Katastrophen-Spalten mitbehoben (Zahlen von §7.13 nachgerechnet, gleich).
- Spielablauf, Zufall `DS:10D2`, DGROUP und Tonfolge mit/ohne Rechenzeit und gegen `main` gleich (P-2). Beobachter ohne Wirkung auf
  den Zustand; #446 erledigt.
- Befunde nur P3. P3-1 ist eine echte Verschlechterung gegen `main`, aber im Maß (1 Bild, Drift unverändert); §7.13 sollte sie
  vor dem Merge nennen statt „ohne Änderung weggelassen“. Blockiert nicht.

## 2. Befunde

**P3-1 – Ganzseitenkopien auf die angezeigte Seite erscheinen jetzt 1 Bild zu früh (Ernte, Stationen, Einkauf, Menü); §7.13 nennt es nicht.**
[`ComputingTime.cs:112`](https://github.com/kaaasi/traders-redone/blob/114790cfe2c92d42196d11b2b81e4bc3eff75865/src/Traders.App/Timing/ComputingTime.cs#L112),
[`DOSBOX-VERGLEICH.md:750`](https://github.com/kaaasi/traders-redone/blob/114790cfe2c92d42196d11b2b81e4bc3eff75865/docs/analyse/DOSBOX-VERGLEICH.md#L750)
- Beleg: `DosboxProbeRuns` `h2-h6-partie` und `roboter` (2500 s, Tasten wie §7) auf `main` `360ebd5` und Head, `vergleich.py ablaeufe
  … --folgen 3`; RefEmu-CSV beider Stände byteweise gleich. `main` → Head: **Ernte** gleiche Abstände `roboter` 1 504 → **1 484**
  (Pausen ≠ 13 → 33), `h2-h6` 145 → 141 (2 → 6); **Stationen** `roboter` 1 832 → 1 830; **Einkauf** `h2-h6` Port 42 → 43 Wechsel,
  davon 42 gepaart (ein Bild, das der RefEmu nie zeigt). Drift überall unverändert ≤ 1 (Roboterphase 2, A066).
- Beispiel `h2-h6` Woche 0 Ernte (`w0c16`): RefEmu `F12CA60B44ED` nach 11 Bildern, dann +1; `main` 11/+1 (exakt), Head **10/+2**.
  Einkauf `w0c29`: Head zeigt `467649AD13AA` (Zeilen 0–197) 1 Bild vor `3551C2C4C148`; RefEmu und `main` springen direkt.
- Ursache (Diagnoseprobe, temporär): in allen Fällen eine Seitenkopie `CommandList.CopyGamePage` → `ModeXDriver.LatchCopy` (16 000
  Zugriffe, alle mit derselben Befehlszahl) auf die angezeigte Seite, aus `FieldScene.ApplyOutput` (Ernte, Einkauf),
  `StationScene.Apply`, `MenuScene.MainScreen`, `ReportScene.Apply`; z. B. Ernte Bild 3842: Kopie bei 288 371 von 8 Bildern Arbeit.
  Der RefEmu zeigt diese Bilder erst am Rücklauf – die Kopie liegt im Original später in der Arbeit (oder auf der verdeckten Seite);
  die Reihenfolge der gezählten Befehle im Port bildet das nicht ab. Verbessert dagegen: Handel 8 293 → 8 327, Roboterphase
  +9 gleiche, Fat Mike +10, Wochenbilanz/Katastrophen wie §7.13.
- Vorschlag: §7.13 um die Zeilen gegen `main` ergänzen (Ernte, Stationen, Einkauf); Issue für die Lage von `CopyGamePage` in der Arbeit
  (oder Zugriffe einer Seitenkopie erst am Ende ihrer Zeile zählen), Fundstelle `0A96:0C3F` gegen den RefEmu.

**P3-2 – Der Differenztest prüft die Lage der Aufdeckung zum RefEmu nicht absolut; die im Test genannte Gegenprobe bleibt grün.**
[`ComputingTimeDifferentialTests.cs:678`](https://github.com/kaaasi/traders-redone/blob/114790cfe2c92d42196d11b2b81e4bc3eff75865/tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs#L678)
- `anchor` ist der häufigste Versatz Port − RefEmu je Aufdeckung; ein gleichmäßiger Versatz aller Bilder wird so aufgefangen.
- Beleg (Mutation in temporärer Kopie): `ShowDrawnSoFar()` im Rücklauf selbst entfernt (die Gegenprobe aus dem Doc-Kommentar,
  „alles 1 Bild zu spät“) → `End_screens_reveal_…` **grün** (64/73, 72/77, 72/75, 66/83, 123/134 gleiche Bilder; ungestört
  65/73 … 124/134). Rot wird nur der Modelltest `Writes_to_the_page_shown_…`. Die Aussage „24 von 37 gleich“ im Kommentar
  (Zeile 635) beschreibt also keinen roten Test.
- Andere Mutationen werden rot: Interrupts in `TimeShownWrites` weglassen (49–60 von 73–83 Bildern, Anteil < 75 %),
  `until` ohne `RetraceInstructions` (gemeinsame Bilder < 70 %).
- Vorschlag: Versatz zusätzlich gegen das letzte Bild vor der Aufdeckung (Eintritt `069A`) auf ±2 begrenzen, Kommentar richtigstellen.

**Geprüft ohne Befund (Besonders prüfen):**
1. Zeitachse: Zugriffe mit Befehlszahl nach dem Zugriff, Interrupts der Arbeit davor addiert (`WorkBefore < done`), `exitDelay` vor
   `AdvanceTimer` gesichert. Bild j nach dem Rücklauf zeigt Zugriffe bis `(j+1)·Bild + Rücklauf` = Ende des nächsten Rücklaufs
   (RefEmu `FrameNumber`); Bild des Rücklaufs selbst über `ShowDrawnSoFar` in `Retrace`. Zugriffe nach einem Warten im Rücklauf
   (`> end`) verworfen – sie stehen beim nächsten Rücklauf in der eingefrorenen Kopie. Toleranzen (±2, 75 %, 70 %) mit Messwerten
   und A066/A073 begründet; Messwerte nachgerechnet (79,5–97 %, 72–94 %).
2. `vergleich.py ablaeufe` zum Head: Wochenbilanz 79/78 bzw. 447/447, Katastrophen 576/569, Endbilder 1740/1724, Drift ≤ 1 – gleich §7.13.
   Keine Drift größer; Verschlechterungen nur P3-1.
3. `ModeXMemory.Written`: einziger Setzer `ComputingTime.Retrace`, `finally` setzt `null`; alle Ebenen-Schreibwege laufen über
   `Write`/`WriteLatches` (Suche `Planes[` in `src`: nur `DemoPicture`, RefEmu). Beobachter liest nur; außerhalb eines Rücklaufs ein
   Null-Vergleich je Zugriff. Architektur (`Vga` ← `App`) unverletzt.
4. #446: `grep -rn '/tmp' tests --include=*.cs` leer; `RobotShopCallProbe` schreibt nur mit `PROBE_CALLS_OUT`.
5. CI-Teile 13–20 min, `ohne-daten` 1 min, `linux` grün.

## 3. Ausgeführte Prüfungen

**`tools/pruefen.sh`** (alle drei Läufe, Hintergrund, rund 2,3 h, parallel zu den Proben, auf 2 Kernen, `ENDE-MARKER rc=0`):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1843 | 0 | 8 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 620 | 0 | 796 |
| Pflichtlauf ohne Daten (muss scheitern) | 620 | 1223 | 8 |

Gleich der PR-Beschreibung. Marker: 1760 `[ORIGINAL]`, 68 `[APPROX]`. **CI** auf dem Head: Teile 1–4 und ohne Daten `success`, `linux` `success`.

**P-2 Spielablauf** (temporäre Probe, nicht eingecheckt): `DosboxProbe.Port` mit Gates aus dem RefEmu, Head mit Rechenzeit, Head mit
`--ohne-rechenzeit`, `main` mit Rechenzeit; je Wochenwechsel `DS:10D2` und SHA-256 des DGROUP, Tonbefehle ohne Tick, Statusfolge.
`h2-h6-partie`: W0–2 gleich (W2 `rng E850D3A7`), Ton 1 244/1 244/1 244 ohne Abweichung. `roboter`: W0–11 gleich (W11 `rng 20DE886A`),
Ton Head 14 317 = `main` 14 317, ohne Rechenzeit 14 412 (kommt weiter), gemeinsamer Teil ohne Abweichung.

**Akzeptierte `[APPROX]`:** A064 (Ladepausen), A066 (Interruptphase, Zellen an Bildgrenzen); keine neuen. Mutationen: P3-2.
**Annahmen:** CI-Laufzeit aus einem Lauf. Ursache in P3-1 (Lage der Kopie im Original) nicht im Disassembly belegt.
