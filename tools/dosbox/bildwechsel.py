#!/usr/bin/env python3
"""Bildwechsel in einem DOSBox-Video (ZMBV-AVI) finden – Auswertung für A059 (docs/vorlagen/dosbox-aufnahme.md).

DOSBox 0.74-3 schreibt je Bildrücklauf ein Bild (70,086 Hz bei 320×200); unveränderte Bilder stehen als Wiederholung
im Video. Dieses Skript dekodiert das Video mit ffmpeg zu RGB-Rohbildern (Palettenblenden ändern also das Bild, auch
wenn die Bildspeicher-Indizes gleich bleiben) und vergleicht jedes Bild mit dem vorigen.

Ausgabe neben dem Video (oder in --ausgabe):
  <name>-bildwechsel.csv   je Bildwechsel: Bildnummer, Zeit, Abstand zum vorigen Wechsel in Bildern, geänderte Zeilen
  <name>-abschnitte.csv    aufeinanderfolgende Wechsel mit gleichem Abstand (z. B. Blendstufen, Warteschleifen je n Bilder)

Nur Standardbibliothek; ffmpeg/ffprobe werden als Programme aufgerufen (--ffmpeg, sonst PATH). Ohne ffmpeg bricht das
Skript mit einem Hinweis ab – dann nur das Video als Rohdaten ablegen.

Aufruf: py -3 bildwechsel.py <video.avi> [--ffmpeg <ffmpeg.exe>] [--ausgabe <ordner>]
"""
from __future__ import annotations

import argparse
import csv
import shutil
import struct
import subprocess
import sys
from pathlib import Path


def avi_kopf(pfad: Path) -> tuple[int, int, float, int]:
    """Breite, Höhe, Bildrate und Bildzahl aus dem RIFF-Kopf (avih, erster strh vids)."""
    with open(pfad, "rb") as f:
        daten = f.read(1 << 16)
    i = daten.find(b"avih")
    if daten[:4] != b"RIFF" or i < 0:
        raise SystemExit(f"{pfad}: kein AVI")
    _us, _, _, _, frames, _, _, _, breite, hoehe = struct.unpack_from("<10I", daten, i + 8)
    j = daten.find(b"strh")
    rate = 1e6 / _us
    while j >= 0:
        if daten[j + 8:j + 12] == b"vids":
            scale, r = struct.unpack_from("<2I", daten, j + 8 + 20)
            if scale:
                rate = r / scale
            break
        j = daten.find(b"strh", j + 4)
    return breite, hoehe, rate, frames


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("video", type=Path)
    ap.add_argument("--ffmpeg", default=shutil.which("ffmpeg"), help="Pfad zu ffmpeg (Vorgabe: PATH)")
    ap.add_argument("--ausgabe", type=Path, help="Ausgabeordner (Vorgabe: Ordner des Videos)")
    a = ap.parse_args()
    if not a.ffmpeg:
        raise SystemExit("ffmpeg nicht gefunden: Video nur als Rohdaten ablegen oder --ffmpeg angeben.")

    breite, hoehe, rate, gesamt = avi_kopf(a.video)
    groesse = breite * hoehe * 3
    zeile = breite * 3
    ziel = a.ausgabe or a.video.parent
    name = a.video.stem
    proc = subprocess.Popen([a.ffmpeg, "-v", "error", "-i", str(a.video), "-map", "0:v:0", "-f", "rawvideo",
                             "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE)
    wechsel: list[tuple[int, int, int, int, int]] = []  # bild, abstand, zeilen, erste, letzte
    vorher = None
    letzter = 0
    nr = -1
    assert proc.stdout is not None
    while True:
        bild = proc.stdout.read(groesse)
        if len(bild) < groesse:
            break
        nr += 1
        if vorher is None:
            vorher = bild
            continue
        if bild != vorher:
            geaendert = [y for y in range(hoehe) if bild[y * zeile:(y + 1) * zeile] != vorher[y * zeile:(y + 1) * zeile]]
            wechsel.append((nr, nr - letzter, len(geaendert), geaendert[0], geaendert[-1]))
            letzter = nr
            vorher = bild
    proc.wait()
    anzahl = nr + 1

    with open(ziel / f"{name}-bildwechsel.csv", "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["bild", "zeit_s", "abstand_bilder", "geaenderte_zeilen", "erste_zeile", "letzte_zeile"])
        for b, d, z, e, l in wechsel:
            w.writerow([b, f"{b / rate:.4f}", d, z, e, l])

    # Abschnitte: Folgen von Wechseln mit demselben Abstand (Abstand 1 = jedes Bild neu)
    abschnitte = []
    for b, d, z, e, l in wechsel:
        if abschnitte and abschnitte[-1]["abstand"] == d:
            s = abschnitte[-1]
            s["ende"] = b
            s["wechsel"] += 1
            s["zeilen_max"] = max(s["zeilen_max"], z)
        else:
            abschnitte.append({"anfang": b, "ende": b, "abstand": d, "wechsel": 1, "zeilen_max": z})
    with open(ziel / f"{name}-abschnitte.csv", "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["erstes_bild", "letztes_bild", "zeit_anfang_s", "zeit_ende_s", "abstand_bilder", "wechsel",
                    "geaenderte_zeilen_max"])
        for s in abschnitte:
            w.writerow([s["anfang"], s["ende"], f"{s['anfang'] / rate:.4f}", f"{s['ende'] / rate:.4f}",
                        s["abstand"], s["wechsel"], s["zeilen_max"]])

    print(f"{a.video.name}: {anzahl} Bilder ({gesamt} laut Kopf), {breite}×{hoehe}, {rate:.4f} Hz, "
          f"{len(wechsel)} Bildwechsel, {len(abschnitte)} Abschnitte")
    return 0


if __name__ == "__main__":
    sys.exit(main())
