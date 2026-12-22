# Audiothread: Ton, Effekte und Musik außerhalb des Spielthreads (#475)

Stand 22.12.2026, Spur `umbau/audiothread`, Teile 1 (Probe, Musiktabelle, Entwurf) und 2 (Trennung ohne Thread, §7). **Einen Audiothread gibt
es noch nicht**, am Ton hat sich nichts geändert. „Heute“ meint in §1–§5 den Stand `de78ddc` vor Teil 2.
Heutige Ausgabe und ihre Geschichte: [TON.md](TON.md) §8. „Belegt“ heißt hier: in Simulation oder Test gemessen; unter Windows ist
nichts davon gemessen.

## 1. Ergebnis der Probe

**Gewinn: ja.** Mit eigenem Audiothread läuft das Gerät bei Arbeit im Update bis 100 ms in keinem Muster leer (heute in 30 von 48
Mustern der Probe, §2), Musik und laufende Effekte behalten ihren Takt, und der Verzug Tick → hörbar bleibt gleich, statt nach langen Updates
von ≈ 60 auf bis zu 170 ms (Median) zu steigen. Drei Einschränkungen:

1. **Neue Anweisungen bleiben an den Spielthread gebunden.** Ein Effekt, der in der langen Arbeit entsteht, kommt um diese Arbeit später –
   wie heute und zusammen mit seinem Bild. Bei gehäufter langer Arbeit sind die Abstände *zwischen* Effekten öfter um > 5 ms verschoben als
   heute (in Schritten von 13,7 ms, §4.4). Ab fünfmal 36 ms am Stück
   gehen einzelne Noten verloren (1–12 von 6081; Effekte fallen auf denselben Tick), heute keine.
2. **Im ruhigen Spiel wird der Verzug nicht kleiner.** Mit der vorsichtigen Annahme „Wecker bis 15 ms zu spät“ steigt er am Schub-Gerät
   von 59–62 auf 70–80 ms; mit einem Wecker bis 2 ms liegt er bei 52–62 ms. Die DOSBox-Kette (73–84 ms) wird in beiden Fällen eingehalten.
3. **Toneinsatz beim Laden ist damit vom Wecker abhängig.** Nachmessung 3 lag bei −39 / −47 / −25 ms (DOSBox −20 / −10). Bei 120 Hz kämen
   rechnerisch ≈ −7 ms (guter Wecker) bis ≈ +10 ms (schlechter) hinzu; im schlechten Fall läge der späteste Lauf bei ≈ −15 ms, also zwischen
   den beiden DOSBox-Werten. Der Umbau muss den Wecker daher messen und protokollieren (§6, Teil 3).

## 2. Probe

`tests/Traders.Tests/Audio/AudioThreadProbe.cs` (lokal, nicht in der CI). Die ersten zwei Minuten des Ports mit Rechenzeit (Vorspann, Menü,
Woche 0 mit Roboterladen; Tasten wie `SoundLatencyProbe`) werden einmal aufgezeichnet: jeder Tick, jede Tonanweisung, jede OPL-Schreibung mit
ihrem Bild. Dann spielt dieselbe Aufzeichnung über ein simuliertes Fenster (Update beginnt an einem Bild der Anzeige, arbeitet, das nächste
beginnt am ersten Bild danach; übliche Arbeit 1–3 ms):

- **heute:** `HostAudio` wie in `HostGame`, Schreibungen und Auffüllen nach der Arbeit, Abstand der Füllungen wie `TopUpTimer`. Vergleichsstand:
  `main` `a03f23e` + #472 (`6b148cf`) + #473 (`f943633`), lokal zusammengeführt; der Quelltext ist gleich `main` `de78ddc`.
- **Audiothread:** `AudioThreadModel` am selben `SimulatedSdlDevice`, eigener Musiktreiber und eigene Effektmaschine, eigene Ticks. Anweisungen
  kommen am Ende der Arbeit an (ungünstigster Fall).

