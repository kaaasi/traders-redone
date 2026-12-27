# Arbeitspakete

Die Portierung läuft in **Runden**; je Runde arbeiten mehrere **Spuren** parallel, jede auf einem Branch `paket/<spur>` mit
einem PR, eigenen Dateien und klarer Abnahme. Regeln: [AGENTS.md](../AGENTS.md), Ablauf:
[prozess/zusammenarbeit.md](prozess/zusammenarbeit.md). Den Status pflegt jede Spur nur in ihrem eigenen Abschnitt; Plan-
abschnitte ändert die Leitstelle. Abgeschlossene Runden stehen in [archiv/](archiv/) (Paketphase AP1–AP5: [archiv/runde-0.md](archiv/runde-0.md), Runde 1: [archiv/runde-1.md](archiv/runde-1.md), Runde 2: [archiv/runde-2.md](archiv/runde-2.md), Runde 3: [archiv/runde-3.md](archiv/runde-3.md), Runde 4: [archiv/runde-4.md](archiv/runde-4.md), Runde 5: [archiv/runde-5.md](archiv/runde-5.md), Runde 6: [archiv/runde-6.md](archiv/runde-6.md), Runde 7: [archiv/runde-7.md](archiv/runde-7.md), Runde 8: [archiv/runde-8.md](archiv/runde-8.md), Runde 9: [archiv/runde-9.md](archiv/runde-9.md), Runde 10: [archiv/runde-10.md](archiv/runde-10.md), Runde 11: [archiv/runde-11.md](archiv/runde-11.md), Runde 12: [archiv/runde-12.md](archiv/runde-12.md)).

## Aktuelle Runde: Runde 13 – offene Issues nach v0.9 (Plan Leitstelle 27.12.2026, Go des Nutzers offen)

**Ziel:** alle offenen Issues erledigen: #517 (Roboterkampf abkürzen, Wunsch des Nutzers aus dem Test von v0.9), #262 (Tastenklicks in den Kern), #443
(Rechenzeit, P3), #411 (Prüfwerkzeuge, P3), #451 (Messwerkzeuge, P2). Danach ist kein bekannter Befund offen. Das große Aufräumen und v1.0 (Fahrplan R13+)
sind nicht Teil dieser Runde (F6).

**Ausgangslage:** v0.9 ist seit 26.12.2026 als Vorabversion veröffentlicht (Tag `v0.9`, `54e431c`, [archiv/runde-12.md](archiv/runde-12.md)), #515 ist gemergt.
**Base:** `main` `b1b5635` (letzter Code-Commit `c73cf5f`), keine offenen PRs. **Leitstelle R13:** Claude (Plan: geplanter Lauf vom 27.12.2026). Namen der
Läufe: `Traders R13 <spur>`.

**Offene Issues** (alle offenen laut API, 27.12.2026):

| Issue | Prio | Worum es geht | Spur |
|---|---|---|---|
| #517 | Testbefund | Roboterkampf abkürzen, wenn nur noch ein Roboter unterwegs ist. **Entschieden (Nutzer 27.12.2026): Variante A**, ein Tastendruck beendet den Kampf sofort. Einzelheiten: F1–F3. | 0 |
| #262 | P3 | Tastenklicks (`21A7:0054`) entstehen noch in den Szenen und sollen Kern-Ereignis in `Core/Field` und `Core/Stations` werden (A012). | 1 |
| #443 | P3 | Rechenzeit: Wortlaut von A089 und A090, zwei Testtoleranzen; Menü und Programmstart zählen keine Spiellogik. | 1 |
| #411 | P3 | Heuristiken in `abdeckung.py` und `check-architecture.py`, Kommentarstellung, Echtzeitschwelle in `HostSoundSdlTests`, Kleinigkeiten in `tools/dosbox/`. | 2 |
| #451 | P2 | Messwerkzeuge für Windows: Aufrufe je Tabellenzeile (F1), Hängerregel (F2), Fehlerpfade in `loopback.cs` (F4), Zeitanker in `aufnahme.py:89` eichen; F3 ist mit #466 erledigt. Betrifft nur die Messung, nicht das Spiel. | 2 |

