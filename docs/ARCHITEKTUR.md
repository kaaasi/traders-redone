# Architektur und Verträge

- Traders.Core: deterministische Originalsemantik, Zustand, RNG und Savegame-Codec; keine
  Projektabhängigkeiten. Keine UI, Host-Uhr, Dateizugriffe oder eigene Zufallsquelle.
- Traders.Assets: Ressourcenformate und Export; keine Abhängigkeit auf Viewer oder RefEmu.
- Traders.Vga / Traders.Audio: Ausgabeoperationen auf Assets; verändern keinen Spielzustand/RNG.
- Traders.Viewer / Traders.Tools: Host-Ein-/Ausgabe und Darstellung.
- Traders.RefEmu: unabhängige Ausführung des Originals, Testorakel; nie Laufzeitabhängigkeit des Core.
- Traders.Tests: verbindet Portierung und Original für Differenztests.

OriginalProgram.LoadOnly/BootToMainMenu, Call, DataSegment und Frame bilden den Vertrag für
Differenztests. Neue Hooks additiv und mit der Spur `refemu` (Leitstelle) koordinieren; Aufrufkonvention, Segmentbasis,
Zeit-/Eingabemodell sowie zulässige Seiteneffekte dokumentieren. Tests vergleichen Rückgaben,
relevante Speicherbereiche und Seiteneffekte. Erwartungswerte nicht aus der Portierung selbst
gewinnen. Der Emulator ist ebenfalls Software: unabhängige CPU-Testdaten und Originalbefunde behalten.

DGROUP ist das Byteabbild, GameState das modellierte Zustandsobjekt, SAVEGAME.DAT das historische
Dateiformat. Letzteres enthält nicht alle Zustandsfelder (z.B. RNG-Seed). Ein künftiger Replay- oder
Netzwerksnapshot braucht zusätzlich RNG, Zeit-/Eingabefolge und Phasenzustand, versioniert und mit
Wiederanlaufstest. Dies ist ein Zukunftsvertrag, keine bereits implementierte Netzwerkfunktion.

CPU-Interpreter bei fachlichen Änderungen nach Instruktionsgruppen aufteilen, wenn dies Reviews
verbessert; kein rein kosmetischer Großumbau parallel zu laufender RefEmu-Arbeit. Gemeinsame Schnittstellenänderungen
als eigene Vorarbeit integrieren, danach abhängige Pakete darauf aktualisieren.

## Start ohne Originaldateien (#503)

Bewusste Erweiterung (Nutzer 25.12.2026), nur im Host: `Startup/OriginalFiles` sucht den Ordner (Angabe beim Start, dann nur diese; sonst `gamedata/dos` am Programm und darüber, am
Arbeitsordner und darüber, gemerkter Ordner; der erste vollständige gilt), `Startup/RememberedFolder` merkt ihn in `%LOCALAPPDATA%\TradersRedone\originalordner.txt`,
`Deviations/OriginalFilesStart` zeichnet die Meldung mit `PixelFont` und macht aus einem gezogenen Pfad das Programm. `HostGame` tauscht danach Programm, `HostLoop` und
`BugReportControl` aus. Pflicht sind `T.EXE`, `ENGLISCH.TXT`, `FONTS.PP`, `MASKS.PP` und die zehn `V-*.PP`; ohne `FXDRIVER.EXE` und `*.CMF` läuft das Spiel wie bisher ohne Musik.

- **`Window.FileDrop`** liefert MonoGame DesktopGL 3.8.6 (SDL-Ereignisse `DropFile`, `DropComplete`). Belegt mit dem laufenden Programm unter Xvfb und echtem Ziehen (XDND): leerer
  Ordner → Meldung nennt ihn, Ordner über `dos` → Spiel startet, zweiter Start ohne Angabe → Hauptmenü. Unter Windows nicht ausgeführt.
- **Gemerkt** wird erst, wenn das Programm mit den Dateien läuft. Der Pfad kommt in keine Meldung des Programms und nicht ins Bild des Fehlerberichts.
