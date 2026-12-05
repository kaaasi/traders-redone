# Runde 12 – v0.9 zum Nutzertest (03.–05.12.2026)

Abschnitt „Aktuelle Runde“ aus `docs/arbeitspakete.md` übernommen (nur die Überschrift angepasst); Abschluss und Erfahrungen am Ende.

## Plan: Runde 12 – v0.9 zum Nutzertest (Plan Leitstelle 03.12.2026, Go Nutzer 03.12.2026 nach Plan-Review)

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
| B | Abschlussprüfung in fünf Prüfteilen P1–P5 (Reviews, kein Code) | P2, P3 nach Go auf dem dann aktuellen `main` (zeitversetzt nach A); P1 und P5 nach Merge von Spur 0 und 2 (Orakel, Werkzeuge, R12P-7), P4 nach Merge von Spur 1 |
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
- **CI-Laufzeit** (R12P-3): Job `linux` braucht mit drei Läufen ≈ 47 min bei `timeout-minutes: 60` (`build.yml`). Jede Spur misst den
  Zuwachs ihrer neuen Tests im CI-Lauf; Summe aller Spuren ≤ 5 min. Mehr nur nach Rücksprache mit der Leitstelle.
- Nur VGA. Keine neuen NuGet-Pakete (Runtime- und Host-Packs für `dotnet publish -r …` gelten nicht als neue Pakete, R12P-9). Keine abgeleiteten Daten (WAV-Mitschnitte, Bildabzüge, Spurdateien aus dem Original) in
  dieses Repo; Hörproben und Messdateien nur lokal bzw. per PR im Referenz-Repo (`daten/<thema>`, nur Leitstelle/Nutzer).

**Schnittstellen zwischen den Spuren:**

