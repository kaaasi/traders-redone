# Review PR #444 – Werkzeuge Windows-Abschlussprüfung (`tools/dosbox/`, Erstreview)

Head `dd74c813734c04713273c8353246792274c53229`, Base `9db919f46e06eb728da32a11b0bc5ccb1f0adea4`. Reviewer: Claude (Sonnet 5.5,
geplanter Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (`git rev-parse HEAD` = Head, `git status --porcelain`
leer). **Nur Codelesen und Python-Stichproben:** SDK, `tools/pruefen.sh` und Windows-Teile nicht ausgeführt (reine Werkzeug-PR,
Windows nötig). Referenz-Repo erreichbar (`traders-referenz` `6015890`, `windows-abschluss/v0.9/`); Originaldaten des Spiels nicht gebraucht.

## 1. Merge-Empfehlung

**Ja** für genau diesen Head, mit Einschränkung „nur Codelesen“ (kein Testnachweis nach `zusammenarbeit.md` §6 Nr. 4). Der Diff
berührt nur `tools/dosbox/` (8 neue Dateien, 849 Zeilen), kein Port-Code. CI auf dem Head: 6 Jobs grün, 6 übersprungen
(`windows`, `linux`, `downloads`), keiner rot (`tests (4)` lief zuletzt noch, dann grün). Die Befunde sind Doku- und
Nachvollziehbarkeitsmängel, kein Blocker. Empfohlen: F1 vor dem nächsten Einsatz der Werkzeuge klären.

## 2. Befunde

**F1 (P2) – Zahlen im #429-Kommentar mit den dokumentierten Aufrufen nicht reproduzierbar.** Beleg (alle mit `python3 -I`, Daten
`bildfolgen/*.csv`, Fenster aus `clips.json`):
- `ruckler.py port-1-bildfolge.csv 99.175 109.642` (Standard `--pause 20`): Roboterkauf Port = **eine** Phase, 240 Schritte,
  8,03 s. Die Pause ist nur 0,13 s (≈ 9 Bilder) und trennt nicht. Die Tabelle (Phase 1 / Phase 2 getrennt) braucht `--pause 5`;
  das steht weder im README noch im Kommentar.
- Mit `--pause 5`: `port-ohne-1` Phase 2 = 5,241 s (Tabelle 5,24 ✓), DOSBox-ZMBV Phase 1 = 176 Schritte, 6,492 s (Tabelle 176 /
  6,47–6,49 ✓). Aber `port-1` Phase 2 = 168 Schritte, **5,64 s** (Tabelle 5,94); „Phase 2“ Port 59 Schritte, 1,43 s (Tabelle 80
  Schritte, 1,05 s); DOSBox-Bildschirm 77–79 Schritte, 1,97–2,00 s und ZMBV 110 Schritte, 1,98 s (Tabelle 80 / 1,08 s).
- „Port 2 von 253 verspätet“: Lauf mit ZMBV-Bezug `101.459 111.9` ergibt 3 verspätet bei 209 Bezugsbildern, mit `… 114.125` 3 bei 292.
  Die Fenster der Tabelle sind nirgends festgehalten (`clips.json` nennt nur die Clips).
Folge: Die Richtung der Aussagen (Port schneller als DOSBox, Phasen 1 gleich) bleibt, einzelne Zahlen lassen sich aber nicht
nachrechnen. Fix: Fenster und `--pause` je Tabellenzeile in `v0.9/README.md` bzw. im README der Werkzeuge nennen.

**F2 (P3, Beleg) – Hängerregel blind für Verdopplung bei kleinen Schritten.** `ruckler.haenger([2.0]*10+[4.0]+[2.0]*10)` → `[]`;
`[3.0]*10+[6.0]+[3.0]*10` → `[]`; `[2.0]*10+[4.6]+[2.0]*10` → `[]` (`cd tools/dosbox && python3 -c "import ruckler as r; print(r.haenger(...))"`). Die Ausnahme „ganzes Vielfaches“
(gedacht für 5/5/10) schluckt jeden Stillstand von 2 Schritten, auch bei 2er-/3er-Schritten (Fat Mike, Hauptfall der Prüfung).
Das README nennt nur „genau einen ganzen Schritt zu lange … bei 5/5/10“; die Zahl „Hänger Port 2–3“ ist darum eine Untergrenze.

