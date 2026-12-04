#!/usr/bin/env python3
"""Measures sound recordings for the sound comparison (lane ton, round 12; issues #285-#287).

Measures one or two WAV files (16 bit PCM, any rate, mono or stereo) relative to a marker:

  ton_messung.py messen <wav> [--marker auto|<s>] [--dauer <s>]
  ton_messung.py vergleich <original.wav> <port.wav> [--marker-original auto|<s>] [--marker-port auto|<s>] [--dauer <s>]
                           [--spiegel]

Marker "auto" = onset: first 10 ms window above peak - 40 dB (the first key-on of a piece; in a recording that starts with
silence this is the first audible note). All times are given relative to the marker; "vergleich" applies the limits of the
acceptance measurement (docs/arbeitspakete.md, lane 0 part 3): onset of the port within +-0.5 s of the original's after
aligning both markers by the envelope cross-correlation, no pause > 0.5 s in the port where the original has none, low band
below 100 Hz within 6 dB, raster correlation (0.22 s) >= 0.7.

Measured per file:
  - onset, blocks and pauses (stretches below peak - 40 dB longer than 0.3 s),
  - raster: normalised autocorrelation of the onset strength at 0.22 s (all bands) and 0.44 s (below 150 Hz),
  - band levels relative to 300-1000 Hz: < 100 Hz, 100-300 Hz, > 4 kHz (average power spectrum),
  - with two files: best lag and correlation of the 10 ms log-energy envelopes (alignment check).

Needs numpy (present in the work environment); nothing else. The recordings never go into the code repo (AGENTS.md 2.1).
"""
import argparse
import sys
import wave

try:
    import numpy as np
except ImportError:  # pragma: no cover
    sys.exit("ton_messung.py braucht numpy (pip install numpy)")

HOP = 0.01  # seconds per envelope frame
SILENCE_DB = 40.0  # below peak
MIN_PAUSE = 0.3


MIN_SAMPLES = 8192  # shortest recording the spectral band levels can be measured on (R12P5-3, #402)


def load(path):
    with wave.open(path) as w:
        if w.getsampwidth() != 2:
            sys.exit(f"{path}: nur 16-Bit-PCM")
        n, ch, rate = w.getnframes(), w.getnchannels(), w.getframerate()
        a = np.frombuffer(w.readframes(n), dtype="<i2").astype(np.float64).reshape(-1, ch).mean(axis=1) / 32768.0
    if len(a) < MIN_SAMPLES:
        sys.exit(f"{path}: Aufnahme zu kurz ({len(a)} Samples, mindestens {MIN_SAMPLES} nötig)")
    return a, rate


def envelope_db(a, rate):
    hop = int(round(HOP * rate))
    n = len(a) // hop
    frames = a[: n * hop].reshape(n, hop)
    return 10 * np.log10(np.mean(frames ** 2, axis=1) + 1e-12)


def lowpass_envelope_db(a, rate, cutoff):
    """Log energy per frame of the part below cutoff (FFT per frame of 4 hops)."""
    hop = int(round(HOP * rate))
    size = 4 * hop
    freqs = np.fft.rfftfreq(size, 1 / rate)
    mask = freqs < cutoff
    win = np.hanning(size)
    n = (len(a) - size) // hop
    out = np.empty(max(n, 0))
    for i in range(len(out)):
        s = np.abs(np.fft.rfft(a[i * hop : i * hop + size] * win)) ** 2
        out[i] = 10 * np.log10(s[mask].sum() + 1e-12)
    return out


def onset(env):
    peak = env.max()
    above = np.nonzero(env > peak - SILENCE_DB)[0]
    return above[0] * HOP if len(above) else None


def blocks(env, start, end):
    """(block start, block end) relative to the analysed span, pauses longer than MIN_PAUSE separate blocks."""
    peak = env.max()
    loud = env > peak - SILENCE_DB
    out, cur, quiet = [], None, 0
    for i in range(start, end):
        if loud[i]:
            if cur is None:
                cur = i
            quiet = 0
            last = i
        elif cur is not None:
            quiet += 1
            if quiet * HOP > MIN_PAUSE:
                out.append((cur, last + 1))
                cur = None
    if cur is not None:
        out.append((cur, last + 1))
    return [((b - start) * HOP, (e - start) * HOP) for b, e in out]


def raster(env, start, end, lag_s):
    x = np.diff(env[start:end])
    x = np.maximum(x, 0)
    x = x - x.mean()
    if not np.any(x):
        return 0.0
    best = 0.0
    lag0 = int(round(lag_s / HOP))
    for lag in range(lag0 - 1, lag0 + 2):
        c = np.dot(x[:-lag], x[lag:]) / np.sqrt(np.dot(x[:-lag], x[:-lag]) * np.dot(x[lag:], x[lag:]) + 1e-18)
        best = max(best, c)
    return float(best)


