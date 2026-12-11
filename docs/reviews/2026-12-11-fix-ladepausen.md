# Review PR #430 – `fix/ladepausen` (Rechenzeit des Originals, Ladepausen E, #427)

- **Head:** `6bdf061eaa146babe74dc4ee60ea4f55b5421854` · **Base:** `ce781ed` · Erstreview, frische Sitzung ohne Mitarbeit am PR
- **Checkout:** `git rev-parse HEAD` = Head, `git status --porcelain` leer; Originaldaten aus `kaaasi/traders-referenz` (`7dbede0`,
  Hashes in `tools/pruefen.sh` geprüft). Maßstab: Nutzerentscheidung 11.12.2026 (±2 Bilder gegen den RefEmu, Ladepausen dürfen kürzer sein).

## 1. Merge-Empfehlung: **ja (Teilmerge nach Nutzerentscheidung 11.12.2026)** für genau diesen Head

- Alle drei Läufe von `tools/pruefen.sh` grün (`ENDE-MARKER rc=0`), Zahlen gleich der PR-Beschreibung.
- Befehlszahlen kommen in allen Kostentests aus dem RefEmu. Die Gegenprobe macht Kosten- und Zeitachsentest rot.
- Mit und ohne Rechenzeit sind Zufall `DS:10D2`, der ganze DGROUP und die Tonbefehlsfolge je Woche gleich (Probe P-2).
- Fat Mike (Wochen 0–2) ist Warten für Warten gleich, nur Ladepausen sind kürzer. Der Roboterladen liegt je Woche bei −1 bis +2 Bildern.
- Die Aufstellung weicht in einer Woche um −4 Bilder ab (P2-1). Das liegt über der Toleranz, ist aber keine Verschlechterung:
  Vorher war die Aufstellung ungezählt und schneller. Der Befund gehört zu A066 (erwartet offen) und muss vor dem v0.9-Test zu sein.
- **Merge-Voraussetzung:** Der PR ist Draft. Deshalb ist `Build` auf dem Head übersprungen (`actions/runs?head_sha=…`: Build `skipped`).
  Vor dem Merge „Ready for review“ setzen und grüne CI auf genau diesem Head abwarten (`zusammenarbeit.md` §6).
- Erwartet offen, bestätigt: **A063** (Anbau, Ernte, Katastrophen, Roboterkampf `0EDE`, Handel, Endbild ungezählt; Bericht §7.5,
  Restliste). Richtig: kein `Fixes #429`, nur `Teil von #429`. **A066** (Drift der Aufstellung bei gleicher Arbeit): offen, Klasse K.

## 2. Befunde

