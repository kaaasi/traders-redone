# Review PR #476 – Umbau Audiothread (#475), Erstreview

Head `5398ca52126a4d292ca5c9827db1d39df27665d8` (= PR-Head und letzte Übergabe), Base `de78ddc7170b19c61d22c22927752606e49c1633`. Reviewer: Claude
(Opus 5.6, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain` leer).
Originaldaten geprüft (`traders-referenz` `410ea42`). Unter Windows nichts ausgeführt.

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Kein P0–P2. Musik, Noten und Effekte entstehen im Audiothread, der Spielthread schickt nur Anweisungen und Zeitmarken; Kern,
Zufall und Bildzeitachse hängen nicht am Thread. #473 F1 ist in der Simulation behoben.
**Nicht belegt ist das Ziel „Toneinsatz nicht später als DOSBox“:** Das entscheidet erst Windows-Nachmessung 4 (in #465 bis 23.12., 03:22 MEZ, kein Ergebnis).
Vor der Freigabe von v0.9 muss sie vorliegen, siehe F2.

**Gilt eine Nachmessung auf `8c4913b` weiter? Ja.** `AudioThreadProbeRuns` auf `8c4913b` und Head: alle 52 Zeilen `thread;…` zeichengleich, mit Wecker bis 15 ms und
bis 2 ms zu spät. Das `src/`-Delta enthält nur entfernten Altcode, umgezogene Konstanten und Schnittstelle sowie Kommentare.

## 2. Befunde

**F1 (P3, Beleg) – Die zentrale Abstandsregel ist nach den ersten 10 s Spiel ungetestet.** Ohne `_lateTick = tick;`
([`AudioThread.cs:301`](https://github.com/kaaasi/traders-redone/blob/5398ca52126a4d292ca5c9827db1d39df27665d8/src/Traders.App/Audio/AudioThread.cs#L301))
bleiben alle 141 betroffenen Tests grün. Die Probe zeigt dann 3829 statt 1010 verschobene Effektpaare, also genau den Stand der verworfenen ersten Regel (§8.4). Grund:
`Instructions_behind_a_late_one_keep_their_distance` läuft nach 2 s Spiel, `Patience` (728 Ticks) greift erst nach 10 s. Der Code ist richtig. Beheben: dort 12 statt 2 s
Vorlauf (`Updates(60, 0, 0, 5, 12, 0)`); ausprobiert: Head grün, Mutation rot.

**F2 (P3, Rechnung) – Das Risiko bei Fat Mike fehlt.** §8.1 und PR rechnen +0 bis +11 ms nur auf das Laden (spätester Lauf −25 → −14 ms). Dieselbe Rechnung ergibt für Fat Mike
+170 → **+181 ms, über dem Ziel +175 ms**. Mit gutem Wecker (bis 2 ms) bleibt es bei +170 und −25 ms. Bitte in §8.1/§9 ergänzen.
*Reserve, falls Nachmessung 4 das Ziel verfehlt:* Der Vorlauf zählt den Schub doppelt (`fill + burst`, `fill` enthält ihn schon;
[Zeile 225](https://github.com/kaaasi/traders-redone/blob/5398ca52126a4d292ca5c9827db1d39df27665d8/src/Traders.App/Audio/AudioThread.cs#L225)). Prototyp (nicht gepusht):
bis zur Stelle `Course + (now + Covered) · rate + burst + Chunk` auffüllen statt auf festen Stand, Vorlauf entsprechend. Ruhiges Spiel, Schub-Gerät, Median: 120 Hz 70 → 56 (59 → 51) ms,
60 Hz 79 → 64 (68 → 55) ms, 0 Unterläufe in 52 Mustern. Preis: einzelne verspätete Anweisungen auch im ruhigen Spiel (1–5 von 2664), 1125 statt 1010 verschobene Paare; vier Tests
rot, drei davon für Geräte, die 1–16 % zu schnell laufen. Nur ein Ansatz, nicht fertig.

**F3 (P3, Beleg) – „Leerlauf“ im Ton-Log ist nicht immer eine Lücke.** `_starved` zählt jede *leere* Warteschlange
([Zeile 215](https://github.com/kaaasi/traders-redone/blob/5398ca52126a4d292ca5c9827db1d39df27665d8/src/Traders.App/Audio/AudioThread.cs#L215)). Eine Stunde ruhiges Spiel, Schub-Gerät, Wecker
bis 15 ms, 6 Startwerte: 4/3/2/1/0/2 „Leerläufe“, aber **0** Unterläufe des Geräts. Wichtig für Nachmessung 4 (Ziel „0“): Ein einzelner Eintrag mit Wartezeit ≤ „gedeckt“ kann ein
Fehlalarm sein; dann in der Aufnahme nachsehen. In §8.5 und im Kurzaufruf vermerken.

**Prüfpunkte**
1. **Threadsicherheit: in Ordnung.** Gemeinsam sind nur die `ConcurrentQueue`, `State` (unveränderlich, `Volatile`) und nie geänderte Daten (Musikdateien, Treiberabbild; `EffectMachine` kopiert ihr
   Abbild). `HandOver` nimmt dem Spielthread den Spieler. Das Gerät schließt erst nach `Join`. Fehler, fehlendes Gerät und hängendes Gerät ohne Verklemmung. *Verdacht, nicht geprüft:*
   Hängt der Thread über 1 s in SDL, bleibt unser Gerät offen, aber MonoGame beendet danach SDL.
2. **Kern bitgleich, unabhängig vom Zeitverhalten.** Eigene Probe: echter Thread, dessen Gerät zufällig bis 5 bzw. 200 ms blockiert (bis zu 10 Leerläufe, Anweisungen tausende Ticks verspätet, weil die Spielzeit schneller als Echtzeit lief),
   gegen „kein Gerät“; 240 s Spielzeit, Updates bis 0,3 s, mit und ohne Rechenzeit: Datensegment samt `DS:10D2`, `LastFrame`, `VideoFrame`, Interruptlänge, Musikzustand in jedem Update gleich.
   Gegen die Base: `HostSoundSplitTests` (vier Partien) grün. Eine Stunde Spiel (bis Woche 14, Rechenzeit): Ticks laufen der Spieluhr nicht davon, 0 verspätete Anweisungen, `Shift` 0.
3. **`MusicSchedule`:** Wechsel, Stopp und Neustart mit fünf weiteren Startwerten (je 1500 Starts, dazu 4000 Mischschritte) gleich dem Treiber. Leere, halbe oder verfälschte `.CMF` hängt den Start nicht auf.
4. **OPL-Folge** ohne Verspätung gleich (40 s mit `HostLoop`, 50 s mit Aufzeichnung). Verspätete Anweisungen, Stopp und Wechsel behalten ihre Reihenfolge, keine wird verworfen.
5. **Entfernte Tests:** Verloren ging nur „einzelne lange Updates ≤ 84 ms“, im PR offen genannt. Andere Gerätepuffer (128–2048 Samples, mit und ohne Schübe) laufen durchgehend nur noch in meiner Probe: 0 Unterläufe.
6. **Start:** `--frames 1` unter Xvfb ohne Ton, je 9 Starts, Median 317 → 745 ms (Rechner nebenher belastet; PR: +250 ms). Fehlende Musikdatei: Start ohne Musik, Exit 0. Unter Windows offen.
7. **`[APPROX]`:** alle neuen Host-Konstanten markiert und begründet.
8. **Mutationen:** 18 von 23 eigenen rot (Ende, Fehlerfall, Übergabe, Musikphase, `Shift`, Zeitmarke, Dateiname, alte Noten …). Grün außer F1: Vorlauf fällt sofort, Zeitmessung ohne
   Wiederholung, Startplatz nicht geklemmt, Zeitmarken ohne Gerät eingereiht – alle ohne nachgewiesene Folge, kein Befund.
9. **Nicht flatterhaft:** Tests mit echtem Thread, SDL und `HostLoop` 14-mal bei Last ≈ 10 auf 2 Kernen: 14 × 17/17 grün.

**Gegenbeispiele:** #473 F1 behoben. Probe auf `8c4913b`: alte Ausgabe 393 Unterläufe, Audiothread 0. Eigenes Raster 34–100 ms in 3-ms-Schritten, 60/120/144 Hz, 1/3/10 in Folge, beide Geräte und Wecker
(828 Muster): kein Unterlauf durch Arbeit. Ein Startwert hat einen Unterlauf von 5,8 ms bei 0,03 s, vor dem ersten Ton, unabhängig von der Arbeit. #473 F2: Mutationen in `HostLoop` rot.

**Restabweichung §8.4: Begründung trägt.** Bei Arbeit von 100 ms in Folge ist eine Anweisung bis 200 ms nach ihrem Tick da (100 ms seit dem vorigen Update + 100 ms Arbeit). Abzüglich 22,7 ms Frist sind das
177 ms ≈ 13 Ticks = 178,5 ms, genau der gemessene Höchstwert. Das ist also die Untergrenze, solange laufende Effekte weiterspielen und die Frist kurz bleibt, kein Regelfehler. Insgesamt halbiert sich die
Verschiebung (2134 → 1010 Paare), die Musik bleibt fest. Dass die verlorene Note je 120 s denselben OPL-Kanal betrifft, habe ich nicht nachgeprüft. Akzeptabel; Kenntnisnahme durch den Nutzer empfohlen.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe, `ENDE-MARKER rc=0`, Ergebnis grün, Architektur und Abdeckung grün):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1977 | 0 | 10 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 725 | 0 | 819 |
| Pflichtlauf ohne Daten (muss scheitern) | 725 | 1252 | 10 |

CI auf dem Head: `linux` und alle fünf Teile grün, längster Teil 13,5 min (< 40). Programm unter Xvfb (SDL `dummy`, ohne Gerät, ohne `TRADMENU.CMF`): Exit 0.
**Akzeptierte `[APPROX]`:** Konstanten in `AudioThread`/`ToneClock` (§8.2), keine Musik bei fehlender Datei, Ton läuft bei stehendem Fenster weiter.
**Annahmen, nicht geprüft:** Wecker unter Windows (0–15 ms), WASAPI-Schübe wie simuliert, Startzeit und Hörtest unter Windows.
