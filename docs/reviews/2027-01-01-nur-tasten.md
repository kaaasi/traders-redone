# Review PR #540 – nur Tasten: Joystick, Maus und Parallelport entfernt (#536)

Base `7c000ed975273233a3b5eea5515905f406562302` · Head `77f95024663e9aef654bd31068c104ab9632769f` · Reviewer Claude (Opus 5.6), unabhängige Sitzung, begonnen 31.12.2026.
Checkout sauber (`git rev-parse HEAD` = Head, `git status --porcelain` leer), Originaldaten `e2b970d`. Erstreview.

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Die drei Geräte sind aus Kern, Szene und Host verschwunden, und jeder Mensch hatte in allen geprüften Abläufen eine
funktionierende Tastensteuerung. Bits, Rechenzeit und Zufall der beiden Tastensteuerungen stimmen weiter mit dem RefEmu überein. Kein P0–P2, ein P3 (nur Doku).

## 2. Befunde

**T-1 (P3): `DATENLAYOUT.md` verweist auf entfernte Dateien und Tests.**
[Zeile 296](https://github.com/kaaasi/traders-redone/blob/77f95024663e9aef654bd31068c104ab9632769f/docs/analyse/DATENLAYOUT.md?plain=1#L296) nennt `JoystickReader.cs` als Ort der Konstanten,
[Zeile 302](https://github.com/kaaasi/traders-redone/blob/77f95024663e9aef654bd31068c104ab9632769f/docs/analyse/DATENLAYOUT.md?plain=1#L302) (`Stick1`/`Stick2`) nennt als Beleg „Differenztest `27C6:0268`“.
Zeile 301 (`MouseDriver`) hat der PR dagegen angepasst.

- **Beleg:** `git ls-files | grep -c JoystickReader` ergibt 0; `git grep -n "27C6:0268" HEAD -- src tests` findet nichts.
- **Wirkung:** nur Doku. Die Namen `MouseDriver`, `Stick1` und `Stick2` gibt es im Quelltext nicht mehr.
- **Vorschlag:** in Zeile 296 „bzw. `JoystickReader.cs`“ streichen; in Zeile 302 „G – `27C6:0268` (nicht portiert, #536)“ wie in Zeile 301.

### Zu den drei Prüfpunkten

1. **Reste:** Die Suche nach Joystick, Maus, Parallelport, LPT, Kalibrierung, `IControlDevices`, `KeyboardOnlyDevices`, `KeyboardControls` und `GameDevices` in
   `src`, `tests`, `tools`, `packaging` und `docs` (ohne Archiv, Reviews, Übergaben) ergibt außer T-1 nur Kommentare und Befunde, die das Entfernen nennen, und
   Unbeteiligtes (Asset-Viewer, DOSBox-Werkzeuge). `docs/analyse/abdeckung-grafik/` ist veraltet, das steht im PR.
   **RefEmu:** Entfernt sind nur die zuschaltbaren Gerätemodelle. Port 201h liest weiter FFh und `int 33h` liefert AX = 0, wie zuvor ohne Gerät.
2. **Alte Werte:** `KeyControls.Require` läuft an allen drei Stellen, an denen Art oder Computermerker eines Spielers wechseln können: Eintritt ins Hauptmenü, Laden,
   Umschalten. Weitere Schreibstellen in `src` gibt es nicht (Suche nach `IsComputer` und `ControlDevice`; `GameStateMapper` nutzt im Programm nur eine Überladung von `SaveGame.Write`).
   Geladen wird nur im Diskettenmenü, auch bei laufender Partie. Ein gescheitertes Laden ändert den Zustand nicht.
   Zwei eigene Proben (Abschnitt 3) bestätigen das, eine davon mit Dateien, die das Original selbst geschrieben hat.
3. **Tests:** Die Liste der gelöschten Tests im PR stimmt mit dem Diff überein (Vergleich aller Testmethoden von Base und Head); alle betrafen nur entfernte Geräte
   oder den entfernten Teil des Schalters. Keine Toleranz ist geändert. Menü, Szene, Steuerung und Gesamtpartien vergleichen weiter mit dem RefEmu.
   `--original-tasten` steuert nur noch `EnterFires` und `LeftHandKeys`; `LIESMICH.txt` und die Kommentare zum Aufruf stimmen (eine Hilfeausgabe hat das Programm nicht).

**Geänderter Startwert im Test:** `The_left_keys_follow_the_right_keys_…` startet das Original mit Art 2 und den Port mit Art 4. Das ist zulässig: `192D:1ACE`
zählt nur hoch, und verglichen wird erst der Endzustand, in dem beide Art 3 haben; dazu kommen Bilder, Zufallsaufrufe und Töne. Die Gegenproben M6 und M11 färben ihn rot.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh --hintergrund` (alle drei Läufe), letzte Zeile `ENDE-MARKER rc=0`:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 2252 | 0 | 12 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 881 | 0 | 877 |
| Pflichtlauf ohne Daten (muss scheitern) | 881 | 1371 | 12 |

CI auf diesem Head: `linux`, `tests (1)` … `tests (4)` und `tests (ohne-daten)` grün.

**Eigene Proben** (temporär, nicht eingecheckt), beide grün:

- **Zufallsmenü:** 300 Startwerte, je zwei Menüläufe nacheinander auf demselben Datensegment, beliebige Arten und Computermerker am Start, zufällige Tasten (F1–F4,
  Diskettenmenü, Steuerungsmenü, Weiterspielen), geladene Dateien mit beliebigen Arten und zu kurze Dateien. In jedem Bild hat jeder Mensch Art 3 oder 4, nach
  jedem Lauf liest `ControlReader` „hoch“ mit der passenden Taste. 396 Ladevorgänge, 3180 Wechsel Mensch/Computer. 450 der 600 Läufe endeten von selbst,
  die übrigen an der Grenze von 6000 Bildern.
- **Spielstände des Originals:** `2336:000A` im RefEmu schreibt `SAVEGAME.DAT` mit fünf Belegungen der Arten 0–5 und drei Mischungen aus Menschen und Computern; der
  Port lädt sie im Diskettenmenü und spielt weiter. Alle 15 Fälle wie erwartet, Computerspieler behalten ihre Zahl.

**Gegenproben** (je eine Änderung in einer Kopie, dann die betroffenen Testklassen; genannt sind nur Tests des PR oder ältere, nicht die eigenen Proben):

| Nr. | Änderung | rot in |
|---|---|---|
| M1 | keine Umstellung nach dem Laden | `KeysAndControlsTests`, `HostSessionTests` |
| M2 | keine Umstellung beim Umschalten | `KeysAndControlsTests`, `HostSessionTests` |
| M3 | keine Umstellung beim Eintritt ins Menü | `KeyControlsTests` |
| M4 | rechte und linke Standardtasten vertauscht | `KeyControlsTests`, `KeysAndControlsTests`, `HostSessionTests` |
| M5 | Computerspieler ebenfalls umgestellt | `KeyControlsTests`, `KeysAndControlsTests`, `HostSessionTests`, `ReportGameTests`, `MainMenuDifferentialTests`, `MenuFrameDifferentialTests` |
| M6 | F1–F4 wählen immer die rechten Tasten | `KeyControlsTests`, `KeysAndControlsTests`, `MainMenuDifferentialTests` |
| M7 | Art 5 bleibt stehen | `KeyControlsTests`, `KeysAndControlsTests`, `HostSessionTests` |
| M8 | Art 3: hoch und runter vertauscht | `ControlReaderDifferentialTests`, `KeysAndControlsTests`, `LogicCostTests` |
| M9 | Art 4 kostet einen Befehl mehr | `LogicCostTests` |
| M10 | falsche Beschriftung im Steuerungsmenü | `MenuSceneDifferentialTests`, `MenuFrameDifferentialTests` |
| M11 | zusätzliches `random` bei F1–F4 | `MainMenuDifferentialTests`, `MenuFrameDifferentialTests` |
| M12 | W, A, S, D auch mit `--original-tasten` | `KeysAndControlsTests` |
| M13 | anderer Text der Steuerung im F12-Bericht | `ReportGameTests` |

**Fundstellen in `T.EXE`** (Disassemblierung aus dem Referenz-Repo): `0E9E:0035` mit Art 4 ab `006F` und Art 3 ab `00C1` – Tasten und Reihenfolge wie im Port, Arten über 5
ohne Bits (`0060`–`0065`); `192D:1ACE` überspringt Computerspieler und zählt die Art hoch.

**Nicht geprüft:** Windows-Fassung und Spiel am Fenster von Hand.

**Akzeptierte `[APPROX]`:** A130 (`KeyControls.cs`, ersetzt A122) – bewusste Abweichung, vom Nutzer entschieden (24.12.2026 #490, 31.12.2026 #536). A024 und A067–A069 entfallen zu Recht.