Annahmen (nicht unter Windows gemessen): Der Thread wartet 5 ms und wacht **0–15 ms zu spät** auf (gleichverteilt; Windows-Zeitgeber ohne
erhöhte Auflösung), zum Vergleich 0–2 ms. Gerät gleichmäßig (256 Samples) oder in WASAPI-Schüben (441, Wecken bis 3 ms später). Frist für
Anweisungen 20 ms (§4.3). Nicht simuliert: Rechenlast auf dem Audiothread, Speicherbereinigung (hält auch ihn an), Verlust über 0,25 s.

```bash
TON_THREAD_OUT=<ordner> TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter AudioThreadProbeRuns   # ≈ 80 s
# TON_THREAD_WECKER=0.002 | TON_THREAD_FRIST=0.010 | TON_THREAD_INTERVALL=15 | TON_THREAD_HEUTE=0 | TON_THREAD_LAEUFE=3 | TON_THREAD_NAME=…
```

Je Zeile 3 × 120 s ab 5 s, lange Arbeit alle 5 s einmal („selten“) bzw. fünfmal hintereinander („gehäuft“). Zellen: **heute → Audiothread
(Wecker bis 15 ms)**. Tick → hörbar nur Effekte; „verschoben“ = Notenpaare (< 0,5 s Abstand), deren hörbarer Abstand um > 5 ms vom Tickabstand
abweicht, Musik / Effekte.

Schub-Gerät (WASAPI):

| Hz | Arbeit | Muster | Unterläufe (Lücke ms) | Tick → hörbar Median | höchstens | verschoben Musik | Effekte |
|---:|---:|---|---|---|---|---|---|
| 60 | – | ruhig | 0 → 0 | 62 → 80 | 69 → 80 | 2 → 0 | 0 → 0 |
| 60 | 20 | selten | 0 → 0 | 79 → 80 | 79 → 93 | 3 → 0 | 1 → 2 |
| 60 | 20 | gehäuft | 0 → 0 | 82 → 80 | 100 → 107 | 5 → 0 | 20 → 20 |
| 60 | 30 | selten | 6 (35) → 0 | 90 → 80 | 99 → 93 | 14 → 0 | 19 → 2 |
| 60 | 30 | gehäuft | 5 (29) → 0 | 89 → 80 | 115 → 107 | 38 → 0 | 36 → 36 |
| 60 | 36 | selten | 16 (93) → 0 | 108 → 80 | 117 → 107 | 8 → 0 | 16 → 12 |
| 60 | 36 | gehäuft | 8 (46) → 0 | 98 → 80 | 140 → 135 | 26 → 0 | 57 → 105 |
| 60 | 45 | selten | 9 (52) → 0 | 111 → 80 | 134 → 107 | 9 → 0 | 25 → 12 |
| 60 | 45 | gehäuft | 6 (35) → 0 | 105 → 80 | 155 → 135 | 30 → 0 | 64 → 116 |
| 60 | 66 | selten | 18 (104) → 0 | 135 → 80 | 175 → 107 | 15 → 0 | 32 → 31 |
| 60 | 66 | gehäuft | 0 → 0 | 127 → 80 | 193 → 190 | 31 → 0 | 78 → 193 |
| 60 | 100 | selten | 36 (209) → 0 | 170 → 80 | 245 → 148 | 20 → 0 | 33 → 56 |
| 60 | 100 | gehäuft | 0 → 0 | 165 → 80 | 264 → 478 ¹ | 42 → 0 | 116 → 273 |
| 120 | – | ruhig | 0 → 0 | 59 → 80 | 61 → 80 | 1 → 0 | 0 → 0 |
| 120 | 20 | selten | 0 → 0 | 68 → 80 | 73 → 80 | 5 → 0 | 4 → 0 |
| 120 | 20 | gehäuft | 0 → 0 | 71 → 80 | 89 → 107 | 9 → 0 | 28 → 22 |
| 120 | 30 | selten | 3 (17) → 0 | 81 → 80 | 91 → 80 | 13 → 0 | 25 → 0 |
| 120 | 30 | gehäuft | 2 (12) → 0 | 76 → 80 | 118 → 121 | 37 → 0 | 53 → 34 |
| 120 | 36 | selten | 2 (12) → 0 | 90 → 80 | 99 → 93 | 10 → 0 | 17 → 2 |
| 120 | 36 | gehäuft | 0 → 0 | 82 → 80 | 126 → 135 | 26 → 0 | 52 → 67 |
| 120 | 45 | selten | 9 (52) → 0 | 112 → 80 | 117 → 93 | 9 → 0 | 9 → 6 |
| 120 | 45 | gehäuft | 6 (35) → 0 | 100 → 80 | 148 → 148 | 26 → 0 | 64 → 121 |
| 120 | 66 | selten | 18 (104) → 0 | 131 → 80 | 163 → 107 | 18 → 0 | 33 → 22 |
| 120 | 66 | gehäuft | 0 → 0 | 122 → 80 | 194 → 176 | 37 → 0 | 82 → 198 |
| 120 | 100 | selten | 36 (209) → 0 | 153 → 80 | 221 → 135 | 20 → 0 | 30 → 46 |
| 120 | 100 | gehäuft | 0 → 0 | 153 → 80 | 253 → 245 | 39 → 0 | 133 → 283 |

