# Fehlerbericht auswerten (F12, #486)

F12 im Spiel legt je Meldung eine ZIP-Datei `fehlerberichte/<Datum>_<Uhrzeit>_woche-<n>-<phase>.zip` an (`src/Traders.App/BugReport/`, #512). Darin liegt
ein Ordner gleichen Namens mit den Dateien unten; bis `6a50e10` legte F12 diesen Ordner selbst an. Das ist eine bewusste Erweiterung (Nutzer 24.12.2026),
nicht Verhalten des Originals.

**Berichte enthalten Bilder und Daten des Originals: nie in dieses Repo, kein Issue, keinen PR, keine Doku** (`AGENTS.md` 2.1). Sie gehören ins
private `kaaasi/traders-referenz` unter `fehlerberichte/<Ordnername>/`.

## Inhalt

| Datei | Inhalt |
|---|---|
| `bericht.md` | Text des Nutzers wörtlich, Version, Commit, Optionen, System, Anzeige, Ton, Woche, Phase, Spieler; Abschnitte wie die Issue-Vorlage „Testbefund v0.9“ |
| `screenshot.png`, `verlauf/` | Bild beim Tastendruck und die rund 10 s davor (4 je Sekunde), 320 × 200 mit Palettennummern; Dateiname: Abstand und Bildnummer |
| `zustand.json` | Bildnummer, Strahlrücklauf, Schritt von `main` (`programStep`) und der Wochenschleife (`weekStep`, `WeekLoop`), Zufall, Prüfsumme; `robotLoot` = Geldbeute je Roboter seit Beginn des letzten Kampfs mit 32 Bit (#541; im Datensegment steht nur das Low-Wort `DS:4BDA`) |
| `datensegment.bin`, `.txt` | ganzes Datensegment des Kerns und sein Format (`docs/analyse/DATENLAYOUT.md`) |
| `SAVEGAME.DAT` | nur im Menü einer laufenden Partie und bis zur Wochenbilanz: danach ist die Woche verändert, das Originalformat setzt aber an ihrem Anfang fort |
| `tasten.txt` | Tasten, die das Spiel bekam (5 min), mit Bild und Strahlrücklauf; Codes nach Tastenplatz, W, A, S, D setzt erst `LeftHandKeys` um (#501), beim Nachspielen ebenso |
| `ton.txt`, `meldungen.txt` | Ton-Log (5 min, `docs/analyse/AUDIOTHREAD.md` §8.5), letzte Meldungen und Ausnahmen |

Was das Programm selbst schreibt, enthält weder Benutzer- noch Rechnernamen (`Privacy`): `<Name>` steht für beide, `<Benutzerordner>` für das Benutzerprofil, `<Pfad>\x` für einen
vollen Pfad mit dem letzten Teil `x`; `.\x` liegt im Programmordner. Den Text des Nutzers ändert es nicht.

Eine Datei `….zip.unvollstaendig` ist ein abgebrochener Schreibversuch: Den Namen `….zip` bekommt der Bericht erst, wenn er ganz geschrieben ist. In Ordnern bis
`6a50e10` zeigt das `UNVOLLSTAENDIG.txt`.

## Ablauf

1. **Ablegen** (Leitstelle oder Nutzer): ZIP entpacken und den Ordner darin unverändert, nicht die ZIP, per PR (`daten/fehlerbericht-<datum>`) ins Referenz-Repo.
2. **Lesen:** `bericht.md`, `screenshot.png`, dann den Verlauf. Commit aus dem Bericht auschecken, wenn `main` weiter ist.
3. **Zustand laden:** `ReportedGame.Load(<entpackter ordner>, uhr)` (`tests/Traders.Tests/App/BugReport/ReportedGame.cs`) setzt einen frischen Host mit dem
   Datensegment am gemeldeten Aufruf der Wochenschleife fort; Tasten je Bild wie beim normalen Host mitgeben. Bis zur Wochenbilanz ist die Fortsetzung
   bitgleich (Test `A_reported_game_goes_on_from_its_data_segment`). Später beginnt der laufende Aufruf von vorn, was er schon geändert hat, bleibt: Steckt der
   Fehler mitten in einer Phase, mit den Tasten und Bildnummern aus `tasten.txt` vom letzten Wochenanfang an nachspielen.
4. **Mit dem RefEmu vergleichen:** denselben Zustand ins Original schreiben. Ab Wochenanfang: gespeicherte Werte (`SaveGame.Slots`) und Zufall `DS:10D2/10D4` wie in
   `HostLoadedWeekFrameDifferentialTests`. Einzelne Phase: der vorhandene Harness der Phase mit den Werten aus dem Datensegment und
   `OriginalProgram.Call`. Fernzeiger nicht übernehmen (Segmentwerte in `datensegment.txt`). Reine Bildfehler: Szene rendern und mit dem RefEmu-Bild vergleichen.
5. **Issue** im Code-Repo mit Vorlage „Testbefund v0.9“, Label `v0.9-test`: Befund in eigenen Worten, Woche, Phase, Schritte, Ordnername im
   Referenz-Repo. Keine Bilder, keine Daten, keine Originaltexte.
6. **Fixlauf** wie üblich: roter Regressionstest zuerst (`AGENTS.md` 2.6). Der Test liest den Bericht nicht (er liegt nicht unter `gamedata/`), sondern stellt
   den Zustand aus einzelnen Werten her.

Probe des Fensters ohne Originaldaten: `FEHLERBERICHT_BILD=<ordner>` mit dem Test `Pictures_of_the_window_for_a_look` schreibt Bilder über Farbbalken (nur noch Testbild);
`FEHLERBERICHT_MESSUNG=1` mit `Cost_of_the_recorder` misst den Ringspeicher.
