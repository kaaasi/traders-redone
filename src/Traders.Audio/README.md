# Traders.Audio (Arbeitspaket AP4)
Musikformat „A.H.“, Nachbildung von FXDRIVER (int 64h) und OPL2-Emulation.

## `Opl/` – OPL2-Synthese (R9, Spur `klang`)

C#-Übertragung der YM3812-Teile von [ymfm](https://github.com/aaronsgiles/ymfm) (BSD 3-Clause, `THIRD_PARTY.md`; F1 = B).
Kein Original des Spiels, daher ohne Originalmarker.

| Typ | Aufgabe |
|---|---|
| `Opl2` | Chip: `WriteRegister`/`WritePort`, `Generate` mit 3 579 545 / 72 ≈ 49 716 Hz, 16 Bit mono, DAC-Rundung (YM3014). Nicht nachgebildet: Zeitgeber, Statusregister, CSM. |
| `OplStream` | `Opl2` auf Ausgaberate (44,1/48 kHz), lineare Interpolation mit exaktem ganzzahligem Schritt (ohne Drift). Schreibungen erreichen den Chip **eine je Chipsample** (wie die Wartezeit von 23 µs nach jeder Datenschreibung am echten Chip); sonst verliert ein Aus/An desselben Ticks den Neuanschlag (#285–#287, `docs/analyse/TON.md` §6). |
| `OplWrite`, `OplClock` | Schnittstelle der Tonspuren: `(Tick, Register, Wert)`; Tickrate als exakter Bruch (`Pit`, `TimerTick`). |
| `OplRenderer` | Folge von `OplWrite` → PCM; Lesen des Textformats von `OplTrace.WriteText`; WAV schreiben. |

Deterministisch: gleiche Schreibfolge an gleichen Samplepositionen → bitgleiche Ausgabe. Tests:
`tests/Traders.Tests/Audio/Opl*` (Erwartungen aus dem YM3812-Datenblatt; `OplTraceTests` mit echter Menü-Folge aus dem
RefEmu, WAV mit `OPL_WAV_OUT=<verzeichnis>` – nie ins Repo).

**Host** (`src/Traders.App/Audio/`): `HostAudio` (Ausgabe `SdlPcmOutput`: SDL2-Audiogerät per P/Invoke, `SDL_QueueAudio`,
S16 little-endian mono, 44,1 kHz, Warteschlange je Update auf den Füllstand für das längste Update aufgefüllt, ohne Tongerät stumm
weiter; seit #379 kein OpenAL) mit `OplScheduler` (Schreibungen mit Host-Tick → Samplestelle relativ zum gespielten Sample und zur
Host-Zeit, Neuverankerung bei Rückstand; #447, `docs/analyse/TON.md` §8). Einbindung in `HostGame`: je Update
`SetHostTime(HostClock.Clocks)`, Schreibungen mit `Write(tick, reg, wert)`, dann `Update(elapsed)`.

**Hörprobe:** `traders-tools opl-wav <opl-trace.txt[.gz]> <out.wav> [rate]` rendert eine `OplTrace`-Textdatei
(z. B. `opl.txt.gz` aus `GameRunTests` mit `REFEMU_GAME_OUT`, oder `opl-menu.txt` aus `OplTraceTests` mit `OPL_WAV_OUT`).