¹ Eine Note, deren Gegenstück fehlt, wird der nächsten gleichen zugeordnet; 99 % liegen bei ≤ 245 ms.

Gleichmäßiges Gerät (Kurzfassung):

| Hz | Arbeit | Muster | Unterläufe (Lücke ms) | Tick → hörbar Median | höchstens | verschoben Musik | Effekte |
|---:|---:|---|---|---|---|---|---|
| 60 | – | ruhig | 0 → 0 | 55 → 66 | 55 → 66 | 1 → 0 | 0 → 0 |
| 60 | 45 | selten | 12 (70) → 0 | 94 → 66 | 124 → 94 | 12 → 0 | 36 → 22 |
| 60 | 45 | gehäuft | 6 (35) → 0 | 94 → 66 | 138 → 135 | 36 → 0 | 59 → 139 |
| 60 | 100 | selten | 39 (226) → 0 | 152 → 66 | 235 → 149 | 24 → 0 | 36 → 61 |
| 60 | 100 | gehäuft | 0 → 0 | 146 → 66 | 245 → 465 ¹ | 51 → 0 | 94 → 280 |
| 120 | – | ruhig | 0 → 0 | 43 → 66 | 43 → 66 | 0 → 0 | 0 → 0 |
| 120 | 36 | selten | 9 (52) → 0 | 72 → 66 | 84 → 80 | 21 → 0 | 28 → 2 |
| 120 | 45 | gehäuft | 12 (70) → 0 | 83 → 66 | 127 → 135 | 19 → 0 | 61 → 145 |
| 120 | 100 | selten | 42 (244) → 0 | 141 → 66 | 217 → 135 | 18 → 0 | 33 → 49 |

Alle 5 s gilt für `HostAudio` als wiederkehrend, es kauft weniger Lücken mit Verzug. **Alle 15 s** sind es echte Einzelfälle, dann überwiegen die
Lücken (Schub-Gerät, 60 Hz, 3 × 120 s): 45 ms 75 Unterläufe / 435 ms, 66 ms 174 / 1010 ms, 100 ms 296 / 1718 ms; Audiothread jeweils 0.

**Frist und Wecker** (Schub-Gerät, ruhiges Spiel; Tick → hörbar Median / verspätete Anweisungen von 2664):