| Was | Festlegung | zuständig |
|---|---|---|
| Versionsnummer | `0.9.0` als `<Version>` in `Directory.Build.props` (gemeinsame Datei, Begründung im PR); Anzeige im Host über `--version` und im Fenstertitel; Quelle nur die Assembly-Version. Release-Tag ausdrücklich `v0.9` (Workflow-Eingabe `tag`, nicht aus `<Version>` abgeleitet, R12P-2) | Spur 2 |
| Host-Dateien | `src/Traders.App/Audio/**`, `src/Traders.App/Sound/**`, `src/Traders.App/Timing/**` und in `HostGame.cs` der Ton- und Taktteil (`Update`: Ticks, `MaxStep`, `_audio.Update()`) nur Spur 0; `Program.cs`, `ProgramHost.cs`, `HostArguments.cs` und in `HostGame.cs` nur der Fenstertitel Spur 2 (R12P-4). Integrationsfolge 2 → 0 | Spur 0/2 |
| Host-Tontests | `tests/Traders.Tests/App/HostSoundTests.cs`, `HostSoundDifferentialTests.cs`, `HostSoundOplDifferentialTests.cs`, `TypewriterClicksTests.cs` nur Spur 0; übrige `tests/Traders.Tests/App/**` Spur 2 | Spur 0/2 |
| Kampfbefund `docs/routines/0EDE_0009_kampf.md` | nur Spur 1 (#357, #359, Testverweise zu #360) | Spur 1 |
| `docs/vorlagen/hoervergleich.md` | nur Spur 0 (Startbefehl und Standard „Roboterphase übersprungen“ veraltet seit R11 F1 = A; Prüfung offline vorbereiten) | Spur 0 |

**Zuständigkeit gemeinsamer Dateien:** `Directory.Build.props`, `.github/**`, `README.md` (Abschnitt Start/Auslieferung) nur Spur 2;
`GameState*.cs`, `DgroupLayout.cs`, `OriginalProgram.cs`, `DATENLAYOUT.md` additiv durch alle mit Begründung im PR.
**Integrationsfolge:** 2 → 0 → 1 (1 unabhängig, kann vorziehen). Prüfteile laufen gegen `main` und ändern keinen Code.

## 0 `ton` – Ton gleich dem Original (#285, #286, #287)

- **Teile:** (1) **Diagnose mit Beleg** (Schicht für Schicht, ohne Fix): die OPL-Folge des RefEmu vom Programmstart bis 110 s im
  Hauptmenü (ohne Eingabe, wie die Aufnahme) mit `traders-tools opl-wav` rendern und gegen die DOSBox-Aufnahme
  `audio/dosbox-0.74-3/2026-11-28-programmstart-opl2.wav` (Referenz-Repo, `fetch-reference.sh` um `audio` ergänzen) messen –
  Verfahren wie im Hörvergleich (Einsatzzeit, Blöcke/Pausen, Raster 0,22/0,44 s, Tiefbereich unter 100 Hz und 100–300 Hz); dasselbe
  für die Schreibfolge des **Ports** (Kern-Effektmaschine/Treiber ohne Host) und für den **Host-Pfad** (`OplScheduler`, Zeitstempel
  je Schreibung, Rückstand/Neuverankerung) offline als WAV. Ergebnis je Befund HV-1–HV-3: zuständige Schicht (RefEmu-Takt/PIT und
  `int 08`/`int 64h`-Rate, `FxMusicDriver`/Effektmaschine/Stückwahl `0DFD:000D`/`218B:0094`, `Opl2` inkl. Rhythmusmodus `BDh`,
  Host-Takt/Puffer, **übersprungene Code-Abfrage „INSERT COIN!“** (R4 F1 = B: Vorspann Stück 0 läuft im Original über Laden und
  Code-Abfrage, `0DFD:02FE` → `218B:0094(0,0)`, danach Menü-Stück 1, `1777:015C`; R12P-5)) mit ausführbarer Probe; für den Host
  zusätzlich eine Echtzeit-Logprobe (Leerlauf des Geräts, Neuverankerungen, Korrekturen, längstes Update-Intervall; R12P-6); Messskript als Werkzeug unter `tools/` (Python, nur Standardbibliothek oder vorhandene
  Pakete). Stimmt schon der gerenderte RefEmu nicht mit DOSBox, ist der RefEmu als Orakel für Ton zu prüfen (z. B. Zeitgeberrate) –
  Beleg aus `T.EXE`/`FXDRIVER` (Programmierung von PIT und Timer-Interrupt). (2) **Fix** je Schicht mit rotem Regressionstest
  vorher (Differenztest gegen den korrigierten RefEmu, Synthese-Test gegen Datenblattwerte, Scheduler-Test mit festen Zeitstempeln).
  (3) **Abnahme-Messung:** Host-Pfad offline gerendert gegen DOSBox mit Grenzen im Befund; alle Zeiten **relativ zu einem Marker**
  (erster Key-on von Menü-Stück 1 bzw. Eintritt ins Hauptmenü), nicht ab Programmstart – die Zeitachsen von DOSBox (Eingabe von
  Hand), RefEmu (geplante Eingabe) und Port (keine Code-Abfrage) haben keinen gemeinsamen Nullpunkt; Eingabezeit der Code-Abfrage im
  RefEmu-Lauf dokumentieren (R12P-5). Grenzen: Einsatz von Stück 1 ±0,5 s nach dem Marker, keine Pause > 0,5 s ohne
  Eingabe, Tiefbereich unter 100 Hz innerhalb 6 dB des Originals, Raster-Korrelation ≥ 0,7). Liegt eine Ursache in der Abweichung der
  Code-Abfrage (R4 F1 = B), legt Spur 0 die Lösungen vor (Label `spur-wartet`); die Leitstelle entscheidet nach „wie im Original“
  oder legt dem Nutzer vor (F5). Messung als Werkzeugaufruf dokumentiert, nicht
  als CI-Test (Aufnahme nicht im Repo). `docs/vorlagen/hoervergleich.md` aktualisieren (Startbefehl, Standards seit R11).