**Übersicht:** #262 und #443 liegen in einer Spur, weil beide `StationPhase.cs`, `ComputingTimeDifferentialTests.cs` und die Restliste ändern.

| Spur | Issues | Modell | Start | Merge |
|---|---|---|---|---|
| 0 `kampfende` | #517 | Opus 5.6 (Host, aber Beleg gegen den RefEmu und mehrere Fallen im Ablauf) | nach Go | 1. |
| 1 `klick` | #262, #443 | Opus 5.6 (Spielkern, Ton, Rechenzeit, Differenztests) | nach Go, eine Stunde nach Spur 0 (Nutzungslimit) | 2. |
| 2 `werkzeuge` | #411, #451 | Sonnet 5.6 (Python, Testergänzung, Doku) | nach Go | unabhängig |

**Gemeinsame Vorgaben**

- Branch `paket/<spur>` von aktuellem `main`, ein Draft-PR, Teile als Aufgabenliste (`spur-start.md` „Teile und Fortsetzung“), höchstens drei Fortsetzungen.
- Erst roter Test bzw. ausführbare Probe, dann der Fix (`AGENTS.md` 2.6). Fehler in fremden Dateien: Issue mit Beleg, Fixlauf über die Leitstelle.
- Neue Testbefunde des Nutzers während der Runde bekommen einen eigenen Fixlauf `fix/<thema>`, sie erweitern keine Spur.
- Das Repo ist öffentlich: keine Originaldaten, Bilder oder Fehlerberichte, auch nicht in PR-Texten. Tests stellen den Zustand aus einzelnen Werten her.
- `STATUS.md`: erzeugten Block nur schreiben, wenn `tools/abdeckung.py --check` sonst scheitert. `CHANGELOG.md` pflegt die Leitstelle.
- Keine neuen NuGet-Pakete. Zuwachs der CI-Laufzeit aller Spuren zusammen höchstens 5 min.

**Gemeinsame Dateien und Schnittstellen**

| Was | Festlegung | zuständig |
|---|---|---|
| `src/Traders.App/ProgramHost.cs` | Spur 0: Einschalten der Abweichung und Tasten in `Retrace`. Spur 1: nur Anbindung von `Layers.Effects` und `Clicks`. Spur 1 holt `main` nach dem Merge von Spur 0. | 0, dann 1 |
| `docs/analyse/restliste.md`, `restliste-klassen.csv` | Spur 0: neuer Eintrag Klasse E. Spur 1: A012, A089, A090. Den Block nach jedem Merge von `main` mit `tools/markerliste.py --write` neu erzeugen, nie von Hand zusammenführen. | 0, dann 1 |
| Reihenfolge der Tasten in `ProgramHost.Retrace` | `Makes(held)` (Zähler `DS:115D`) zuerst, mit den wirklich gedrückten Tasten; danach die Umsetzungen (`Walk`, `LeftHand`), zuletzt das zusätzliche Esc der Spur 0. So zählt das Esc nicht als Tastendruck. | 0 |
| Klick als Ereignis | vorhandene Art „Ton“ der Phase (`FieldEventKind.Sound` bzw. `StationCall.Sound`) mit (1, 16h), einmal je Zeichen außer Leerzeichen, im Bild nach dem Seitenwechsel `21FD:060D` und vor der Pause `21FD:0245`; Zeitpunkt in der Arbeit = genau ein `LogicCost.ChargeSound` je Klick. | 1 |

**Integrationsfolge:** 0 → 1; 2 unabhängig, jederzeit. Je Spur Erstreview (Opus, frische Sitzung, alle drei Läufe; Spur 2 berührt mit `tools/abdeckung.py`
und `tools/check-architecture.py` die Prüfung selbst). Am Ende Gesamtreview (ChatGPT, `anhang.md` C), Schwerpunkt Spur 0 und 1.

### 0 `kampfende` – Kampf abkürzen, wenn nur noch ein Roboter unterwegs ist (#517)

