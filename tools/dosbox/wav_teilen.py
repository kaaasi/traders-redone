#!/usr/bin/env python3
"""WAV-Mitschnitt verlustfrei in Teile unter einer Größengrenze schneiden (GitHub: je Datei ≤ 50 MB im Referenz-Repo).

Die Teile hängen ohne Lücke und ohne Überlappung aneinander (Schnitt an Sample-Grenzen, Kopf unverändert bis auf die
Länge); hintereinander gelesen ergeben sie genau die Samples des Originals. Nur Standardbibliothek.

Aufruf: py -3 wav_teilen.py <datei.wav> [--sekunden 240]   → <datei>-teil1.wav, <datei>-teil2.wav, …
"""
from __future__ import annotations

import argparse
import hashlib
import sys
import wave
from pathlib import Path


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("wav", type=Path)
    ap.add_argument("--sekunden", type=float, default=240.0, help="Länge eines Teils (Vorgabe 240 s ≈ 42 MB bei 44,1 kHz Stereo)")
    a = ap.parse_args()
    gesamt = hashlib.sha256()
    with wave.open(str(a.wav), "rb") as quelle:
        p = quelle.getparams()
        je_teil = int(a.sekunden * p.framerate)
        nr = 0
        while True:
            daten = quelle.readframes(je_teil)
            if not daten:
                break
            nr += 1
            gesamt.update(daten)
            ziel = a.wav.with_name(f"{a.wav.stem}-teil{nr}.wav")
            with wave.open(str(ziel), "wb") as aus:
                aus.setparams(p)
                aus.writeframes(daten)
            print(f"{ziel.name}: {len(daten) // (p.sampwidth * p.nchannels) / p.framerate:.3f} s, "
                  f"SHA-256 {hashlib.sha256(ziel.read_bytes()).hexdigest()}")
    print(f"SHA-256 der Sample-Daten aller Teile zusammen: {gesamt.hexdigest()}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
