# Nachprüfung PR #476 – Umbau Audiothread (#475), Fixlauf zu F1–F3

Head `01abb6b40c3e0f85b20f5cb1f7a603ca7fff0beb` (= PR-Head), bisher geprüfter Head `5398ca52126a4d292ca5c9827db1d39df27665d8`, Base
`de78ddc7170b19c61d22c22927752606e49c1633` (= `main`). Geprüft: Delta `5398ca5..01abb6b` (1 Commit, 4 Dateien) und die Befunde aus
[2026-12-23-audiothread.md](2026-12-23-audiothread.md) (Review-PR #480). Reviewer: Claude (Opus 5.6, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR).
Checkout nachgewiesen, Baum sauber, Originaldaten geprüft (`traders-referenz` `410ea42`). Unter Windows nichts ausgeführt.

## 1. Merge-Empfehlung
**Ja** für genau diesen Head. F1 bis F3 sind behoben, kein neuer Fehler im Programm, ein neuer Befund P3 in der Doku (N1).

**Tonverhalten gegenüber `8c4913b6bf4a80778b18e2514706231c4d76c0e9`: nicht geändert. Eine Windows-Nachmessung 4 auf `8c4913b`, `5398ca5` oder `01abb6b` gilt weiter.**
- `5398ca5` → `01abb6b`: in `src/` nur `///`-Kommentare. `traders.dll` und die fünf `Traders.*.dll` sind bytegleich (gebaut ohne Debugdaten und ohne Commit-Kennung).
  Damit sind auch Threadsicherheit, Ende, Bildzeitachse und Zufall unverändert; es gelten die Prüfungen des Erstreviews.
- `8c4913b` → `01abb6b`: toter Code entfernt, zwei Konstanten und `IPcmOutput` umgezogen, dazu das Ton-Log ohne den alten Zweig.
- `AudioThreadProbeRuns` auf allen drei Ständen: je 52 Zeilen `thread;…` zeichengleich, mit Wecker bis 15 ms und bis 2 ms; 0 Unterläufe.

Weiter offen, wie erwartet: Unter Windows ist nichts gemessen oder gehört, und die Restabweichung aus AUDIOTHREAD.md §8.4 bleibt.

## 2. Befunde
| Erstreview | behoben | Gegenbeispiel, erneut ausgeführt |
|---|---|---|
| F1 (P3) Abstandsregel nach 10 s ungetestet | **ja** | Ohne `_lateTick = tick;`: auf `5398ca5` 115/115 grün, auf `01abb6b` `Instructions_behind_a_late_one_keep_their_distance` rot |
| F2 (P3) Risiko bei Fat Mike fehlt | **ja** | §8.1, §9 und PR nennen +170 bis +181 ms bei Ziel +175 ms. Mediane nachgemessen (120 Hz, Schub-Gerät): 59,1 ms (bis 2 ms) und 70,3 ms (bis 15 ms), also +0 bis +11 ms |
| F3 (P3) „Leerlauf“ nicht immer eine Lücke | **ja**, Rest siehe N1 | 6 × 1 h ruhiges Spiel, Schub-Gerät, Wecker bis 15 ms: 4/3/2/1/0/2 Einträge, 0 Unterläufe. §8.5, §9, Kurzaufruf und Kommentare sagen es richtig |

**N1 (P3, Beleg) – „sonst wahrscheinlich eine Lücke“ stimmt beim Schub-Gerät nicht.**
[AUDIOTHREAD.md §8.5](https://github.com/kaaasi/traders-redone/blob/01abb6b40c3e0f85b20f5cb1f7a603ca7fff0beb/docs/analyse/AUDIOTHREAD.md#85-am-programm-gemessen-ton-log)
rät, die Wartezeit mit `gedeckt` der 10-s-Zeile davor zu vergleichen. Eigene Probe: 6 × 1 h bei 60 Hz, alle 5 bis 65 s ein zusätzlicher Aussetzer des Threads von 12 bis 35 ms
(Annahme, keine Windows-Messung). Anteil echter Lücken an den Einträgen:

| Gerät, Wecker | Wartezeit länger als `gedeckt` davor | nicht länger |
|---|---:|---:|
| Schübe (WASAPI-Modell), bis 2 ms | 81 von 205 | 0 von 1 |
| Schübe (WASAPI-Modell), bis 15 ms | 35 von 118 | 0 von 1 |
| gleichmäßig, bis 2 ms | 286 von 384 | 3 von 10 |
| gleichmäßig, bis 15 ms | 175 von 314 | 0 von 4 |

„Nicht länger → wahrscheinlich Fehlalarm“ trägt, der Umkehrschluss gerade beim erwarteten Gerät nicht: Dort sind 60 bis 70 % der Einträge trotzdem keine Lücke. Folge gering, weil
§8.5 und der Kurzaufruf ohnehin die Aufnahme entscheiden lassen. Vorschlag: „sonst offen: nur die Aufnahme zeigt es“. Nebenbei: Von den zwölf Einträgen oben hat einer (0,4 s nach dem
Start) keine 10-s-Zeile davor, es sind also elf. Beides hält den Merge nicht auf und ändert die Nachmessung nicht.

**Aussage zu `gedeckt` in der Ereigniszeile: richtig.** In allen vier Mustern war bis 35 ms Wartezeit keine länger als `gedeckt` derselben Zeile, auch nicht bei einer echten Lücke.
Die Abweichung des Fixlaufs vom Vorschlag des Erstreviews ist damit begründet.

**Neue und geänderte Tests, Mutationen auf `01abb6b`** (117 Tests `AudioThread*`, ohne Mutation alle grün):

| Mutation in `AudioThread.cs` | rot |
|---|---|
| `_lateTick = tick;` entfernt | `Instructions_behind_a_late_one_keep_their_distance` |
| `_starved` nur bei Wartezeit über `Covered` | `An_empty_queue_need_not_be_a_gap`, `The_covered_wait_after_a_gap_includes_its_wait` |
| `_starved` nur bei Wartezeit über `Covered` vor dem Aufwachen | `An_empty_queue_need_not_be_a_gap` |
| `CoveredWait` meldet den Wert vor dem Aufwachen | `The_covered_wait_after_a_gap_includes_its_wait` |

## 3. Ausgeführte Prüfungen
`tools/pruefen.sh --schnell` auf `01abb6b` mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`), `ENDE-MARKER rc=0`: **1979 bestanden, 0 fehlgeschlagen, 10 übersprungen**; darin
`HostSoundSplitTests`, `HostLoopTests`, `ComputingTime*` und die Gesamtpartien.
CI auf dem Head ([Lauf 51257337806](https://github.com/kaaasi/traders-redone/actions/runs/51257337806)): `linux` und alle fünf Teile grün, Zählprüfung „jeder Test genau einmal“ ok, mit
Originaldaten zusammen 1979 / 0 / 10. Längster Teil 20,2 min (< 40).
**`[APPROX]`:** im Delta keine neuen. **Annahmen, nicht geprüft:** Wecker und WASAPI-Schübe unter Windows wie simuliert.