| Frist | Wecker bis 15 ms: 60 Hz | 120 Hz | Wecker bis 2 ms: 60 Hz | 120 Hz |
|---:|---|---|---|---|
| 0 | 60 ms / 369 | 60 ms / 86 | 42 ms / 562 | 42 ms / 181 |
| 10 ms | 70 ms / 16 | **70 ms / 0** | 52 ms / 33 | **52 ms / 0** |
| 20 ms | **80 ms / 0** | 80 ms / 0 | **62 ms / 0** | 62 ms / 0 |

Die Frist sollte also dem Takt des Fensters folgen (Abstand der Updates + ≈ 3 ms), nicht fest sein.

**Tests ohne Originaldaten** (`AudioThreadModelTests`, CI): alle 48 Muster ohne Unterlauf und mit festen Notenabständen; übliche Updates: keine
Anweisung verspätet, Verzug ≤ 84 ms; Abstandsregel nach Verspätung; Gegenprobe `HostAudio` läuft bei 100 ms leer. Mit Originaldaten: Treiber und
Effektmaschine des Modells machen aus den Anweisungen allein **dieselbe Folge von OPL-Schreibungen in denselben Ticks** wie heute (50 s: Vorspann,
Menümusik, Spielstart).

**Grenzen der Aussage:** eine Partie, zwei Minuten, simuliertes Gerät. Die Zahlen zeigen die Mechanik; wie der Wecker unter Windows wirklich läuft, muss
gemessen werden.

## 3. Musiktabelle

**Ja, vorab berechenbar.** `MusicSchedule` bekommt dieselben Aufrufe wie `FxMusicDriver` und liefert Zustand (Fn 12h), Zeitgeber an/aus,
`TickInstructions` und `TickRestoredVector` aus Tabellen. Es erzeugt keine Noten. Der Treiber zeichnet die Tabellen selbst auf
(`FxMusicDriver.Record`), die Befehlszählung ist nirgends doppelt.

| Stück (Aufruf) | Takte bis Ende / Schleife ab | Dauer |
|---|---|---|
| `TRADINTR` (0, 0) | 3841, dann Ende | 211 s |
| `TRADMENU` (1, 2) | 5633, Schleife ab 2817 (Länge 2816) | Schleife 155 s |
| `TRAD_END` (2, 3), Einblenden mit Schritt 3 | 7169, Schleife ab 3585 (Länge 3584) | Schleife 197 s |

Bis zum ersten gleichen Zustand wird aufgezeichnet (ganzes Datensegment verglichen), nicht bis zu einer angenommenen Länge. 12 Tabellen (3 Stücke × 4
Untertakte), je 30–95 ms, zusammen ≈ 0,6 s auf dem Prüfrechner, unter 1 MB.

**Weitere Einflüsse, die im Issue fehlen.** Ein Stück beginnt nicht immer gleich, es übernimmt vom vorigen:

- **Untertakt `DS:004A`:** Fn 01h setzt ihn nicht zurück. Nach einem Stopp mitten in der Zeile beginnt das nächste Stück im alten Untertakt; Länge und jeder
  Takt verschieben sich. Darum je Stück vier Tabellen.
- **Noten der Stimmen `DS:0170`–`0178`:** Die Beugung rechnet die Frequenz mit der alten Note, bevor die neue gesetzt ist, und die Schleifen dort hängen von der Note
  ab; Stimme 8 vergleicht sie. Die Tabelle nennt je Stimme den Takt (bei `TRADINTR` erst Takt 900) und den Unterschied für jede alte Note, meist ±1 Befehl.
- Gesucht wurde systematisch: jedes Byte des Datensegments, das sich beim Spielen je ändert (1016), vor dem Start verändert. Sonst wirken nur
  Stückdaten und Einstellungen, die `218B:0094` vor jedem Start selbst setzt (Tempo, Modus, Wiederholen, Fahrt).
- Ausblenden (Fn 19h) und Einstellungen *während* ein Stück läuft ruft das Spiel nie auf. `MusicSchedule` lehnt sie mit Ausnahme ab, statt falsch zu antworten.

