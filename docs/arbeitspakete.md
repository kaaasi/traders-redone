# Arbeitspakete

Die Portierung läuft in **Runden**; je Runde arbeiten mehrere **Spuren** parallel, jede auf einem Branch `paket/<spur>` mit
einem PR, eigenen Dateien und klarer Abnahme. Regeln: [AGENTS.md](../AGENTS.md), Ablauf:
[prozess/zusammenarbeit.md](prozess/zusammenarbeit.md). Den Status pflegt jede Spur nur in ihrem eigenen Abschnitt; Plan-
abschnitte ändert die Leitstelle. Abgeschlossene Runden stehen in [archiv/](archiv/) (Paketphase AP1–AP5: [archiv/runde-0.md](archiv/runde-0.md), Runde 1: [archiv/runde-1.md](archiv/runde-1.md), Runde 2: [archiv/runde-2.md](archiv/runde-2.md), Runde 3: [archiv/runde-3.md](archiv/runde-3.md), Runde 4: [archiv/runde-4.md](archiv/runde-4.md), Runde 5: [archiv/runde-5.md](archiv/runde-5.md), Runde 6: [archiv/runde-6.md](archiv/runde-6.md), Runde 7: [archiv/runde-7.md](archiv/runde-7.md), Runde 8: [archiv/runde-8.md](archiv/runde-8.md), Runde 9: [archiv/runde-9.md](archiv/runde-9.md), Runde 10: [archiv/runde-10.md](archiv/runde-10.md), Runde 11: [archiv/runde-11.md](archiv/runde-11.md)).

## Aktuelle Runde: Runde 12 – v0.9 zum Nutzertest (Plan Leitstelle 03.12.2026, Go Nutzer 03.12.2026 nach Plan-Review)

**Ziel: Version 0.9 zum Test durch den Nutzer** (Nutzer 03.12.2026), nach heutigem Wissen fehlerfrei. Dazu (1) alle bekannten
Fehler lösen: Ton #285–#287 (Hörvergleich M14 H1 „deutlich anders“), Testlücke #360, P3 #341, #342, #357, #359; (2) die
**Abschlussprüfung** (`prozess/anhang.md` C: alle Routinen, Tests und Entscheidungen einmal umfassend) mit Behebung ihrer Befunde;
(3) Auslieferung v0.9 als Paket ohne Originaldateien mit Kurzanleitung und Meldeweg für Fehler. Nicht in R12: #262 (Tastenklicks
aus den Szenen in den Kern, nicht hörbar, `[APPROX]`) → Aufräumen vor v1.0 (Fahrplan R13+).

**Leitstelle R12:** Claude (Sitzung vom 03.12.2026). **Base:** `main` `3570b92` (letzter Code `5c83d91`). Namen der Läufe:
`Traders R12 <spur>` bzw. `Traders R12 pruefung-<teil>`. **Modell** (`prozess/zusammenarbeit.md` §5): Spuren 0 und 1 Claude Opus
(Ton-Treiber, Synthese, RefEmu, Differenztests), Spur 2 Claude Sonnet (Werkzeug, Workflow, Doku, Testergänzung); Prüfteile,
Erstreviews und Plan-Review Opus; Fixläufe nach Befund. **Nachschau** (Erfahrung R10): nach jedem Start und Merge Labels und
`list_triggers` prüfen, fällige Läufe sofort anlegen.

**Ablauf in vier Abschnitten:**

| Abschnitt | Inhalt | Start |
|---|---|---|
| A | Spuren 0 `ton`, 1 `kampfbild`, 2 `auslieferung` parallel | nach Go; 0 und 2 sofort, 1 eine Stunde später (Nutzungslimit) |
| B | Abschlussprüfung in fünf Prüfteilen P1–P5 (Reviews, kein Code) | P2, P3, P5 nach Go auf dem dann aktuellen `main` (zeitversetzt nach A); P1 nach Merge von Spur 0 und 2, P4 nach Merge von Spur 1 |
| C | Fixläufe `fix/<thema>` für die Befunde aus A und B (P0–P2 je Befund bzw. je Thema, P3 gesammelt) | sobald Befunde vorliegen |
| D | Gesamtreview Codex auf dem letzten Code-Head (`anhang.md` C, D); Auslieferung v0.9 als GitHub-Release mit Tag `v0.9` (F2 = B, Workflow aus Spur 2), Rundenabschluss; Hörvergleich H1–H7 im v0.9-Test des Nutzers (F3 = B) | nach C |