**P2-1 – Aufstellung außerhalb ±2 Bilder; der Zeitachsentest prüft dort keine Bildzahl.**
- [`ComputingTimeDifferentialTests.cs:223`](https://github.com/kaaasi/traders-redone/blob/6bdf061eaa146babe74dc4ee60ea4f55b5421854/tests/Traders.Tests/Timing/ComputingTimeDifferentialTests.cs#L223):
  `Lineup_counts_the_work_of_the_original` berechnet `fa`/`fb`, gibt sie aber nur aus. Kein `Assert` auf die Bildzahl.
- Beleg: `TR_REQUIRE_GAMEDATA=1 dotnet test tests/Traders.Tests -c Release --no-build --filter "FullyQualifiedName~ComputingTimeDifferentialTests" --logger "console;verbosity=detailed"`
  → `w1c18: lineup waits 476–1011: original 554 frames, port 550`. Der Port ist also 4 Bilder schneller.
  w2 551/551, w3 552/552. Bericht §7.5 (`roboter`, Wochen 1–9) nennt bis 553/548 (−5) und eine Drift von 5 in einer Bewegung.
- Nach der Nutzerentscheidung vom 11.12. ist das ein Befund (Aufstellung > 2 Bilder). Ursache laut PR: die eigene Interruptphase (A066).
  Die gezählte Arbeit ist Warten für Warten gleich (Test grün).
- Abhilfe (eigene Spur, kein Merge-Hindernis): Interruptphase nach A066 an die Zeit des Originals binden. Danach im Test
  `Math.Abs(fb - fa) <= 2` je Woche prüfen. Bis dahin A066 in der Restliste mit dieser Zahl führen.

**P3-1 – Kommentar widerspricht dem Code.** [`ComputingTime.cs:56-57`](https://github.com/kaaasi/traders-redone/blob/6bdf061eaa146babe74dc4ee60ea4f55b5421854/src/Traders.App/Timing/ComputingTime.cs#L56-L57)
  sagt: „the sound commands of a retrace are all executed before its interrupts“. Der Code führt aber in der Schleife
  `RunSound(workStart + …)` vor jedem Interrupt nur die Befehle bis zu dessen Stelle aus. Beleg: `sed -n 54,70p` dieser Datei. Text anpassen.

**P3-2 – `LIESMICH.txt` nennt den Roboterkauf weiter als nicht erreicht.**
  [`packaging/LIESMICH.txt:54`](https://github.com/kaaasi/traders-redone/blob/6bdf061eaa146babe74dc4ee60ea4f55b5421854/packaging/LIESMICH.txt#L54):
  „(z. B. Aufbau mancher Bilder, Roboterkauf, Wochenbilanz)“. Der Laden liegt aber jetzt in ±2 (Test oben). Offen ist dagegen die
  Aufstellung (P2-1) und die Phasen aus A063. Vorschlag: „Roboteraufstellung, Anbau, Ernte, Wochenbilanz“.

**P3-3 – Verdacht (ohne roten Test): Tastenklicks verbrauchen Effektstellen.**
  `TypewriterClicks` schickt Effekte direkt an `HostSound.Execute`, ohne `LogicCost.ChargeSound`. Mit `Defer` holt sich
  ein solcher Effekt die nächste Stelle aus `EffectPoints`. Diese Stelle gehört aber zu einem Effekt des Ladens.
  Fallen beide in dasselbe Warten, gilt der Zeitpunkt eines Effekts bis zum Ende des Wartens nicht mehr.
  Reihenfolge und Spielablauf bleiben unberührt (P-2). Höchstens die Tick-Lage ändert sich.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh --hintergrund` (alle drei Läufe), dotnet 10.0.402. Ergebnis grün, `ENDE-MARKER rc=0`. Hashes, Fetch-Selbsttest,
Architektur, Abdeckung, Restore `--locked-mode`, Build mit Warnungen als Fehler: grün.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 1729 | 0 | 8 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 617 | 0 | 722 |
| Pflichtlauf ohne Daten (muss scheitern) | 617 | 1112 | 8 |

Markerbericht: 1273 `[ORIGINAL]`, 69 `[APPROX]`.

- **Zeitachse** (Befehl in P2-1, Ausgabe in Bildern Original/Port):
  - Fat Mike w0–w2: 965/1435/839 Warten, keine abweichenden Warten außer Ladepausen (Summen 1126/1010, 1638/1522, 1007/891).
  - Laden w0–w3: 475/477, 453/453, 550/549, 492/492. Damit liegt `ShopShort` = 1 innerhalb ±2. Aufbau 7/7, Kampffeld 33/33, 38/39, 32/32.
- **P-1, Gegenprobe Kosten** (temporärer Worktree): `RobotLineupAi.cs:55` `Charge(11)` → `Charge(12)`.
  - `LineupCostTests.Plan_costs…` wird rot: `12C8:003B case 0: original 8236, port 8237`.
  - `Lineup_counts_the_work_of_the_original` wird rot: `w1c18: 4 lineup waits differ … 6: 66870/66871`.
- **P-2, Rechenzeit ohne Wirkung auf den Spielablauf** (temporäre Probe):
  - Aufbau: `DosboxProbe.Port` zweimal mit denselben Gates aus dem RefEmu, Standard gegen `--ohne-rechenzeit`.
  - Je Wochenwechsel verglichen: `DS:10D2` und SHA-256 des ganzen DGROUP. Dazu die Folge aller ausgeführten Tonbefehle ohne Tick.
  - `roboterkauf` und `wochen`: Wochen 0–4 gleich (z. B. w3 `rng 4AC7C44C`), erste Abweichung der Folge: keine.
  - Damit ändern `HostSound.Defer`, `ProgramHost.TicksSound` und das Abschalten in `HostGame` weder Ton-Reihenfolge noch Zufall noch Spielablauf.
- **Interruptzählung `PcMachine`**: Der Diff fügt nur Zähler und den Rückruf `InterruptEnded` hinzu. `Cpu.Step` und `Pic` bleiben unverändert.
  Snapshot- und RefEmu-Tests sind grün.
- **Kostentests mit RefEmu-Erwartung** gelesen: `LogicCostTests.Count`, `LineupLogicCostTests`. Die Aufrufkosten sind an `21FD:0245` bzw. am
  `retf`-Stummel `0A96:001B` kalibriert. `StubCalls` wird je Stummel abgezogen, Interrupts maskiert (`Out8(0x21, 0xFF)`).
  `Driver*`, `CommandList*`, `Page*`, `RobotShop*`, `Effects*`-Tests sind im Lauf mit Daten grün.
- **Fundstelle** `0D73:00D3` in `T.EXE` (`tools/segmap.py`): zwei Schleifen auf `3DAh` Bit 3, erst solange gesetzt, dann bis gesetzt.
  Das passt zum Befund `0D73_00D3_rechenzeit.md`.
- **Teil B:**
  - A031/#427 ist in der Restliste ergänzt (K, Leitstelle: kein Codefix).
  - P3-1 alt ist erledigt: `git grep "still open"` bzw. `"steht aus"` auf dem Head findet in `StepHandling.cs` und `1777_01F8_wochenschleife.md` nichts mehr.
  - P3-2 alt ist erledigt: `DOSBOX-VERGLEICH.md` §3 und CSV A059 sagen jetzt „+1 Bild … (Deutung)“.
  - §7 bis §7.5 sind vorhanden, `LIESMICH.txt` hat `--ohne-rechenzeit` (siehe P3-2).
  - `HostArgumentsTests` prüft `--ohne-rechenzeit` (`Time` = null).

**Akzeptierte `[APPROX]`:**
- A064 (E): nur Ladepausen. Gilt für Laden über `186C:0002/0AB1`; im Test sind nur als `Load` erkannte Warten kürzer.
- A066 (K): offen, Zahl siehe P2-1.
- A067–A072 (K) unverändert.
- A073: vorheriger Handler als Messwert 5/1 394.
- A074/A075: Aufbau der Aufstellung als Messbetrag, je ein Warten.

**Annahmen, nicht geprüft:**
- DOSBox-Abläufe (`vergleich.py ablaeufe`, §7.4/§7.5) nicht erneut ausgeführt, Zahlen aus dem Bericht.
- Windows-Lauf nicht ausgeführt.
- Hörprobe nicht ausgeführt.
