# 27C6:0043 / 27C6:03E4 / 27C6:037A / 27C6:03C3 / 27C6:041B / 27C6:0000 / 27C6:0027 / 27C6:00AC / 27C6:00D2 / 27C6:0551 / 27C6:0576 / 27C6:00E6 / 27C6:058B – Tastatur, Zeitgeber, Vektoren

- **Ladebild-Adresse:** Segment `27C6` (Dateioffset `0x2B260`, Länge `0x5B0`, Assembler, kein C-Rahmen). Unterbrechungsroutinen
  ohne eigenen Einsprung: Tastatur `27C6:0043` (IRQ 1, `int 9`), Zeitgeber `27C6:03E4` (IRQ 0, `int 8`), DOS-Filter `27C6:058B`
  (`int 21h`).
- **Aufgabe:** eigene Tastatur- und Zeitgeberunterbrechung für das ganze Spiel: Tastenzustand je Scancode, letzter Make-Code,
  Make-Zähler; Zeitgeber auf etwa 72,8 Hz mit Rückruf je Tick und Weitergabe an den alten Handler bei jedem vierten Tick.
- **Aufgerufen von / Phase:** Ein- und Ausschalten nur über `0D73:040E(Maske)` (Bit 0 Tastatur, Bit 1 Zeitgeber; Zustand in
  `DS:0648`, Filter-Merker `DS:065D`), beim Start aus `1777:0527` über `0D73:049B` mit Maske 3. Rückruf setzen: `21A7:000D`
  (Tonweg, `DS:0910`; Teil 3 der Spur). Auf Taste warten: `27C6:00D2` aus `186C:0BED`, `20B3:0083`.
- **Parameter / Rückgabe:** `041B(Offset, Segment)` setzt den Rückruf; alle anderen ohne Parameter und Rückgabe.

## Ablauf (eigene Worte)

- **`0043` Tastatur:** Byte von Port 60h lesen, Port 61h Bit 7 kurz setzen und zurücknehmen (Quittung). Bit 7 = 0 (Make):
  `DS:1158` = Code, Byte `DS:115D` += 1 (läuft über), `DS:3D47 + Code` = 1. Bit 7 = 1 (Break): `DS:3D47 + (Code & 7Fh)` = 0.
  Dann spezifisches EOI für IRQ 1 (`out 20h, 61h`). Kein Ringpuffer, kein BIOS-Aufruf, keine Umschalt- oder Sperrtasten-Logik.
  Der Präfix `E0h` (erweiterte Tasten) hat Bit 7 gesetzt und löscht damit `DS:3DA7` (Taste 60h); der folgende Code zählt wie
  bei der Grundtaste (Cursor hoch = `48h` wie Ziffernblock 8). Ein `cmp al, 7` nach dem Make-Zweig bleibt ohne Wirkung; der Block
  `27C6:008F` (Vektoren zurück, Textmodus, `int 21h/4Ch`) ist von dort nicht erreichbar (kein Sprung im Programm gefunden).
- **`037A` Zeitgeber an:** alten `int 8` (über DOS 35h) nach `CS:040E` und `CS:0412` merken, `int 8` auf `03E4` setzen, PIT
  Kanal 0 Modus 3 mit Teiler `4000h` (1 193 182 / 16 384 ≈ 72,82 Hz), `DS:117E` = `DS:1180` = 0.
- **`03E4` Zeitgeber-Tick:** zuerst Rückruf `call far [CS:0416]` (Vorgabe `27C6:041A` = `retf`), dann `DS:117E` += 1 und
  `DS:1180` += 1. Ist `DS:1180 & 3` ≠ 0: EOI, `iret`; sonst Sprung in den gemerkten Handler `[CS:0412]` (der das EOI gibt) – der
  alte Takt bleibt so bei 18,2 Hz. `117E` liest im Programm niemand außer dieser Routine (Codesuche über alle Segmente).
