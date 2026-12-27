#!/usr/bin/env python3
"""Bildfolge eines Mitschnitts (aufnahme.py: .mkv mit Wanduhr-Zeitstempeln; DOSBox: ZMBV-.avi mit 70,086 Hz) als CSV.

  py -3 bildfolge.py <video> --ffmpeg <ffmpeg.exe> [--ffprobe <ffprobe.exe>] [--aus <csv>] [--roh]

Liegt neben einer .mkv die Datei <name>-eichung.json (aufnahme.py), wird ihr Anker von jeder Bildzeit abgezogen (t ist dann
die geeichte Epoche); --roh lässt die Zeiten, wie sie im Video stehen.

Jedes Bild wird auf 320×200 verkleinert (nächster Bildpunkt; 640×400-Fenster = Skalierung 2) und auf 6 Bit je Farbkanal
zurückgeführt (VGA-DAC: Port und DOSBox rechnen 6→8 Bit verschieden hoch, >>2 gibt bei beiden den DAC-Wert). Gleiche Bilder
haben so in Port und DOSBox denselben Hash (gebildet ohne 4 Bildpunkte Rand: abgerundete Fensterecken). Nur Standardbibliothek; das Dekodieren macht ffmpeg.

CSV-Spalten: n (Bildnummer im Video), t (s; .mkv: Epoche, .avi: n/70,086), hash (12 Hex), neu (1 = anders als das vorige
Bild), mittel (mittlere Helligkeit 0–63), p0…p3 (6-Bit-RGB der Prüfpunkte 5,5 / 100,100 / 300,100 / 160,100 als rrggbb).
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
import subprocess
import sys
from pathlib import Path

B, H = 320, 200
DOSBOX_HZ = 70.086
RAND = 4
VIER = bytes(i >> 2 for i in range(256))
PUNKTE = [(5, 5), (100, 100), (300, 100), (160, 100)]


def zeiten(video: Path, ffprobe: Path, hoechstens: int | None = None) -> list[float]:
    nur = ["-read_intervals", f"%+#{hoechstens}"] if hoechstens else []
    out = subprocess.run([str(ffprobe), "-v", "error", "-select_streams", "v:0", *nur, "-show_entries", "frame=pts_time",
                          "-of", "csv=p=0", str(video)], capture_output=True, text=True, check=True).stdout
    return [float(z.split(",")[0]) for z in out.split() if z.strip() and z.split(",")[0] != "N/A"]


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("video", type=Path)
    ap.add_argument("--ffmpeg", type=Path, default=Path("ffmpeg"))
    ap.add_argument("--ffprobe", type=Path)
    ap.add_argument("--aus", type=Path)
    ap.add_argument("--roh", action="store_true", help="Zeiten nicht eichen")
    a = ap.parse_args()
    ffprobe = a.ffprobe or a.ffmpeg.with_name("ffprobe" + a.ffmpeg.suffix)
    aus = a.aus or a.video.with_name(a.video.stem + "-bildfolge.csv")
    avi = a.video.suffix.lower() == ".avi"
    ts = [] if avi else zeiten(a.video, ffprobe)
    eichung = a.video.with_name(a.video.stem + "-eichung.json")
    anker_s = 0.0
    if not avi and not a.roh and eichung.exists():
        anker_s = json.loads(eichung.read_text(encoding="utf-8"))["anker_ms"] / 1000
        print(f"Zeiten geeicht: {anker_s * 1000:.1f} ms abgezogen ({eichung.name})")
    groesse = B * H * 3
    proc = subprocess.Popen([str(a.ffmpeg), "-v", "error", "-i", str(a.video), "-vf", f"scale={B}:{H}:flags=neighbor",
                             "-fps_mode", "passthrough", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                            stdout=subprocess.PIPE, bufsize=groesse * 4)
    voriger = None
    n = 0
    with open(aus, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["n", "t", "hash", "neu", "mittel", "p0", "p1", "p2", "p3"])
        while True:
            roh = proc.stdout.read(groesse)
            if len(roh) < groesse:
                break
            bild = roh.translate(VIER)
            # Hash ohne 4 Bildpunkte Rand: Windows 11 rundet die Fensterecken und übermalt dort das Spielbild
            innen = b"".join(bild[(y * B + RAND) * 3:(y * B + B - RAND) * 3] for y in range(RAND, H - RAND))
            h = hashlib.blake2b(innen, digest_size=6).hexdigest()
            t = n / DOSBOX_HZ if avi else (ts[n] - anker_s if n < len(ts) else float("nan"))
            mittel = sum(bild[::97]) / len(bild[::97])
            p = [bild[(y * B + x) * 3:(y * B + x) * 3 + 3].hex() for x, y in PUNKTE]
            w.writerow([n, f"{t:.6f}", h, int(h != voriger), f"{mittel:.1f}", *p])
            voriger = h
            n += 1
    proc.wait()
    if not avi and n != len(ts):
        print(f"Warnung: {n} Bilder dekodiert, {len(ts)} Zeitstempel", file=sys.stderr)
    print(f"{aus}: {n} Bilder")
    return 0


if __name__ == "__main__":
    sys.exit(main())
