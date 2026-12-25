# Review PR #487 – Fehler im Spiel melden mit F12 (#486), Erstreview

Head `c47ea316ac5207b336fd9323ee211489f870da03` (= PR-Head und Übergabe), Base = Merge-Base mit `main` `c148a3029b1ba79b10d8d3b2605b333681a5445d`. Reviewer: Claude
(Opus 5.6, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain` leer).
Originaldaten geprüft (`traders-referenz` `9075d57`). Unter Windows nichts ausgeführt.

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Kein P0–P2, fünf P3. Ohne F12 läuft das Spiel wie `main`, nach einer Meldung laufen Kern, Zufall, Bild und OPL-Schreibungen bitgleich weiter.
Für „v0.9 ohne bekannte Fehler“ sollten F1–F3 vor der Freigabe behoben werden: Der Nutzer kann sie beim Melden bemerken, und die Änderungen sind klein.

**Gilt die Windows-Nachmessung 4 des Tons weiter? Ja, für das Spiel ohne F12.** `AudioThreadProbeRuns` auf `main` und Head: Ausgabedatei mit 54 Zeilen bytegleich
(SHA-256 `ce4f7572…`). Im Audiothread kommt ohne Meldung nur eine Kopie der Samples in einen Ringspeicher hinzu. Nach einer Meldung gilt sie kurz nicht, siehe F4.

## 2. Befunde

**F1 (P3, Beleg) – Das Spiel läuft 6 s nach dem Speichern von allein weiter, obwohl das Fenster auf eine Taste wartet.** Angezeigt wird „Weiter mit einer beliebigen Taste. Das Spiel
läuft dann … weiter“, aber `_shown >= SavedTime` schließt ohne Taste, auch ohne Fokus
([`ReportWindow.cs:64`](https://github.com/kaaasi/traders-redone/blob/c47ea316ac5207b336fd9323ee211489f870da03/src/Traders.App/BugReport/ReportWindow.cs#L64), Text Zeile 132).
Am laufenden Programm (Xvfb): F12, Text, Strg+Enter, 8 s keine Taste → Spiel läuft. Wer den Pfad liest oder den Ordner öffnet, verliert Zeit in Kampf oder Handel. `LIESMICH.txt` nennt
es nicht. Beheben: Zeitablauf streichen oder im Fenster nennen.

**F2 (P3, Beleg) – Eine beim Zurückwechseln gehaltene Taste zählt im Meldefenster als Druck; Esc verwirft dann den Text.** Ohne Fokus gibt `BugReportControl` eine leere Tastenliste weiter
([Zeile 36](https://github.com/kaaasi/traders-redone/blob/c47ea316ac5207b336fd9323ee211489f870da03/src/Traders.App/BugReport/BugReportControl.cs#L36)). Für F12 gibt es die Sperre `_wasActive`, für die
Fenstertasten nicht. Am laufenden Programm: F12, „hallo“, Fokus weg, Esc drücken und halten, Fokus zurück → Fenster zu, Text weg, das Spiel läuft. Kleinste Probe, rot (`Close` statt `None`):
`var w = new ReportWindow(new uint[64000], "x", () => "", [Keys.F12]); w.Type('a'); w.Update([], t); Assert.Equal(ReportAction.None, w.Update([Keys.Escape], t));`
Selten, aber der Text ist nicht wiederherstellbar. Beheben: beim ersten Update mit Fokus die gehaltenen Tasten nur merken.

**F3 (P3, Beleg) – Rechnername mit Domäne und fremde Pfade bleiben im Bericht.** `LIESMICH.txt:85` verspricht „keinen Benutzer- oder Rechnernamen“. `Privacy.Clean` mit Benutzer
`Erika Muster`, Rechner `WERKBANK`: `\\werkbank\x` → `\\<Name>\x` (richtig), aber `\\WERKBANK.fritz.box\Spiele\x`, `\\werkbank.local\x` und `D:\Daten Erika Muster\x` bleiben unverändert, denn der
Ausdruck verlangt einen Trenner davor und lässt dahinter keinen Punkt zu
([`Privacy.cs:23`](https://github.com/kaaasi/traders-redone/blob/c47ea316ac5207b336fd9323ee211489f870da03/src/Traders.App/BugReport/Privacy.cs#L23)). Auch sonstige Pfade bleiben
(`D:\Privat\Steuer 2026\Traders\x`; ein Test legt das für `E:\Spiele\…` fest). Der Prüfauftrag nennt „keine Pfade“, das Issue nicht. Die Berichte sind nicht öffentlich, deshalb P3.
Beheben: Rechnername auch vor einem Punkt ersetzen; ob Pfade ganz entfallen, entscheidet die Leitstelle.

**F4 (P3, Beleg) – Nach einer Meldung kommt der Ton bis etwa 40 s lang um 1–12 ms später, bei mehreren Meldungen bis 25 ms.** Die 220 ausgeblendeten Samples spielt das Gerät in der angehaltenen Zeit;
`ToneClock.Device` hält sie für einen Schub, `Burst` und `Lead` steigen. Eigene Probe (simuliertes Gerät, Meldungen von 0,5–2 s): Abstand 60 s → höchstens +9,5 ms, 10 s → +12,4 ms, 3 s → +24,6 ms;
danach fällt der Vorlauf zurück. `Shift` bleibt dabei 0. Bei 637 Meldungen in 25 min, viele direkt hintereinander, versetzte sich die Tonuhr aber 26-mal um je 2 Ticks; der Satz „ändern sich weder
`Shift` noch die Abstände“ (`AUDIOTHREAD.md` §4.2) gilt so nicht allgemein. Ursache bestätigt: Zieht man die Blende in `Device(now, Rendered - queued - …)` ab, bleiben bei 60 s +0,0 und bei 10 s +1,7 ms.
Kein Einfluss auf Spiel, Ticks oder Notenfolge.

**F5 (P3, Beleg) – Zwei Testlücken.** Diese Mutationen bleiben grün (Filter `BugReport|AudioThreadHold`, 44 Tests): `Math.Max(_last, Seconds(before))` → `Seconds(before)` (`AudioThread.cs:234`);
`WeekStep is <= WeekSteps.ReportCall` → `<= 4` (`GameSnapshot.cs:99`), also eine `SAVEGAME.DAT` mitten in den Katastrophen. Der Code ist richtig.

**Prüfpunkte**
1. **Ohne F12 unverändert.** Kern und `Traders.Presentation` ohne Diff. Ein Kern (`taskset -c 0`), je 5 Läufe im Wechsel, Median: Start bis Bild 1 0,75 s (`main`) / 0,74 s (Head); 1400 Bilder 19,21 / 19,29 s Rechenzeit,
   302 / 310 MB. Ringspeicher je Update 1,5 µs, mit Bild 4,2 µs, 0 Bytes. Einzige gewollte Abweichung: F12 zählt nicht mehr als „beliebige Taste“.
2. **Anhalten und Fortsetzen: bitgleich.** Eigene Probe, zwei Hosts nebeneinander, Meldungen an zufälligen Stellen, 0–60 Updates oder 200 s lang, mit Tasten im Fenster. Drei Läufe zu 25 min (145–150 Meldungen) und drei bis nach dem
   Endbild (187–197, davon 40–43 im Endbild), mit und ohne Rechenzeit; 16 Meldungen lagen in laufender Rechenzeit. Nach jedem Update gleich: Datensegment samt `DS:10D2`, `LastFrame`, `VideoFrame`; Bild in jedem
   vierten. Alle OPL-Schreibungen gleich (59 819–176 343 je Lauf, 0 Abweichungen). Fenster bei offener Meldung geschlossen: Ende mit rc 0, kein halber Bericht; der Text geht dabei ohne Rückfrage verloren.
3. **Tasten.** Tests und Mutationen decken F12, Sperre nach dem Schließen, gehaltene Tasten und AltGr ab. Fokusverlust: F2. Windows-Tastatur nicht geprüft.
4. **Threads.** Echter Audiothread mit SDL2 (Treiber `dummy`), 20 s mit 878 Meldungen, bis 0 ms kurz: kein Fehler, kein Leerlauf, Ticks lückenlos, Ende bei angehaltenem Ton in 14 ms. Tonaufnahme des Programms
   (Treiber `disk`): je Meldung eine Stille mit Aus- und Einblendung. `Replace` hält SDLs Gerätesperre, die derselbe Thread erneut nehmen darf.
5. **Bericht.** Volle Platte (tmpfs 300 KB): Rest entfernt, Fehler gemeldet, Ausweichordner genutzt. 20 000 Zeichen mit Emoji, Steuerzeichen und Backticks: 1 ms je Bild. Ordnernamen nur aus Ziffern, Buchstaben, `-` und `_`.
6. **Daten.** Der PR bringt nur Textdateien; CI-Artefakte sind Testlisten, Viewer und Paket. Die Schrift steht als Tabelle im Code, laut Kommentar selbst gezeichnet; keine Hinweise auf eine Übernahme gefunden.
7. **Datensegment.** Fortsetzung zusätzlich ab den Aufrufen 5, 8, 20, 26 und 29 gleich. Ab Aufruf 11 (Stationen) nicht (36 Bytes, `DS:10D2` zuerst): Er zieht schon im ersten Bild Zufall und beginnt beim Laden neu. So steht es
   in der Anleitung; „setzt gleich fort“ gilt also bis zur Wochenbilanz, später nur, wenn der Aufruf noch nichts geändert hat.
8. **Fenster.** Mit Farbbalken im Programm bei 1×, 1× 4:3 und 3× 4:3, dazu 3× als Testbild angesehen: alles lesbar, Umlaute klar, nichts abgeschnitten.
9. **Paket.** CI-Job `bauen (win-x64)` mit `paket-pruefen.sh` grün; lokal nachgestellt (Attrappe statt `Traders.exe`): grün, mit `fehlerberichte/` rot. `LIESMICH.txt` stimmt bis auf F1 und F3. ZIP selbst nicht geladen (Netzsperre).

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe, rc=0):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2025 | 0 | 12 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 760 | 0 | 826 |
| Pflichtlauf ohne Daten (muss scheitern) | 760 | 1265 | 12 |

- **CI auf dem Head:** startete nach „Ready for review“ (Lauf 51637968333); alle Teile und `linux` grün, „jeder Test genau einmal“, längster Teil 20 min.
- **Mutationen:** 13 eigene, 11 rot, 2 grün (F5). Rot u. a.: Haltezeit falsch abgezogen, Ringspeicher um ein Sample versetzt, Zeit vor dem Anhalten verloren, Tastensperre, AltGr, Codezaun, Rechnername, Aufräumen.
- **Erwartet offen, bestätigt:** Test unter Windows durch den Nutzer (WASAPI, Tastatur, Zwischenablage).
- **Akzeptierte `[APPROX]`:** F12-Fenster und Anhalten (bewusste Erweiterung, Nutzer 24.12.2026), Blende 5 ms.
- **Annahme:** Alle Zeit- und Tonwerte stammen aus Simulation oder Linux; unter Windows können F2 und F4 anders ausfallen.