**Test** `MusicScheduleTests` (die Kernklasse `SoundControl` ruft beide auf): alle Stücke mit allen vier Merkern Takt für Takt bis zum Ende bzw. über 10 000 Takte; 1500 Starts
hintereinander mit Stopp an zufälliger Stelle, Wechsel und Neustart ohne Laden (530 137 Takte). Mutationen rot: Schleife einen Takt kürzer · Untertakt immer 0 · alte
Noten ignoriert · Ende einen Takt früher. Die Sollwerte des Treibers sind durch `MusicDriverCostTests` gegen den RefEmu belegt.

## 4. Entwurf

### 4.1 Was der Spielthread heute aus dem Ton zurückliest

| Stelle | liest | künftig |
|---|---|---|
| `ProgramSound.Answer` → `SoundControl.MusicState` (`StopMusic` in `PlayMusic`, `PlayEffect`, `Teardown`) | `HostSound.PlaybackState` | `MusicSchedule` |
| `SoundStep` (Hauptprogramm, `218B:013A`, zwei Aufrufe; verzweigt danach) | ebenso | ebenso |
| `TypewriterClicks.Answer` | ebenso | ebenso |
| `ProgramHost.UseComputingTime` → `ComputingTime.TimerTick` | `HostSound.LastInterrupt` aus `EffectsTicking`, `Effects.TickInstructions`, `Music.TimerActive`, `Music.TickInstructions`, `Music.TickRestoredVector` | stumme Effektmaschine + `MusicSchedule` |
| `SoundControl.Start` | `DriverVector`, `Allocate` | Festwerte, beim Start bekannt |
| `HostSound.ExecuteNow`, Laden | **umgekehrt:** Treiber liest Dateiname aus dem Datensegment des Kerns und die Datei von der Platte | Name im Spielthread auflösen, alle drei Dateien beim Start lesen |
| `HostGame` | `HostSound.Written` → `HostAudio.Write`; `SoundLog` liest `HostAudio` | entfällt; Zähler als Kopie |

Nicht vom Ton abhängig: `SoundCost` (nur `DS:0910`/`10A5`/`10A7`), Spielstand (Tonzustand wird nicht gespeichert, Laden eines Spielstands ändert nichts).
Die stumme Effektmaschine und `HostSound.Executed` sammeln heute alles unbegrenzt (`EffectMachine.Writes`); im Umbau leeren bzw. weglassen.

### 4.2 Aufteilung

```
Spielthread                                            Audiothread
Kern → SoundCommand → GameSound                        SoundPlayer: FxMusicDriver, EffectMachine
        MusicSchedule, stumme EffectMachine              → OPL-Schreibungen → OplStream → SDL-Warteschlange
        LastInterrupt, PlaybackState                    ToneClock: eigener Tick ↔ Sample
              └────────── Anweisungswarteschlange ──────────┘   (einzige gemeinsame Stelle)
```

Die Warteschlange (`ConcurrentQueue`, ein Schreiber, ein Leser, kein Warten im Spielthread) trägt nur unveränderliche Werte:
**Anweisung** (Tick, nach dem sie kam; `SoundCommand`; aufgelöster Dateiname) und **Zeitmarke** (je Update: `HostClock.Clocks` mit Zeitstempel). Zurück geht nichts, was das
Spiel auswertet; nur eine unveränderliche Kopie der Zähler für das Ton-Log. Musik und Effekte bleiben in *einem* Thread, weil die Reihenfolge am
OPL zählt (Empfehlung des Issues bestätigt).

`Defer`/`RunDeferred`/`EffectPoints` (Rechenzeit) bleiben im Spielthread; erst die *ausgeführte* Anweisung geht mit ihrem Tick in die Warteschlange.

### 4.3 Zeitabgleich Tick ↔ Gerätezeit