**Befund** (`docs/routines/0EDE_0009_kampf.md`, Zustand im Bericht des Nutzers):

- Die Kampfschleife `0EDE:0009` endet bei Esc (`DS:3D48`) ohne weiteres Bild. Der Ausklang schreibt danach mit `0EDE:1C2D` jedem Spieler gut, was er bis dahin
  erbeutet hat (`3D22`, `4BDA`), gleich wo sein Roboter steht. Der Abbruch kostet also keine schon gemachte Beute.
- Wer zurück am Start ist, muss dort noch „hoch“ drücken. Erst das löscht sein Bit in `DS:3488` (`0EDE:0224`); mit „runter“ kommt er zurück in den Kampf.
- Der gemeldete Zustand: `3488` hat genau ein Bit, dieser Spieler hat Modus `43B2` = 10h, die anderen 0Fh, `37C7` = `2C3E` = 0, alle `2EA8` = 0.

**Vorschlag** (F1–F3, gilt mit dem Go, soweit der Nutzer nichts anderes sagt):

- **Bedingung für Hinweis und Taste**, je Bild aus dem Kern gelesen: Die Woche steht in Aufruf 18, Teil Kampf, und `3488` hat genau ein Bit, der Spieler
  dieses Bits hat `43B2` = 10h (im Feld), `37C7` = 0, `2C3E` = 0 und alle vier `2EA8` = 0. Während der Letzte schießt, verschwindet der Hinweis kurz.
- **Taste K** (Scancode `25h`, liegt auf deutscher und US-Tastatur gleich). Es zählt nur ein neuer Druck, solange der Hinweis steht. Eine schon vorher
  gehaltene Taste zählt nicht. Der Host meldet dem Kern dann Esc, bis der Teil Kampf zu Ende ist, denn die Schleife liest die Taste nur einmal je Durchlauf.
- **Hinweis** „Letzter Roboter: K beendet den Kampf“, unten in der Mitte des Fensters mit der Pixelschrift des Fehlerberichts (`BugReport/PixelFont`). Er
  liegt über dem Bild und ändert weder Bildspeicher noch Szene.
- **Schalter** `--original-kampf` stellt das Verhalten des Originals her: kein Hinweis, K ohne Wirkung. Esc wirkt immer wie im Original.

**Nicht nehmen:** F10 (`44h`) ist im Original die Abbruchtaste der Endprüfung `20B3:0005` gleich nach der Roboterphase, eine noch gehaltene Taste beendet die
Partie. Rücktaste (`0Eh`) bricht an der Wochenbilanz ins Hauptmenü ab. Tab kollidiert mit Alt+Tab. P ist Pause, E liegt neben W und D.

- **Teile:** (1) Abweichung `src/Traders.App/Deviations/` (neue Datei, `[APPROX] bewusste Abweichung, Nutzer 27.12.2026 (#517)`), Einschalten wie
  `UseWalkWhileHeld`, Schalter, Tests der Bedingung. (2) Hinweis im Fenster-Host. (3) Beleg gegen den RefEmu. (4) `LIESMICH.txt` (Abschnitte 2, 3, 4), Nachtrag in
  `docs/routines/0EDE_0009_kampf.md`, Restliste.
- **Dateigrenzen:** `src/Traders.App/Deviations/<neu>.cs`, `ProgramHost.cs`, `HostArguments.cs`, `HostGame.cs` (nur Zeichnen des Hinweises), `packaging/LIESMICH.txt`,
  `docs/routines/0EDE_0009_kampf.md`, Restliste, neue Tests unter `tests/Traders.Tests/App/`, `HostArgumentsTests.cs`; `tests/Traders.Tests/Support/**` und
  `tests/Traders.Tests/Robots/Combat/Frames/**` nur additiv. **`src/Traders.Core/**` und `src/Traders.Presentation/**` bleiben unverändert.**
