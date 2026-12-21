#!/usr/bin/env python3
"""Tonmitschnitt (WAV: loopback.exe 32 Bit float oder DOSBox 16 Bit PCM) in Zeitfenstern prüfen: Aussetzer, Knacken, Einsätze.

  py -3 ton_pruefen.py <wav> --start <epoche_s_von_sample_0> --fenster <name>=<von>,<bis> [...] [--csv <aus>]

Zeiten der Fenster in s Epoche (Wanduhr wie aufnahme.py/bildfolge.py). Für loopback.exe steht die Epoche des ersten
Samples in <wav>.json (start_epoch); `--start json` liest sie dort. Nur Standardbibliothek. Das JSON (--json) hält je
Fenster auch dessen Grenzen (`fenster_epoche` [von, bis]) und die Epoche des ersten Samples (`start_epoche`) fest (#451 F3).

Je Fenster (Blöcke zu 5 ms, Summe beider Kanäle):
- Pegel: mittlerer RMS in dBFS, Anteil stiller Blöcke (< -60 dBFS).
- Aussetzer: stille Strecke von 10–200 ms, vor und nach der in 50 ms Ton über -40 dBFS liegt (die Musik bricht kurz ab).
- Knacken: Sample, dessen zweite Differenz größer als 0,25 und größer als das 12-Fache des Mittels der letzten 5 ms ist
  (Sprung, den weder Musik noch Effekt so steil erzeugen); benachbarte Treffer (< 5 ms) zählen einmal.
- Einsätze: Blöcke, deren Pegel um mehr als 15 dB über dem Mittel der 50 ms davor liegt und über -40 dBFS (Effekt- oder
  Notenbeginn aus der Stille); als s ab Fensterbeginn.
"""
from __future__ import annotations

import argparse
import array
import json
import math
import sys
import wave
from pathlib import Path


def lies(pfad: Path):
    """(rate, kanäle, Funktion (von_sample, anzahl) -> Liste der Monosummen in [-1, 1])."""
    with open(pfad, "rb") as f:
        kopf = f.read(64)
    fmt = int.from_bytes(kopf[20:22], "little")
    kan = int.from_bytes(kopf[22:24], "little")
    rate = int.from_bytes(kopf[24:28], "little")
    bits = int.from_bytes(kopf[34:36], "little")
    # Datenbeginn suchen
    with open(pfad, "rb") as f:
        f.seek(12)
        while True:
            cid = f.read(4)
            groesse = int.from_bytes(f.read(4), "little")
            if cid == b"data":
                daten = f.tell()
                break
            f.seek(groesse + (groesse & 1), 1)
    breite = bits // 8 * kan
    typ, skala = ("f", 1.0) if fmt == 3 else ("h", 1 / 32768)

    def block(von: int, anzahl: int) -> list[float]:
        with open(pfad, "rb") as f:
            f.seek(daten + max(0, von) * breite)
            roh = f.read(anzahl * breite)
        a = array.array(typ)
        a.frombytes(roh[: len(roh) // a.itemsize * a.itemsize])
        return [sum(a[i:i + kan]) * skala / kan for i in range(0, len(a) - kan + 1, kan)]

    return rate, kan, block


def db(x: float) -> float:
    return 20 * math.log10(x) if x > 1e-9 else -180.0


def pruefe(samples: list[float], rate: int) -> dict:
    blk = rate // 200                                    # 5 ms
    pegel = []
    for i in range(0, len(samples) - blk + 1, blk):
        s = samples[i:i + blk]
        pegel.append(db(math.sqrt(sum(v * v for v in s) / blk)))
    still = [p < -60 for p in pegel]
    laut = [p > -40 for p in pegel]
    aussetzer = []
    i = 0
    while i < len(still):
        if still[i]:
            j = i
            while j < len(still) and still[j]:
                j += 1
            lang = (j - i) * 5
            if 10 <= lang <= 200 and any(laut[max(0, i - 10):i]) and any(laut[j:j + 10]):
                aussetzer.append((round(i * 0.005, 3), lang))
            i = j
        else:
            i += 1
    knacken, letzter = [], -10**9
    mittel = 0.0
    fenster = rate // 200
    d2s = [0.0] * len(samples)
    for n in range(2, len(samples)):
        d2s[n] = abs(samples[n] - 2 * samples[n - 1] + samples[n - 2])
    summe = sum(d2s[:fenster])
    for n in range(fenster, len(samples)):
        mittel = summe / fenster
        d2 = d2s[n]
        if d2 > 0.25 and d2 > 12 * mittel and n - letzter > fenster:
            knacken.append(round(n / rate, 4))
            letzter = n
        summe += d2 - d2s[n - fenster]
    einsaetze = []
    for k in range(10, len(pegel)):
        davor = sum(10 ** (p / 20) for p in pegel[k - 10:k]) / 10
        if pegel[k] > -40 and pegel[k] - db(davor) > 15:
            if not einsaetze or k * 0.005 - einsaetze[-1] > 0.1:
                einsaetze.append(round(k * 0.005, 3))
    lin = [10 ** (p / 20) for p in pegel]
    return {"rms_db": round(db(math.sqrt(sum(v * v for v in lin) / max(1, len(lin)))), 1),
            "still_anteil": round(sum(still) / max(1, len(still)), 3), "aussetzer": aussetzer, "knacken": knacken,
            "einsaetze": einsaetze}


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("wav", type=Path)
    ap.add_argument("--start", required=True, help="Epoche (s) des ersten Samples oder 'json' (<wav>.json)")
    ap.add_argument("--fenster", nargs="+", required=True)
    ap.add_argument("--json", type=Path, help="Ergebnis als JSON hierhin")
    a = ap.parse_args(argv)
    start = json.loads(Path(str(a.wav) + ".json").read_text())["start_epoch"] if a.start == "json" else float(a.start)
    rate, _, block = lies(a.wav)
    ergebnis = {}
    for f in a.fenster:
        name, bereich = f.split("=")
        von, bis = (float(v) for v in bereich.split(","))
        s0 = round((von - start) * rate)
        e = pruefe(block(s0, round((bis - von) * rate)), rate)
        # window bounds and sample-0 epoch, so the result can be recomputed from the JSON alone (#451 F3)
        e["fenster_epoche"] = [von, bis]
        e["start_epoche"] = start
        ergebnis[name] = e
        print(f"{name}: RMS {e['rms_db']} dBFS, still {e['still_anteil']:.1%}, Aussetzer {len(e['aussetzer'])} "
              f"{e['aussetzer'][:5]}, Knacken {len(e['knacken'])} {e['knacken'][:5]}, Einsätze {len(e['einsaetze'])}")
    if a.json:
        a.json.write_text(json.dumps(ergebnis, indent=1), encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