- Der Audiothread zählt eigene Ticks in gleichem Sampleabstand (Rate · 4000h / 1 193 182). Eine Anweisung „nach Tick t“ läuft unmittelbar vor Tick t + 1, jeder vierte
  Tick geht an die Musik, wie in `HostSound.Tick`.
- Lage: Tick t liegt um den **Vorlauf** = `Fill` + Schub + Frist hinter der gleichmäßigen Position des Geräts zur Host-Zeit von t. `Fill` deckt nur noch die längste
  Wartezeit des Audiothreads; die Frist deckt, wie spät eine Anweisung üblicherweise kommt: Das Bild endet bis 23 ms nach dem Tick, dazu das Update.
- Gleichmäßige Position: unterste Lage (genommene Samples − Zeit) der letzten Sekunde; Schübe verschieben sie nicht.
- Nachführen (Uhrendrift, nach einem Leerlauf): Tickabstand ± 1 % außerhalb eines Bandes von einer Periode, kein Sprung. `[APPROX]` Host-Wahl.
- Verliert der Host Zeit (Update > 0,25 s, `MaxStep`), ist die Zeitmarke um d zurück. Der Audiothread zählt weiter und rechnet Anweisungen ab da mit t + d;
  die Musik springt nicht. Das Spiel rechnet mit seinen eigenen Ticks, die Bildzeitachse merkt davon nichts.

### 4.4 Regeln

| Fall | Regel |
|---|---|
| Anweisung rechtzeitig | vor Tick t + 1; Schreibfolge gleich heute (Test) |
| verspätet | vor dem nächsten noch nicht erzeugten Tick, nie verwerfen, Reihenfolge bleibt |
| Folgende nach einer verspäteten | behalten ihren Abstand zu ihr und holen höchstens ein Viertel davon auf. Ohne diese Regel fallen Effekte auf denselben Tick (100 ms gehäuft: 86 statt 12 verlorene Noten, 737 statt 273 verschobene Paare). Alternative „nie aufholen“: Abstände fast fehlerfrei (3 statt 273), aber der Verzug bleibt nach der langen Arbeit stehen (Median 103–254 ms). Feinabstimmung in Teil 3, `[APPROX]` |
| Stopp, Musikwechsel | gewöhnliche Anweisungen, keine Vorfahrt. Ein verspäteter Stopp lässt die Musik so viele Ticks länger laufen; das nächste Stück kann dadurch in einem anderen Untertakt beginnen als im Spielthread (§3), hörbar höchstens die erste Zeile. Rechenzeit unberührt |
| Stück endet | Treiber und Tabelle enden je für sich im selben eigenen Tick |
| Musik laden | Dateien beim Start in den Speicher, danach kein Dateizugriff im Audiothread; Tabellen vor dem ersten Bild aufzeichnen (≈ 0,6 s, im Hintergrund während des Fensteraufbaus; vor dem ersten Bild darauf warten, sonst hinge der Ablauf am Rechner). Fehlt eine Datei: kein Musiktreiber (Vektor 0) wie ohne `FXDRIVER.EXE`, `[APPROX]` |
| Pause, Fenster verschoben | Das Spiel hat keine eigene Pause. Steht das Fenster, spielt der Ton weiter (im Original lief der Zeitgeber ebenso); heute verstummt er. `[APPROX]` |
| Spielstand laden | keine Sonderregel (§4.1) |
| Programmende | Flagge setzen, Thread wecken, höchstens 1 s `Join`, erst dann Gerät schließen; endet er nicht, bleibt das Gerät offen (Hintergrundthread). Kein Ausspielen der Warteschlange, wie heute |
| kein Tongerät | kein Thread, Anweisungen werden verworfen; `MusicSchedule` und stumme Effektmaschine laufen gleich, also dieselbe Bildzeitachse |
| Fehler im Audiothread | fangen, einmal melden, stumm weiter; nie das Spiel beenden |
| `--ohne-rechenzeit` | Ticks aus `HostGame` vor dem Bild wie heute; `MusicSchedule` weiter nötig (Zustand), stumme Effektmaschine nicht |