- **Dateigrenzen:** `src/Traders.Audio/**`, `src/Traders.App/Audio/**`, `src/Traders.App/Sound/**`, `src/Traders.Core/Sound/**` und
  Tonbuchungen im Kern nur mit Beleg (Begründung im PR), `src/Traders.RefEmu/**` nur Zeitgeber/Ton mit Beleg, `src/Traders.Tools/**`
  (Hörprobe), `tests/Traders.Tests/Audio/**`, `tests/Traders.Tests/Sound/**`, `tools/ton*.py`, `docs/routines/218B_21A7_ton.md`,
  `docs/routines/0000_0750_effekte.md`, `src/Traders.Audio/README.md`, `docs/vorlagen/hoervergleich.md`; dazu (R12P-4)
  `src/Traders.App/Timing/**`, Ton-/Taktteil von `HostGame.cs`, die vier Host-Tontests unter `tests/Traders.Tests/App/` (Tabelle oben),
  `docs/analyse/TON.md`, `docs/analyse/FXDRIVER.md`, `tools/claude/fetch-reference.sh` (Teil `audio`).
- **Abnahme:** je HV-Befund Beleg der Ursache und roter → grüner Test; Messung Teil 3 innerhalb der Grenzen; Ganzspielprobe (Tonbefehle
  und OPL-Folge gleich dem RefEmu) weiter grün; alle drei Läufe von `tools/pruefen.sh` (RefEmu ist Test-Infrastruktur). Hörurteil
  des Nutzers erst im v0.9-Test (F3 = B); die Messung Teil 3 ist deshalb Pflicht für den Merge.
- **Abhängigkeiten:** keine; nach Spur 2 mergen (Host-Dateien). **Modell:** Opus. **Fortsetzungen:** bis zu zwei über das Limit von 3 (F4 = ja).
- **Status:** Teile 1–3 fertig, PR #365 (Claude) zum Review. Eine Ursache für HV-1–3: Schreibungen eines Timerticks auf einer
  Samplestelle verloren Neuanschläge; Fix `OplStream` (eine Schreibung je Chipsample), Messung Teil 3 in den Grenzen
  (`analyse/TON.md` §6). Code-Abfrage keine Ursache. Offen: Echtzeit-Logprobe auf einem Gerät mit Ton, Hörurteil v0.9.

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
- **Status:** 🟢 PR #367: Teil 1 ✅ (alle 14 Stellen im Gleichschritt), Teil 2 ✅ (Pause, Feldvorgang und Kampfende `37C7` im regulären Spiel), Teil 3 ✅; Review offen.

## 2 `auslieferung` – Paket v0.9, Meldeweg, P3 der Werkzeuge (#341, #342)

- **Teile:** (1) **Version** `0.9.0` (Schnittstelle oben), `--version`, Fenstertitel „Traders Redone 0.9“. (2) **Paketprüfung**
  `tools/paket-pruefen.sh <zip|verzeichnis>` (lokal und im Workflow): kein Originalinhalt im Paket (Hashliste
  `tools/originale/SHA256SUMS.*` gegen alle Paketdateien, Namen `*.PP`, `T.EXE`), Pflichtdateien vorhanden (R12P-2). (3) **Workflow**
  `.github/workflows/auslieferung.yml` auf `ubuntu-24.04`: `dotnet publish` von `src/Traders.App` self-contained für `win-x64` und
  `linux-x64`, ohne Originaldateien und ohne RefEmu/Tests, Restore für Publish ohne `--locked-mode` bzw. mit `RuntimeIdentifiers` in
  der Lockdatei (R12P-9); ZIPs mit `LIESMICH.txt`, `THIRD_PARTY.md`, Lizenzhinweisen; danach `tools/paket-pruefen.sh`. Auslöser
  `pull_request` (Pfadfilter: Workflow-Datei, `packaging/**`, `tools/paket-pruefen.sh`) = nur Bauen und Prüfen, ZIPs als Artefakt;
  `workflow_dispatch` (nur von `main`, Eingaben `ref`, `tag`, `prerelease`, `loeschen`) = zusätzlich GitHub-Release mit Tag `tag` und
  den ZIPs als Assets bzw. mit `loeschen` Release und Tag entfernen (Claude-Sitzungen können Refs nicht löschen); Rechte
  `contents: write` nur im Release-Job. (4) **`LIESMICH.txt`** (Deutsch): Entpacken, Originaldateien angeben (Pfad-Argument), Optionen
  (`--ohne-roboter`, `--original-ende`, `--scale`, `--aspect`, `--version`), bewusste Abweichungen vom Original, Speicherort
  `SAVEGAME.DAT`, Fehler melden. (5) **Meldeweg:** Issue-Vorlage `.github/ISSUE_TEMPLATE/testbefund-v09.md` (Version, Woche/Phase,
  Schritte, erwartet/tatsächlich, Spielstand anhängbar), Label `v0.9-test`. (6) **#341:** Wartebild ohne Rücklauf bei gehaltener
  Taste in `HostSettingsNewGameDifferentialTests` erkennen (Mutation aus dem Review rot). (7) **#342:** `TEST_METHOD` in
  `tools/abdeckung.py` erkennt Tests mit `[]` in Attributen. (8) `AGENTS.md` §6: Ausnahme „Keine Tags“ für `v0.9` und Probe-Tags
  `v*-probe*` (F2 = B).