- **Abnahme:**
  1. **Beute:** Kampf mit genau einem beladenen Roboter im Feld; K im Port gegen Esc im RefEmu an derselben Stelle der Schleife. Nach dem Ende von Aufruf 18 sind Geld
     `3CD2`, Vorrat `3CF4`, Zufall `DS:10D2` und das übrige Datensegment gleich (Tastentabelle `3D47` und Zähler `115D` ausgenommen).
  2. **Bedingung:** je ein Test, dass kein Angebot besteht und K nichts bewirkt, bei zwei Robotern im Feld, bei einem Zweiten, der noch am Start wartet, bei
     fliegendem Schuss oder fliegender Rakete, bei laufendem Blitz und wenn ein Fertiger mit „runter“ zurückkommt.
  3. **Reste des vorigen Kampfs:** Nach einem Abbruch behält `3488` sein Bit bis zum nächsten Kampfbeginn. Test über zwei Kämpfe einer Partie: Beim Ausblenden und
     Aufbau des zweiten Kampfs erscheint kein Hinweis, eine Taste dort bricht ihn nicht ab.
  4. **Tasten:** kurzer Druck zwischen zwei Durchläufen wirkt; K während der Pause (P) wirkt höchstens nach ihrem Ende; K vor dem Hinweis gehalten wirkt nicht;
     nach dem Kampf sieht der Kern kein Esc mehr; die Endprüfung danach läuft normal weiter.
  5. **Ohne Druck und mit `--original-kampf`:** Zustand, Bild und Ton gleich wie vorher; Gesamtpartieproben grün.
  6. Fehlerbericht (F12) während des Hinweises geht und zeigt das Bild ohne ihn. Hinweis bei `--scale 1` ganz lesbar.
  7. Gegenproben (Bedingung `43B2` weggelassen, Esc nur ein Bild lang, kein Rücksetzen nach dem Kampf) rot. `tools/pruefen.sh --schnell` grün.
- **Hinweis zur Wirkung:** Ist der Letzte ein Computer, der noch plündert, kann ein Mensch ihn mit K stoppen. Das erlaubt Esc im Original jederzeit auch.
- **Test durch den Nutzer:** Die Änderung an `packaging/**` löst im PR den Paketbau aus; das Windows-ZIP liegt sieben Tage als Artefakt am Lauf (F5).
- **Abhängigkeiten:** keine. **Status:** wartet auf Go.

### 1 `klick` – Tastenklicks im Kern (#262), Rechenzeit-P3 (#443)

- **Teile:**
  1. **Anbau** (`0609:0204`, Hinweis der zweiten Runde): `Planting` meldet den Klick als Ereignis nach der Schnittstelle oben; die Kosten zählt der Kern dort schon,
     bisher ohne Zeitpunkt im Ablauf. `FieldScene` spielt ihn nicht mehr.
  2. **Stationen** (`0A69:01AD`/`0243`/`0288`): ebenso in `StationPhase.Typewriter`; dort gibt es den Zeitpunkt schon (`ChargeSound`), aber kein Ereignis dazu.
  3. **Rückbau:** `TypewriterClicks` und `ITypewriterEffects` samt A012 entfallen, wenn kein Aufrufer bleibt (vorher Codesuche, auch `GraphicsLayers.Typewriter` und
     `Vga/CommandListTests`). `DS:10A5` wird dann vom Kern wie im Original gebucht. Der zweite Marker in `TypewriterClicks.cs` (`21FD:0245`) wird geprüft: überflüssig oder an
     die Stelle, die ihn noch braucht.
  4. **#443:** P3-1 A090 nennt ausdrücklich, dass Menü und Programmstart nur die Zeichenroutinen zählen (Empfehlung: nennen, nicht messen; die Menüblende ist laut
     Review gleich). P3-2 Wortlaut „Summe über den Aufruf hinaus gleich“, `PollShift` 16 → 13. P3-3 Bildtoleranz des Kampffelds in
     `Robot_purchase_counts_…` gerichtet wie `HiddenByPhase`. P3-4 Begründung von A089 schärfen (Datum, Betrag 427 aus dem RefEmu); A089 und A090 bleiben K (Nutzer 15.12.2026).
     Die Zeilennummern im Issue sind veraltet, nach Namen suchen.