Wecken: `WaitHandle` mit 5 ms, Priorität über normal. SDL2 stellt den Windows-Zeitgeber nach unserem Kenntnisstand auf 1 ms (nicht geprüft), dann gilt eher die
2-ms-Spalte. Der Thread misst seine längste Wartezeit und vergrößert `Fill` danach; bei `Fill` 1792 (41 ms) und Schüben sind ≈ 25 ms gedeckt.
**Rückfall**, falls der Wecker unter Windows schlecht ist: SDL-Rückruf statt Warteschlange (das Gerät weckt selbst).

### 4.5 Was entfällt

| heute in `HostAudio`/`OplScheduler` | künftig |
|---|---|
| `Longest`, `Window`, `LongestUpdate`, `StallWindow`, `StallsPerWindow`, wiederkehrende Stockungen | entfällt: die Updatelänge zählt nicht mehr |
| `Rhythm`, `SingleShare`, `CoverFor`, `MostSingleLead` | entfällt |
| `Extra`, `ExtraHold`, `MaxExtra`, `StarveReason` | ersetzt durch die gemessene längste Wartezeit |
| `Burst`, `BurstHold`, `RiseWindow` | bleibt vereinfacht als Eigenschaft des Geräts |
| `FillFor` | bleibt mit Wartezeit statt Updatelänge |
| Neuverankerung, Korrektur, Band (`SlackFor`) | ersetzt durch `ToneClock` (± 1 %) |
| `SetHostTime`, `TopUpTimer` | ersetzt durch Zeitmarken |

## 5. Teststrategie

- **Deterministisch zuerst:** Der Kern des Audiothreads ist eine Klasse mit einem Schritt `Wake(jetzt)`; Uhr und Gerät kommen von außen (`TimeProvider`, `IPcmOutput`). Alle Regeln aus §4.4
  laufen so ohne Thread mit `SimulatedSdlDevice`, wie jetzt am Modell. `AudioThreadModel` wird dabei durch die echte Klasse ersetzt, `AudioThreadModelTests` und Probe bleiben.
- **Gleichheit:** Schreibfolge der Anweisungen gegen heute (aufgezeichnete Partie), `GameSound.LastInterrupt` und `PlaybackState` Tick für Tick gegen das heutige `HostSound`, Bildzeitachse und
  `DS:10D2` durch die vorhandenen `ComputingTime*`-Tests und Gesamtpartien.
- **Architekturtest:** `GameSound` hält keinen `FxMusicDriver`.
- **Ein Test mit echtem Thread:** Anweisungen aus einem zweiten Thread, Gerät mit Zähler; geprüft werden nur Invarianten (jede Anweisung genau einmal, Reihenfolge, Ende innerhalb der Frist, kein
  Zugriff nach dem Schließen), keine Zeiten.

## 6. Weitere Teile

#472 und #473 sind auf `main` (`de78ddc`); die Teile bauen darauf auf. Die Grenze aus Review #473 F1 (bei 60 Hz Lücken schon ab ≈ 34 ms Arbeit)
entfällt mit Teil 3.