- **Dateigrenzen:** `Directory.Build.props`, `.github/**`, `AGENTS.md` §6 (nur die Tag-Ausnahme), `src/Traders.App/Program.cs`,
  `ProgramHost.cs`, `HostArguments.cs`, `HostGame.cs` (nur Titel), `packaging/**` (neu: `LIESMICH.txt`), `README.md` (Abschnitt
  Auslieferung), `tests/Traders.Tests/App/**` ohne die vier Host-Tontests (Spur 0), `tools/abdeckung.py`, `tools/paket-pruefen.sh`.
- **Abnahme:** `pull_request`-Lauf des Workflows auf dem PR-Head grün mit beiden ZIPs als Artefakt; `tools/paket-pruefen.sh` grün und
  mit eingeschleuster Originaldatei rot (Gegenprobe lokal im Review); entpackter `linux-x64`-Build startet mit `--version` in der
  Sitzung; alle drei Läufe (`.github/` berührt); Gegenproben #341/#342 rot. **Nach dem Merge** (Leitstelle): Probe-Release per
  `workflow_dispatch` (`tag` = `v0.9-probe1`, `prerelease`), Assets prüfen, dann mit `loeschen` entfernen; Fehler → Fixlauf.
- **Abhängigkeiten:** keine; zuerst mergen. **Modell:** Sonnet.
- **Status (Claude Sonnet, 03.12.2026):** PR #366, Teile 1–8 fertig, `pruefen.sh` grün (alle drei Läufe) (Version, `tools/paket-pruefen.sh`, `auslieferung.yml`,
  `packaging/LIESMICH.txt`/`LIZENZEN.txt`, Issue-Vorlage und Label `v0.9-test`, #341 mit Reflexionslesen der Menüwartezeit
  `LastMenuWait`, #342 `BRACKETED` in `abdeckung.py`, `AGENTS.md` §6, README); Abnahme siehe PR.

## Abschlussprüfung P1–P5 (Abschnitt B)

Je Prüfteil ein Review als geplanter Lauf (Opus, frische Sitzung) gegen einen festen `main`-Head, Kurzaufruf aus
`vorlagen/review-anfrage.md` (statt „PR“: „Abschlussprüfung Teil P<n>, Head `<sha>`“, Label entfällt), Ablage
`docs/reviews/2026-12-<tt>-r12-pruefung-p<n>.md` (≤ 120 Zeilen, Fortsetzung `…-teil<n>.md`). Prüflauf: `tools/pruefen.sh --schnell`
mit Originaldaten. **Je Teil prüfen:**

