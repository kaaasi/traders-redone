#!/usr/bin/env python3
"""Dauer und Ruckler einer Bewegung aus einer Bildfolge (bildfolge.py) – Windows-Abschlussprüfung v0.9 (#429).

  py -3 ruckler.py <bildfolge.csv> <von_s> <bis_s> [--bezug <zmbv-bildfolge.csv> <von_s> <bis_s>] [--pause 20]
  py -3 ruckler.py --selbsttest

Zeiten in s ab dem ersten Bild des jeweiligen Videos. Verfahren:
1. Wechsel im Fenster, die weniger als 0,75 Spielbilder (70,086 Hz) auseinanderliegen, gelten als ein Schritt (der Bildschirm
   zeigt gelegentlich einen halb fertigen Schritt eine Auffrischung lang).
2. Phasen: getrennt an Pausen über --pause Spielbildern; gezählt werden Phasen mit mindestens 15 Schritten.
3. Hänger (Bild zu lange stehen): Abstand ≥ Median der 9 umgebenden Abstände + 1,6 Spielbilder (ein ganzes Bild mehr als die
   Nachbarn; 0,6 Bild Spielraum für das 120-Hz-Raster der Aufnahme). Ausgenommen ist nur das Muster 5/5/10 des Originals: das
   Doppelte (± 0,6) eines Medians ab 4,4 Bildern. Verdopplungen bei 2er-, 3er- und 4er-Schritten zählen (#451 F2). Grenze: bei
   Schritten ab 5 Bildern fällt ein Bild, das genau einen ganzen Schritt zu lange steht, nicht auf.
4. Mit --bezug (ZMBV-Bildfolge von DOSBox, jedes gerechnete Bild): Bilder über den Inhalt (Hash) zugeordnet.
   fehlend = Bezugsbilder, die mindestens ein ganzes Spielbild stehen und auf dem Bildschirm nie erscheinen;
   verspätet = gezeigte Bezugsbilder, deren Zeitlage (Bildschirmzeit − Bezugszeit) um mehr als 1,6 Spielbilder über dem
   Median der 9 Nachbarn liegt.
Nur Standardbibliothek.
"""
from __future__ import annotations

import argparse
import csv
import statistics
import sys

HZ = 70.086
MUSTER_AB = 4.4  # ab diesem Median kann ein doppelter Abstand zum Muster 5/5/10 gehören (5 ± 0,6 aus dem 120-Hz-Raster)


def wechsel(pfad: str, von: float, bis: float) -> list[tuple[float, str]]:
    r = list(csv.DictReader(open(pfad, encoding="utf-8")))
    t0 = float(r[0]["t"])
    return [(float(x["t"]) - t0, x["hash"]) for x in r if x["neu"] == "1" and von <= float(x["t"]) - t0 <= bis]


def schritte(ch: list[tuple[float, str]]) -> list[tuple[float, str]]:
    """Wechsel unter 0,75 Spielbildern Abstand zusammenfassen (Zeit des ersten, Bild des letzten Teilbilds)."""
    out: list[list] = []
    for t, h in ch:
        if out and (t - out[-1][0]) * HZ < 0.75:
            out[-1][1] = h
        else:
            out.append([t, h])
    return [(t, h) for t, h in out]


def haenger(abst: list[float]) -> list[int]:
    treffer = []
    for i, f in enumerate(abst):
        nachbarn = abst[max(0, i - 4):i] + abst[i + 1:i + 5]
        if len(nachbarn) < 4:
            continue
        m = statistics.median(nachbarn)
        muster = m >= MUSTER_AB and abs(f - 2 * m) <= 0.6   # 5/5/10 des Originals
        if f >= m + 1.6 and not muster:
            treffer.append(i)
    return treffer


