# Review PR #479 – Rundennachtrag R12 (nur Doku)

Base `1aa414fa188cb24e24d3f4085db83d527cce5ffd` · Head `a7bae32ede0b966ad4331647cbded9f290ec0569` · Claude (Opus 5.6), eigene Sitzung ohne Anteil am PR.
Checkout: `git rev-parse HEAD` = Head, `git status --porcelain` leer. Zeilen beziehen sich auf den [Head](https://github.com/kaaasi/traders-redone/tree/a7bae32ede0b966ad4331647cbded9f290ec0569).

## 1. Merge-Empfehlung

**Ja für genau diesen Head, mit einer noch nicht erfüllten Bedingung: Die CI auf dem Head muss grün sein. Das ist sie nicht.** Inhaltlich nur P3, kein P0–P2.

**CI:** Der einzige `Build`-Lauf auf `a7bae32` ([51559098910](https://github.com/kaaasi/traders-redone/actions/runs/51559098910), 09:48:46Z) ist `skipped`, ebenso `linux` und
`tests`. Es läuft auch keiner nach, obwohl der PR seit 09:48:43Z „Ready for review“ ist. Der PR ändert `STATUS.md`, damit gilt die Ausnahme „nur Doku“ nicht
(`zusammenarbeit.md` §6 Nr. 3). Vermutung: Der Lauf gehört zum Push davor, als der PR noch Draft war. Die Leitstelle muss einen Lauf auslösen und `linux` grün abwarten.
Entsteht dabei ein neuer Head, gilt §5 Nr. 4 (Delta-Prüfung). Ich habe keinen Lauf ausgelöst, das war nicht beauftragt.

## 2. Befunde (alle P3, Doku)

- **F1 – Bekannte Einschränkung unvollständig** (`CHANGELOG.md:34`). Dort steht nur, dass Effekte „verrutschen“ können. `AUDIOTHREAD.md` §8.4 nennt für gehäufte lange Arbeit auch
  **Notenverlust** (5 × 100 ms bei 120 Hz: eine Note je 120 s, 6 von 316 212) und einen Verzug, der bis zur nächsten Pause bzw. 10 s stehen bleibt. Das Gesamtreview nennt
  „verspätete oder abgeschnittene Effekte“. Vorschlag: „… verrutschen, sehr selten wird ein Effektton abgeschnitten“. Die 0,18 s sind belegt (178 ms).
- **F2 – Überholter Satz zum Gesamtreview** (`docs/archiv/runde-12.md:255–256`). „‚OFFEN:‘ markiert, was … noch fehlt: Gesamtreview und Freigabe“ widerspricht Zeile 348 ff.
  (Gesamtreview „ja“). `grep -n OFFEN` findet im Nachtrag nur noch die Freigabe. Ebenso steht das erledigte Gesamtreview in `CHANGELOG.md:37` unter „Noch offen“.
- **F3 – Folgerung nicht als solche gekennzeichnet** (`TON.md:228`). „die wirkliche Kette ist eher länger (§8.2)“ steht ohne den Hinweis, dass dies gefolgert und nicht gemessen ist.
  Nur PR-Text und Übergabe sagen es. Der NUC-Bericht §3 kennzeichnet seine Aussage als „Schluss aus Fremdwerten, dort nicht geeicht“. Vorschlag: „Folgerung, nicht gemessen:“ voranstellen.
  `AUDIOTHREAD.md:11` nennt 73–84 ms weiter ohne Vorbehalt. Der Schluss selbst stimmt (§3).
- **F4 – Messwert fehlt** (`runde-12.md:296`, Bestand auch `TON.md:225`). Vor #449 stehen beim Laden drei Läufe, bei Fat Mike nur +295 / +260. Der dritte ist gemessen: `port-ohne-2`
  **+245 ms** (`nachmessung/README.md` §3). Die Aussage ändert sich nicht (Ziel +175).
- **F5 – Missverständlich** (`CHANGELOG.md:29`). „(`--original-ende` schaltet das ab)“ lässt sich auch auf die Code-Abfrage beziehen. Der Schalter betrifft nur die Rückkehr ins Hauptmenü
  (`HostArguments.cs:16`). Vorschlag: zwei Punkte. Hinweis außerhalb des PR: `packaging/LIESMICH.txt` Abschnitt 3 nennt die fehlende Code-Abfrage nicht, sagt aber „Alles andere soll dem Original entsprechen“.
- **Hinweis A116** (E): Vergleichbare Fälle „kommt mit den Originaldateien nicht vor“ (A016, A017, A020) sind K. E ist als bewusste Host-Wahl vertretbar, keine Änderung nötig.
- **Hinweis PR-Text:** Prüfstand (`0dd1eed`) und „OFFEN: Gesamtreview“ sind älter als der Head.

## 3. Ausgeführte Prüfungen

| Prüfpunkt | Ergebnis |
|---|---|
| (1) `CHANGELOG.md` | Für Nutzer verständlich. Aussagen gegen #416, #426, #429, #445, #447, #454, #461, #465, #475, `LIESMICH.txt` und Messberichte belegt. Einschränkungen: F1 |
| (2) Archiv per API | 46 PRs (#419–#482): alle gemergt, Nummern und Inhalt passen. 21 Issues: Zustand wie beschrieben. Alle im Archiv genannten Review-Dateien vorhanden. Offen sind genau #262, #411, #443, #451, #483 |
| (2) Nutzerentscheidungen | Alle Zeilen gegen Issue-/PR-Text und Kommentare gelesen; 17 von 18 belegt. Nicht nachprüfbar: Modellangaben 21.12. (Fundstelle nur der Auftrag, im Archiv so angegeben) |
| (3) Nachmessungen 1–4 | Versätze, Leerläufe, Wartezeiten, Vorlauf, Updates und Startzeiten gleich den Berichten in `traders-referenz` `9075d57`. Abstände Fat Mike − Laden nachgerechnet: DOSBox 195/185, N3 199/197/195, PC 195/204/203/181/202, NUC 180/205/≈189. Ausnahme F4 |
| (3) DOSBox-Kette | 73 / 84 / 78 ms = Bildschirm − ZMBV nachgerechnet. `aufnahme.py:89` setzt den Anker mit `RTCTIME` beim ersten verarbeiteten Bild. Das Bild liegt also zu spät, der Bildschirmversatz zu niedrig, die Kette damit eher länger. Der ZMBV-Wert hat diesen Anker nicht. Größe unbekannt, auch der Loopback-Anker ist nicht geeicht: „eher“ ist richtig |
| (4) `python3 tools/markerliste.py` | rc 0, 85 Marker (`grep` ebenfalls 85), 0 unklassifiziert, V 0; Ausgabe steht zeichengleich in `restliste.md` |
| (4) A099, A102–A116 am Code | `AudioThread.cs`, `ToneClock.cs`, `MusicFiles.cs`: Werte und Wirkung stimmen (u. a. `Hold` 30 s in 3 Fächern = 30–40 s, `Delay` Hälfte/Viertel, `Read` null bei fehlendem Stück). E passt |
| (5) v0.9 | Nirgends als veröffentlicht dargestellt (`grep` über `*.md`, `*.txt`); weder Tag noch Release `v0.9` vorhanden |
| `python3 tools/abdeckung.py --check` mit Originaldaten | „Abdeckung aktuell.“ |
| `tools/check-architecture.py`, `tests/tools/test_*.py` (3) | grün |
| `git diff --check`; relative Verweise der geänderten `.md` | sauber; 912 geprüft, 0 defekt |

**Erwartet offen, bestätigt:** Freigabe und Datum von v0.9 (mit „OFFEN“ markiert); #483 (Fixlauf in Draft-PR #484).
**`[APPROX]`:** keine neuen, `src/` unverändert. **Nicht ausgeführt:** `tools/pruefen.sh`, Build und Tests (Auftrag: entfällt); Messwerte nur gegen die Berichte geprüft, nicht aus den Aufnahmen.
