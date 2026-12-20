#!/usr/bin/env python3
"""Lage eines Effekts zum Bild (fix ton-latenz, #447): Versatz vom Bildwechsel bis zum Effektbeginn im Systemton, je Lauf und
gegen einen Bezugslauf (erster Lauf, z. B. DOSBox).

Je Lauf: Bildfolge (`bildfolge.py`, Spalte t = Wanduhr in s Epoche), Ton (WAV/FLAC, mit ffmpeg gelesen), Wanduhr des ersten
Samples und Fenster (Epoche von, bis). Der erste Einsatz im Fenster des Bezugslaufs (Regel wie `ton_pruefen.py`: Pegel über
-40 dBFS und 15 dB über dem Mittel der 50 ms davor, hier in 1-ms-Blöcken) legt die Stelle fest; verglichen werden die letzten
`--bilder` Bilder vor ihm, die in allen Läufen vorkommen (gleicher Hash). Je Lauf und Bild: Versatz vom ersten Erscheinen des
Bildes bis zum ersten Einsatz danach (ab 20 ms vor dem Bild), in ms; dazu der Mehrbetrag gegen den Bezugslauf. Ausgabe als
Tabelle und mit `--json` als Datei samt Fenstern und Optionen (nachrechenbar, vgl. #451 F3). Nur Standardbibliothek und ffmpeg.

Aufruf:
  py -3 tools/dosbox/ton_lage.py --ffmpeg <ffmpeg.exe> --bilder 4 --json lage.json \\
     dosbox-1=dosbox-1-bildfolge.csv,dosbox-1-loopback.wav,json,<von>,<bis> \\
     port-1=port-1-bildfolge.csv,port-1-loopback.wav,json,<von>,<bis>
  Ton-Start `json`: <ton>.json (`loopback.exe`, Feld start_epoch); sonst eine Zahl (Epoche des ersten Samples).
"""
from __future__ import annotations

import argparse
import array
import csv
import json
import math
import subprocess
import sys
from pathlib import Path

RATE = 48_000


def lies_ton(pfad: Path, ffmpeg: str) -> array.array:
    roh = subprocess.run([ffmpeg, "-v", "error", "-i", str(pfad), "-ac", "1", "-ar", str(RATE), "-f", "s16le", "-"],
                         capture_output=True, check=True).stdout
    a = array.array("h")
    a.frombytes(roh)
    if sys.byteorder != "little":
        a.byteswap()
    return a


def einsaetze(x: array.array, von: int, bis: int) -> list[float]:
    """Einsätze (s ab Sample 0) zwischen den Samples von und bis, 1-ms-Blöcke."""
    blk = RATE // 1000
    pegel = []
    for i in range(von, min(bis, len(x)) - blk + 1, blk):
        s = sum(v * v for v in x[i:i + blk]) / blk
        pegel.append(20 * math.log10(math.sqrt(s) / 32768) if s > 0 else -180.0)
    lin = [10 ** (p / 20) for p in pegel]
    aus: list[float] = []
    for k in range(50, len(pegel)):
        davor = sum(lin[k - 50:k]) / 50
        if pegel[k] > -40 and pegel[k] - (20 * math.log10(davor) if davor > 0 else -180.0) > 15:
            t = (von + k * blk) / RATE
            if not aus or t - aus[-1] > 0.1:
                aus.append(t)
    return aus


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("laeufe", nargs="+", help="name=bildfolge.csv,ton,start|json,von,bis (Epoche in s)")
    ap.add_argument("--ffmpeg", default="ffmpeg")
    ap.add_argument("--bilder", type=int, default=4, help="Bilder vor dem Einsatz des Bezugslaufs")
    ap.add_argument("--json", type=Path)
    a = ap.parse_args()

    laeufe = []
    for spec in a.laeufe:
        name, rest = spec.split("=", 1)
        bf, ton, start, von, bis = rest.split(",")
        t0 = json.loads(Path(ton + ".json").read_text())["start_epoch"] if start == "json" else float(start)
        von_e, bis_e = float(von), float(bis)
        erst: dict[str, float] = {}
        with open(bf, newline="") as f:
            for r in csv.DictReader(f):
                t = float(r["t"])
                if r["neu"] == "1" and von_e <= t <= bis_e:
                    erst.setdefault(r["hash"], t)
        x = lies_ton(Path(ton), a.ffmpeg)
        on = [t0 + t for t in einsaetze(x, int((von_e - t0) * RATE), int((bis_e - t0) * RATE))]
        laeufe.append({"name": name, "bildfolge": bf, "ton": ton, "ton_start": t0, "fenster": [von_e, bis_e],
                       "bilder": erst, "einsaetze": on})

    bezug = laeufe[0]
    if not bezug["einsaetze"]:
        print(f"{bezug['name']}: kein Einsatz im Fenster")
        return 1
    stelle = bezug["einsaetze"][0]
    gemeinsam = set(bezug["bilder"]).intersection(*[set(l["bilder"]) for l in laeufe[1:]])
    vor = sorted((h for h in gemeinsam if bezug["bilder"][h] <= stelle + 0.001), key=lambda h: bezug["bilder"][h])[-a.bilder:]
    zeilen = []
    for nr, h in enumerate(reversed(vor), 1):
        zeile = {"bild": -nr, "versatz_ms": {}}
        for l in laeufe:
            t = l["bilder"][h]
            nach = [o for o in l["einsaetze"] if o >= t - 0.02]
            zeile["versatz_ms"][l["name"]] = round((nach[0] - t) * 1000, 1) if nach else None
        b = zeile["versatz_ms"][bezug["name"]]
        zeile["mehr_ms"] = {n: (round(v - b, 1) if v is not None and b is not None else None)
                            for n, v in zeile["versatz_ms"].items()}
        zeilen.append(zeile)
    print("Bild (vor dem Einsatz des Bezugs) | " + " | ".join(l["name"] for l in laeufe) + " | Mehrbetrag gegen " + bezug["name"])
    for z in zeilen:
        werte = " | ".join(f"{z['versatz_ms'][l['name']]}" for l in laeufe)
        mehr = ", ".join(f"{n} {v:+}" for n, v in z["mehr_ms"].items() if n != bezug["name"] and v is not None)
        print(f"{z['bild']} | {werte} | {mehr}")
    if a.json:
        a.json.write_text(json.dumps({"optionen": {"bilder": a.bilder, "rate": RATE, "block_ms": 1},
                                      "laeufe": [{k: v for k, v in l.items() if k != "bilder"} for l in laeufe],
                                      "zeilen": zeilen}, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