- **Dateigrenzen:** `src/Traders.Core/Field/Planting.cs`, `Field/TypewriterCost.cs`, `src/Traders.Core/Stations/**`, `src/Traders.Presentation/Field/FieldScene.Output.cs`,
  `src/Traders.Presentation/Stations/StationScene.cs`, `src/Traders.Vga/Layers/DrawHelpers.cs`, `src/Traders.Vga/ModeXCost.cs` (nur Kommentar), `src/Traders.App/Sound/TypewriterClicks.cs`,
  `src/Traders.App/ProgramHost.cs` (Tabelle oben), die Tests dazu unter `tests/Traders.Tests/{App,Field,Stations,Sound,Timing,Vga}/`, `docs/routines/` (nur die betroffenen Befunde),
  `docs/analyse/TON.md`, Restliste.
- **Abnahme:** Test zuerst rot (Kern meldet keinen Klick), dann im Gleichschritt mit dem RefEmu grün: Zahl, Reihenfolge und Bild der Aufrufe `21A7:0054(1, 16h)` in beiden
  Phasen, dazu `DS:10A5` und `DS:10D2`; Fälle Ton aus, PC-Lautsprecher und laufende Musik beim ersten Klick. Rechenzeit je Warten unverändert, genau ein Effektpunkt je
  Klick. Mehrrundenprobe: Gesamtpartie mit Ton (`HostWholeGameFrameDifferentialTests`, mehr als vier Wochen) grün. Gegenproben rot: Klick auch bei Leerzeichen, Klick ein Bild
  später, Klick doppelt (Szene und Kern). `PollShift = 12` rot. `grep PlaySound src/Traders.Presentation` leer. `tools/pruefen.sh --schnell` grün.
- **Abhängigkeiten:** Merge nach Spur 0. **Status:** wartet auf Go.

### 2 `werkzeuge` – Prüfwerkzeuge (#411), Messwerkzeuge (#451)

- **Teile:**
  1. **#411 Prüfung:** `abdeckung.py` wertet nur bekannte Mengenwörter als Menge. `check-architecture.py`: Kommentarentfernung beachtet Zeichenketten, dazu die Muster aus dem
     Issue. Je neuer Regel ein Fall im Selbsttest des Werkzeugs.
  2. **#411 Tests:** Kommentarstellung in `MainMenuDifferentialTests.cs`. `HostSoundSdlTests`: Die im Issue genannte Schwelle (30 Puffer) gibt es seit #476 nicht mehr; der Nachfolger
     `The_audio_thread_plays_through_sdl` hängt noch an 600 ms Schlaf und soll stattdessen auf die Bedingung warten, mit großzügiger Obergrenze.
  3. **#411 `tools/dosbox/`:** `bildwechsel.py` mit `lineterminator="\n"`; `steuern.py` prüft die Plattform vor `ctypes.WinDLL` und sendet nichts ohne Fokus oder nach Prozessende.
  4. **#451 F2:** Hängerregel in `ruckler.py`, sodass Verdopplungen bei 2er- und 3er-Schritten zählen und das Muster 5/5/10 des Originals nicht; Fat Mike mit den Bildfolgen aus dem Referenz-Repo neu
     auswerten. **F1:** Fenster und Optionen je Tabellenzeile in `tools/dosbox/README.md`, Tabelle aus #429 nachrechnen. Text für das README im Referenz-Repo liefert die Spur im PR, die
     Leitstelle legt ihn dort ab.
  5. **#451 F4 und Zeitanker:** `loopback.cs` gibt den Speicher von `GetMixFormat` frei, führt Längen als `uint` und endet auch ohne `stop`-Datei. `aufnahme.py` übernimmt die Eichung mit
     Farbmarken gegen die Wanduhr aus der Nachmessung 4 auf dem NUC (`lauf.py`, `eichung.py`, `anker.py` im Referenz-Repo) und schreibt die geeichte Epoche ins Protokoll.
