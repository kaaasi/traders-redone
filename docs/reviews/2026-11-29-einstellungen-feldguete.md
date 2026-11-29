# Review: Fixlauf einstellungen-feldguete (#300)

- **Geprüft:** Head `b76c704027118a99991bd293bb253a78e2656590`, Base `04385cb`; `git rev-parse HEAD` = Head,
  `git status --porcelain` leer. Originaldaten aus `kaaasi/traders-referenz` `0183d15` (Hashes geprüft),
  Disassemblierung lokal mit `tools/segmap.py`. Reviewer: Claude Opus, frische Sitzung ohne Implementierungskontext.

## 1. Merge-Empfehlung

**Ja** für genau `b76c704`. Alle drei Läufe von `tools/pruefen.sh` sind grün. Zu `beleg-strittig` (#296) habe ich beide Belege
ausgeführt. **Der Gegenbeleg aus #300 trägt:** Die Abweichung aus #293 entsteht nur, wenn die Probe das Start-RETURN des
Originals in Wanduhrzeit plant. Plant man es nach Hauptmenü-Durchläufen, macht das Original genauso viele Durchläufe wie der Host
(20). Dann sind Feldgüte und das ganze DS gleich, Bild für Bild bis Woche 4. Ein Fehler in Kern oder Host liegt für #296 nicht vor.
Die Prüfnaht `AfterCardSelected` ist sauber. Der neue Test erkennt grobe Abweichungen im Rücklauftakt, feine Abweichungen
erkennen die vorhandenen Menütests (B-1). Offene Punkte sind nur P3.
Hinweis zur Merge-Prüfung (§6 Nr. 2): `main` ist seit der Base im Code neu (`eecdfb6`, kauf-ki). Ein Merge ist konfliktfrei
(`git merge-tree`), danach ist die CI auf dem neuen Head nötig.

## 2. Befunde

**Strittiger Beleg #296 – Entscheidungsgrundlage (kein Befund gegen den PR).**
- *Befund aus #293 nachgestellt:* Worktree `paket/sammel` `6f5b6b5`, nur der Skip von
  `Whole_game_to_the_lowest_regular_target_runs_frame_by_frame_to_the_teardown` durch `[GameDataFact]` ersetzt.
  `dotnet test … --filter FullyQualifiedName~Whole_game_to_the_lowest_regular_target` → **rot**:
  `frame 0 (host frame 311, week 0, call 3, its frame 0): DS:45DE original 00, host 02 (from DS:45DA original 000303030002020101020203, host 000303030202020101020203)`.
  Eine Spur an `192D:0345` zeigt den Grund. Im Original kommt Durchlauf 2 bei 17,470 s und Durchlauf 3 (nach dem Einstellungsmenü)
  bei 20,968 s, also nach rund 245 Bildern Wanduhrzeit. Das RETURN bei 260/70 s fällt dadurch schon in Durchlauf **10**.
  Der Host ist zur selben Bildzahl bei Durchlauf **20**.
- *Gegenbeleg aus #300 nachgestellt:* Dieselbe Probe, nur das Start-RETURN der Originalseite bei Durchlauf 2 + 17 geplant
  statt in Wanduhrzeit (Umgebungsvariable in der lokalen Kopie, F7/F2/RETURN unverändert). Damit macht das Original **20**
  Durchläufe wie der Host. Bild 0 und alle weiteren Bilder sind gleich (Zufallszustand, DS ohne `Ignored`, Bild, Ton) bis
  `frame 46907 (host frame 47218, week 4, call 4, its frame 757): sound command 19894: original … int 64h 12h …, EffectsReset, callback 0000:0732, Effect 0016 | host callback 0000:0732, Effect 0000`.
  Das ist ein anderer Befund, Ton in Woche 4 (siehe Hinweise).
- *`T.EXE`:* `192D:0A05` ruft `21A7:0054(0,2)`, `0A26`, `0AB4` und bei `0A20` near `00C5` (Neuaufbau mit `random`, Fade-in
  `21FD:0353` bei `00C5+0166`). Die Hauptschleife zieht `random(1)` bei `0345`. Die Lesart im Befund
  ([192D_0007_menues.md#L88](https://github.com/kaaasi/traders-redone/blob/b76c704027118a99991bd293bb253a78e2656590/docs/routines/192D_0007_menues.md#L88))
  stimmt damit überein. Rechenzeit des Originals in Wanduhrzeit hängt von der CPU ab (RefEmu 3 MIPS). Der Port rechnet ohne sie,
  das war schon vorher dokumentiert. Ein Vergleich je Rücklauf ist darum der richtige Maßstab.
- Der neue Differenztest bestätigt den Gegenbeleg. `New_game_after_the_settings_menu_has_the_original_land` ist in beiden
  Szenarien grün. Die Gegenprobe `Wall_clock_key_times_…` ist ebenfalls grün und zeigt damit die Abweichung bei Wanduhrzeit.
  Die Erwartungswerte stammen aus dem RefEmu (`RunOriginal`), nicht aus dem Port.

**B-1 (P3): `HostSettingsNewGameDifferentialTests` erkennt den Rücklauftakt des Hosts nur grob.**
[HostSettingsNewGameDifferentialTests.cs#L204](https://github.com/kaaasi/traders-redone/blob/b76c704027118a99991bd293bb253a78e2656590/tests/Traders.Tests/App/HostSettingsNewGameDifferentialTests.cs#L204):
Der Test vergleicht nur die Zahl der Durchläufe bis zum Start, den Zufall und das DS am Ziel. Gegenproben in einer Kopie von `b76c704`:
- M1: Kern-`MenuWait.Retrace` am Ende von `SettingsMenu` (`MainMenu.cs`), ohne Rücklauf der Szene → hier **grün** (3/3).
  Diese Grenze hat der Fixlauf genannt. Rot werden `MainMenuDifferentialTests` (`settings-*`, 3),
  `MenuFrameDifferentialTests(settings)` und `MenuSceneDifferentialTests(settings)`.
- M2: `FadeInFastSteps` mit einem Rücklauf mehr (`FrameSteps.cs#L47`, 2 Rückläufe mehr im Fenster) → hier **grün** (3/3).
  Rot werden 10 und mehr Fälle von `MenuFrameDifferentialTests` und `HostMenuPictureDifferentialTests` (u. a. `settings`).
- M2b: dieselbe Stelle mit vier Rückläufen mehr → hier **rot** (2/3, `Assert.Equal` der Durchläufe; die Wanduhr-Gegenprobe bleibt grün).

Die Testsuite als Ganzes hat damit keine Lücke. Der Test selbst ist aber unempfindlich für Abweichungen unter etwa einem
Durchlauf (2 Rückläufe). Vorschlag: `Assert.True(made <= 1, …)` wie in `HostMenuPictureDifferentialTests` (Zeile 130)
übernehmen oder die Grenze im Testkommentar nennen.

**Prüfnaht `AfterCardSelected` (B1 aus #75), kein Befund.** Die Naht steht in
[Pages.cs#L46](https://github.com/kaaasi/traders-redone/blob/b76c704027118a99991bd293bb253a78e2656590/src/Traders.Vga/Layers/Pages.cs#L46)/[L67](https://github.com/kaaasi/traders-redone/blob/b76c704027118a99991bd293bb253a78e2656590/src/Traders.Vga/Layers/Pages.cs#L67).
Gesetzt wird sie nur in `PageLayerTests.cs:123` (`grep -rn AfterCardSelected src tests`); im Spiel ist sie null. Sie liegt an der
Stelle des Original-Hooks `0B67:003B`, dem Rücksprung von `23CD:04F6`. Für Modus 1 springt `0B67:000F` direkt nach `0032`.
Die Kartenwahl kommt also vor der 500h-Allokation, und die Reihenfolge im Port stimmt. Gegenproben:
M3 (Naht nicht aufgerufen) → 3/3 rot; M4 (zweite `FillRect` weg) → 2/3 rot. Grün bleibt der Fall `buffer 0`, der richtig nichts füllt.

**Erwartet offen #75 B2, B3: nur teilweise bestätigt (P3, Pflege von #75).**
- B2 ist **schon behoben** (`ecf55a2`, Spur sammel R9). [GRAFIK.md#L145](https://github.com/kaaasi/traders-redone/blob/b76c704027118a99991bd293bb253a78e2656590/docs/analyse/GRAFIK.md#L145)
  nennt neun Einreihaufrufe mit Verweis auf #75 R3S-B2.
- B3 Teil 1 (Kommentar zur Linienrichtung) ist behoben, siehe `CommandListTests.cs#L332–334`. **Offen** ist Teil 2: `AddRandom`
  wird mit `h.Rng.Next(20)` aufgerufen (L211). Laut Kommentar (L48) stehen „18–19“ für Zahlen, die `switch` hat aber nur
  `case 13 or 18`. Art 19 läuft also leer; das ist harmlos.
- Für #75 bleibt danach nur der Rest von B3 offen.

**Hinweise (keine Befunde gegen #300):**
- Ein neuer Befund für die Leitstelle zeigt sich, sobald die Probe aus #293 die Tasten nach Durchläufen plant. Dann fehlen
  ab Woche 4, Aufruf 4, Bild 757 im Host Tonbefehle (`int 64h 12h`, `EffectsReset`, `Effect 0016`). Der Skip-Text in #293 nennt
  dieselbe Form für Woche 9 ohne F7. Ein eigenes Issue ist sinnvoll.
- Der Kurzaufruf nennt `tools/pruefen.sh --hintergrund`. Weder auf `b76c704` noch auf `main` gibt es diese Option, sie steht
  nur auf `paket/sammel`. Ohne sie läuft das Skript im Vordergrund und wurde nach 2 min abgebrochen. Ich habe es danach mit
  `nohup setsid` gestartet.

## 3. Ausgeführte Prüfungen

| Prüfung | Befehl | Ergebnis |
|---|---|---|
| Zugriff | `git ls-remote …/traders-redone HEAD`, `…/traders-referenz HEAD` | beide ok |
| Vollprüfung | `nohup setsid tools/pruefen.sh` (alle drei Läufe) auf `b76c704` | grün |
| #293 ohne Skip | `dotnet test --filter …Whole_game_to_the_lowest_regular_target` (`6f5b6b5`) | rot bei Bild 0, `DS:45DE` |
| #293, RETURN nach Durchläufen | wie oben, Start-RETURN bei Durchlauf 2 + 17 | Feldgüte und DS gleich; rot erst bei Bild 46907 (Ton) |
| M1 / M2 / M2b | Filter `HostSettingsNewGameDifferentialTests` (+ Menütests) | grün / grün / rot; Menütests bei M1, M2 rot |
| M3 / M4 | Filter `InitializePages_0B67_0002` | 3/3 rot / 2/3 rot |
| Konflikt mit `main` | `git merge-tree --write-tree origin/main b76c704` | konfliktfrei |

Tabelle aus `tools/pruefen.sh` zum Head `b76c704`:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (TR_REQUIRE_GAMEDATA=1) | 1402 | 0 | 0 |
| Ohne Originaldaten (TR_SKIP_GAMEDATA=1) | 589 | 0 | 474 |
| Pflichtlauf ohne Daten (muss scheitern) | 589 | 813 | 0 |

Markerbericht: 835 `[ORIGINAL]`, 54 `[APPROX]`. Der PR bringt keine neuen `[APPROX]`.
Akzeptiert ist die schon dokumentierte Abweichung „Port rechnet ohne Rechenzeit, Vergleich je Rücklauf“ (`192D_0007_menues.md`).
Annahme, nicht geprüft: Das Verhalten auf echter Hardware ist bei anderer CPU-Geschwindigkeit genauso wie bei 3 MIPS im RefEmu.
Die Zahl der Durchläufe in Wanduhrzeit hängt dort von der CPU ab.