def bands(a, rate, t0, t1):
    seg = a[int(t0 * rate) : int(t1 * rate)]
    size = 8192
    if len(seg) < size:
        return None
    win = np.hanning(size)
    acc = np.zeros(size // 2 + 1)
    for i in range(0, len(seg) - size, size // 2):
        acc += np.abs(np.fft.rfft(seg[i : i + size] * win)) ** 2
    f = np.fft.rfftfreq(size, 1 / rate)

    def level(lo, hi):
        return 10 * np.log10(acc[(f >= lo) & (f < hi)].sum() + 1e-18)

    ref = level(300, 1000)
    return {"<100": level(20, 100) - ref, "100-300": level(100, 300) - ref, ">4k": level(4000, rate / 2) - ref,
            "gesamt": 10 * np.log10(np.mean(seg ** 2) + 1e-18)}


def measure(path, marker, duration):
    a, rate = load(path)
    env = envelope_db(a, rate)
    t_on = onset(env)
    m = t_on if marker == "auto" else float(marker)
    if m is None:
        return {"datei": path, "einsatz": None}
    start = int(round(m / HOP))
    end = len(env) if duration is None else min(len(env), start + int(round(duration / HOP)))
    low = lowpass_envelope_db(a, rate, 150)
    return {
        "datei": path, "rate": rate, "laenge": len(a) / rate, "marker": m, "einsatz": t_on - m if t_on is not None else None,
        "bloecke": blocks(env, start, end), "raster022": raster(env, start, end, 0.22),
        "raster044_tief": raster(low, start, min(end, len(low)), 0.44),
        "baender": bands(a, rate, m, m + (end - start) * HOP), "env": env[start:end],
    }


def show(r):
    if r.get("einsatz") is None:
        print(f"{r['datei']}: kein Einsatz (still)")
        return
    print(f"{r['datei']}: {r['laenge']:.2f} s, {r['rate']} Hz, Marker {r['marker']:.2f} s")
    print(f"  Einsatz relativ zum Marker: {r['einsatz']:+.2f} s")
    bl = r["bloecke"]
    print(f"  Blöcke ({len(bl)}): " + ", ".join(f"{b:.2f}–{e:.2f}" for b, e in bl))
    pauses = [bl[i + 1][0] - bl[i][1] for i in range(len(bl) - 1)]
    print(f"  Pausen > {MIN_PAUSE} s: " + (", ".join(f"{p:.2f}" for p in pauses) if pauses else "keine"))
    print(f"  Raster 0,22 s: {r['raster022']:.2f} · tiefer Schlag 0,44 s (< 150 Hz): {r['raster044_tief']:.2f}")
    b = r["baender"]
    if b:
        print(f"  Bänder relativ zu 300–1000 Hz: <100 Hz {b['<100']:+.1f} dB, 100–300 Hz {b['100-300']:+.1f} dB, "
              f">4 kHz {b['>4k']:+.1f} dB; Pegel {b['gesamt']:.1f} dBFS")


def align(e1, e2, max_lag_s=3.0):
    n = min(len(e1), len(e2))
    x, y = e1[:n] - e1[:n].mean(), e2[:n] - e2[:n].mean()
    best = (-2.0, 0)
    for lag in range(-int(max_lag_s / HOP), int(max_lag_s / HOP) + 1):
        if lag >= 0:
            u, v = x[lag:], y[: n - lag]
        else:
            u, v = x[: n + lag], y[-lag:]
        c = np.dot(u, v) / np.sqrt(np.dot(u, u) * np.dot(v, v) + 1e-18)
        best = max(best, (c, lag))
    return best[1] * HOP, best[0]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    m = sub.add_parser("messen")
    m.add_argument("wav")
    m.add_argument("--marker", default="auto")
    m.add_argument("--dauer", type=float)
    v = sub.add_parser("vergleich")
    v.add_argument("original")
    v.add_argument("port")
    v.add_argument("--marker-original", default="auto")
    v.add_argument("--marker-port", default="auto")
    v.add_argument("--dauer", type=float)
    args = ap.parse_args()
    if args.cmd == "messen":
        show(measure(args.wav, args.marker, args.dauer))
        return 0
    o = measure(args.original, args.marker_original, args.dauer)
    p = measure(args.port, args.marker_port, args.dauer)
    show(o)
    show(p)
    if o.get("einsatz") is None or p.get("einsatz") is None:
        print("Grenzen: nicht prüfbar (eine Datei still)")
        return 1
    lag, corr = align(o["env"], p["env"])
    print(f"Hüllkurven: beste Verschiebung Port gegen Original {lag:+.2f} s, Korrelation {corr:.2f}")
    checks = []
    checks.append(("Einsatz ±0,5 s (nach Ausrichtung)", abs(p["einsatz"] - o["einsatz"] + lag) <= 0.5,
                   f"{p['einsatz'] - o['einsatz'] + lag:+.2f} s"))
    o_pause = max([b2[0] - b1[1] for b1, b2 in zip(o["bloecke"], o["bloecke"][1:])], default=0.0)
    p_pause = max([b2[0] - b1[1] for b1, b2 in zip(p["bloecke"], p["bloecke"][1:])], default=0.0)
    checks.append(("keine Pause > 0,5 s (wo das Original keine hat)", p_pause <= max(0.5, o_pause + 0.5),
                   f"Port {p_pause:.2f} s, Original {o_pause:.2f} s"))
    d = p["baender"]["<100"] - o["baender"]["<100"]
    checks.append(("Tiefbereich < 100 Hz innerhalb 6 dB", abs(d) <= 6, f"{d:+.1f} dB"))
    checks.append(("Raster-Korrelation 0,22 s ≥ 0,7", p["raster022"] >= 0.7, f"{p['raster022']:.2f}"))
    print("Grenzen:")
    for name, ok, val in checks:
        print(f"  {'ok  ' if ok else 'FEHL'} {name}: {val}")
    return 0 if all(ok for _, ok, _ in checks) else 1


if __name__ == "__main__":
    sys.exit(main())