- **`03C3` Zeitgeber aus:** PIT-Teiler `FFFFh` (nicht `0` = 65 536; Abweichung ≈ 0,0015 % vom BIOS-Takt), alten Vektor zurück.
- **`0551` / `0576` DOS-Filter:** setzt bzw. entfernt `058B` als `int 21h`. `058B` fängt „Vektor 8 lesen“ (liefert `[CS:040E]`)
  und „Vektor 8 setzen“ (schreibt nur `[CS:0412]`, das Ziel der Weitergabe) ab; alles andere geht an das alte `int 21h`. Ein
  später geladener Treiber hängt sich damit hinter den Spielhandler statt ihn zu ersetzen. Befehle für „Vektor 8 setzen“
  (Rechenzeit, #429 A073; so setzt FXDRIVER am Ende eines Stücks `int 8` zurück): `pushf`, `cmp`, `jnz`, `cmp`, `jz` (5), dann
  `05A7`–`2821:0007` (10) – zusammen 15 (`HostSound.DosSetTimerVector`, Differenztest `HostSoundInterruptCostTests`).
- **`0000` / `0027`:** `int 9` auf `0043` setzen (alten Vektor in `DS:1159`) bzw. zurück. **`00AC`:** Tastentabelle `3D47…3DC6`
  löschen und den BIOS-Tastaturpuffer leeren: nur das niedrige Byte des Kopfzeigers `0040:001A` wird nach `0040:001C` (Ende)
  kopiert (`27C6:00C5`, Byte statt Wort; ohne Folge für den Port, der BIOS-Puffer hat keine Entsprechung). **`00D2`:** `DS:115D` = 0, warten bis ein Make kommt (Nachtrag R9 Spur `ende`: aufgerufen nur von `20B3:0083`; Port `EndScreens.WaitKey` – `115D` = 0, je Bild ein Abfragen, bis der Tastaturtreiber zählt; `WaitKeyDifferentialTests`).
- **Joystick** (für `0E9E`, Befund [0E9E_000E_steuerung.md](0E9E_000E_steuerung.md)): `00E6(n, Schritt)` kalibriert über Port
  201h (Mitte, dann zwei Ecken; Schrittweiten `DS:1166…117C`, je mindestens 1), `0268(n, Ziel)` liest Achsen als vorzeichen-
  behaftete Stufen nach `Ziel[0..1]` und Knöpfe in AX (Bit 0 = Knopf 1, Bit 1 = Knopf 2; Joystick 1 Bits 10h/20h, Joystick 2
  40h/80h von Port 201h). Ohne Kalibrierung (Schrittweite 0) endet die Zählschleife in `0268` nicht.
  **Wartet jeder Schritt von `00E6`** über `0213` auf einen Knopf (Port 201h, Bits 4/5 bzw. 6/7 aktiv niedrig) oder Esc
  (`DS:3D48`): Ohne Gerät liest Port 201h `FFh`, kein Knopf kommt, nur Esc beendet den Schritt – mit Rückgabe 1 (Kalibrierung
  gescheitert), danach zeigt `192D:197F` das Steuerungsmenü erneut und der Joystick ist nicht gewählt. Host (#403, Entscheidung
  Leitstelle F5): `SaveFileHost.CalibrationFailed` meldet in jedem Schritt Misserfolg (`[ORIGINAL] 27C6:00E6`, nur diese Rückgabe,
  kein Port-Zugriff). Tests: `HostCalibrationDifferentialTests.cs` – `00E6` im RefEmu ohne Gerät mit Esc (AX = 1, alle sechs
  Kombinationen von Joystick 1/2 und Schritt 0–2), ohne Esc und Knopf endet der Aufruf nicht; Hauptmenü mit Host gegen Original
  (Joystick gewählt → Misserfolg → Menü erneut → anderes Gerät).
- Übrige Einsprünge ohne Bezug zur Eingabe: `042E` (DAC-Register laden, aus `0D73`/`2295`), `048B`/`04CE` (Bytekopie über
  Segmentgrenzen rückwärts/vorwärts, `186C`), `0511` (AdLib-Register über Port `DS:2BE8`, `0D73`).

## Zustand

| DS-Offset | Breite | Bedeutung | gelesen/geschrieben |
|---|---|---|---|
| `3D47` | B[128] | Tastenzustand je Scancode (1 gedrückt, 0 los) | G `0043`, `00AC`; L u. a. `0E9E`, `21FD:07A5` |
| `1158` | B | letzter Make-Code | G `0043`; L/G `21FD:07A5` (Code-Abfrage) |
| `115D` | B | Make-Zähler (mod 256) | G `0043`, `00D2` |
| `1159` | Far | alter `int 9` | G `0000`, L `0027` |
| `117E` / `1180` | W | Tickzähler (72,82 Hz); `1180 & 3` steuert die Weitergabe | G `037A`, `03E4` |
| `115E…1165`, `1166…117C` | W | Joystick-Kalibrierung (Ecken, Mitte, Schrittweiten) | G `00E6`, L `0268` |
| `0648`, `065D` | W | eingeschaltete Handler (Maske), DOS-Filter aktiv | G `0D73:040E` |

## Seiteneffekte in Reihenfolge

Eingabe (Port 60h/61h, 201h), Zeitgeber (PIT, Vektoren 8/9/21h), PIC-EOI. Kein Zufall, keine Grafik. Der Rückruf je Tick ist der
einzige Weg vom Zeitgeber in den Ton (`21A7:000D`, Teil 3).

**Spieltakt:** Weder `117E` noch `1180` dienen dem Spiel als Uhr; gewartet wird auf den Strahlrücklauf (`0D73:00D3`: Port 3DAh
Bit 3 erst 0, dann 1 – ein Bild bei 70 Hz) und auf Make-Codes. Der Host braucht daher zwei Takte: Bildtakt (Rücklauf) und
PIT-Tick 72,82 Hz für den Tonrückruf.

## C#-Umsetzung

`src/Traders.App` (Host, R3): `Input/KeyStateTable.cs` (`0043` als `Receive`, Tabellenteil von `00AC` als `Clear`, Abbild in
ein DGROUP-Bytefeld mit `CopyTo`), `Timing/TimerTicks.cs` (`03E4`: Rückruf, beide Zähler, Weitergabe), `Timing/HostClock.cs`
(Teiler aus `037A`; Host-Zeit → Ticks und Bilder ohne Rundungsdrift; Bildtakt 70 Hz wie der RefEmu, `[APPROX]`).
Host-Ersatz ohne Original: `Input/HostKeyMap.cs` (Tastenplatz → Set-1-Bytes mit `E0h`; siehe „Tasten nach Platz“),
`Input/HostKeyboard.cs` (gehaltene Tasten → Scancodes des Spiels), `Input/KeyboardEdges.cs` (Reihenfolge gleichzeitiger Änderungen, keine Tastenwiederholung, `[APPROX]`),
`HostGame.MaxStep` (Stillstand > 0,25 s wird nicht nachgeholt, `[APPROX]`). Nicht portiert: Vektor- und PIT-Verwaltung, DOS-Filter,
`00D2` (Warteschleife; im Host Sache der Phasenmaschine), Joystick.

## Tasten nach Platz, Enter als Feuer (#490)

**Platz statt Beschriftung:** Das Original liest Scancodes, also Tastenplätze. MonoGame DesktopGL 3.8.6 kennt nur Beschriftungen:
`SdlGamePlatform.SdlRunLoop` gibt `Event.Keysym.Sym` (Tastencode der eingestellten Belegung) an `KeyboardUtil.ToXna` und legt das Ergebnis in die
Liste, die `Keyboard.GetState()` liefert; `Keysym.Scancode` liest die Schleife nicht (IL der Bibliothek). Auf deutscher Tastatur waren deshalb Y und Z vertauscht,
Ü, Ö, Ä, ß und `´` fehlten (kein Eintrag in der Tabelle von `ToXna`), `+` kam als `4Eh` (Ziffernblock) und `<` nur deshalb als `56h`,
weil `ToXna` das Zeichen `<` so benennt. Der Host liest die Plätze jetzt mit `SDL_GetKeyboardState` (`SdlPcmOutput.HeldKeys`, `KeyPosition` = `SDL_Scancode`).
Nur das Meldefenster von F12 arbeitet weiter nach Beschriftung und mit `TextInput`.

**Enter als Feuer** (bewusste Abweichung, `Deviations/EnterFires.cs`, aus mit `--original-tasten`): Enter und Ziffernblock-Enter halten zusätzlich zu `1Ch` auch
`52h`. Alle Stellen im Original, die einen der Codes oder „beliebige Taste“ lesen (Suche nach den Adressen über das ganze Ladebild,
Test `The_original_reads_Enter_and_fire_in_different_places`):

| Gelesen | Stellen | Folge |
|---|---|---|
| `1Ch` (`DS:3D63`) | nur Menüs `192D`: Hauptmenü `0328`, Stufe `0554`, Einstellungen `0BD4`, Diskette `1146`, Info `1290`, Steuerung `1A90`; jede wartet danach an `0335`, `0561`, `0BE1`, `1153`, `1299`, `1A9D` auf das Loslassen | Die Menüs lesen `52h` nicht und rufen `0E9E` nicht auf |
| `52h` (`DS:3D99`) | nur `0E9E:00AF` (Steuerungsart 4) | Die Spielphasen lesen `1Ch` nicht |
| beliebige Taste, Make-Zähler `DS:115D` | nur `27C6:00D2`; aufgerufen von `20B3:0083` (Endbild) und `186C:0BED` (Ladebild, nicht im Port) | löscht den Zähler und wartet auf ≠ 0: zwei Makes wirken wie einer |
| beliebige Taste, `DS:1158` und indiziert `3D47 + Code` | nur `21FD:07A5` (Code-Abfrage) | nicht im Port |

Weil jedes Menü erst nach dem Loslassen weitergeht, ist die Taste, die das Steuerungsmenü bestätigt, beim ersten Abfragen der Steuerung oben. Ein eigenes Warten auf
das Loslassen ist nicht nötig (Test: je 5 s gehalten, `Enter_held_in_the_menus_does_not_fire_in_the_game`). Umgekehrt bestätigt ein aus dem Spiel
heraus gehaltenes Enter das Hauptmenü nach dem Partie-Ende; das war vorher schon so, wenn man das Endbild mit Enter verließ.

## W, A, S, D (#501)

Bewusste Abweichung (Nutzer 25.12.2026), `src/Traders.App/Deviations/LeftHandKeys.cs`, aus mit `--original-tasten`: Die Steuerungsart 3 („linke Tasten“) reagiert im
Spiel auf die Plätze W hoch, S runter, A links, D rechts; Feuer bleibt die Leertaste. Der Kern liest weiter die Codes des Originals, der Host setzt die Plätze um.

Alle Stellen im Original, die einen der sieben Codes lesen (Suche nach den Adressen über das ganze Ladebild, Test
`The_original_reads_the_left_keys_in_the_menus_and_the_control_reader_only`):

| Platz | Code | Menüs `192D` | Spiel (nur `0E9E:0035`) | Spiel jetzt |
|---|---|---|---|---|
| Q | `10h` | `0314`, `0321` Programmende | `00E1` hoch | – |
| A | `1Eh` | `12ED` „fortsetzen?“ ja | `00F2` runter | links (`2Ch`) |
| S | `1Fh` | `0BBF`, `0BCD` Ton; `1131`, `113F` Speichern | – | runter (`1Eh`) |
| Z (deutsch Y) | `2Ch` | – | `00D2` links | – |
| X | `2Dh` | – | `00C1` rechts | – |
| W | `11h` | – | – | hoch (`10h`) |
| D | `20h` | – | – | rechts (`2Dh`) |

P (`21FD:0245`), O, L, N und V sind nicht betroffen.

- **Umschaltpunkt:** Beginn und Ende der Wochenschleife (`ProgramStatus.InWeek` vor dem Bild). Menüs und `0E9E` laufen nie gleichzeitig; im Bild des Wechsels liest
  keine Seite eine der Tasten (die Woche beginnt vor der ersten Abfrage, das Hauptmenü mit dem Ausblenden).
- **Am Übergang gehaltene Tasten** aus der Tabelle gelten auf der anderen Seite als losgelassen, bis sie neu gedrückt werden. Sonst würde das A, das „fortsetzen?“
  beantwortet (`192D:12ED` wartet nicht auf das Loslassen), die Figur nach links bewegen, und ein gehaltenes S schaltete nach dem Spiel den Ton aus. Alle anderen Tasten bleiben,
  auch die Leertaste: Sie bedeuten auf beiden Seiten dasselbe.
- Der Make-Zähler `DS:115D` („beliebige Taste“) zählt die gedrückten Tasten vor der Umsetzung: Der Wechsel ist kein neuer Druck, und Q, Y und X zählen dort weiter.
- `tasten.txt` im Fehlerbericht enthält die Codes der Plätze; beim Nachspielen setzt der Host sie wieder um.

## Prüfung

RefEmu-Proben `tests/Traders.Tests/App/OriginalInputProbeTests.cs` (nach dem Hochlauf ins Hauptmenü): Vektoren 8/9 zeigen auf
`03E4`/`0043`, PIT-Teiler `4000h`; Tickzähler +728 ± 1 in 10 emulierten Sekunden, BIOS-Uhr `0040:006C` ein Viertel davon;
Make/Break von Umschalt links (Tabelle, letzter Code, Zähler); `E0 48`/`E0 C8` (Tabelle 60h gelöscht, Cursor wie `48h`);
Überlauf des Make-Zählers ohne Nachbarbyte. Nicht geprüft: Joystick (RefEmu ohne Port 201h-Gerät), Rückruf je Tick (Teil 3).

Differenztests: `tests/Traders.Tests/App/HostInputDifferentialTests.cs` – 300 zufällige Bytes (Umschalt-, Sperr- und unbelegte
Tasten, `E0h`, Codes `00h`/`7Fh`/`FFh`) nach dem Hochlauf, nach jedem Byte Tabelle, letzter Make-Code und Zähler gleich; `00AC`
auf zufälliger Tabelle (Nachbarwörter unberührt); Host-Tasten → Tabelle → `0E9E:0035` im Original. `HostTimerTests.cs` – `037A`
auf dem Ladebild (Teiler, Zähler 0, Vektor 8); `03E4` mit Startwerten 0/0, FFF0h/FFFEh (Überlauf), 7/1, 8000h/3 über 1,5–5 s:
Zähler und Anzahl der Weitergaben (BIOS-Uhr) gleich, Tickzahl = Zeit · 72,82 Hz ± 1. Host-Uhr unabhängig von der Bildrate
(30–1000 Hz, unregelmäßige Schritte).
