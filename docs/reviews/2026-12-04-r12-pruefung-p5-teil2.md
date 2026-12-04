# Abschlussprüfung Runde 12 – Teil P5, Fortsetzung (Prüfpunkt 1)

Fortsetzung von [`2026-12-04-r12-pruefung-p5.md`](2026-12-04-r12-pruefung-p5.md), Head `main` `49c966d`: Einstufung der nicht
portierten Far-Einsprünge (R12P-8) und Stichproben je Segment.

**Prüfpunkt 1 – Routinen.** Abgleich der Far-Einsprünge aus `T.EXE` (Funktionen von `tools/abdeckung.py` importiert) gegen Befunde,
Marker, Tags: in allen zwölf Segmenten kein Einsprung „portiert ohne Test“; unportiert sind 114. Einstufung nach R12P-8 (Aufrufer-Index
aller `9A`-Aufrufe der Disassemblierung; Stichproben `27C6:037A/03C3/03E4` selbst gelesen):

| Einsprünge | Einstufung | Beleg |
|---|---|---|
| `23CD:0570 0575 069B…06B9 06D4 06D9 06E3` | ersetzt | Sprungleiste `jmp far [cs:…]` auf VGA-Ziele, diese ✅ (`ModeXDriver.cs`) |
| `23CD:058A` | ersetzt | Zeiger Schrift/Atlas/Masken, nur `0DFD:0223`; Host-Heap (A007/A009/A042) |
| `23CD:166A`, `23CD:1715` | unerreichbar | nur bei `[090E]` = 2/63h bzw. −1; VGA setzt 1 (`0D73` `int 10h/1A00h`) |
| `21FD:0863`, `21FD:0977` | ersetzt | Code-Kästchen (R4 F1 = B, `CodeQuery.cs`); leere Marke (`WeekLoop`/`PhaseMachine`) |
| `21FD:08AA` | unerreichbar | Aufrufer `080A` hinter `07FA jmp short 0811`, kein Sprung auf `07FC…080A` |
| `2336:051E 0947` | ersetzt | Dword schreiben/lesen, nur aus `2336`, inline in `SaveGame.cs` |
| `27C6:0000 0027 03C3 0551 0576 042E 048B 04CE 0511 00E6` | ersetzt | Vektoren/PIT/DOS-Filter/DAC-Block/Huge-Kopie/AdLib → Host (A003–A005, A015, A025–A028, A047–A050, `Palettes.cs`); Joystick-Kalibrierung → `CalibrationFailed` (s. R12P5-4) |
| `2821:0008` | ersetzt | `PowerPacker.cs`, SHA256 gegen `tools/pp20.py` für 14 Dateien (E-*-Rest nur EGA); Szenen-Harnesses vergleichen entpackte Bilder indirekt mit dem RefEmu |
| `0D73:0712 04CA 04E7 00F8 03F9 049B 04A9 06F5 07B6 059A 064E` | ersetzt | Karten-/AdLib-/Maus-Init, Handler, `harderr`, Videomodus, Block-E/A → Host (A010, A027, A028, A047–A049) |
| `0D73:0396 03B4` | unerreichbar | nur aus `0D73:02BD` ohne Aufrufer |
| `0000` Long (`4F4E 4F89 4F90 4F98 4FA0 5037 5058 5189`) | ersetzt | `LongMath.cs`, `OriginalRandom.cs`, `ReportScene.cs`; M3 rot |
| `0000` `time()`-Familie, stdio/Datei, Speicher, Start/Ende, DOS/BIOS, `sprintf`/`printf`, Strings (51) | ersetzt | `BorlandClock.cs` (A014), Assets/`SaveFileHost` (A010, A047–A050), Host-Heap, A011, A027, A030, `FormatNumber` |
| `0000:35A4 41DF 41F4 3A82 4209 4235 3A72 45FE 423C 3F14 2674` | unerreichbar | nur aus `stime`, `0D73:013E/021F/0279/0296`, `hardretn`, tmpnam-Pfad – ohne Aufrufer (tmpnam: Hilfsagent, nicht vollständig) |

Stichproben (je Segment eine) gegen `analyse/disasm/<seg>.asm`, Befund, Port und Test – alle **stimmen**, Erwartung jeweils aus dem
RefEmu: `21FD:01BA` (LXMUL, `n+1` 16 Bit null-erweitert, LUMOD; `DS:10D2` nach 3000 Aufrufen, n = −32768/−2/0/32767), `23CD:378B`
(Linie, `jnc`/`jns`/`jng`; VRAM aller Ebenen), `0A96:0884` (Kacheln, `jg`/`jl`; ganzes DS + Bild), `0A69:0090` (`imul`, `shr`),
`0B67:0238` (Long-Vergleich), `21AF:00CA` (`cwd`+LXMUL, `idiv 4`), `2295:0001` (`%*lu`, DS:1127), `2295:006D`, `2336:000A/0539`
(Plätze 1–25, Datei bytegleich, Laden ganzes DS), `27C6:0268` (Joystick 8-Bit-Zähler), `0000:4FA3` (LDIV/LMOD über Beträge),
`0D73:07E0` (Maus, Betrag −32768). Kleinere Lücken ohne Befund: negative Maße in `0A96`/`21AF` nicht getestet (aus Spieldaten nicht
erzeugbar), `LongMath` ohne eigenes Tag (über Regeltests, M3 rot), nach dem Speichern wird DS nicht ganz verglichen.