- **Dateigrenzen:** `tools/abdeckung.py`, `tools/check-architecture.py`, `tools/dosbox/**`, `tests/Traders.Tests/Menus/MainMenuDifferentialTests.cs` (nur Kommentarstellung),
  `tests/Traders.Tests/App/HostSoundSdlTests.cs`. Kein `src/`. Meldet eine neue Regel einen Treffer in `src/`: Issue, nicht selbst ändern.
- **Abnahme:** Selbsttests rot ohne die jeweilige Regel; `abdeckung.py --check` und `check-architecture.py` ohne neue Meldung auf `main`. `HostSoundSdlTests` 20-mal hintereinander grün unter Last.
  `ruckler.haenger`: die drei Beispiele aus Review #450 F2 liefern je einen Treffer, das 5/5/10-Muster keinen. `loopback.cs` baut mit Warnungen als Fehler. Rechenteil der Eichung mit den
  gespeicherten Marken des NUC geprüft (189, 33 und 75 ms). Alle drei Läufe von `tools/pruefen.sh`.
- **Nicht prüfbar in der Cloud:** Aufnahme und Tastensteuerung brauchen Windows. Im PR als „nicht ausgeführt“ nennen; Probe nach F4.
- **Abhängigkeiten:** keine. **Status:** wartet auf Go.

### Fragen an den Nutzer (Runde 13)

