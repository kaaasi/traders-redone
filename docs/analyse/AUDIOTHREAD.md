# Audiothread: Ton, Effekte und Musik außerhalb des Spielthreads (#475)

Stand 24.12.2026, Spur `umbau/audiothread`, gemergt mit PR #476 (`7b662f4`). **Unter Windows auf zwei Rechnern gemessen und gehört: §9.**
„Belegt“ heißt in §1 bis §8: in Simulation oder Test gemessen. Vergleichsstand ist überall `de78ddc` (`main` mit #472 und #473), wo der Spielthread die
Warteschlange füllte; Befund und Geschichte dieser Ausgabe: [TON.md](TON.md) §8.

## 1. Ergebnis

- **Kein Leerlauf** bei Arbeit im Update bis 100 ms, bei 60 und 120 Hz (vorher 393 Unterläufe in 30 von 52 Mustern), auch auf dauernd langsamen
  Rechnern und nach Stockungen. Musik und laufende Effekte behalten ihren Takt.
- **Im ruhigen Spiel ist der Ton nicht früher als vorher, sondern je nach Wecker des Threads 0 bis 17 ms später** (Schub-Gerät, Median; höchstens 81 ms, DOSBox-Kette 73–84 ms, ungeeicht, siehe TON.md §8.1). Der
  Toneinsatz beim Laden hängt damit vom Wecker ab (§8.3). Unter Windows liegt er im Ziel (§9).
- **Neue Anweisungen bleiben an den Spielthread gebunden.** Ein Effekt, der in langer Arbeit entsteht, kommt um diese Arbeit später, wie vorher und
  zusammen mit seinem Bild. Bei gehäufter langer Arbeit rückt er gegen die laufenden (§8.4).
- **Der Start dauert länger** (Musiktabellen, §7).
- Kern, Zufall und Bildzeitachse hängen nicht am Audiothread und sind bitgleich.

## 2. Probe

`tests/Traders.Tests/Audio/AudioThreadProbe.cs` (lokal, nicht in der CI). Die ersten zwei Minuten des Ports mit Rechenzeit (Vorspann, Menü,
Woche 0 mit Roboterladen; Tasten wie `SoundLatencyProbe`) werden einmal aufgezeichnet: jeder Tick, jede Tonanweisung, jede OPL-Schreibung mit
ihrem Bild. Dann spielt dieselbe Aufzeichnung über ein simuliertes Fenster (Update beginnt an einem Bild der Anzeige, arbeitet, das nächste
beginnt am ersten Bild danach; übliche Arbeit 1–3 ms) in den echten `AudioThread` an einem simulierten Gerät (`SimulatedSdlDevice`). Anweisungen kommen am
Ende der Arbeit an (ungünstigster Fall).

Annahmen (Vergleich mit Windows: §9): Der Thread wartet 5 ms und wacht **0–15 ms zu spät** auf (gleichverteilt; Windows-Zeitgeber ohne
erhöhte Auflösung), zum Vergleich 0–2 ms. Gerät gleichmäßig (256 Samples) oder in WASAPI-Schüben (441, Wecken bis 3 ms später). Nicht
simuliert: Rechenlast auf dem Audiothread, Speicherbereinigung (hält auch ihn an).

```bash
TON_THREAD_OUT=<ordner> TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --filter AudioThreadProbeRuns   # ≈ 50 s
# TON_THREAD_WECKER=0.002 | TON_THREAD_WARTEN=0.005 | TON_THREAD_INTERVALL=15 | TON_THREAD_LAEUFE=3 | TON_THREAD_SEKUNDEN=120 | TON_THREAD_NAME=…
```

**Grenzen der Aussage:** eine Partie, zwei Minuten, simuliertes Gerät. Die Zahlen zeigen die Mechanik; wie der Wecker unter Windows wirklich läuft,
steht in §9.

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

**Was sonst noch hineinspielt.** Ein Stück beginnt nicht immer gleich, es übernimmt vom vorigen:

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

## 4. Aufbau und Regeln

### 4.1 Aufteilung

```
Spielthread                                            Audiothread
Kern → SoundCommand → GameSound                        SoundPlayer: FxMusicDriver, EffectMachine
        MusicSchedule, stumme EffectMachine              → OPL-Schreibungen → OplStream → SDL-Warteschlange
        LastInterrupt, PlaybackState                    ToneClock: eigener Tick ↔ Sample
              └────────── Anweisungswarteschlange ──────────┘   (einzige gemeinsame Stelle)
```

- **`GameSound`** (Spielteil) beantwortet, was das Spiel aus dem Ton zurückliest: Musikzustand (`ProgramSound`, `SoundStep`, `TypewriterClicks`) aus `MusicSchedule`,
  Interruptlänge für `ComputingTime.TimerTick` aus `MusicSchedule` und einer stummen Effektmaschine. Die gibt es nur mit Rechenzeit, ihre Schreibungen werden
  sofort verworfen. `Defer`/`RunDeferred` bleiben hier; erst die *ausgeführte* Anweisung geht mit ihrem Tick hinaus. Er hält keinen `FxMusicDriver` (Test).
- **`SoundPlayer`** (hörbar) hält Musiktreiber und Effektmaschine und kennt nur `SoundInstruction` und Ticks. Musik und Effekte bleiben in *einem* Thread, weil die
  Reihenfolge am OPL zählt.
- **`AudioThread`** enthält alle Regeln in `Wake()`, ohne Thread aufrufbar. **`ToneClock`** setzt eigene Ticks in gleichem Abstand; `Shift` = eigener Tick − Tick des Spiels.
- **`HostLoop`** ist alles aus `HostGame`, was ohne Fenster geht: Uhr, Bilder, Ton. `Load` öffnet das Gerät, startet den Thread und wartet auf die Musiktabellen;
  `Update` setzt zuerst eine Zeitmarke, dann laufen Ticks und Bilder. `HostSound.HandOver` gibt Spieler und Warteschlange ab, danach kommt der Spielthread nicht mehr an
  den Spieler. Ein Update vor `Load` ist eine Ausnahme.
- **`MusicFiles`** liest `FXDRIVER.EXE` und die drei Stücke einmal beim Start; danach öffnet niemand mehr eine Datei.

### 4.2 Anweisungswarteschlange

`ConcurrentQueue`, ein Schreiber, ein Leser, kein Warten im Spielthread, nur unveränderliche Werte: **Anweisung** (Tick, nach dem sie kam; `SoundCommand`; aufgelöster
Dateiname) und **Zeitmarke** (je Update: `HostClock.Clocks` mit Zeitstempel). Zurück geht nichts, was das Spiel auswertet, nur `AudioThreadState`, eine
unveränderliche Kopie der Zähler für Ton-Log und Fehlermeldung.

Dritte Nachricht seit #486: **Anhalten** (`SoundHold`, Beginn und Ende mit Zeitstempel) für den Fehlerbericht mit F12. Beim Beginn nimmt der Thread die Füllung vom Gerät
zurück bis auf 5 ms, in denen der Ton ausgeblendet wird; beim Ende gibt er erst so viel Stille hin, wie das Gerät inzwischen gespielt hat, dann den Rest, eingeblendet. Jedes
Sample wird genau einmal gespielt. Die Zeit dazwischen fehlt in der Zeit des Threads wie in der des Spiels.

Vierte Nachricht seit #502: **Zustand der Menümusik** (`MenuMusicState`), nur bei einer Änderung. Sie behält ihren Platz zwischen den Anweisungen, ändert aber deren Verzug nicht.
Dazu ein zweiter Musiktreiber mit eigenem OPL2 nur für das Menü (`TON.md` §9).

- **Der Ton bleibt so weit hinter dem Spiel wie vorher,** auch nach vielen Meldungen: im Mittel auf rund 2 ms, in einer einzelnen Sekunde auf 15 ms, denn das Gerät läuft in anderer Phase
  weiter und der Ton folgt ihm mit höchstens 1 %. Diese neue Phase zählt nicht als Schub (`ToneClock.Resume`). Keine verspätete Anweisung, `Shift` unverändert (Simulation mit gleichmäßigem
  und Schub-Gerät, 25 Startwerte, Meldungen im Abstand von 1 bis 10 s Spielzeit; Wächter: `AudioThreadHoldTests`).
- **Grenze:** Bei 100 Meldungen im Abstand von 0,2 s Spielzeit am Schub-Gerät kommt die Nachführung nicht mehr mit; `Shift` änderte sich in 17 von 25 Läufen, ab 0,5 s in keinem.
- **Warum Stille und kein Abzug:** Ohne Ausgleich ist das Gerät nach jeder Meldung um die Blende voraus, der Ton kam bis 25 ms später (Review #487, F4). Zieht man die Blende nur in
  `ToneClock.Device` ab, bleibt das Gerät voraus, und der Ton rückt mit jeder Meldung 5 ms näher an das Spiel: nach 30 Meldungen 146 ms, mit verspäteten Anweisungen.

### 4.3 Zeitabgleich Tick ↔ Gerätezeit

- Der Audiothread zählt eigene Ticks in gleichem Sampleabstand (Rate · 4000h / 1 193 182). Eine Anweisung „nach Tick t“ läuft unmittelbar vor Tick t + 1, jeder vierte
  Tick geht an die Musik.
- Tick t liegt um den **Vorlauf** = Füllung + Schub + Frist hinter der gleichmäßigen Position des Geräts zur Host-Zeit von t. Die Füllung deckt nur noch die längste
  Wartezeit des Threads, die Frist, wie spät eine Anweisung üblicherweise kommt.
- Gleichmäßige Position: unterste Lage (genommene Samples − Zeit) der letzten Sekunde; Schübe verschieben sie nicht.
- Nachführen: Ticks bis 1 % enger oder weiter, anteilig zur Abweichung. Ab 1,5 Ticks (20 ms) ändert sich `Shift`, die Ticks laufen gleichmäßig weiter; das gilt für
  verlorene Zeit des Spiels (Update > 0,25 s) ebenso wie für Leerläufe. Die Musik springt nie.

### 4.4 Regeln

| Fall | Regel |
|---|---|
| Anweisung rechtzeitig | vor Tick t + 1; Schreibfolge gleich der im Spielthread (Test) |
| verspätet | vor dem nächsten noch nicht erzeugten Tick, nie verwerfen, Reihenfolge bleibt |
| Folgende nach einer verspäteten | behalten ihren vollen Abstand zu ihr; aufgeholt wird in einer Pause ab 0,5 s (höchstens deren Hälfte) oder nach 10 s ohne neue Verspätung (dann höchstens ein Viertel des Abstands), §8.4 |
| Stopp, Musikwechsel | gewöhnliche Anweisungen, keine Vorfahrt. Ein verspäteter Stopp lässt die Musik so viele Ticks länger laufen; das nächste Stück kann dadurch in einem anderen Untertakt beginnen als im Spielthread (§3), hörbar höchstens die erste Zeile. Rechenzeit unberührt |
| Musikdatei fehlt | kein Musiktreiber (Vektor 0) wie ohne `FXDRIVER.EXE`, `[APPROX]` |
| Pause, Fenster verschoben | Das Spiel hat keine eigene Pause. Steht das Fenster, spielt der Ton weiter (im Original lief der Zeitgeber ebenso). `[APPROX]` |
| Spielstand laden | keine Sonderregel, der Tonzustand wird nicht gespeichert |
| Programmende | Flagge setzen, Thread wecken, höchstens 1 s `Join`, erst dann Gerät schließen; endet er nicht, bleibt das Gerät offen (Hintergrundthread). Kein Ausspielen der Warteschlange |
| kein Tongerät | kein Thread, Anweisungen werden verworfen; der Spielteil läuft gleich, also dieselbe Bildzeitachse |
| Fehler im Audiothread | fangen, einmal melden, stumm weiter; nie das Spiel beenden |
| `--ohne-rechenzeit` | Ticks aus `HostLoop` vor dem Bild; `MusicSchedule` weiter nötig (Zustand), stumme Effektmaschine nicht |

**Rückfall**, falls der Wecker unter Windows schlecht ist (nach Nachmessung 4 nicht nötig, §9): SDL-Rückruf statt Warteschlange (das Gerät weckt selbst). SDL2 stellt den Windows-Zeitgeber nach unserem
Kenntnisstand auf 1 ms (nicht geprüft), dann gälte eher die Spalte „bis 2 ms“.

## 5. Tests

Alle Regeln laufen deterministisch über `Wake()` mit simulierter Uhr und simuliertem Gerät; die meisten Tests brauchen keine Originaldaten.

| Test | prüft |
|---|---|
| `AudioThreadTests` | kein Unterlauf und feste Notenabstände bei 20–100 ms Arbeit (60 und 120 Hz, einzeln und gehäuft), auf dauernd langsamen Rechnern, bei wiederkehrenden Stockungen, Ladephasen und einer Pause von 10 s; ruhiges Spiel ≤ 84 ms ohne Verspätung; Abstandsregel; Stockungen bleiben nicht im Verzug; Anweisungen vor der Uhr des Spiels warten; Schub 30 s gehalten; Gerät bis 16 % neben der Uhr; Fehlerfall, Ende, Ton-Log; ein Test mit echtem Thread (nur Invarianten, keine Zeiten). Mit Originaldaten: gleiche OPL-Schreibungen in denselben Ticks (50 s); Folge der Windows-Prüfung über 200 s ohne Leerlauf, ≤ 84 ms |
| `AudioThreadSoundTests` | die Samples: Ton an der Stelle seines Ticks, Reihenfolge der Schreibungen, Schlüssel aus und an im selben Tick |
| `HostLoopTests` | Verdrahtung; 40 s Programm mit Audiothread, ohne Tongerät und allein: Datensegment samt `DS:10D2`, Bildzeit, Interruptlänge und Musikzustand gleich |
| `HostSoundSplitTests` | Spielteil gegen das ungeteilte `HostSound` von `de78ddc` (`HostSoundBeforeSplit`): vier ganze Partien, mit und ohne Rechenzeit |
| `MusicScheduleTests` | Musiktabelle gegen den Treiber, Takt für Takt (§3) |
| `HostSoundSdlTests` | Samples bitgleich über SDL, Audiothread über SDL, kein Gerät |

## 6. Umsetzung in Teilen

| Teil | Inhalt | Head |
|---|---|---|
| 1 | Probe, Musiktabelle, Entwurf | `a6f01ac` |
| 2 | Trennung in `GameSound` und `SoundPlayer`, noch ohne Thread | `14dc973` |
| 3 | `AudioThread`, `ToneClock`, `HostLoop`, Ton-Log | `8c4913b` |
| 4 | frühere Regelung und ihre Tests entfernt, noch gültige Aussagen auf den Audiothread übertragen, Doku; am Ton keine Änderung (§8.3) | – |

## 7. Startzeit

Die Tabellen entstehen parallel im Hintergrund, `HostLoop.Load` wartet vor dem ersten Bild darauf. Wer sie früher braucht, wartet dort: Der Ablauf hängt nie vom Rechner
ab. Im ersten Bild gewartet, wäre es eine Stockung über `MaxStep` gewesen (gemessen ≈ 270 ms).

Bis zum ersten Bild des Programms (Prüfrechner mit 2 Kernen, Xvfb, SDL `dummy`, je 10 Starts, Median): 333 → 581 ms; auf einen Kern
beschränkt ≈ 0,35 → ≈ 1,0 s (je 3 Starts). Die Tabellen brauchen dabei 424 ms. Unter Windows rund 0,2 s (PC)
bzw. 0,4 s (NUC) länger, §9.

## 8. Konstanten, Messwerte, Ton-Log

### 8.1 Preis

Gegen Nachmessung 3 (120 Hz) kommen rechnerisch 0 bis +11 ms hinzu (Median im ruhigen Spiel, Schub-Gerät: 59 → 59 bzw. 70 ms), an beiden Messstellen gleich:

| spätester Lauf | DOSBox | Nachmessung 3 | Wecker bis 2 ms (+0) | Wecker bis 15 ms (+11) |
|---|---:|---:|---:|---:|
| Laden `20d9b6336fee` | −20 / −10 ms | −25 ms | −25 ms | **−14 ms**, zwischen den DOSBox-Werten |
| Fat Mike `2754c78be798` | +175 ms | +170 ms | +170 ms | **+181 ms, Ziel um 6 ms verfehlt** |

Mit schlechtem Wecker ist das Ziel also bei Fat Mike rechnerisch nicht erreicht (Review #476 F2). Gemessen: §9; alle Werte
dieser Tabelle hängen am ungeeichten Zeitanker.

### 8.2 Host-Wahlen (`[APPROX]`)

| Punkt | Wert | Grund |
|---|---|---|
| Wecken | alle 5 ms, Priorität über normal | eine Geräteperiode ist 5,8 ms |
| Nachführen | bis 1 %, anteilig; ab 1,5 Ticks `Shift` | Mit einem Totband lagen die Ticks bis 6 ms neben ihrem Platz, einzelne Anweisungen kamen dadurch zu spät |
| Frist | Median der letzten 64 Abstände der Updates (höchstens 50 ms) + 6 ms: 22,7 ms bei 60 Hz, 14,3 ms bei 120 Hz | Bilder der Rechenzeit enden bis 22,6 ms nach ihrem Tick. Ruhiges Spiel: 5 von 10 656 Anweisungen verspätet mit + 3 ms, 1 mit + 6 ms |
| Füllung | gemessene längste Wartezeit der letzten 30–40 s, mindestens 10, höchstens 35 ms, am Anfang 20 ms; dazu Schub und eine Periode | längere Wartezeiten sind Stockungen des Rechners |
| Schub | größter Vorsprung des Geräts innerhalb 0,1 s, 30–40 s gehalten, höchstens 0,1 s | über 1 s zählte der Gangunterschied der Uhren als Schub (SDL `dummy` läuft 16 % zu schnell) |
| Vorlauf | steigt sofort, fällt mit 0,5 % der Zeit | die Ticks folgen ohne Sprung |

Warum die Frist dem Takt des Fensters folgt (Teil 1, feste Frist, Schub-Gerät, ruhiges Spiel; Tick → hörbar Median / verspätete Anweisungen von 2664):

| Frist | Wecker bis 15 ms: 60 Hz | 120 Hz | Wecker bis 2 ms: 60 Hz | 120 Hz |
|---:|---|---|---|---|
| 0 | 60 ms / 369 | 60 ms / 86 | 42 ms / 562 | 42 ms / 181 |
| 10 ms | 70 ms / 16 | **70 ms / 0** | 52 ms / 33 | **52 ms / 0** |
| 20 ms | **80 ms / 0** | 80 ms / 0 | **62 ms / 0** | 62 ms / 0 |

### 8.3 Probe

Wie §2 (3 × 120 s je Zeile). Zellen: `de78ddc` → Audiothread mit Wecker bis 15 ms zu spät, in Klammern bis 2 ms. Die Zahlen für
`de78ddc` lassen sich seit Teil 4 nicht mehr nachrechnen, die damalige Ausgabe ist entfernt (letzter Stand mit beiden: `8c4913b`). Schub-Gerät:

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
- **Nach dem Aufräumen (Teil 4) gleich:** Die Ausgabe von `AudioThreadProbeRuns` stimmt in allen 52 Zeilen des Audiothreads Zeichen für Zeichen mit `8c4913b` überein,
  ebenso nach dem Fixlauf zum Review #476 (nur Tests, Kommentare und Doku; Wecker bis 15 und bis 2 ms).
- **Ruhiges Spiel ≤ 84 ms**: höchstens 81 ms (Schübe, 60 Hz, schlechter Wecker). Aber **höher als bisher**: Median 79 statt 62 ms bei 60 Hz, 70 statt 59 ms bei
  120 Hz, mit gutem Wecker 68 und 59 ms. Was das für Laden und Fat Mike heißt: §8.1.
- **Musik nie verschoben.**

### 8.4 Gehäufte lange Arbeit

Verschobene Effektpaare über alle 52 Zeilen: 2134 auf `de78ddc`, 3829 mit der ersten Regel („ein Viertel aufholen“), **1010** mit der gebauten Regel. **Nicht ganz erreicht** ist „nicht stärker verschoben als bisher“:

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

### 8.5 Am Programm gemessen, Ton-Log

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

**`Leerlauf` heißt „Warteschlange leer vorgefunden“, nicht „Lücke im Ton“** (Review #476 F3): Das Gerät kann die letzten Samples gerade erst geholt haben. Eine Stunde ruhiges
Spiel, Schub-Gerät, Wecker bis 15 ms, sechs Startwerte: 4 / 3 / 2 / 1 / 0 / 2 Einträge, aber **0** Unterläufe des Geräts (kurzer Fall als Test: `An_empty_queue_need_not_be_a_gap`).

- **`gedeckt` in der Ereigniszeile hilft nicht beim Trennen:** Es gilt ab diesem Aufwachen und enthält dessen Wartezeit schon, ist also bis 35 ms nie kleiner – auch bei einer echten
  Lücke (`The_covered_wait_after_a_gap_includes_its_wait`).
- Vergleichen mit `gedeckt` der **10-s-Zeile davor**: War die Wartezeit nicht länger (so alle elf Einträge oben, die eine solche Zeile haben), ist es wahrscheinlich ein
  Fehlalarm, sonst offen: nur die Aufnahme zeigt es (Nachprüfung #481 N1).
- Sicher ist nur die Aufnahme: an der Stelle jedes Eintrags nachsehen.

### 8.6 Befunde aus den Reviews

Nummern nach dem geprüften PR. Reviews: #472 → #477, #473 → #478, #476 → #480 und Nachprüfung #481. Alle Punkte sind behoben oder entfallen.

| Befund | Stand |
|---|---|
| #473 F1 (Lücken bei 60 Hz ab ≈ 34 ms) | behoben: in der Simulation (8.3) und unter Windows, 0 Leerläufe bei 60 Hz (PC) und 59 Hz (NUC, Updates bis 137 ms), §9 |
| #473 F2 (Verdrahtung ohne Test) | behoben: `HostLoop`, `HostLoopTests` |
| #473 F3, #472 F2 (überholte Texte) | entfallen: Klassen und Texte sind entfernt, TON.md §8 ist gekürzt |
| #472 F1 (Übergang in eine langsame Phase) | entfallen: Die Füllung hängt nicht mehr von der Länge der Updates ab. Test: Wechsel zwischen 60 Hz und 70 ms ohne Leerlauf |
| #472 F3 (Takterkennung kippt) | entfallen: gibt es nicht mehr |
| #476 F1 (Abstandsregel nach 10 s Spiel ungetestet) | behoben: `Instructions_behind_a_late_one_keep_their_distance` läuft nach 12 s statt 2 s |
| #476 F2 (Risiko bei Fat Mike fehlt) | ergänzt: §8.1, §9 |
| #476 F3 (`Leerlauf` ist nicht immer eine Lücke) | ergänzt: §8.5, §9, Kommentare; zwei Tests |
| #481 N1 („sonst wahrscheinlich eine Lücke“) | berichtigt: §8.5; §9 enthält die Aussage nicht |

## 9. Windows-Nachmessung

**Nachmessung 4** (Aufnahmen 22.12.2026, Hör- und Handtest 24.12.2026) auf `8c4913b`; sie gilt für den gemergten Stand (Nachprüfung #481: am Ton nichts geändert).
Ergebnis: Ziel erreicht (Auswertung der Leitstelle in #465, 24.12.2026). Berichte in `kaaasi/traders-referenz`, `windows-abschluss/v0.9/nachmessung-4/`
(`pc/README.md`, `nuc/README.md`). **PC:** OptiPlex 3080, i5-10500T, drei Läufe bei 120 Hz, zwei bei 60 Hz. **NUC:** NUC6CAY, Celeron J3455, 59 Hz.

| | Ziel | Nachmessung 3 (PC, 120 Hz) | PC 120 Hz | PC 60 Hz | NUC 59 Hz, **geeicht** |
|---|---|---|---|---|---|
| Laden `20d9b6336fee`, ms | ≤ −20 / −10 (DOSBox) | −39 / −47 / −25 | −85\* / −49 / −108\* | −81 / −72\* | −15 / −20 / ≈ −24\* |
| Fat Mike `2754c78be798`, ms | ≤ +175 (DOSBox) | +160 / +150 / +170 | +110 / +155 / +95 | +100 / +130 | +165 / **+185** / +165 |
| `Leerlauf` im Ton-Log, auch beim Start | 0 Lücken | 5 / 6 / 4, keine hörbar | 0 / 0 / 0 | 0 / 0 | 0 in sechs Läufen und im Hörtest |
| längste Wartezeit im Spiel, ms | – | – | 7,6 / 7,2 / 7,3 | 7,8 / 7,3 | 9,2–15,7; ohne Bildaufnahme 8,5 |
| mittlere Wartezeit, ms | 5 (Soll) | – | 5,4–5,5 | 5,5 | 5,3–5,4 |
| verspätete Anweisungen im Spiel | nur bei langen Updates | – | 1 / 0 / 2, höchstens 1 Tick | 4 / 2, höchstens 1 Tick | 1–7 je Lauf, höchstens 2 Ticks |
| Vorlauf im Spiel | – | – | 59 ms | 67 ms | 66–73 ms |
| längstes Update im Spiel, ms | – | 42–46, einmal 66 und 145 | 40,4 / 43,6 / 22,6 | 38,2 / 42,1 | 120–137 |
| Hörtest des Nutzers | ohne Befund | ohne Befund | ohne Befund | ohne Befund | ohne Befund |

\* Bezugsbild nicht aufgenommen, Zeitpunkt aus Nachbarbildern bestimmt (PC: Fehler in der Gegenprobe höchstens 9 ms).

- **Messfehler des Zeitankers (#451):** `tools/dosbox/aufnahme.py:89` liest die Wanduhr, wenn ffmpeg das erste Bild *verarbeitet*. Dessen Anlaufzeit verschiebt alle Bilder eines Laufs
  nach hinten, der Ton erscheint um denselben Betrag **zu früh**. Auf dem NUC waren es 189, 33 und 75 ms (Farbmarken gegen die Wanduhr); diese Werte sind oben abgezogen.
  **Nicht geeicht sind die Absolutwerte der Nachmessungen 1 bis 4 auf dem PC und die DOSBox-Werte**, also auch das Ziel. Wie groß der Fehler dort ist, ist unbekannt. Weil er je Lauf
  anders ausfällt, sind auch Vergleiche zwischen diesen Läufen nur grob.
- **Frei von diesem Fehler** ist der Abstand Fat Mike − Laden im selben Lauf: DOSBox 195 / 185 ms, Nachmessung 3 199 / 197 / 195, PC 195 / 204 / 203 / 181 / 202, NUC 180 / 205 / ≈ 189.
  Auf dem PC streuen Laden und Fat Mike um rund 60 ms, ihr Abstand nur um 23 ms. Vermutlich kommt der Ton beim Laden auf dem PC deshalb scheinbar früher als in §8.1 erwartet;
  belegen kann das nur ein geeichter Lauf dort.
- **Fat Mike auf dem NUC** liegt einmal 10 ms über dem Ziel, innerhalb der Unsicherheit von rund einem Monitorbild (17 ms). Das wahre Ziel liegt eher höher, weil auch der Ton von DOSBox
  zu früh erscheint. Sicher ist: kein Rückstand von mehr als 30 ms gegen die DOSBox-Werte.
- **Wecker:** Auf dem PC gilt am ehesten die Spalte „bis 2 ms“ aus §8.3. Der NUC liegt zwischen beiden Spalten, beim Start wartet der Thread dort bis 39 ms, ebenfalls ohne Leerlauf.
- **Außerhalb des Spiels:** auf dem PC je Lauf 1 bis 2 verspätete Anweisungen beim Start (höchstens 5 Ticks) und eine beim Übergang vom Menü ins Spiel (höchstens 3 Ticks).
- **Fenster verschieben:** Die Musik läuft weiter, die Tonuhr wird versetzt (PC 159 und 20 Ticks, NUC von 23 auf 168 Ticks), kein Leerlauf. Im Hörtest auf dem NUC
  gab es 7 verspätete Anweisungen, höchstens 5 Ticks.

**Startzeit und Beenden** (Median, Starts abwechselnd; „erstes Bild“ ist auf beiden Rechnern verschieden bestimmt):

| | `main` `de78ddc` | `8c4913b` |
|---|---:|---:|
| PC, Prozessstart → `dd3de02cec0d` (je 6 Starts) | 976 ms | **1178 ms** |
| NUC, Prozessstart → erstes Bild (je 8 Starts) | 1839 ms | **2256 ms** |
| Fenster schließen → Prozessende, PC / NUC | 0,18 / 0,30 s | 0,18 / 0,30 s |

Der Start dauert also rund 0,2 s (PC) bis 0,4 s (NUC) länger. Auf dem NUC entsteht die Mehrzeit, bevor das Fenster erscheint. Die Ursache wurde dort nicht untersucht; die Tabellen (§7) liegen nahe.

**Startzeit** aus der Aufnahme: Zeit des ersten Bilds `dd3de02cec0d` in `<lauf>-bildfolge.csv` − „Start Epoche“ in `<lauf>-protokoll.tsv`. Das Bild steht in den neun Läufen
vor Nachmessung 4 am Anfang (939–1051 ms).

**Kurzaufruf** der Nachmessung 4 (ausgeführt; für eine Wiederholung zuerst den Zeitanker eichen, #451; `<head>` = Head des PR, am Ton gleich `8c4913b`, §8.3):

> Repo kaaasi/traders-redone. Lokale Windows-Nachmessung 4, Ton mit Audiothread (#465, #475), auf PR #476 Head `<head>`. Ablauf, Fenster und Auswertung wie
> `windows-abschluss/v0.9/nachmessung-3/README.md` (kaaasi/traders-referenz), Ziele und Vergleichswerte in `docs/analyse/AUDIOTHREAD.md` §9. Paket wie Job `win-x64` aus diesem Head.
> **Rechner 1** (wie bisher), Anzeige 120 Hz: drei Läufe `port-thread-1..3` mit `set TRADERS_TON_LOG=1` und `py -3 tools/dosbox/aufnahme.py port --name <lauf>
> --folge tools/dosbox/folgen/windows-abschluss.txt --paket <paket> --bereich 640,340,640,400 --ausgabe <ordner> --ffmpeg <ffmpeg.exe> --loopback <loopback.exe> -- --scale 2`.
> Danach ein Lauf `port-thread-60hz` mit der Anzeige auf 60 Hz, sonst gleich (bei 60 Hz ist nicht jedes Spielbild sichtbar: Versatz nur werten, wenn das Bezugsbild aufgenommen ist).
> **Rechner 2** (langsamer, falls vorhanden, möglichst mit 60-Hz-Anzeige): ein Lauf `port-thread-langsam`; geht die Aufnahme dort nicht, reicht
> `cmd /c "set TRADERS_TON_LOG=1&& Traders.exe --scale 2 > port-thread-langsam-port.txt 2>&1"` mit etwa 10 min Spiel samt Laden und Fat Mike.
> **Auswerten:** Versatz an `20d9b6336fee` und `2754c78be798` gegen DOSBox (−20/−10, +175 ms) und Nachmessung 3 (−39/−47/−25, +160/+150/+170); Startzeit nach §9; aus dem Ton-Log
> (Format AUDIOTHREAD.md §8.5, `tonlog.py` aus Nachmessung 3 liest nur das alte und ist anzupassen): Leerläufe beim Start und im Spiel, längste und mittlere Wartezeit je 10-s-Zeile
> (`gedeckt` daneben); zu jedem `Leerlauf` Wartezeit und `gedeckt` der 10-s-Zeile davor und in der Aufnahme nachsehen, ob dort wirklich eine Lücke ist (§8.5: der Eintrag allein
> kann ein Fehlalarm sein); verspätete Anweisungen mit Ticks und Updatelänge, Füllung, Schub, Vorlauf, Frist, Versatz der Tonuhr, längstes Update.
> **Hörtest** (Nutzer): drei Läufe vollständig und Ausschnitte um jeden Leerlauf; dazu von Hand im Vorspann das Fenster 5 s lang mit der Maus verschieben – die Musik soll ohne
> Aussetzer weiterlaufen, danach sollen Effekte wieder zum Bild passen.
> Ablage im Referenz-Repo `windows-abschluss/v0.9/nachmessung-4/` per PR (`daten/…`), Ergebnis als Kommentar in #465. Am Code nichts ändern.