def selbsttest() -> int:
    """Die drei Beispiele aus Review #450 F2 geben je einen Treffer, das Muster 5/5/10 keinen."""
    faelle = [(f"{m}er-Schritte mit {f}", [m] * 10 + [f] + [m] * 10, [10]) for m, f in ((2.0, 4.0), (3.0, 6.0), (2.0, 4.6))]
    faelle += [("5/5/10", [5.0, 5.0, 10.0] * 8, []), ("5/5/10 im Raster", [5.25, 4.67, 9.93] * 8, []),
               ("5er-Schritte mit 15", [5.0] * 10 + [15.0] + [5.0] * 10, [10])]
    fehler = [f"{n}: {haenger(a)} statt {soll}" for n, a, soll in faelle if haenger(a) != soll]
    print("\n".join(fehler) if fehler else f"Selbsttest ruckler.haenger: {len(faelle)} Fälle ok")
    return 1 if fehler else 0


def phasen(st: list[tuple[float, str]], pause: float) -> list[list[tuple[float, str]]]:
    teile, cur = [], [st[0]] if st else []
    for a, b in zip(st, st[1:]):
        if (b[0] - a[0]) * HZ > pause:
            teile.append(cur)
            cur = []
        cur.append(b)
    if cur:
        teile.append(cur)
    return [p for p in teile if len(p) >= 15]


def main() -> int:
    if sys.argv[1:] == ["--selbsttest"]:
        return selbsttest()
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("csv")
    ap.add_argument("von", type=float)
    ap.add_argument("bis", type=float)
    ap.add_argument("--bezug", nargs=3)
    ap.add_argument("--pause", type=float, default=20)
    a = ap.parse_args()
    st = schritte(wechsel(a.csv, a.von, a.bis))
    if not st:
        print("keine Wechsel im Fenster")
        return 1
    print(f"Fenster {a.von:.2f}–{a.bis:.2f} s: {len(st)} Schritte, erster {st[0][0]:.3f} s, letzter {st[-1][0]:.3f} s, "
          f"Dauer {st[-1][0] - st[0][0]:.2f} s")
    for i, p in enumerate(phasen(st, a.pause)):
        abst = [(b[0] - a_[0]) * HZ for a_, b in zip(p, p[1:])]
        h = haenger(abst)
        print(f"  Phase {i + 1}: ab {p[0][0]:.3f} s, {len(p)} Schritte, Dauer {p[-1][0] - p[0][0]:.3f} s, "
              f"Median {statistics.median(abst):.2f} Bilder, Hänger {len(h)}"
              + (f" bei {', '.join(f'{p[j][0]:.2f}' for j in h[:8])} s" if h else ""))
    if a.bezug:
        ref = schritte(wechsel(a.bezug[0], float(a.bezug[1]), float(a.bezug[2])))
        gezeigt: dict[str, float] = {}
        for t, h in wechsel(a.csv, a.von, a.bis):
            gezeigt.setdefault(h, t)
        dauer = [(b[0] - x[0]) * HZ for x, b in zip(ref, ref[1:])] + [99.0]
        fehlend = [x for x, d in zip(ref, dauer) if d >= 0.9 and x[1] not in gezeigt]
        paare = [(t, gezeigt[h]) for t, h in ref if h in gezeigt]
        lage = [(s - t) * HZ for t, s in paare]
        spaet = []
        for i, v in enumerate(lage):
            nb = lage[max(0, i - 4):i] + lage[i + 1:i + 5]
            if len(nb) >= 4 and v > statistics.median(nb) + 1.6:
                spaet.append(i)
        print(f"  Bezug: {len(ref)} Bilder, davon gezeigt {len(paare)}, fehlend (≥ 1 Bild lang) {len(fehlend)}"
              + (f" bei Bezug {', '.join(f'{x[0]:.2f}' for x in fehlend[:8])} s" if fehlend else "")
              + f", verspätet {len(spaet)}" + (f" bei {', '.join(f'{paare[j][1]:.2f}' for j in spaet[:8])} s" if spaet else ""))
        if paare:
            print(f"  Bezug Dauer {ref[-1][0] - ref[0][0]:.3f} s; zugeordnet erstes→letztes Bild: Bezug "
                  f"{paare[-1][0] - paare[0][0]:.3f} s, Bildschirm {paare[-1][1] - paare[0][1]:.3f} s")
    return 0


if __name__ == "__main__":
    sys.exit(main())