- **G1:** Go für Runde 13 nach diesem Plan? Mit dem Go gelten die Empfehlungen unten, soweit nichts anderes gesagt wird.
- **F1 – Taste (#517): A** (Empfehlung): **K**, eigene Taste; sie wirkt nur, solange der Hinweis steht. **B:** keine neue Taste, der Hinweis nennt Esc. Das ist weniger Aufwand, aber Esc beendet den
  Kampf im Original jederzeit für alle, auch wenn man es zu früh drückt.
- **F2 – Wortlaut (#517): A** (Empfehlung): „Letzter Roboter: K beendet den Kampf“. Deutsch wie das F12-Fenster, kurz genug für das kleinste Fenster. **B:** englisch wie die Texte im Spiel: „Last robot: K ends the battle“.
- **F3 – Roboter, der noch am Start wartet (#517): A** (Empfehlung): Er zählt als „noch im Kampf“, der Hinweis erscheint erst, wenn sein Spieler mit „hoch“ aussteigt. Sonst könnte man jemandem
  den Kampf nehmen, der gerade erst losfahren will. Computer ohne Ziel steigen selbst aus. Folge: Wer am Start stehen bleibt, hält auch den Hinweis auf. **B:** Er zählt nicht, nur Roboter im Feld zählen.
- **F4 – Probe unter Windows (#451): A** (Empfehlung): keine eigene Messung in dieser Runde; #451 wird nach Review geschlossen und die Werkzeuge werden vor der nächsten Messung einmal kurz erprobt. **B:** gleich ein Probelauf auf
  dem PC oder NUC, in einer Sitzung auf diesem Rechner.
- **F5 – Test von #517: A** (Empfehlung): Der Nutzer probiert das Windows-ZIP aus dem PR der Spur 0 vor dem Merge, kein neues Release. **B:** zusätzlich Probe-Release `v0.9-probe1` am Rundenende (nach
  `AGENTS.md` §6 erlaubt). **C:** Vorabversion v0.9.1; dafür wären eine neue Ausnahme von „keine Tags“ und eine Änderung an `auslieferung.yml` nötig.
- **F6 – Danach: A** (Empfehlung): Runde 14 = Aufräumen vor v1.0 nach dem Fahrplan, wenn der Nutzer den Test von v0.9 für abgeschlossen hält. **B:** Aufräumen schon als vierte Spur in Runde 13; das kollidiert
  mit den Dateigrenzen der Spuren 0 bis 2.
- **F7 – Vier weitere F12-Meldungen vom 26.12.2026 abends** (Referenz-Repo, bisher ohne Issue): Restzeitbalken im Handel beginnt nicht voll (zwei Meldungen), Gesichter der Figuren im Einkauf, Computer verbauen nicht alle Mauern.
  Alle sind als Fragen gestellt. **A** (Empfehlung, falls noch nicht beantwortet): Die Leitstelle beantwortet sie aus den Befunden und mit dem RefEmu; nur wenn der Port vom Original abweicht, entsteht ein Issue mit Fixlauf. **B:** erledigt, nichts tun.
- **F8 – Läufe: A** (Empfehlung): Die Leitstelle legt nach dem Go alle Läufe der Runde selbst an und entscheidet offene Punkte nach „wie im Original“ (wie R11 und R12). **B:** Rückfrage je Lauf.

## Fahrplan

Nach Runde 2, je Runde 2–4 Spuren; Vorschlag nach BESTAND §3.2 (Leitstelle 11.11.2026), jede Runde mit eigenem Plan und Go:

| Runde | Themen | Segmente |
|---|---|---|
| R3 | Phasenmaschine mit Takt und Zufallsereignissen (F3 = A) · Wochenregeln ohne Bildschirm · Grafikschichten · App-Host mit Eingabe · Ton-Analyse | `1777`, Teile von `0825`/`0609`/`22A3`/`08CF`/`0B9F`; `0A96`, `0A69`, `0B67`, `21AF`, `21FD`-Paletten; `0E9E`/`27C6` |
| R4 | Menüs · neue Partie · Start/Code-Abfrage · Spielfeldschicht | `192D`, `0E31`, `0DFD`, `21FD:0687`, Teile von `0609` |
| R5 | Anbau · Anbau-KI und Wochenplanung · Wochenbilanz | `0609`, `135D`, `11A3`, `0825` |
| R6 | Produktion/Ernte/Wetter · Katastrophen · Wochenereignisse | `22A3`, `111D`, `17CB` |
| R7 | Stationen/Rakete/Piraten – in R6 vorgezogen (F1 = B); dafür jetzt Endprüfung (Aufruf 19) · Handel · Handels-KI · Zusatzphase; Roboterphase im Host übersprungen (Abweichung, Nutzer 16.11.2026) | `20B3:0005`, `0B9F`, `0C29`, `141D`, `1DEF` |
| R8 | Fat Mike und Wettbewerb · Einkauf | `1F63`, `08CF` |
| R9 | Ende/Abend (Rest `20B3`) · Ton (Steuerung, Effekte, CMF-Musik, OPL2-Synthese, Ausgabe im Host) · **Gesamtpartie ohne Roboterkampf** (Zwischenziel) | `20B3`, `218B`, `21A7`, `0000:06FE`–`131F`, `FXDRIVER` |
| R10 | Roboterphase bis vor den Kampf: Steuerung, Kauf mit KI, Kampffeld, Kampfvorbereitung der KI, Aufstellung mit KI (Plan 28.11.2026) | `1C68`, `16D6`, `1E7E:0004`, `150F:012E`, `12C8`, `0535` (ohne `06CE`) |
| R11 ✅ | Kampf mit KI, Nachlauf `0535:06CE`, Einbindung Aufruf 18 im Host (Ende der Überspringung), Gesamtpartie mit Roboterkampf; M12 | `0EDE`, `150F` (Rest), `1E7E` (Rest), `0535:06CE` |
| R12 ✅ | **v0.9 zum Test durch den Nutzer** (Nutzer 03.12.2026): alle bekannten Fehler lösen – Ton-Befunde #285–#287, Testlücke #360, offene P3 –, Abschlussprüfung mit Behebung der Befunde; Auslieferung v0.9 | – |
| R13+ | Vom Nutzer im Test von v0.9 gemeldete Fehler lösen; als letzter Schritt vor v1.0 **Aufräumen** (Nutzer 17.11.2026): Quelltext nach Thema zusammenführen, Leichen entfernen, #262 · Testdateien nach Thema bündeln · veraltete Analysen und Reviews verdichten oder archivieren, Verweise prüfen · ungenutzte Skripte entfernen; dann **v1.0** | – |

Danach Erweiterungen ([PORTIERUNGSPLAN.md](PORTIERUNGSPLAN.md)).
