# Audiothread: Ton, Effekte und Musik außerhalb des Spielthreads (#475)

Stand 22.12.2026, Spur `umbau/audiothread`, Teile 1 (Probe, Musiktabelle, Entwurf), 2 (Trennung ohne Thread, §7) und 3 (Audiothread, §8).
**§1–§5 sind Probe und Entwurf aus Teil 1; was gebaut ist und wie es misst, steht in §8**, mit den Abweichungen vom Entwurf. „Heute“
meint in §1–§5 den Stand `de78ddc` vor Teil 2.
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
- **Audiothread:** `AudioThreadModel` (seit Teil 3 durch die echte Klasse ersetzt, §8) am selben `SimulatedSdlDevice`, eigener Musiktreiber und eigene Effektmaschine, eigene Ticks. Anweisungen
  kommen am Ende der Arbeit an (ungünstigster Fall).

Annahmen (nicht unter Windows gemessen): Der Thread wartet 5 ms und wacht **0–15 ms zu spät** auf (gleichverteilt; Windows-Zeitgeber ohne
erhöhte Auflösung), zum Vergleich 0–2 ms. Gerät gleichmäßig (256 Samples) oder in WASAPI-Schüben (441, Wecken bis 3 ms später). Frist für
Anweisungen 20 ms (§4.3). Nicht simuliert: Rechenlast auf dem Audiothread, Speicherbereinigung (hält auch ihn an), Verlust über 0,25 s.

