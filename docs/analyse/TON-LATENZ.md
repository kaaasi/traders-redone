# Ton-Latenz: Bild → Effekt im Port (fix ton-latenz, #447)

Befund der Windows-Abschlussprüfung v0.9 (#429, Daten `kaaasi/traders-referenz` `windows-abschluss/v0.9/`): Effekte erklingen im
Port später nach dem Bild als in DOSBox 0.74-3. Hier: die Kette im Port aufgeschlüsselt, die Ursache belegt, die Messdaten
nachgerechnet und der Fix mit seinen Grenzwerten. **Belegt** heißt: Test oder Nachrechnung in dieser Sitzung; **vermutet**:
Herleitung ohne Messung auf dem Zielrechner.

## 1 Messdaten nachgerechnet (belegt)

Werkzeug `tools/dosbox/ton_lage.py` (neu): je Lauf Bildfolge (`bildfolgen/*-bildfolge.csv`, Wanduhr des Bildschirmmitschnitts)
und Systemton (`clips/*-loopback.flac`, Wanduhr des ersten Samples = Clipbeginn laut `clips.json`); Einsatz nach der Regel von
`ton_pruefen.py` in 1-ms-Blöcken; verglichen werden die letzten vier Bilder vor dem ersten Effekt des Bezugslaufs `dosbox-1`, die
in allen fünf Läufen vorkommen (gleicher Hash). Fenster = Clipfenster aus `clips.json`; Aufruf siehe §6. Versatz Bild → erster
Effekteinsatz in ms:

| Stelle | Bild | dosbox-1 | dosbox-2 | port-1 | port-ohne-1 | port-ohne-2 | Port mehr als DOSBox |
|---|---|---|---|---|---|---|---|
| Roboterkauf W0 | −1 | 3 | 5 | 128 | 97 | 101 | 94–125 |
| | −2 | 36 | 38 | 153 | 130 | 134 | 94–117 |
| | −4 | 86 | 96 | 203 | 188 | 176 | 90–117 |
| Fat Mike W0 | −1 | 175 | 179 | 296 | 264 | 247 | 72–121 |
| | −2 | 225 | 229 | 346 | 314 | 306 | 81–121 |

„Bild −1“ ist der letzte gemeinsame Bildwechsel vor dem Einsatz in `dosbox-1`. Der Mehrbetrag schwankt je **Lauf** (port-1 stets am
höchsten), kaum je Bild: Er ist ein fester Versatz des Laufs, kein Bildtakt-Effekt. Gegen die Tabelle in #429 (60–120 ms, „erster
Effekt nach Szenenbeginn“) ist die Richtung bestätigt, die Spanne etwas größer (vgl. #451 F1: dortige Fenster nicht festgehalten).

**DOSBox-eigene Kette** (ZMBV-Video mit DOSBox-eigener Tonspur, beide in Emulatorzeit, `clips/*-fatmike-zmbv.mkv`): Fat Mike
Bild −1 → Einsatz 97 ms (`dosbox-1`) bzw. 90 ms (`dosbox-2`). Am Bildschirm sind es 175/179 ms, die Ausgabekette von DOSBox
(Ton später als Bild, Tonpuffer minus Anzeige) also **78–89 ms** (`prebuffer=25`, `blocksize` 1024 und SDL-1.2-Puffer).
Für den Roboterkauf findet die Einsatzregel in der Vorbis-Tonspur des ZMBV-Clips den Effekt nicht sicher – nicht ausgewertet.
Nimmt man die Modellzeit des Ports gleich der von DOSBox an (gleiche Bildfolge; mit Rechenzeit belegt, ohne Rechenzeit nicht), ist die
Ausgabekette des Ports **ca. 150–206 ms** (Fat Mike 247–296 ms minus 90–97 ms).

## 2 Kette im Port vor dem Fix (belegt durch Code und Probe)

1. **Modell:** Das Bild, das einen Effekt auslöst, wird im selben Host-Update verarbeitet und mit dessen `Draw` gezeigt
   (`HostGame.Update`/`Draw`; mit Rechenzeit das Bild des Rücklaufs davor). Die Effektmaschine startet mit dem nächsten Timer-Tick
   (0–13,7 ms, wie im Original und in DOSBox). Mit Rechenzeit hält `HostSound.Defer` den Effekt bis zu seiner Stelle in der Arbeit
   (`RunDeferred`) – ebenfalls Modellzeit, keine Host-Latenz. Test `ToneLatencyTests.Effect_sounds_within_the_bound_after_its_frame`:
   Bild → erster OPL-Schreibzugriff 1,8 ms.
2. **OPL-Erzeugung:** `OplScheduler` setzt jede Schreibung auf `Sample(Tick) + Offset`; der Offset wurde einmal beim ersten Schreiben
   auf „Renderstelle + 3 × 1/60 s“ (2 205 Samples, 50 ms) verankert und nur bei Rückstand (Schreibung in der Vergangenheit) neu gesetzt
   oder ab „Renderstelle + 4 × Latenz + 100 ms“ (≈ 300 ms) zurückgeholt.
3. **Warteschlange:** `HostAudio` hielt je Update drei Puffer zu 1/60 s (2 205 Samples) in der SDL-Warteschlange
   (`SDL_QueueAudio`). Die Renderstelle liegt damit schon 33–50 ms vor der Abspielstelle – die 50 ms Latenz aus 2 kamen **obendrauf**.
4. **Gerät:** SDL nimmt 512 Samples (11,6 ms) je Abruf aus der Warteschlange, danach Treiber/System (WASAPI gemeinsam, ca. 10–30 ms,
   **vermutet**, nicht messbar ohne Tongerät).

**Ursache (belegt):** Zu 2 + 3 (zusammen 83–100 ms statt der nötigen Warteschlange allein) kommt jede Lücke im Gerät **auf Dauer**
dazu: Läuft das Gerät leer (Start, Fenster verschieben, Ruckler über 50 ms), spielt SDL Stille, die Renderstelle bleibt gegen die Uhr
zurück, der Offset bleibt – der Ton kommt danach um die Lücke später, bis 300 ms. Probe vor dem Fix (Gerät Sample für Sample, ohne
Geräte-/Systemanteil): 60 Hz 66,8 ms Tick → Gerät; nach einem Ruckler von 150 ms 166,8 ms **dauerhaft**; nach einem Start mit
200 ms erstem Update 250 ms dauerhaft. Das erklärt Größe und Streuung je Lauf in §1 (port-1 mit Rechenzeit startet langsamer).

## 3 Fix

- **Füllstandsregelung** (`HostAudio`): Die Warteschlange wird je Update auf ein Füllziel aufgefüllt (Samples, nicht ganze Puffer):
  längstes Update-Intervall der letzten 2 s + ein Gerätepuffer (`DeviceSamples`, von SDL gemeldet) + 256 Samples Reserve
  (`MarginSamples`, 5,8 ms) + Zuschlag. Damit holt das Gerät zwischen zwei Updates nie aus einer leeren Warteschlange.
  Intervalle über 100 ms gelten als Hänger (kein Takt) und zählen nicht. Läuft das Gerät trotzdem leer, +256 Samples Zuschlag
  (höchstens 2 048), nach je 10 s ohne Leerlauf −256. Grenzen: mindestens Gerätepuffer + Reserve, höchstens 100 ms (4 410 Samples).
- **Steuerung des Offsets** (`OplScheduler.Steer`, je Update): Eine Schreibung des aktuellen Ticks soll `Vorlauf` = Füllziel +
  128 Samples (`GuardSamples`) nach der Abspielstelle (Renderstelle − Warteschlange) liegen. Abweichungen gleitet der Offset mit
  höchstens 1 % der gespielten Samples aus (Tempoänderung der Schreibungen ≤ 1 %, unhörbar; Tonhöhe unberührt). Liegt der Ton mehr
  als 50 ms zu spät (Gerät war leer), springt der Offset samt der wartenden Schreibungen sofort: Der Ton überspringt, was der Hänger
  verschluckt hat, statt dauerhaft nachzulaufen (wie Bild und Spiel, die nach `HostGame.MaxStep` ebenfalls aufholen). Die
  Reihenfolge der Schreibungen bleibt (Ziele fallen nie). Die bisherige Vorwärtskorrektur entfällt mit Steuerung.
- **Tick des Updates:** `HostGame` übergibt den neuesten Ton-Tick (ohne Rechenzeit der Host-Tick, mit Rechenzeit
  `ProgramHost.SoundTick`, der Tick der Modell-Interrupts) und das echte Update-Intervall.
- **Unverändert:** Kern, Effektmaschine, Musiktreiber, Tonfolge, Zufall `DS:10D2`, Spielablauf, Bildzeitachse (nur `src/Traders.App/Audio/`,
  `HostGame`, eine lesende Eigenschaft in `ProgramHost`). Gerätepuffer bleibt 512 (langsame Rechner).

## 4 Ergebnis (belegt, Simulation; `ToneLatencyTests`)

Gerät nimmt 512 Samples je Abruf; Versatz Tick → Gerät ohne Geräte-/Systemanteil:

| Lage | vorher | nachher | Unterläufe nachher |
|---|---|---|---|
| 60 Hz | 66,8 ms | 39–50 ms (Vorlauf 1 630 Samples) | 0 |
| 120 Hz (Messrechner) | 58,4 ms | 31–42 ms (Vorlauf 1 263) | 0 |
| 59 Hz | – | 39–51 ms | 0 |
| Ruckler 150 ms nach 10 s | danach 166,8 ms dauerhaft | ein Sprung, danach im Band (≤ 62 ms) | nur im Ruckler |
| Start mit 200 ms | 250 ms dauerhaft | nach < 3 s im Band | 0 |
| Gerätetakt ±0,2 % | langsameres Gerät: wächst bis zur Grenze ≈ 300 ms (Code, nicht gemessen) | 39–52 ms | 0 |
| langsamer Rechner (16–50 ms, jedes 40. Update 90 ms) | – | 68–117 ms (Füllziel 100 ms) | nur in den ersten 2 s |

Mit der echten Effektmaschine (T.EXE, Effekt 1, 60 Hz): Bild → Effekt am Gerät **46,6 ms** (2 056 Samples), davon Modell 1,8 ms
und Host 44,2 ms.

**Erwartung auf dem Messrechner (vermutet):** Ausgabekette Port ≈ 31–50 ms + Gerät/System 10–30 ms = 41–80 ms gegen DOSBox
78–89 ms (§1): nicht größer als DOSBox. Gegen vorher (150–206 ms) etwa 100–130 ms früher. **Nicht ausgeführt:** Messung mit
echtem Tongerät (Arbeitsumgebung ohne Ton) – Nachmessung nach §6.

## 5 Grenzen und Restrisiken

- Der Versatz hängt am längsten Update der letzten 2 s: Ein Rechner mit 30 ms Updates bekommt ≈ 30 ms mehr Versatz (gewollt: lieber
  später als Aussetzer).
- Phase der Gerätabrufe gegen die Updates: ±1 Gerätepuffer (11,6 ms) und ±1 Tick (13,7 ms) Streuung des Versatzes; nach einem
  Ruckler kann er sich im Band neu einpendeln.
- Ein Sprung nach einem Hänger verkürzt die gerade klingende Note um die Sprunglänge (einmalig, wie das Aufholen des Bildes).
- `TRADERS_TON_LOG=1` zeigt alle 10 s Leerlauf, Sprünge, Füllziel, kleinsten Füllstand, Vorlauf und Abweichung.

## 6 Nachmessung (Windows, lokal)

Wie die Abschlussprüfung (#444/#451; Fenster und Optionen festhalten): Paket vom PR-Head bauen, dann

```
py -3 tools/dosbox/aufnahme.py port --name port-fix-1 --folge tools/dosbox/folgen/windows-abschluss.txt --paket <entpacktes paket> \
      --bereich 640,340,640,400 --ausgabe <ordner> --ffmpeg <ffmpeg.exe> --loopback <loopback.exe> -- --scale 2
py -3 tools/dosbox/bildfolge.py <ordner>/port-fix-1.mkv --ffmpeg <ffmpeg.exe>
py -3 tools/dosbox/ton_lage.py --ffmpeg <ffmpeg.exe> --bilder 4 --json <ordner>/lage-laden.json \
      dosbox-1=<ref>/bildfolgen/dosbox-1-bildfolge.csv,<ref>/clips/dosbox-1-laden-loopback.flac,1797706826.217,1797706826.217,1797706838.883 \
      port-fix-1=<ordner>/port-fix-1-bildfolge.csv,<ordner>/port-fix-1-loopback.wav,json,<von>,<bis>
py -3 tools/dosbox/ton_pruefen.py <ordner>/port-fix-1-loopback.wav --start json --fenster laden=<von>,<bis> fatmike=<von>,<bis>
```

`<ref>` = `traders-referenz/windows-abschluss/v0.9`; `<von>,<bis>` = Epoche des Roboterkaufs W0 bzw. Fat Mike W0 im neuen Lauf
(Bildfolge: erster Bildwechsel der Szene − 0,5 s bis + 10 s). Abnahme: Mehrbetrag gegen `dosbox-1` bei Bild −1 bis −4 ≤ 0 ms
(Toleranz ±15 ms für Gerätepuffer und Tick), Aussetzer und Knacken nicht mehr als in DOSBox, `TRADERS_TON_LOG=1`: Leerlauf 0 nach dem Start.
Fenster, Optionen und Ergebnisse in die Daten-PR (`daten/…`, Leitstelle) und in #447.
