# Review PR #487 – Fehler im Spiel melden mit F12 (#486), Nachprüfung

Head `7df76c089eedc8fabf069c5bc1689e623e0f9b19` (= PR-Head und Übergabe), Delta ab `c47ea316ac5207b336fd9323ee211489f870da03` ([Erstreview](2026-12-24-fehlerbericht.md)), Base `main` `677699b`
(im Head enthalten). Reviewer: Claude (Opus 5.6, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain`
leer). Originaldaten geprüft (`traders-referenz` `53e6721`). Unter Windows nichts ausgeführt.

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. F1–F5 sind behoben, kein P0–P2. Neu ist ein P3 (N1): In seltenen Meldungen geht Text für die Diagnose verloren. Spiel, Ton und Datenschutz sind davon nicht berührt.
Ohne F12 läuft das Spiel wie `main`, nach einer Meldung bitgleich weiter. Die Windows-Nachmessung 4 des Tons gilt für das Spiel ohne F12 weiter.

## 2. Befunde

**N1 (P3, Beleg, neu im Fixlauf) – `Privacy.Clean` verschluckt den Text zwischen zwei Pfaden, wenn der zweite im Benutzerordner liegt oder in Anführungszeichen mit `/` beginnt.** Probe (Programm
`D:\Spiele\Traders\`, Benutzerordner `C:\Users\Erika Muster`): `Could not find file 'D:\a\x.dat'. at A.B() in C:\Users\Erika Muster\src\X.cs:line 12` → `Could not find file '<Pfad>\X.cs:line 12`.
Dateiname und erste Aufrufe fehlen. Ebenso `'/a/b/x.dat' fehlt, siehe '/c/d/y.dat'` → `'<Pfad>/y.dat'`. Ursache: Ein Ordnername darf in
[`Privacy.cs:65`](https://github.com/kaaasi/traders-redone/blob/7df76c089eedc8fabf069c5bc1689e623e0f9b19/src/Traders.App/BugReport/Privacy.cs#L65) das Zeichen `\uE000` (steht für den Benutzerordner) und Hochkommas enthalten.
Mit `D:\b\src\X.cs` oder ` /_/src/X.cs` als zweitem Pfad bleibt alles erhalten; das Paket aus der CI (gebaut unter Linux) trifft es in Aufruflisten deshalb nicht, wohl aber einen eigenen Build
im Benutzerordner. Beheben: `\uE000` in `Part` ausschließen. Damit ist das erste Beispiel richtig, und `ReportFileTests` bleiben grün (ausprobiert). Das zweite Beispiel braucht vermutlich zusätzlich
eine Grenze am schließenden Hochkomma. Kein Grund, den Merge aufzuhalten.

**Befunde des Erstreviews, Gegenbeispiele erneut ausgeführt**

| Befund | Ergebnis auf dem neuen Head |
|---|---|
| F1 | **Behoben.** Am laufenden Programm (Xvfb): F12, Text, Strg+Enter, dann rund 20 s keine Taste → Fenster steht, erst „a“ schließt es. Der alte Head zeigte nach 9 s wieder das Spiel. |
| F2 | **Behoben.** Am laufenden Programm: Fokus weg, Esc gehalten, Fokus zurück → Fenster und Text bleiben, der Text steht im Bericht. Der alte Head schloss das Fenster. Probe: 10 s gehaltenes Esc schließt nicht, nach dem Loslassen neu gedrückt schon. |
| F3 | **Behoben.** `\\werkbank\x`, `\\WERKBANK.fritz.box\Spiele\x`, `\\werkbank.local\x`, `D:\Daten Erika Muster\x`, `D:\Privat\Steuer 2026\Traders\x` → je `<Pfad>\x`. In 25 weiteren Texten (Ausnahmen, Optionen, `file:///`, `ERIKA~1`) blieben nur `%5C%5CWERKBANK` und die Schreibweise `erika.muster` stehen; beides ist im Programm nicht zu erwarten. |
| F4 | **Behoben,** anders als vorgeschlagen, mit guter Begründung. Messung unten. |
| F5 | **Behoben.** Beide Mutationen sind jetzt rot (`The_time_of_the_thread_does_not_run_backwards`, `The_save_game_comes_up_to_the_week_report_only`). |

**F4, eigene Simulation** (eigenes Gerät, Wecker 5–15 ms, F12 irgendwo im Update, je 6 Startwerte; Abstand des Tons zum Spiel gegen den Lauf ohne Meldung, Mittel und Spanne der Sekundenmittel in ms):

| Abstand der Meldungen | gleichmäßig, alt | gleichmäßig, neu | Schübe, alt | Schübe, neu |
|---|---:|---:|---:|---:|
| 48 s (10 Meldungen) | 3,2 (−30 … 21) | 0,0 (−5 … 3) | 1,5 (−10 … 19) | 0,1 (−8 … 7) |
| 8 s (40) | 11,9 (−3 … 22) | −0,1 (−5 … 3) | 0,9 (−32 … 25) | −0,2 (−13 … 8) |
| 2,4 s (60) | 12,6 (−3 … 22) | −0,1 (−6 … 3) | 1,3 (−30 … 25) | −0,5 (−13 … 6) |
| 0,8 s (100) | 9,3 (−7 … 23) | −0,6 (−9 … 4) | −12,2 (−60 … 24) | −1,4 (−14 … 10) |

Neu in diesen Läufen: keine verspätete Anweisung, `Shift` unverändert, kein Leerlauf, kein Knacken (größter Sprung zwischen Samples wie ohne Meldung), jedes Sample genau einmal und in Reihenfolge. Erst bei
0,4 s Abstand am Schub-Gerät änderte sich `Shift` in 1 von 6 Läufen, bei 0,16 s in 2 von 6 mit 5 verspäteten Anweisungen. Das passt zur Grenze in `AUDIOTHREAD.md` §4.2 und ist kein Befund.

## 3. Ausgeführte Prüfungen

| Lauf (`tools/pruefen.sh --hintergrund --schnell`, `ENDE-MARKER rc=0`) | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2071 | 0 | 12 |

- **Ohne F12 wie `main`:** `AudioThreadProbeRuns` auf `main` und Head bytegleich (54 Zeilen, SHA-256 `ce4f7572…`). Dazu 15 min Spiel mit Zufallstasten durch `HostLoop` (Head: `BugReportControl`), bis Woche 4 bzw. 5, mit und
  ohne Rechenzeit: Prüfsummen über Datensegment, Bildnummern und Bild nach jedem Update und über alle OPL-Schreibungen (113 850 / 103 299) gleich.
- **Nach Meldungen bitgleich:** drei Läufe zu 8 min mit 136–172 zufälligen Meldungen (47–61 gespeichert, dann je rund 9 s ohne Taste): Datensegment, Bild und Bildnummern nach jedem Update gleich, alle OPL-Schreibungen gleich.
- **Kern unverändert:** kein Diff gegen `main` in `Traders.Core`, `Presentation`, `Vga`, `Audio`, `Assets`. **Keine Originaldaten:** nur Textdateien im PR, keine Binärdatei.
- **Mutationen:** 12 eigene, alle rot (F1: 1, F2: 2, F3: 2, F4: 5, F5: 2).
- **CI auf dem Head:** grün ([Lauf 51677146628](https://github.com/kaaasi/traders-redone/actions/runs/51677146628)): `linux`, alle fünf `tests (…)`, `bauen` für win-x64 und linux-x64.
- **Offen, wie erwartet:** Test unter Windows durch den Nutzer; ein Absturz des Programms erzeugt keinen Bericht.
- **Akzeptierte `[APPROX]`:** F12-Fenster und Anhalten, Blende 5 ms, neu 0,5 s Sperre nach dem Zurückwechseln. **Annahme:** Alle Tonwerte stammen aus Simulation; ob 0,5 s unter Windows reichen, ist nicht belegt.