```bash
TON_THREAD_OUT=<ordner> TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter AudioThreadProbeRuns   # ≈ 80 s
# TON_THREAD_WECKER=0.002 | TON_THREAD_INTERVALL=15 | TON_THREAD_HEUTE=0 | TON_THREAD_LAEUFE=3 | TON_THREAD_NAME=…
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

**Tests ohne Originaldaten** (`AudioThreadModelTests`, seit Teil 3 `AudioThreadTests`, CI): alle 48 Muster ohne Unterlauf und mit festen Notenabständen; übliche Updates: keine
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
| 2 (fertig, §7) | **Trennung ohne Thread:** `GameSound` (Tabelle, stumme Effekte, `LastInterrupt`) und `SoundPlayer` (Treiber, hörbare Effekte), verbunden durch die Warteschlange, noch im selben Thread geleert. Tabellen beim Start | neu `src/Traders.App/Sound/GameSound.cs`, `SoundPlayer.cs`, `SoundInstruction.cs`; `HostSound.cs`, `TypewriterClicks.cs`, `ProgramHost.cs`; Tests `App/HostSound*` und neue | Bildzeitachse, Kern, `DS:10D2` bitgleich; `LastInterrupt`/`PlaybackState` je Tick gleich dem alten Stand; OPL-Folge gleich; kein `FxMusicDriver` im Spielteil; hörbar unverändert |
| 3 (fertig, §8) | **Audiothread:** `ToneClock` und `AudioThread` (`Wake`, Zeitmarken, Regeln §4.4), Einbau in `HostGame`, Ton-Log mit Wartezeit, Verspätung, Leerlauf | neu `src/Traders.App/Audio/AudioThread.cs`, `ToneClock.cs`; `HostGame.cs`, `SoundLog.cs`, `SdlPcmOutput.cs`; Tests | Probe mit der echten Klasse: 0 Unterläufe bis 100 ms, Tick → hörbar ≤ 84 ms im ruhigen Spiel, Musik ohne Verschiebung; Schreibfolge ohne Verspätung gleich; Test mit echtem Thread; Ende, kein Gerät, Fehlerfall |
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

Seit Teil 3 leert `HostSound` die Warteschlange nur noch in Tests und Proben selbst; im Programm gibt es den Spieler ab (§8).

## 8. Stand nach Teil 3: der Audiothread

### 8.1 Aufbau

- **`HostLoop`** (neu) ist alles aus `HostGame`, was ohne Fenster geht: Uhr, Bilder, Ton. `Load` öffnet das Gerät, startet den Thread und wartet
  auf die Musiktabellen; `Update` setzt zuerst eine Zeitmarke, dann laufen Ticks und Bilder. `HostGame` ruft nur noch `Load`, `Update` und `Dispose`. So
  ist die Verdrahtung ohne Fenster testbar (`HostLoopTests`, Review #473 F2); ein Update vor `Load` ist eine Ausnahme.
- **`HostSound.HandOver`** gibt Spieler und Warteschlange an den Thread ab, danach kommt der Spielthread nicht mehr an den Spieler. Ohne Tongerät
  `Discard`: kein Thread, Anweisungen werden verworfen, der Spielteil läuft gleich.
- **`AudioThread`**: alle Regeln in `Wake()`, ohne Thread aufrufbar. Zurück geht nur `AudioThreadState` (unveränderliche Kopie der Zähler) für Ton-Log und
  Fehlermeldung.
- **`ToneClock`**: eigene Ticks in gleichem Abstand; `Shift` = eigener Tick − Tick des Spiels.

### 8.2 Abweichungen vom Entwurf, neue Host-Wahlen (`[APPROX]`)

| Punkt | gebaut | Grund |
|---|---|---|
| Nachführen (§4.3) | bis 1 %, anteilig zur Abweichung statt erst ab einer Periode; ab 1,5 Ticks (20 ms) ändert sich `Shift`, die Ticks laufen gleichmäßig weiter | Mit dem Totband lagen die Ticks bis 6 ms neben ihrem Platz, einzelne Anweisungen kamen dadurch zu spät. Eine Regel für verlorene Zeit des Spiels *und* für Leerläufe: Der Entwurf hätte nach 0,3 s Leerlauf 30 s lang aufgeholt |
| Frist | Median der letzten 64 Abstände der Updates (höchstens 50 ms) **+ 6 ms** statt + 3 ms: 22,7 ms bei 60 Hz, 14,3 ms bei 120 Hz | Bilder der Rechenzeit enden bis 22,6 ms nach ihrem Tick. Ruhiges Spiel: 5 von 10 656 Anweisungen verspätet mit 3 ms, 1 mit 6 ms |
| `Fill` | gemessene längste Wartezeit der letzten 30–40 s, mindestens 10, höchstens 35 ms, am Anfang 20 ms; dazu Schub und eine Periode | längere Wartezeiten sind Stockungen des Rechners |
| Schub | größter Vorsprung des Geräts innerhalb 0,1 s, 30–40 s gehalten | über 1 s zählte der Gangunterschied der Uhren als Schub (SDL `dummy` läuft 16 % zu schnell) |
| Vorlauf | steigt sofort, fällt mit 0,5 % der Zeit | die Ticks folgen ohne Sprung |
| Verspätung (§4.4) | Folgende behalten ihren **vollen** Abstand; aufgeholt wird in einer Pause ab 0,5 s (höchstens deren Hälfte) oder nach 10 s ohne neue Verspätung (dann höchstens ein Viertel des Abstands) | siehe 8.4 |

Unverändert: 5 ms Wartezeit, Priorität über normal, Ende (höchstens 1 s `Join`, sonst bleibt das Gerät offen), Fehler (einmal gemeldet, danach stumm).

### 8.3 Probe mit der echten Klasse

Wie §2 (3 × 120 s je Zeile). Zellen: `de78ddc` → Audiothread mit Wecker bis 15 ms zu spät, in Klammern bis 2 ms. Noten werden
jetzt je OPL-Kanal zugeordnet; vorher galt als verloren, was nur die Reihenfolge mit einem anderen Kanal tauschte. Schub-Gerät:

| Hz | Arbeit | Muster | Unterläufe (Lücke ms) | Tick → hörbar Median | höchstens | verschoben Musik | Effekte | größte Verschiebung Effekte ms |
|---:|---:|---|---|---|---|---|---|---|
| 60 | – | ruhig | 0 → 0 | 62 → 79 (68) | 69 → 81 (79) | 2 → 0 | 0 → 0 | 0 → 1 |
| 60 | 20 | selten | 0 → 0 | 79 → 79 (68) | 79 → 93 (82) | 3 → 0 | 1 → 2 | 8 → 14 |
| 60 | 20 | gehäuft | 0 → 0 | 82 → 92 (82) | 100 → 108 (96) | 5 → 0 | 20 → 5 | 37 → 28 |
| 60 | 30 | selten | 6 (35) → 0 | 90 → 79 (68) | 99 → 93 (82) | 14 → 0 | 19 → 2 | 34 → 14 |
| 60 | 30 | gehäuft | 5 (29) → 0 | 89 → 93 (82) | 115 → 122 (109) | 38 → 0 | 36 → 14 | 44 → 41 |
| 60 | 36 | selten | 16 (93) → 0 | 108 → 84 (82) | 117 → 108 (96) | 8 → 0 | 16 → 6 | 28 → 28 |
| 60 | 36 | gehäuft | 8 (46) → 0 | 98 → 120 (113) | 140 → 148 (137) | 26 → 0 | 57 → 34 | 77 → 69 |
| 60 | 45 | selten | 9 (52) → 0 | 111 → 84 (82) | 134 → 108 (96) | 9 → 0 | 25 → 6 | 36 → 28 |
| 60 | 45 | gehäuft | 6 (35) → 0 | 105 → 134 (123) | 155 → 148 (137) | 30 → 0 | 64 → 24 | 54 → 69 |
| 60 | 66 | selten | 18 (104) → 0 | 135 → 98 (90) | 175 → 122 (109) | 15 → 0 | 32 → 13 | 53 → 41 |
| 60 | 66 | gehäuft | 0 → 0 | 126 → 170 (164) | 193 → 190 (178) | 31 → 0 | 78 → 94 | 70 → 110 |
| 60 | 100 | selten | 36 (209) → 0 | 170 → 134 (123) | 244 → 149 (137) | 20 → 0 | 33 → 11 | 80 → 69 |
| 60 | 100 | gehäuft | 0 → 0 | 165 → 239 (241) | 264 → 259 (247) | 42 → 0 | 116 → 108 | 107 → 178 |
| 120 | – | ruhig | 0 → 0 | 59 → 70 (59) | 61 → 72 (71) | 1 → 0 | 0 → 0 | 0 → 1 |
| 120 | 20 | selten | 0 → 0 | 68 → 70 (59) | 73 → 72 (71) | 5 → 0 | 4 → 0 | 22 → 1 |
| 120 | 20 | gehäuft | 0 → 0 | 71 → 84 (73) | 88 → 100 (88) | 9 → 0 | 28 → 10 | 33 → 27 |
| 120 | 30 | selten | 3 (17) → 0 | 81 → 70 (59) | 91 → 72 (73) | 13 → 0 | 25 → 0 | 30 → 1 |
| 120 | 30 | gehäuft | 2 (12) → 0 | 76 → 97 (91) | 118 → 125 (114) | 37 → 0 | 53 → 6 | 52 → 55 |
| 120 | 36 | selten | 2 (12) → 0 | 90 → 75 (60) | 99 → 86 (74) | 10 → 0 | 17 → 4 | 26 → 14 |
| 120 | 36 | gehäuft | 0 → 0 | 82 → 120 (114) | 126 → 127 (115) | 26 → 0 | 52 → 17 | 47 → 41 |
| 120 | 45 | selten | 9 (52) → 0 | 112 → 83 (72) | 117 → 86 (74) | 9 → 0 | 9 → 6 | 23 → 14 |
| 120 | 45 | gehäuft | 6 (35) → 0 | 100 → 134 (123) | 148 → 155 (142) | 26 → 0 | 64 → 26 | 50 → 68 |
| 120 | 66 | selten | 18 (104) → 0 | 130 → 97 (87) | 163 → 100 (101) | 18 → 0 | 33 → 5 | 44 → 28 |
| 120 | 66 | gehäuft | 0 → 0 | 122 → 166 (155) | 194 → 182 (170) | 37 → 0 | 82 → 43 | 77 → 96 |
| 120 | 100 | selten | 36 (209) → 0 | 153 → 129 (123) | 221 → 141 (129) | 20 → 0 | 30 → 11 | 69 → 69 |
| 120 | 100 | gehäuft | 0 → 0 | 153 → 235 (224) | 253 → 250 (239) | 39 → 0 | 133 → 45 | 101 → 178 |

Gleichmäßiges Gerät, Auszug:

| Hz | Arbeit | Muster | Unterläufe (Lücke ms) | Tick → hörbar Median | höchstens | verschoben Musik | Effekte | größte Verschiebung Effekte ms |
|---:|---:|---|---|---|---|---|---|---|
| 60 | – | ruhig | 0 → 0 | 55 → 64 (52) | 55 → 64 (64) | 1 → 0 | 0 → 0 | 1 → 0 |
| 60 | 36 | gehäuft | 3 (17) → 0 | 83 → 105 (107) | 116 → 119 (107) | 21 → 0 | 50 → 17 | 49 → 55 |
| 60 | 45 | selten | 12 (70) → 0 | 94 → 73 (66) | 124 → 91 (80) | 12 → 0 | 36 → 10 | 30 → 28 |
| 60 | 66 | gehäuft | 0 → 0 | 112 → 160 (148) | 175 → 174 (162) | 36 → 0 | 81 → 100 | 66 → 110 |
| 60 | 100 | gehäuft | 0 → 0 | 146 → 233 (230) | 245 → 242 (231) | 51 → 0 | 94 → 104 | 102 → 178 |
| 120 | – | ruhig | 0 → 0 | 43 → 55 (44) | 43 → 69 (55) | 0 → 0 | 0 → 1 | 1 → 14 |
| 120 | 45 | gehäuft | 12 (70) → 0 | 83 → 119 (112) | 126 → 138 (126) | 19 → 0 | 61 → 28 | 44 → 69 |
| 120 | 100 | selten | 42 (244) → 0 | 141 → 119 (112) | 217 → 138 (126) | 18 → 0 | 33 → 8 | 74 → 82 |
| 120 | 100 | gehäuft | 0 → 0 | 141 → 225 (218) | 239 → 234 (222) | 45 → 0 | 118 → 55 | 99 → 178 |

- **Kein Unterlauf** in allen 52 Zeilen, auch nicht bei 34 und 40 ms (`AudioThreadTests`, 60 und 120 Hz). Review #473 F1 ist damit in der Simulation behoben.
- **Ruhiges Spiel ≤ 84 ms**: höchstens 81 ms (Schübe, 60 Hz, schlechter Wecker). Aber **höher als bisher**: Median 79 statt 62 ms bei 60 Hz, 70 statt 59 ms bei
  120 Hz, mit gutem Wecker 68 und 59 ms. Gegen Nachmessung 3 (120 Hz, Laden −39 / −47 / −25 ms) kommen damit rechnerisch 0 bis +11 ms hinzu; mit
  schlechtem Wecker läge der späteste Lauf bei ≈ −14 ms, zwischen den DOSBox-Werten −20 und −10. Entscheiden muss die Windows-Nachmessung.
- **Musik nie verschoben.**

### 8.4 Gehäufte lange Arbeit

Verschobene Effektpaare über alle 52 Zeilen: 2134 auf `de78ddc`, 3829 mit dem Viertel aus dem Entwurf, **1010** mit der gebauten Regel. **Nicht ganz erreicht** ist „nicht stärker verschoben als bisher“:

- **Mehr verschobene Paare** in vier von 48 Mustern mit Arbeit: 60 Hz, 5 × 66 ms (94 statt 78, gleichmäßig 100 statt 81), 60 Hz, 5 × 100 ms gleichmäßig (104 statt 94), 60 Hz,
  einzeln 20 ms mit Schüben (2 statt 1).
- **Einzelne Verschiebungen sind größer** (bis 178 statt 107 ms bei 5 × 100 ms).
- **Notenverlust:** in allen Mustern 0, außer 5 × 100 ms bei 120 Hz: eine Note je 120 s (6 von 316 212 Noten der ganzen Probe).

**Warum das so bleibt:** Eine Anweisung, die 100–200 ms nach ihrem Tick ankommt, kann nur später gespielt werden. Bisher hielt in dieser Zeit alles an, auch laufende
Effekte und Musik, darum blieb der Abstand zu ihnen erhalten (um den Preis der Lücken und der verschobenen Musik). Jetzt laufen sie weiter, wie verlangt, und der neue Effekt
rückt gegen sie. Beginnt er auf demselben OPL-Kanal, kann er eine Note abschneiden: Das ist die eine verlorene. Vermeiden ließe sich das nur mit einer Frist von
≈ 200 ms für alles.

**Preis der Regel:** Der Verzug bleibt nach einer Häufung bis zur nächsten Pause bzw. bis 10 s danach stehen. Weil sie im Muster alle 5 s wiederkommt, liegt der Median dort
höher als bisher (5 × 36 ms bei 60 Hz: 120 statt 98 ms), der Höchstwert höchstens 18 ms. Kommt sie nur alle 15 s, ist der Median bis auf 5 ms der des ruhigen Spiels. In der Probe kommen Anweisungen erst am
Ende der Arbeit an; wirklich gehen sie einzeln während der Arbeit hinaus, also eher früher.

### 8.5 Am Programm gemessen

Fenster unter Xvfb, SDL `dummy`, 60 s (2 Kerne, ≈ 300 Updates/s; kein Windows, kein echtes Gerät): 0 Leerläufe, mittlere Wartezeit 5,3–5,5 ms, längste 19 ms beim Start, danach
9–14 ms; Arbeit des Threads höchstens 10 ms beim Start, danach 2–5 ms. Der Thread endet sauber, mit Tongerät und ohne.

**Ton-Log** (`TRADERS_TON_LOG=1`), alle 10 s und je Ereignis:

```
Ton-Log 40 s: Leerlauf <n>, Wartezeit längste <ms> / mittlere <ms> ms (gedeckt <ms>), Rechenzeit längste <ms> ms, geweckt <n>×, Anweisungen <n>, verspätet <n> (höchstens <n> Ticks), Füllung <Samples>, Schub <Samples>, Vorlauf <Samples> Samples, Frist <ms> ms, Versatz <n> Ticks (<n>×), längstes Update <ms> ms
Ton-Log 41.250 s: Leerlauf ×<n>, Wartezeit <ms> ms (gedeckt <ms>), Füllung …, Schub …, Vorlauf … Samples, Frist … ms, Update <ms> ms
Ton-Log 41.250 s: verspätete Anweisungen ×<n>, höchstens <n> Ticks, Füllung …
Ton-Log 41.250 s: Tonuhr versetzt von <n> auf <n> Ticks, Füllung …
```

`Wartezeit` ist der gemessene Wecker (Soll 5 ms), Zeitraum 10–12 s. `Leerlauf` und `Versatz` zählen seit dem Start, `verspätet`, `Anweisungen` und `geweckt` seit der letzten Zeile.

### 8.6 Befunde aus den Reviews

| Befund | Stand |
|---|---|
| #473 F1 (Lücken bei 60 Hz ab ≈ 34 ms) | behoben in der Simulation (8.3), unter Windows offen |
| #473 F2 (Verdrahtung ohne Test) | behoben: `HostLoop`, `HostLoopTests` |
| #472 F1 (Übergang in eine langsame Phase) | entfallen: `Fill` hängt nicht mehr von der Länge der Updates ab |
| #472 F2 („keine Lücke dazukommen“) | behoben: Satz in [TON.md](TON.md) §8 auf die Muster der Tabelle begrenzt |
| #472 F3 (`Rhythm` kippt) | entfallen: `Rhythm` gibt es im Audiothread nicht |

„Entfallen“ gilt für das Programm. `HostAudio`, `OplScheduler` und `TopUpTimer` benutzt es nicht mehr; sie und ihre Tests entfernt Teil 4.