**Gemeinsame Vorgaben:**

- Branch `paket/<spur>` von aktuellem `main`, ein Draft-PR, Teile als Aufgabenliste (`spur-start.md` „Teile und Fortsetzung“).
- „Erst reproduzieren, dann reparieren“ (`AGENTS.md` §2.6): jeder Fehler zuerst als roter Test bzw. ausführbare Probe, dann der
  Fix. Ursachen sind bei Ton bisher nur Vermutungen (#285–#287) – Teil 1 von Spur 0 belegt sie.
- Findet eine Spur oder ein Prüfteil einen Fehler in fremden Dateien: nicht selbst beheben, Issue mit Beleg, Fixlauf über die
  Leitstelle (Nutzer 24.11.2026).
- **`STATUS.md`:** den erzeugten Block nur schreiben, wenn `tools/abdeckung.py --check` sonst scheitert (Erfahrung R11: Doku-Konflikte
  je Merge); die Leitstelle erzeugt ihn beim Rundenabschluss neu.
- Nur VGA. Keine neuen NuGet-Pakete. Keine abgeleiteten Daten (WAV-Mitschnitte, Bildabzüge, Spurdateien aus dem Original) in
  dieses Repo; Hörproben und Messdateien nur lokal bzw. per PR im Referenz-Repo (`daten/<thema>`, nur Leitstelle/Nutzer).

**Schnittstellen zwischen den Spuren:**

| Was | Festlegung | zuständig |
|---|---|---|
| Versionsnummer | `0.9.0` als `<Version>` in `Directory.Build.props` (gemeinsame Datei, Begründung im PR); Anzeige im Host über `--version` und im Fenstertitel; Quelle nur die Assembly-Version | Spur 2 |
| Host-Dateien | `src/Traders.App/Audio/**`, `src/Traders.App/Sound/**` nur Spur 0; `Program.cs`, `ProgramHost.cs`, `HostArguments.cs`, `HostGame.cs` (Titel) nur Spur 2. Braucht Spur 0 eine Änderung in `HostGame.cs` (Tonanbindung), nennt sie sie im PR; Integrationsfolge 2 → 0 | Spur 0/2 |
| Kampfbefund `docs/routines/0EDE_0009_kampf.md` | nur Spur 1 (#357, #359, Testverweise zu #360) | Spur 1 |
| `docs/vorlagen/hoervergleich.md` | nur Spur 0 (Startbefehl und Standard „Roboterphase übersprungen“ veraltet seit R11 F1 = A; Prüfung offline vorbereiten) | Spur 0 |

**Zuständigkeit gemeinsamer Dateien:** `Directory.Build.props`, `.github/**`, `README.md` (Abschnitt Start/Auslieferung) nur Spur 2;
`GameState*.cs`, `DgroupLayout.cs`, `OriginalProgram.cs`, `DATENLAYOUT.md` additiv durch alle mit Begründung im PR.
**Integrationsfolge:** 2 → 0 → 1 (1 unabhängig, kann vorziehen). Prüfteile laufen gegen `main` und ändern keinen Code.

## 0 `ton` – Ton gleich dem Original (#285, #286, #287)

- **Teile:** (1) **Diagnose mit Beleg** (Schicht für Schicht, ohne Fix): die OPL-Folge des RefEmu vom Programmstart bis 110 s im
  Hauptmenü (ohne Eingabe, wie die Aufnahme) mit `traders-tools opl-wav` rendern und gegen die DOSBox-Aufnahme
  `audio/dosbox-0.74-3/2026-11-28-programmstart-opl2.wav` (Referenz-Repo, `fetch-reference.sh` ggf. um `audio` ergänzen) messen –
  Verfahren wie im Hörvergleich (Einsatzzeit, Blöcke/Pausen, Raster 0,22/0,44 s, Tiefbereich unter 100 Hz und 100–300 Hz); dasselbe
  für die Schreibfolge des **Ports** (Kern-Effektmaschine/Treiber ohne Host) und für den **Host-Pfad** (`OplScheduler`, Zeitstempel
  je Schreibung, Rückstand/Neuverankerung) offline als WAV. Ergebnis je Befund HV-1–HV-3: zuständige Schicht (RefEmu-Takt/PIT und
  `int 08`/`int 64h`-Rate, `FxMusicDriver`/Effektmaschine/Stückwahl `0DFD:000D`/`218B:0094`, `Opl2` inkl. Rhythmusmodus `BDh`,
  Host-Takt/Puffer) mit ausführbarer Probe; Messskript als Werkzeug unter `tools/` (Python, nur Standardbibliothek oder vorhandene
  Pakete). Stimmt schon der gerenderte RefEmu nicht mit DOSBox, ist der RefEmu als Orakel für Ton zu prüfen (z. B. Zeitgeberrate) –
  Beleg aus `T.EXE`/`FXDRIVER` (Programmierung von PIT und Timer-Interrupt). (2) **Fix** je Schicht mit rotem Regressionstest
  vorher (Differenztest gegen den korrigierten RefEmu, Synthese-Test gegen Datenblattwerte, Scheduler-Test mit festen Zeitstempeln).
  (3) **Abnahme-Messung:** Host-Pfad offline gerendert gegen DOSBox mit Grenzen im Befund (Einsatz ±0,5 s, keine Pause > 0,5 s ohne
  Eingabe, Tiefbereich unter 100 Hz innerhalb 6 dB des Originals, Raster-Korrelation ≥ 0,7); als Werkzeugaufruf dokumentiert, nicht
  als CI-Test (Aufnahme nicht im Repo). `docs/vorlagen/hoervergleich.md` aktualisieren (Startbefehl, Standards seit R11).
- **Dateigrenzen:** `src/Traders.Audio/**`, `src/Traders.App/Audio/**`, `src/Traders.App/Sound/**`, `src/Traders.Core/Sound/**` und
  Tonbuchungen im Kern nur mit Beleg (Begründung im PR), `src/Traders.RefEmu/**` nur Zeitgeber/Ton mit Beleg, `src/Traders.Tools/**`
  (Hörprobe), `tests/Traders.Tests/Audio/**`, `tests/Traders.Tests/Sound/**`, `tools/ton*.py`, `docs/routines/218B_21A7_ton.md`,
  `docs/routines/0000_0750_effekte.md`, `src/Traders.Audio/README.md`, `docs/vorlagen/hoervergleich.md`.
- **Abnahme:** je HV-Befund Beleg der Ursache und roter → grüner Test; Messung Teil 3 innerhalb der Grenzen; Ganzspielprobe (Tonbefehle
  und OPL-Folge gleich dem RefEmu) weiter grün; alle drei Läufe von `tools/pruefen.sh` (RefEmu ist Test-Infrastruktur). Hörurteil
  des Nutzers erst im v0.9-Test (F3 = B); die Messung Teil 3 ist deshalb Pflicht für den Merge.
- **Abhängigkeiten:** keine; nach Spur 2 mergen (Host-Dateien). **Modell:** Opus. **Fortsetzungen:** bis zu zwei über das Limit von 3 (F4 = ja).

## 1 `kampfbild` – Zufallsreihenfolge im ganzen Kampfbild (#360), Kampfbefund (#357, #359)

- **Teile:** (1) **#360:** Orakelzustände bzw. Tastenfolgen echter Partien, die die übrigen sieben der 14 `random`-Stellen des
  Kampfes (Liste aus `docs/routines/0EDE_0009_kampf.md`) **im Gleichschritt Bild für Bild** gegen den RefEmu erreichen (Datensegment,
  `DS:10D2`, Bildzähler, Bild); Stelle, die keine Partie erreicht, mit Machbarkeitsbeleg (Bedingung aus `T.EXE`) begründen.
  (2) Kampfende über `37C7`, Feldanimation im regulären Spiel (nicht nur Orakelzustand) und Pause über Taste P (`21FD:0245`) im
  Gleichschritt. (3) **#357, #359:** Befund `0EDE_0009_kampf.md` (nicht mehr vorhandener Test, Bedingung der KI-Zielwahl bei
  `DS:2DD4 != FFh`, `150F:194B`) und Testverweise zu Teil 1–2.
- **Dateigrenzen:** neue Testdateien unter `tests/Traders.Tests/Robots/Combat/Frames/` (Namensraum entsprechend),
  `tests/Traders.Tests/Support/**` nur additiv (Begründung), `docs/routines/0EDE_0009_kampf.md`, `docs/routines/150F_0000_kampf_ki.md` (nur #359).
  Abweichung des Ports gefunden → Issue mit Beleg und Skip mit Verweis, Fixlauf über die Leitstelle.
- **Abnahme:** jede der 14 Stellen im Gleichschritt erreicht oder Unerreichbarkeit belegt; Gegenproben (Ziehung vertauscht, Pause ohne
  Wirkung) rot; Testlaufzeit je Test ≤ 20 min, eigener Startwert je Fall; alle drei Läufe (Support berührt) bzw. `--schnell` ohne.
- **Abhängigkeiten:** keine. **Modell:** Opus.

## 2 `auslieferung` – Paket v0.9, Meldeweg, P3 der Werkzeuge (#341, #342)

- **Teile:** (1) **Version** `0.9.0` (Schnittstelle oben), `--version`, Fenstertitel „Traders Redone 0.9“. (2) **Workflow**
  `.github/workflows/auslieferung.yml`, nur `workflow_dispatch` (Eingabe `ref`): auf `ubuntu-24.04` `dotnet publish` von
  `src/Traders.App` self-contained für `win-x64` (und `linux-x64`), ohne Originaldateien und ohne RefEmu/Tests; ZIP mit
  `LIESMICH.txt`, `THIRD_PARTY.md`, Lizenzhinweisen; Prüfschritt, dass kein Originalinhalt im Paket liegt (Hashliste
  `tools/originale/SHA256SUMS.*` gegen alle Paketdateien, Namen `*.PP`, `T.EXE`); Ablage als GitHub-Release mit Tag (F2 = B):
  Eingaben `ref` und `version`, legt Tag `v<version>` auf `ref` an und lädt die ZIPs als Release-Assets hoch (Rechte `contents: write`
  nur in diesem Workflow); Probelauf mit Vorabversion (`prerelease`, Tag `v0.9-probe<n>`), die das Review danach wieder löscht. Windows-Start bleibt Handprobe des
  Nutzers. (3) **`LIESMICH.txt`** (Deutsch): Entpacken, Originaldateien angeben (Pfad-Argument), Optionen (`--ohne-roboter`,
  `--original-ende`, `--scale`, `--aspect`, `--version`), bewusste Abweichungen vom Original, Speicherort `SAVEGAME.DAT`, Fehler
  melden. (4) **Meldeweg:** Issue-Vorlage `.github/ISSUE_TEMPLATE/testbefund-v09.md` (Version, Woche/Phase, Schritte, erwartet/
  tatsächlich, Spielstand anhängbar), Label `v0.9-test`. (5) **#341:** Wartebild ohne Rücklauf bei gehaltener Taste in
  `HostSettingsNewGameDifferentialTests` erkennen (Mutation aus dem Review rot). (6) **#342:** `TEST_METHOD` in `tools/abdeckung.py`
  erkennt Tests mit `[]` in Attributen.
- **Dateigrenzen:** `Directory.Build.props`, `.github/**`, `AGENTS.md` §6 (Ausnahme `v<version>` bei „Keine Tags“, F2 = B), `src/Traders.App/Program.cs`, `ProgramHost.cs`, `HostArguments.cs`,
  `HostGame.cs` (nur Titel), `packaging/**` (neu: `LIESMICH.txt`), `README.md` (Abschnitt Auslieferung), `tests/Traders.Tests/App/**`,
  `tools/abdeckung.py`.
- **Abnahme:** Workflow-Lauf auf dem PR-Head (per `workflow_dispatch` durch die Leitstelle, Vorabversion) erzeugt Release mit beiden ZIPs, Prüfschritt grün und
  mit eingeschleuster Originaldatei rot (Gegenprobe im Review); entpackter `linux-x64`-Build startet mit `--version` in der Sitzung;
  alle drei Läufe (`.github/` berührt); Gegenproben #341/#342 rot.
- **Abhängigkeiten:** keine; zuerst mergen. **Modell:** Sonnet.

## Abschlussprüfung P1–P5 (Abschnitt B)

Je Prüfteil ein Review als geplanter Lauf (Opus, frische Sitzung) gegen einen festen `main`-Head, Kurzaufruf aus
`vorlagen/review-anfrage.md` (statt „PR“: „Abschlussprüfung Teil P<n>, Head `<sha>`“, Label entfällt), Ablage
`docs/reviews/2026-12-<tt>-r12-pruefung-p<n>.md` (≤ 120 Zeilen, Fortsetzung `…-teil<n>.md`). Prüflauf: `tools/pruefen.sh --schnell`
mit Originaldaten. **Je Teil prüfen:**

1. **Routinen:** jede Routine des Bereichs (Liste aus `STATUS.md` und `tools/abdeckung.py`) hat Befund, gültige `[ORIGINAL]`-Marker und
   `[DIFFERENTIAL]`-Test mit Erwartung aus dem RefEmu; Stichproben (mindestens je Segment eine Routine) Befund gegen `T.EXE` gelesen,
   inkl. Grenzfälle und `DS:10D2` danach.
2. **`[APPROX]` und Abweichungen** des Bereichs: Begründung noch gültig? Für den Spieler sicht- oder hörbar? Sichtbar und nicht vom
   Nutzer entschieden → Befund.
3. **Entscheidungen des Nutzers** des Bereichs (Abschnitte „Entscheidungen“ in `docs/archiv/runde-*.md`) umgesetzt und getestet.
4. **Tests:** übersprungene oder bedingte Tests, Abbruchzähler, Gleichschrittproben; gezielte Mutationen an den drei riskantesten
   Stellen des Bereichs (Zufall, 16-Bit, Geld/Vorräte, Phasenwechsel) müssen rot werden; Lücken als „Testlücke“.
5. **Spielbarkeit im Host:** der Bereich ist im Host ohne Absturz und mit Eingaben erreichbar (Host-Probe oder vorhandene
   Gesamtpartie-Tests benennen); Doku des Bereichs (`STATUS.md` Segmenttabelle, `docs/routines/`) stimmt mit dem Stand (Beispiel:
   Segmentzeilen `08CF`, `0B9F` stehen noch auf 🟡).

| Teil | Bereich | Segmente |
|---|---|---|
| P1 | Start, Menüs, Spielstand, Host, Eingabe, Abweichungen (`src/Traders.App/Deviations/`), Ton-Anbindung im Host | `1777`, `0DFD`, `186C`, `192D`, `0E31`, `21FD:0687`, `0E9E`, `218B`, `21A7`, App |
| P2 | Woche: Phasenmaschine, Anbau, Planung, Bilanz, Produktion, Wetter, Katastrophen, Ereignisse | `0609`, `135D`, `11A3`, `0825`, `22A3`, `21FD:021F`, `111D`, `17CB`, `1777` (Wochenschritte) |
| P3 | Handel, Zusatzphase, Stationen/Rakete/Piraten, Fat Mike/Wettbewerb, Einkauf, Ende/Abend/Rang | `0B9F`, `0C29`, `141D`, `1DEF`, `1B03`, `1F63`, `08CF`, `20B3` |
| P4 | Roboterphase und Kampf | `1C68`, `16D6`, `1E7E`, `150F`, `12C8`, `0535`, `0EDE` |
| P5 | Fundament: `OriginalRandom`, `Int16Math`, Spielzustand/Spielstand, Grafik und VGA, Assets, RefEmu, Architekturregeln, Werkzeuge (`pruefen.sh`, `abdeckung.py`, `check-architecture.py`) | `23CD`, `0A96`, `0A69`, `0B67`, `21AF`, `21FD` (Rest), `2295`, `2336`, `27C6` |

Befunde als Issues (`befund`, `P0`–`P3`, zusätzlich `abschluss`); die Leitstelle bündelt sie nach Dateigrenzen zu Fixläufen
(Abschnitt C, Nachtrag im Plan). Ton selbst prüft Spur 0 mit Erstreview und der Hörvergleich (F3), nicht P1.

## Offene Fragen an den Nutzer (Runde 12)

- **G1:** Go für Runde 12 nach diesem Plan (nach Vorliegen des Plan-Reviews)?
- **F1 – Wer prüft ab:** **A** (Empfehlung): Abschlussprüfung als fünf Claude-Opus-Läufe P1–P5, danach wie gewohnt Gesamtreview
  Codex risikoorientiert auf dem letzten Code-Head. **B:** Codex übernimmt die ganze Abschlussprüfung (in Teilen, Aufrufe vom Nutzer
  gestartet); kein zusätzliches Gesamtreview.
- **F2 – Form der Auslieferung:** **A** (Empfehlung): ZIP als Workflow-Artefakt (7 Tage abrufbar, jederzeit neu auslösbar), keine
  Tags. **B:** GitHub-Release „v0.9“ – braucht einen Tag, also eine Ausnahme von „keine Tags“.
- **F3 – Ton-Abnahme:** **A** (Empfehlung): Nach Spur 0 hört der Nutzer H1–H7 nach `vorlagen/hoervergleich.md` (Port gegen DOSBox,
  etwa 30 min); M14 ✅ ist Voraussetzung für die Auslieferung. **B:** Der Ton wird erst im v0.9-Test vom Nutzer beurteilt.
- **F4 – Fortsetzungen:** Spur 0 `ton` bis zu zwei Fortsetzungen über das Limit von 3 (Ursachen unbekannt)? (Empfehlung: ja)
- **F5 – Läufe:** Die Leitstelle legt alle Läufe der Runde 12 (Spuren, Prüfteile, Fortsetzungen, Fixläufe, Reviews, Nachschauen,
  Auslieferungs-Workflow) selbständig an und entscheidet offene Punkte nach „wie im Original“ (wie R11)? (Empfehlung: ja)
## Entscheidungen des Nutzers (Runde 12, 03.12.2026)

- **G1 = Go** (nach Vorliegen des Plan-Reviews).
- **F1 = A:** Abschlussprüfung als fünf Claude-Opus-Läufe P1–P5, danach Gesamtreview Codex.
- **F2 = B:** Auslieferung als GitHub-Release „v0.9“ mit Tag `v0.9` (Ausnahme von „keine Tags“, Spur 2 trägt sie in `AGENTS.md` §6 ein).
- **F3 = B:** Der Nutzer beurteilt den Ton erst im v0.9-Test; kein Hörvergleich vor der Auslieferung.
- **F4 = ja:** Spur `ton` bis zu zwei Fortsetzungen über das Limit von 3.
- **F5 = ja:** Die Leitstelle legt alle Läufe der Runde 12 selbständig an und entscheidet offene Punkte nach „wie im Original“.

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
| R12 🟡 | **v0.9 zum Test durch den Nutzer** (Nutzer 03.12.2026): alle bekannten Fehler lösen – Ton-Befunde #285–#287, Testlücke #360, offene P3 –, Abschlussprüfung mit Behebung der Befunde; Auslieferung v0.9 | – |
| R13+ | Vom Nutzer im Test von v0.9 gemeldete Fehler lösen; als letzter Schritt vor v1.0 **Aufräumen** (Nutzer 17.11.2026): Quelltext nach Thema zusammenführen, Leichen entfernen, #262 · Testdateien nach Thema bündeln · veraltete Analysen und Reviews verdichten oder archivieren, Verweise prüfen · ungenutzte Skripte entfernen; dann **v1.0** | – |

Danach Erweiterungen ([PORTIERUNGSPLAN.md](PORTIERUNGSPLAN.md)).
