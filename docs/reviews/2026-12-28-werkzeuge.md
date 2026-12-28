# Review PR #521 – Spur `werkzeuge`, Runde 13 (Erstreview)

Head `f204143731062b27e1a9e146fe4f0885aa047656`, Base `e38f058f00c701c6718353df047e36e43a5dc093`. Reviewer: Claude (Opus 5.6, geplanter Lauf,
frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain` leer, vor und nach der
Prüfung), Originaldaten vorhanden (Referenz-Repo `5aa4dcf`).

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Die Abnahme aus `docs/arbeitspakete.md` ist erfüllt, soweit sie ohne Windows prüfbar ist: Alle drei Läufe von
`tools/pruefen.sh` sind grün, beide Prüfwerkzeuge melden in den Gegenproben alles, was sie vorher zu Recht meldeten, und mehr. Der Tontest war
unter Last 40-mal grün (Base unter gleicher Last 9 von 20 rot). Es gibt keine P0–P2, nur vier P3. F1 ist eine Zeile und lohnt sich vor dem Merge,
hält ihn aber nicht auf.

Bestätigt offen: Aufnahme, Farbmarken und Tastensteuerung sind unter Windows nicht ausgeführt. Der Probelauf folgt lokal (F4 = B), #451 bleibt bis
dahin offen; der PR schreibt richtig „Teil von #451“.

## 2. Befunde

**F1 (P3, Beleg) – Ein vorhandener Selbsttestfall prüft nichts mehr.**
[`check-architecture.py:570`](https://github.com/kaaasi/traders-redone/blob/f204143731062b27e1a9e146fe4f0885aa047656/tools/check-architecture.py#L570):
Aus `\n` wurde `\\n`. Der ganze Fall steht damit in einem Zeilenkommentar, und `OriginalRandom q = new();` wird nicht mehr als erlaubt geprüft.
Probe: in `_CORE_HOST_ACCESS` das führende `\b` entfernen (`r'\b(?:DateTime…` → `r'(?:DateTime…`), dann `python3 -I tools/check-architecture.py`:

| Stand | Ergebnis |
|---|---|
| Base, ohne `\b` | rc 1, „kein Befund erwartet, 1 gefunden“ |
| Head, ohne `\b` | **rc 0**, „Architekturgrenzen geprüft“ |
| Head mit `\n` statt `\\n` | rc 0; ohne `\b` wieder rc 1 |

Betroffen ist nur der Schutz vor Fehlalarmen, die Prüfung selbst findet weiter alles. Behebung: wieder `\n`.

**F2 (P3, Beleg) – Zwei Teile der Zeichenketten- und Kommentarbehandlung haben keinen Selbsttestfall.** Im Head überleben diese Mutationen
(je rc 0): Escape-Zweig aus ([Zeile 121](https://github.com/kaaasi/traders-redone/blob/f204143731062b27e1a9e146fe4f0885aa047656/tools/check-architecture.py#L121)
`if not verbatim and text[i] == '\\'` → `if False`) und Blockkommentar aus (Zeile 76 `'/*'` → `'/!'`). Ebenso überleben `Parallel.ForAsync` und
`Parallel.Invoke`, wenn man sie aus dem Muster nimmt. Die Aussage im PR „die Zeichenketten-Behandlung … einzeln zurückgenommen → Selbsttest rot“
gilt also nicht für jeden Zweig. Der Code ist richtig (siehe Abgleich mit Roslyn in Teil 3). Vorschlag: Fälle
`var s = "\""; var t = DateTime.Now; // "` und `/* DateTime.Now */` ergänzen.

**F3 (P3, Beleg) – Mengenwörter, die auch Verben oder Beschreibungen sind, verschlucken weiter eine Adresse.**
[`abdeckung.py:63`](https://github.com/kaaasi/traders-redone/blob/f204143731062b27e1a9e146fe4f0885aa047656/tools/abdeckung.py#L63): An
`src/Traders.Vga/Layers/Pages.cs` angehängt, dann `python3 -I tools/abdeckung.py --check`:
`// [ORIGINAL] 0B67:0002 / 0999 draws` → rc 1 (Base: rc 0, also verbessert), aber `… / 0999 calls the driver` und `… / 0999 entry point` → rc 0.
Keine Verschlechterung, die Base übersah alle drei. Im Repo gibt es heute keine Markerliste, die an einem solchen Wort endet. Vorschlag: `calls?` und
`entry|entries` streichen oder nur bei einer rein dezimalen Zahl als Menge werten.

**F4 (P3, Beleg für `loopback`, `aufnahme.py` nur gelesen) – Nach 3600 s endet der Ton ohne Warnung.** `loopback.cs` endet bei der Höchstdauer mit
rc 0 und `"ended_by": "timeout"` (Probe mit Attrappe, Teil 3).
[`aufnahme.py:88`](https://github.com/kaaasi/traders-redone/blob/f204143731062b27e1a9e146fe4f0885aa047656/tools/dosbox/aufnahme.py#L88) übergibt keine
Höchstdauer und warnt in Zeile 137 nur bei rc ≠ 0. Ein Lauf über eine Stunde verliert den Rest des Tons, und das steht nur im JSON. Vorschlag: `ended_by`
lesen und ins Protokoll schreiben, wenn es nicht `stop` ist.

Hinweise ohne eigenen Befund: `ruckler.py --selbsttest` und `eichung.py --selbsttest` laufen weder in `tools/pruefen.sh` noch in `tests/tools` (beide
außerhalb der Dateigrenzen der Spur). README „Probelauf“ Zeile 4 schreibt `<a>\\bin\\loopback.exe`, die übrigen Zeilen einfache Schrägstriche.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh --hintergrund` auf dem Head, letzte Logzeile `ENDE-MARKER rc=0`, dotnet 10.0.402:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2221 | 0 | 12 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 882 | 0 | 869 |
| Pflichtlauf ohne Daten (muss scheitern) | 882 | 1339 | 12 |

CI auf dem Head: `tests (1)`–`(4)`, `tests (ohne-daten)` und `linux` grün.

| Punkt | Ergebnis |
|---|---|
| Gegenbeispiele #450 F2 | `ruckler.haenger`: Base `[] [] []`, Head `[10] [10] [10]`; 5/5/10 (8-mal) in beiden `[]` ✓ |
| (1) Architektur, Muster | 24 alte Verstöße in je 29 Umgebungen (nach Zeichenketten aller Arten, Kommentaren, `#region`): 696 Fälle, 0 verloren, 0 unentdeckt, 48 neu gefunden |
| (1) Architektur, ganzer Lauf | 10 Verstöße einzeln in den Quellbaum gesetzt (Uhr, Zufall, schreibende Szene, Rohadresse, Projektreferenz): Base meldet 6, Head alle 10, darunter dieselben 6 |
| (1) Scanner gegen Roslyn | `strip_code` gegen die Token des C#-Compilers aus dem SDK (Direktivenzeilen entfernt): 592 `.cs`-Dateien, 0 Abweichungen |
| (1) Architektur, Mutationen | 27 Rücknahmen: 22 rot; grün blieben `\b` (F1), Escape, Blockkommentar, `ForAsync`, `Invoke` (F2). Zusätzlich die Zufallsprüfung außerhalb des Kerns auf den Rohtext umgestellt: grün, weil `src/` heute kein solches Wort in Kommentaren hat, das nur dort stört |
| (1) Abdeckung | Marker ohne Adresse, ohne Befund, als Listeneintrag: Base und Head rc 1. Auf allen Markerlisten in `src/`, `tests/`, `docs/routines/` weichen Base und Head an 4 Stellen ab, jedes Mal erkennt der Head eine Adresse mehr; daher die Zeile `0B67:01B5` in `STATUS.md` |
| (2) `HostSoundSdlTests` | 2 Kerne, 8 Lastprozesse: Head 20/20 grün, Base 11/20. 32 Lastprozesse: Head 20/20 grün |
| (2) Mutationen `SdlPcmOutput.Submit` | Bytes vertauscht, Puffer doppelt, letztes Sample fehlt, Stille angehängt, nichts gesendet: alle rot. Das Überspringen der Nullen schwächt den Test für diese Fehler nicht |
| (3) Eichung, NUC-Marken | `anker()` mit `port-nuc-e1/e2/e3`: 189,4 / 32,7 / 75,1 ms, Einzelwerte gleich `anker.json`. Einschränkung: Die Rohfolgen fehlen im Referenz-Repo; der Anker wurde auf die geeichten Folgen zurückaddiert. Unabhängig belegt ist damit Zuordnung und Streuung der Marken (geeichte Folgen ergeben 0,0 ms) |
| (3) Eichung, ganzer Weg | Drei erzeugte `.mkv` (Versatz 189, 33, 75 ms, 120 Hz) durch `Mitschnitt.eichen`, `bildfolge.py`, `--roh`, `eichung.py`: 191,7 / 33,3 / 75,0 ms, erstes Bild danach auf ± 0,3 ms richtig (3 ms bei 189 aus dem Bildraster des erzeugten Videos). Fehlende Marke, fehlendes Video, Port ohne `--bereich`: Warnung, kein JSON |
| (3) `loopback.cs` | Build mit `TreatWarningsAsErrors` ohne Warnung. Unter Linux mit Attrappen für die COM-Schnittstellen gelaufen: `stop`, Höchstdauer, Lücke, nur Stille: rc 0, `ended_by` richtig; Gerät weg (`0x88890004`): rc 1, `error`, Aufnahme erhalten; 2,69 GB: beide Längen richtig. In allen Fällen WAV-Kopf stimmig. `Initialize` scheitert oder kein Gerät: Abbruch mit rc ≠ 0, keine Datei |
| #411 `steuern.py` | Attrappen für `user32`: ohne Fokus und nach Prozessende 0 gesendete Tasten (Base 13), selbst gedrückte Taste wird trotzdem losgelassen; Import unter Linux endet mit klarer Meldung |
| #451 F1, Fat Mike | README-Tabelle in Stichproben (10 Fenster) und Hängertabelle (11 von 14 Zellen, neu und alt) mit den Bildfolgen aus dem Referenz-Repo nachgerechnet: gleich |
| Dateigrenzen | nur erlaubte Dateien, dazu `STATUS.md` (erzeugter Block) und die eigene Statuszeile; kein `src/` ✓ |

**Nicht ausgeführt (braucht Windows):** `aufnahme.py` mit echtem Bildschirm, `marken_zeigen`, `SendInput`, echtes `loopback.exe`, README „Probelauf“.
Die Attrappen belegen die Logik, nicht das Verhalten von WASAPI, DWM oder ffmpeg `ddagrab`.

**Akzeptierte `[APPROX]`:** keine neuen. **Annahme:** Die Spalte „Tabelle in #429“ im README habe ich nicht gegen den Kommentar in #429 geprüft.