| Teil | Inhalt | Dateien | Abnahme |
|---|---|---|---|
| 2 | **Trennung ohne Thread:** `GameSound` (Tabelle, stumme Effekte, `LastInterrupt`) und `SoundPlayer` (Treiber, hörbare Effekte), verbunden durch die Warteschlange, noch im selben Thread geleert. Tabellen beim Start | neu `src/Traders.App/Sound/GameSound.cs`, `SoundPlayer.cs`, `SoundInstruction.cs`; `HostSound.cs`, `TypewriterClicks.cs`, `ProgramHost.cs`; Tests `App/HostSound*` und neue | Bildzeitachse, Kern, `DS:10D2` bitgleich; `LastInterrupt`/`PlaybackState` je Tick gleich dem alten Stand; OPL-Folge gleich; kein `FxMusicDriver` im Spielteil; hörbar unverändert |
| 3 | **Audiothread:** `ToneClock` und `AudioThread` (`Wake`, Zeitmarken, Regeln §4.4), Einbau in `HostGame`, Ton-Log mit Wartezeit, Verspätung, Leerlauf | neu `src/Traders.App/Audio/AudioThread.cs`, `ToneClock.cs`; `HostGame.cs`, `SoundLog.cs`, `SdlPcmOutput.cs`; Tests | Probe mit der echten Klasse: 0 Unterläufe bis 100 ms, Tick → hörbar ≤ 84 ms im ruhigen Spiel, Musik ohne Verschiebung; Schreibfolge ohne Verspätung gleich; Test mit echtem Thread; Ende, kein Gerät, Fehlerfall |
| 4 | **Aufräumen und Übergabe an die Nachmessung:** alte Regelung und ihre Tests entfernen, `TON.md` §8 kürzen, Kurzaufruf für die Windows-Nachmessung (auch langsamerer Rechner) | `HostAudio.cs`, `OplScheduler.cs`, `TopUpTimer.cs`, `HostAudio*Tests`, `docs/analyse/` | Gesamtprüfung in allen drei Läufen; danach Nutzer: Laden ≤ −20/−10 ms, Fat Mike ≤ +175 ms, keine Leerläufe im Spiel, Hörtest |

## 7. Stand nach Teil 2

`HostSound` ist nur noch die Klammer um zwei Seiten, die allein die Anweisungswarteschlange verbindet; es leert sie nach jedem Aufruf im
Spielthread:

- **`GameSound`** (Spielteil): Zustand aus `MusicSchedule`, `LastInterrupt`, `Defer`/`RunDeferred`. Die stumme Effektmaschine gibt es nur mit
  Rechenzeit (`CountInterrupts`); ihre Schreibungen werden sofort verworfen.
- **`SoundPlayer`** (hörbar): `FxMusicDriver`, `EffectMachine`; kennt nur `SoundInstruction` (Tick, `SoundCommand`, Dateiname) und Ticks.
- **`MusicFiles`**: `FXDRIVER.EXE` und die drei Stücke, einmal beim Start gelesen; danach öffnet niemand mehr eine Datei. Fehlt eines, ist der
  Vektor 0 (`[APPROX]`). Die Tabellen entstehen parallel im Hintergrund, `HostGame.LoadContent` wartet darauf. Wer sie früher braucht, wartet
  dort: Der Ablauf hängt nie vom Rechner ab. Im ersten Bild gewartet, wäre es eine Stockung über `MaxStep` gewesen (gemessen ≈ 270 ms).

**Startzeit** bis zum ersten Bild des Programms (Prüfrechner mit 2 Kernen, Xvfb, SDL `dummy`, je 10 Starts, Median): 333 → 581 ms; auf einen Kern
beschränkt ≈ 0,35 → ≈ 1,0 s (je 3 Starts). Die Tabellen brauchen dabei 424 ms. Unter Windows nicht gemessen.

**Belege** (`HostSoundSplitTests`, Vergleich mit dem alten `HostSound` von `de78ddc`, im Testprojekt als `HostSoundBeforeSplit`): vier ganze Partien (Vorspann,
Menü, zwei Wochen, Ende, zurück im Menü), mit und ohne Rechenzeit: Datensegment und Bildzeit in jedem Bild, Zustand und
Interruptlänge in jedem Tick, alle OPL-Schreibungen gleich. Dazu 4000 zufällige Schritte mit Musik und Effekten zugleich, was im Spiel nicht vorkommt.

**Für Teil 3:** `HostSound.Tick` gibt `chained` noch an beide Seiten; der Spieler braucht dann eigene `TimerTicks`. `HostSound.Executed`
(nur Diagnose der Proben) sammelt weiter alle Befehle und kann mit `HostSound` entfallen.