1. **Routinen:** jede Routine des Bereichs (Liste aus `STATUS.md` und `tools/abdeckung.py`) hat Befund, gültige `[ORIGINAL]`-Marker und
   `[DIFFERENTIAL]`-Test mit Erwartung aus dem RefEmu; nicht portierte Far-Einsprünge stuft der Bericht je Einsprung ein: „ersetzt
   durch Host/`[APPROX]`“, „unerreichbar (Beleg)“ oder „Lücke“ – nur Lücken sind Befunde (R12P-8); Stichproben (mindestens je Segment eine Routine) Befund gegen `T.EXE` gelesen,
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
| P1 | Start, Menüs, Spielstand, Host, Eingabe, Abweichungen (`src/Traders.App/Deviations/`), Ton: Steuerung, Effektmaschine, Musiktreiber, Synthese und Anbindung im Host (R12P-1) | `1777`, `0DFD`, `186C`, `192D`, `0E31`, `21FD:0687`, `0E9E`, `218B`, `21A7`, `0000:06FE`–`15B1` (Effekte), `FXDRIVER` (`[ORIGINAL-FX]`), App |
| P2 | Woche: Phasenmaschine, Anbau, Planung, Bilanz, Produktion, Wetter, Katastrophen, Ereignisse | `0609`, `135D`, `11A3`, `0825`, `22A3`, `21FD:021F`, `111D`, `17CB`, `1777` (Wochenschritte) |
| P3 | Handel, Zusatzphase, Stationen/Rakete/Piraten, Fat Mike/Wettbewerb, Einkauf, Ende/Abend/Rang | `0B9F`, `0C29`, `141D`, `1DEF`, `1B03`, `1F63`, `08CF`, `20B3` |
| P4 | Roboterphase und Kampf | `1C68`, `16D6`, `1E7E`, `150F`, `12C8`, `0535`, `0EDE` |
| P5 | Fundament: `OriginalRandom`, `Int16Math`, Spielzustand/Spielstand, Grafik und VGA, Assets, RefEmu, Architekturregeln, Werkzeuge (`pruefen.sh`, `abdeckung.py`, `check-architecture.py`) | `23CD`, `0A96`, `0A69`, `0B67`, `21AF`, `21FD` (Rest), `2295`, `2336`, `27C6`, `0000` (Laufzeithilfen: Long-Arithmetik, `time()`), `2821` (PP20), `0D73` |

Befunde als Issues (`befund`, `P0`–`P3`, zusätzlich `abschluss`); die Leitstelle bündelt sie nach Dateigrenzen zu Fixläufen
(Abschnitt C, Nachtrag im Plan). Ton: P1 nach Merge von Spur 0; Hörurteil im v0.9-Test (F3 = B). P5 prüft ausdrücklich die von
 Spur 0 (RefEmu-Zeitgeber) und Spur 2 (`abdeckung.py`, `.github/**`) geänderten Dateien mit.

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
## Nachträge zum Plan (Leitstelle R12)

- **03.12.2026 – Fixlauf `fix/auslieferung-p3`** (#374, PR #378, Sonnet): P3 B-1–B-5 aus dem Erstreview von #366 (Tag-Regex, Ziel-SHA,
  Pin `download-artifact`, Suchpfad in `LIESMICH.txt`, Lizenztexte im Paket). Probe-Release `v0.9-probe1` lief und ist gelöscht.
