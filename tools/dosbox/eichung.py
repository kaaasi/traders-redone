#!/usr/bin/env python3
"""Zeitanker eines Mitschnitts eichen (#451; Verfahren der Nachmessung 4 auf dem NUC).

aufnahme.py liest die Wanduhr (RTCTIME), wenn ffmpeg das erste Bild *verarbeitet*, nicht wenn es entstand. Die Anlaufzeit
(gemessen 33, 75 und 189 ms) verschiebt alle Bilder eines Laufs um denselben Betrag nach hinten. Darum wechselt der
Aufnahmebereich vor dem Programmstart achtmal die Farbe; die Wanduhr nach DwmFlush steht in <name>-marken.csv. Der Median
„Videozeit minus Wanduhr“ über die acht Marken ist der Anker, den bildfolge.py von jeder Bildzeit abzieht.

  py -3 eichung.py <marken.csv> <bildfolge.csv>     Anker in ms (bildfolge.csv mit ungeeichten Zeiten: bildfolge.py --roh)
  py -3 eichung.py --selbsttest

Nur Standardbibliothek; läuft auf jedem System (Marken zeigen: nur Windows, aufgerufen von aufnahme.py).
"""
from __future__ import annotations

import csv
import statistics
import subprocess
import sys
import time
from pathlib import Path

import bildfolge

FARBEN = ("#ff00ff", "#00ff00")
ANZAHL = 8
# Farbe im Fenster → Prüfpunkt p0 der Bildfolge (6 Bit je Kanal, 5,5 in 320×200)
IM_VIDEO = {"#ff00ff": "3f003f", "#00ff00": "003f00"}
STREUUNG_MS = 50.0  # ein Monitorbild sind 17 ms; mehr Streuung heißt: keine brauchbaren Marken
BILDER = 3000       # so viele erste Videobilder werden nach den Marken durchsucht


def anker(marken: list[tuple[str, float]], bilder: list[tuple[float, str]]) -> tuple[float, list[float]]:
    """(Median, Einzelwerte) von Videozeit minus Wanduhr in ms. marken: (Farbe, Epoche), bilder: (Zeit, p0)."""
    if not marken:
        raise ValueError("keine Marken")
    soll = [IM_VIDEO[f] for f, _ in marken]
    wechsel, voriger = [], None
    for t, p in bilder:
        if p != voriger and p in IM_VIDEO.values():
            wechsel.append((t, p))
        voriger = p
    for i in range(len(wechsel) - len(soll) + 1):
        if [p for _, p in wechsel[i:i + len(soll)]] == soll:
            d = [1000 * (t - e) for (t, _), (_, e) in zip(wechsel[i:], marken)]
            if max(d) - min(d) > STREUUNG_MS:
                raise ValueError(f"Marken streuen {max(d) - min(d):.0f} ms (höchstens {STREUUNG_MS:.0f})")
            return statistics.median(d), d
    raise ValueError(f"Marken nicht im Video gefunden ({len(wechsel)} Farbwechsel, {len(soll)} erwartet)")


def marken_zeigen(x: int, y: int, w: int, h: int) -> list[tuple[str, float]]:
    """Nur Windows: ein Fenster über dem Aufnahmebereich wechselt ANZAHL-mal die Farbe; liefert (Farbe, Epoche)."""
    import ctypes
    import tkinter
    dwm = ctypes.WinDLL("dwmapi")
    fenster = tkinter.Tk()
    try:
        fenster.overrideredirect(True)
        fenster.attributes("-topmost", True)
        fenster.geometry(f"{w}x{h}+{x}+{y}")
        fenster.update()
        time.sleep(0.5)
        marken = []
        for i in range(ANZAHL):
            farbe = FARBEN[i % 2]
            fenster.configure(bg=farbe)
            fenster.update()
            dwm.DwmFlush()
            marken.append((farbe, time.time()))
            time.sleep(0.37)
        return marken
    finally:
        fenster.destroy()


def marken_schreiben(pfad: Path, marken: list[tuple[str, float]]) -> None:
    with open(pfad, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["farbe", "epoche"])
        w.writerows([farbe, f"{e:.4f}"] for farbe, e in marken)


def marken_lesen(pfad: Path) -> list[tuple[str, float]]:
    with open(pfad, encoding="utf-8") as f:
        return [(r["farbe"], float(r["epoche"])) for r in csv.DictReader(f)]


def video_punkte(video: Path, ffmpeg: Path) -> list[tuple[float, str]]:
    """(Zeit, p0) der ersten BILDER Bilder eines .mkv, wie bildfolge.py sie bildet."""
    ffprobe = ffmpeg.with_name("ffprobe" + ffmpeg.suffix)
    zeiten = bildfolge.zeiten(video, ffprobe, BILDER)
    roh = subprocess.run([str(ffmpeg), "-v", "error", "-i", str(video), "-frames:v", str(BILDER), "-vf",
                          f"scale={bildfolge.B}:{bildfolge.H}:flags=neighbor,format=rgb24,crop=1:1:5:5",
                          "-fps_mode", "passthrough", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                         capture_output=True, check=True).stdout.translate(bildfolge.VIER)
    return [(t, roh[3 * i:3 * i + 3].hex()) for i, t in zip(range(len(roh) // 3), zeiten)]


def selbsttest() -> int:
    """Synthetische Läufe mit den auf dem NUC gemessenen Ankern 189, 33 und 75 ms; dazu die Ablehnungen."""
    fehler = []
    marken = [(FARBEN[i % 2], 1000.0 + 0.384 * i) for i in range(ANZAHL)]
    for soll in (189.0, 33.0, 75.0):
        bilder = [(999.0, "3f3f3f")]
        for i, (f, e) in enumerate(marken):
            t = e + soll / 1000 + (i % 3 - 1) * 0.001
            bilder += [(t, IM_VIDEO[f]), (t + 0.1, IM_VIDEO[f])]  # das zweite Bild ist kein Wechsel
        bilder.append((1005.0, "000000"))
        ist = anker(marken, bilder)[0]
        if abs(ist - soll) > 0.5:
            fehler.append(f"Anker {soll:.0f} ms: {ist:.1f}")
        for name, falsch in (("Marke fehlt", bilder[:-3]),
                             ("Streuung", [(t + (0.2 if 1 < n < 4 else 0), p) for n, (t, p) in enumerate(bilder)])):
            try:
                anker(marken, falsch)
                fehler.append(f"{name}: nicht abgelehnt")
            except ValueError:
                pass
    print("\n".join(fehler) if fehler else "Selbsttest eichung.anker: ok")
    return 1 if fehler else 0


def main() -> int:
    if sys.argv[1:] == ["--selbsttest"]:
        return selbsttest()
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    with open(sys.argv[2], encoding="utf-8") as f:
        bilder = [(float(r["t"]), r["p0"]) for r in csv.DictReader(f)]
    median, einzeln = anker(marken_lesen(Path(sys.argv[1])), bilder)
    print(f"Video minus Wanduhr: {median:.1f} ms (Marken: {', '.join(f'{d:.0f}' for d in einzeln)})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