**F3 (P3, Verdacht) – `ton_pruefen.py` nicht nachrechenbar.** `ton/*.json` enthält die Fenstergrenzen nicht. Lauf auf dem Clip
`port-1-fatmike-loopback.flac` (mit `ffmpeg -c:a pcm_f32le` in WAV, `--start` = Clip-Epoche, ganzer Clip): RMS −11,6 dBFS, 12
Aussetzer, 117 Knacken – gegenüber −30,8 dBFS, 20, 8 in `ton-port-1.json`. Wohl anderes Fenster, nicht widerlegt. Das Werkzeug
läuft (`-I`, nur Standardbibliothek, WAV float und 16 Bit); Zahlen aus README „Knacken … Notentakt“ sind plausibel, nicht belegt.

**F4 (P3) – `loopback.cs`:** `GetMixFormat`-Speicher wird nicht mit `CoTaskMemFree` freigegeben (einmalig, folgenlos);
RIFF-/data-Länge als `int` (Überlauf ab 2 GiB, Lauf von 673 s ≈ 258 MB ok); kein Fehlerpfad, wenn `stop`-Datei nie erscheint.

## 3. Ausgeführte Prüfungen und Zuordnung zu den Prüfpunkten

| Punkt | Ergebnis |
|---|---|
| (1) Daten im Repo | `git diff --stat 9db919f..HEAD`: nur `tools/dosbox/`; Folgen enthalten nur Tasten/Zeiten; Suche nach `C:\`, `/home`, `/Users` ohne Treffer; keine Medien, keine Hashes aus Originaldaten außer Werkzeug-SHA-256 im README ✓ |
| (2) Python | `python3 -I {ruckler,bildfolge,ton_pruefen}.py -h` ok, `py_compile aufnahme.py` ok; Importe nur Standardbibliothek (+ `ctypes`/`steuern` in `aufnahme.py`, Windows). `ruckler.py` mit Referenzdaten gelaufen (F1); Stichprobe nachgerechnet (Dauer = letzter − erster Wechsel, DOSBox-1 Phase 2: 104 Wechsel, 115,925–117,925 s = 2,00 s von Hand ✓ gegen Werkzeug). `bildfolge.py` mangels Video nicht ausgeführt, Code gelesen: Rand 4 px, `>>2`-Tabelle, Hash `blake2b` stimmig zur Doku |
| (3) `loopback.cs` | gelesen: nur `MMDeviceEnumerator`/`IAudioClient`, Flag `0x00020000` (LOOPBACK), gemeinsamer Modus, `GetDefaultAudioEndpoint(0,0)`; COM-Vtable-Reihenfolgen der drei Schnittstellen nach meiner Kenntnis der Windows-SDK-Köpfe stimmig (nicht gegen den Kopf geprüft); keine Netzwerk-/Prozess-/Registry-Aufrufe, kein Manifest mit Adminrecht (`grep` nach Socket/Http/runas leer) ✓ Ausführung nicht möglich |
| (4) README | Werkzeugtabelle deckt alle 8 Dateien; Aufrufe stimmen mit den `argparse`-Optionen überein; Vorlage `dosbox-aufnahme.md` (Standardbibliothek, Konfiguration ohne Pfade, Daten nur im Referenz-Repo) eingehalten. Offen: `--pause 5` fehlt (F1); `loopback.cs` braucht .NET SDK 10 (im README genannt) |
| (5) CI | Head `dd74c81`: success 6, skipped 6, failure 0 |

Nicht ausgeführt: `tools/pruefen.sh`, `aufnahme.py`, `loopback.exe`, `bildfolge.py` (Windows bzw. Videos fehlen). Keine akzeptierten
`[APPROX]` zu bestätigen; die zwei Restlücken der PR-Beschreibung (Hängerregel, `ton_pruefen`-Sprechpausen) sind bestätigt (F2).