- **03.12.2026, 23:11/23:15 – Nutzer: Tonausgabe über SDL2 statt OpenAL Soft** (keine LGPL-Bibliothek im Paket; kein neues
  NuGet-Paket). Fixlauf `fix/ton-sdl2` (#379, Opus), bis zu zwei Fortsetzungen über das Limit von 3; Start nach Merge von Spur 0.
  **Status (Claude Sonnet, 04.12.2026):** PR #384, Teile 1–4 erledigt; `main` (mit #386) eingemergt, OpenAL bleibt aus Paket, Preload und
  Lizenzhinweisen (`paket-pruefen.sh` rot bei OpenAL); P3 B-1 (`spielstaende/` leer im Paket), B-2 (Preload-Meldung auf stderr), B-4
  (Verweise auf `lizenzen/THIRD_PARTY.md`/`LIZENZEN.txt`) aus `2026-12-04-r12-paket-struktur.md` umgesetzt. Ready für Review.
- **03.12.2026, 23:17/23:20 – Nutzer: Paketaufbau v0.9** – Einzeldatei (`PublishSingleFile`, Weg A), im Wurzelverzeichnis nur
  Programm, Liesmich und künftig Konfigurationsdateien; Unterordner `lizenzen/`, `gamedata/dos/`, `spielstaende/` (Spielstände, Rückfall
  Benutzerordner bei fehlendem Schreibrecht). Fixlauf `fix/paket-struktur` (#380, Sonnet) nach Merge von #378.
  **Status (Claude Sonnet, 04.12.2026):** PR #386, Einzeldatei, Zielbaum, `spielstaende/` mit Rückfall, Paketprüfung mit Gegenproben und
  MonoGame-Urheberzeile (P3 B-1) umgesetzt; Probe Weg A: MonoGame findet SDL2 im Entpackordner nicht von selbst, `Program.cs` lädt es vorab
  (Belege im PR). Abnahme siehe PR.
- **Integrationsfolge neu:** #378 → `fix/paket-struktur` → `fix/ton-sdl2`. **P1 und P5** erst nach Merge beider Fixläufe (Host-Audio,
  Paket, Werkzeuge geändert).
- **Korrektur R12P-5** (Erstreview Spur 0, `reviews/2026-12-03-r12-ton.md`): Im Hauptmenü ohne Eingabe erklingt im Original kein
  Menü-Stück 1; der Vorspann dauert 210,9 s und endet in Stille (RefEmu = Port = DOSBox). „Danach Menü-Stück 1“ gilt nur nach dem Ende
  einer Partie. Marker der Ton-Abnahme ist daher der erste Ton des Vorspanns (`docs/analyse/TON.md` §6).
- **Stand 04.12.2026, 00:35:** Spur 2 `auslieferung` (#366) und Spur 0 `ton` (#365) gemergt; P2 (#373) und P3 (#377) „Ja“, nur P3-Befunde
  #369–#372, #375, #376 (Sammelfixlauf in Abschnitt C).

## Plan-Review

[reviews/2026-12-03-r12-plan.md](../reviews/2026-12-03-r12-plan.md) („Nein“ auf `8d0eb03`, nur P2/P3): R12P-1–9 eingearbeitet
(Segmente `0000`, `FXDRIVER`, `0D73`, `2821` in P1/P5; Paketprüfung als Skript, `pull_request`-Auslöser, Probe-Release nach dem Merge
mit `loeschen`, Tag `v0.9`; CI-Budget ≤ 5 min; Dateigrenzen Spur 0 um Takt und Host-Tontests; Messung relativ zum Marker und
Code-Abfrage als Kandidat; Echtzeit-Logprobe; P5 nach Spur 0/2; Einstufung nicht portierter Einsprünge; Runtime-Packs).
Delta-Prüfung Leitstelle (nur Plantext). Actions-Kontingent: Nutzer prüft (R12P-3).

## Entscheidungen des Nutzers (Runde 12, 03.12.2026)

- **G1 = Go** (nach Vorliegen des Plan-Reviews).
- **F1 = A:** Abschlussprüfung als fünf Claude-Opus-Läufe P1–P5, danach Gesamtreview Codex.
- **F2 = B:** Auslieferung als GitHub-Release „v0.9“ mit Tag `v0.9` (Ausnahme von „keine Tags“, Spur 2 trägt sie in `AGENTS.md` §6 ein).
- **F3 = B:** Der Nutzer beurteilt den Ton erst im v0.9-Test; kein Hörvergleich vor der Auslieferung.
- **F4 = ja:** Spur `ton` bis zu zwei Fortsetzungen über das Limit von 3.
- **F5 = ja:** Die Leitstelle legt alle Läufe der Runde 12 selbständig an und entscheidet offene Punkte nach „wie im Original“.

## Abschluss (05.12.2026)

- Alle Spuren und Fixläufe gemergt: 2 `auslieferung` #366; 0 `ton` #365; 1 `kampfbild` #367; Fixläufe `fix/auslieferung-p3` #378 (#374),
  `fix/paket-struktur` #386 (#380), `fix/ton-sdl2` #384 (#379), `fix/sammel-p3` #390, `fix/sammel-p3b` #394, `fix/infra` #407,
  `fix/sammel-p3c` #408. Plan #363, Nachtrag #382. `main` nach dem letzten Code-Merge `bc36bae`.
- Reviews: Plan `reviews/2026-12-03-r12-plan.md` („Nein“, R12P-1–9 eingearbeitet); Erstreviews `…-r12-auslieferung.md`, `…-r12-ton.md`,
  `2026-12-04-r12-kampfbild.md`, `…-fix-auslieferung-p3.md`, `…-paket-struktur.md`, `…-sammel-p3.md`, `…-sammel-p3b.md`, `…-fix-infra.md`,
  `…-sammel-p3c.md` („Ja“, nur P3) und `…-ton-sdl2.md` („Nein“ B-1 P2, behoben, Delta-Prüfung Leitstelle).
- **Abschlussprüfung P1–P5** (`reviews/2026-12-03-r12-pruefung-p2.md`, `…-p3.md`, `2026-12-04-r12-pruefung-p4.md`, `…-p1.md`, `…-p5.md`):
  alle „Ja“, keine P0/P1; ein P2 (#400 CI-Zeitgrenze), sonst P3 (Testlücken, Doku, #369 Wunschart mit Vorzeichen, #403 Joystick-
  Kalibrierung ohne Gerät – Entscheidung Leitstelle „wie im Original“). Alle behoben.
- Gesamtreview Codex [reviews/2026-12-04-r12-gesamt.md](../reviews/2026-12-04-r12-gesamt.md) und
  [Teil 2](../reviews/2026-12-04-r12-gesamt-teil2.md) „Ja“ auf `bc36bae`: kein Produktfehler; Gegenbeispiele #369, #403, #365 und
  Paketprüfung rot wie erwartet; `tools/pruefen.sh --schnell` grün (1685/0/2). P3 Testinstabilität `HostSoundSdlTests` → #411.
- Entscheidungen des Nutzers während der Runde (03.12.2026): Tonausgabe über SDL2 statt OpenAL Soft (keine LGPL-Bibliothek im
  Paket, kein neues NuGet-Paket); Paketaufbau als Einzeldatei mit Unterordnern `lizenzen/`, `gamedata/dos/`, `spielstaende/`;
  Reserve von zwei Fortsetzungen für `fix/ton-sdl2`. Entscheidungen der Leitstelle: leeres `spielstaende/` im Paket, Rückfall in den
  Benutzerordner ohne Schreibrecht, `27C6` in `STATUS.md` 🟡 wie `0D73` (R12S3C-3).
- Ergebnis: **M14 ✅** (Ursache der Ton-Abweichungen belegt und behoben, Messung gegen die DOSBox-Aufnahme in allen Grenzen;
  Hörurteil im v0.9-Test), **v0.9 auslieferungsbereit** (Release mit Tag `v0.9` nach Freigabe des Nutzers). Offen: #262, #411
  (Aufräumen vor v1.0); A059 (V, Lage der Warteschleifen zum Bildwechsel, Messung vor v1.0); Hörurteil und Windows-Start der
  Einzeldatei im Nutzertest.
- Erfahrungen: Die Abschlussprüfung in fünf Opus-Teilen fand keinen schweren Fehler, aber viele kleine Lücken; Sammel-Fixläufe
  (Sonnet) je Welle hielten den Takt. Erstreviews mit Sonnet reichten für Fixläufe. Fixläufe, die dieselben Dateien berühren
  (Paket, Workflow, Host-Start), brauchen eine feste Integrationsfolge im Plan-Nachtrag. Der Codex-Gesamtreview brauchte zwei
  Sitzungen (Schnelllauf > Sitzungsdauer). Echtzeit-Tests mit fester Schwelle sind auf geteilten Rechnern instabil (#411).
