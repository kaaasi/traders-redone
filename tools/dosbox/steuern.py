#!/usr/bin/env python3
"""DOSBox 0.74-3 per Skript steuern und Mitschnitte aufnehmen (docs/vorlagen/dosbox-aufnahme.md).

Nur Windows, nur Standardbibliothek. Ablauf je Lauf:
  1. Spieldateien aus original/dos/ in einen Laufordner kopieren (Prüfsummen gegen SHA256SUMS.dos, Kopie schreibgeschützt).
  2. Konfiguration mit eingesetzten Pfaden (@SPIEL@, @CAPTURES@) in den Laufordner schreiben, DOSBox damit starten.
  3. Auf das DOSBox-Fenster warten, Tastenfolge aus der Folgendatei per SendInput (Scancodes) senden.
  4. Mitschnitte beenden, DOSBox schließen, Mitschnittdateien umbenennen, Protokoll mit Zeiten und SHA-256 schreiben.

Folgendatei (eine Anweisung je Zeile, '#' leitet Kommentare ein, Zeiten in ms ab dem Start von DOSBox bzw. relativ):
  TASTE <name> [halten=100] [pause=300]   Taste drücken, <halten> ms halten, danach <pause> ms warten
  DRUECKE <name> / LOSLASSEN <name>       Taste nur drücken bzw. nur loslassen (am Ende lässt das Skript alles los)
  WARTE <ms>                              warten
  BIS <ms>                                warten bis <ms> nach dem Zeitnullpunkt (DOSBox-Start bzw. START; keine Wirkung, wenn vorbei)
  WARTEFARBE <x>,<y>=<rrggbb> … [max=<ms>]  warten, bis alle Bildpunkte (Spielkoordinaten 320×200) die Farbe haben
                                          (Toleranz je Kanal 24; liest den Bildschirm, sendet nichts ans Spiel)
  MITSCHNITT <WAV|DRO|VIDEO>              Mitschnitt umschalten (Strg+F6, Strg+Alt+F7, Strg+Alt+F5)
  BILD                                    Bildschirmfoto von DOSBox (Strg+F5, PNG)
  START                                   Leertaste: beendet das PAUSE im Autoexec und startet TRADERS.BAT; neuer
                                          Zeitnullpunkt (alle späteren Zeiten im Protokoll und bei BIS ab Spielstart)
  ENDE                                    laufende Mitschnitte beenden und DOSBox schließen

Achtung: Die Mitschnitt- und Bildtasten erreichen das Spiel als Strg/Alt-Druck (DOSBox reicht die Umschalttasten durch).
Das Original zählt jeden Tastendruck (Make) – Warteschleifen auf „irgendeine Taste“ können dadurch enden. BILD und
MITSCHNITT darum nur an Stellen ohne Tastenwarten (vor der Code-Abfrage, am Ende).

Aufruf:
  py -3 steuern.py --dosbox <DOSBox.exe> --original <original/dos> --folge folgen/h1-vorspann.txt --ausgabe <ordner>
"""
from __future__ import annotations

import argparse
import ctypes
import hashlib
import os
import shutil
import stat
import subprocess
import sys
import time
from ctypes import wintypes
from pathlib import Path

HIER = Path(__file__).resolve().parent

# ---------------------------------------------------------------- Scancodes (Satz 1, wie die PC-Tastatur)
SCANCODES = {
    "ESC": 0x01, "1": 0x02, "2": 0x03, "3": 0x04, "4": 0x05, "5": 0x06, "6": 0x07, "7": 0x08, "8": 0x09, "9": 0x0A,
    "0": 0x0B, "BACKSPACE": 0x0E, "TAB": 0x0F, "Q": 0x10, "W": 0x11, "E": 0x12, "R": 0x13, "T": 0x14, "Y": 0x15,
    "U": 0x16, "I": 0x17, "O": 0x18, "P": 0x19, "ENTER": 0x1C, "CTRL": 0x1D, "A": 0x1E, "S": 0x1F, "D": 0x20,
    "F": 0x21, "G": 0x22, "H": 0x23, "J": 0x24, "K": 0x25, "L": 0x26, "SHIFT": 0x2A, "Z": 0x2C, "X": 0x2D,
    "C": 0x2E, "V": 0x2F, "B": 0x30, "N": 0x31, "M": 0x32, "ALT": 0x38, "SPACE": 0x39,
    "F1": 0x3B, "F2": 0x3C, "F3": 0x3D, "F4": 0x3E, "F5": 0x3F, "F6": 0x40, "F7": 0x41, "F8": 0x42, "F9": 0x43,
    "F10": 0x44, "KP_MINUS": 0x4A, "KP_PLUS": 0x4E,
}
# Erweiterte Tasten (E0-Präfix)
ERWEITERT = {"UP": 0x48, "DOWN": 0x50, "LEFT": 0x4B, "RIGHT": 0x4D}

# DOSBox-0.74-3-Mapper (Handbuch „Special Keys“; im Mapper Strg+F1 geprüft)
MITSCHNITT_TASTEN = {
    "WAV": ["CTRL", "F6"],
    "DRO": ["CTRL", "ALT", "F7"],
    "VIDEO": ["CTRL", "ALT", "F5"],
}
ENDUNG = {"WAV": ".wav", "DRO": ".dro", "VIDEO": ".avi"}

# ---------------------------------------------------------------- Win32 über ctypes
if sys.platform != "win32":  # vor ctypes.WinDLL: sonst endet der Import mit AttributeError (#411)
    raise SystemExit("steuern.py und aufnahme.py laufen nur unter Windows (SendInput).")
user32 = ctypes.WinDLL("user32", use_last_error=True)
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)

INPUT_KEYBOARD = 1
KEYEVENTF_EXTENDEDKEY = 0x0001
KEYEVENTF_KEYUP = 0x0002
KEYEVENTF_SCANCODE = 0x0008
WM_CLOSE = 0x0010
SW_RESTORE = 9
ULONG_PTR = ctypes.c_size_t


class KEYBDINPUT(ctypes.Structure):
    _fields_ = [("wVk", wintypes.WORD), ("wScan", wintypes.WORD), ("dwFlags", wintypes.DWORD),
                ("time", wintypes.DWORD), ("dwExtraInfo", ULONG_PTR)]


class MOUSEINPUT(ctypes.Structure):
    _fields_ = [("dx", wintypes.LONG), ("dy", wintypes.LONG), ("mouseData", wintypes.DWORD),
                ("dwFlags", wintypes.DWORD), ("time", wintypes.DWORD), ("dwExtraInfo", ULONG_PTR)]


class _EINGABE(ctypes.Union):
    _fields_ = [("ki", KEYBDINPUT), ("mi", MOUSEINPUT)]


class INPUT(ctypes.Structure):
    _fields_ = [("type", wintypes.DWORD), ("u", _EINGABE)]


user32.SendInput.argtypes = [wintypes.UINT, ctypes.POINTER(INPUT), ctypes.c_int]
user32.SendInput.restype = wintypes.UINT
WNDENUMPROC = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
user32.EnumWindows.argtypes = [WNDENUMPROC, wintypes.LPARAM]
user32.GetWindowThreadProcessId.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.DWORD)]
user32.GetWindowThreadProcessId.restype = wintypes.DWORD
user32.GetForegroundWindow.restype = wintypes.HWND
user32.PostMessageW.argtypes = [wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM]
user32.GetWindowTextW.argtypes = [wintypes.HWND, wintypes.LPWSTR, ctypes.c_int]


def taste_senden(name: str, oben: bool) -> None:
    name = name.upper()
    flags = KEYEVENTF_SCANCODE | (KEYEVENTF_KEYUP if oben else 0)
    if name in ERWEITERT:
        sc = ERWEITERT[name]
        flags |= KEYEVENTF_EXTENDEDKEY
    elif name in SCANCODES:
        sc = SCANCODES[name]
    else:
        raise ValueError(f"unbekannte Taste: {name}")
    eingabe = INPUT(type=INPUT_KEYBOARD)
    eingabe.u.ki = KEYBDINPUT(0, sc, flags, 0, 0)
    if user32.SendInput(1, ctypes.byref(eingabe), ctypes.sizeof(INPUT)) != 1:
        raise OSError(f"SendInput fehlgeschlagen ({ctypes.get_last_error()})")


def fenster_von(pid: int) -> int | None:
    gefunden: list[int] = []

    def rueckruf(hwnd, _):
        p = wintypes.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid and user32.IsWindowVisible(hwnd):
            puffer = ctypes.create_unicode_buffer(256)
            user32.GetWindowTextW(hwnd, puffer, 256)
            if puffer.value.startswith("DOSBox"):
                gefunden.append(hwnd)
        return True

    user32.EnumWindows(WNDENUMPROC(rueckruf), 0)
    return gefunden[0] if gefunden else None


class RECT(ctypes.Structure):
    _fields_ = [("left", wintypes.LONG), ("top", wintypes.LONG), ("right", wintypes.LONG), ("bottom", wintypes.LONG)]


user32.GetDC.restype = wintypes.HDC
user32.GetDC.argtypes = [wintypes.HWND]
user32.ReleaseDC.argtypes = [wintypes.HWND, wintypes.HDC]
gdi32 = ctypes.WinDLL("gdi32", use_last_error=True)
gdi32.GetPixel.argtypes = [wintypes.HDC, ctypes.c_int, ctypes.c_int]
gdi32.GetPixel.restype = wintypes.DWORD


def bildpunkte(hwnd: int, punkte: list[tuple[int, int]]) -> list[tuple[int, int, int]]:
    """Farben der Spielbildpunkte (320×200) im Client-Bereich des DOSBox-Fensters, gelesen vom Bildschirm."""
    r = RECT()
    user32.GetClientRect(hwnd, ctypes.byref(r))
    p = wintypes.POINT(0, 0)
    user32.ClientToScreen(hwnd, ctypes.byref(p))
    dc = user32.GetDC(None)
    try:
        farben = []
        for x, y in punkte:
            sx = p.x + int((x + 0.5) * r.right / 320)
            sy = p.y + int((y + 0.5) * r.bottom / 200)
            c = gdi32.GetPixel(dc, sx, sy)
            farben.append((c & 0xFF, (c >> 8) & 0xFF, (c >> 16) & 0xFF))
        return farben
    finally:
        user32.ReleaseDC(None, dc)


def fenstertitel(hwnd: int) -> str:
    puffer = ctypes.create_unicode_buffer(256)
    user32.GetWindowTextW(hwnd, puffer, 256)
    return puffer.value


def nach_vorn(hwnd: int) -> bool:
    """Holt das DOSBox-Fenster in den Vordergrund (Eingaben gehen nur an das Fenster mit dem Fokus)."""
    if user32.GetForegroundWindow() == hwnd:
        return True
    vorne = user32.GetForegroundWindow()
    eigener = kernel32.GetCurrentThreadId()
    fremder = user32.GetWindowThreadProcessId(vorne, None) if vorne else 0
    if fremder and fremder != eigener:
        user32.AttachThreadInput(eigener, fremder, True)
    try:
        user32.ShowWindow(hwnd, SW_RESTORE)
        user32.BringWindowToTop(hwnd)
        user32.SetForegroundWindow(hwnd)
    finally:
        if fremder and fremder != eigener:
            user32.AttachThreadInput(eigener, fremder, False)
    time.sleep(0.05)
    return user32.GetForegroundWindow() == hwnd


# ---------------------------------------------------------------- Hilfen
def sha256(pfad: Path) -> str:
    h = hashlib.sha256()
    with open(pfad, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def spiel_kopieren(original: Path, ziel: Path, summen: Path | None) -> None:
    if ziel.exists():
        for f in ziel.iterdir():
            os.chmod(f, stat.S_IWRITE)
        shutil.rmtree(ziel)
    shutil.copytree(original, ziel)
    if summen and summen.exists():
        for zeile in summen.read_text(encoding="utf-8").splitlines():
            if not zeile.strip():
                continue
            soll, name = zeile.split(maxsplit=1)
            ist = sha256(ziel / name.strip())
            if ist != soll:
                raise SystemExit(f"Prüfsumme falsch: {name} ({ist})")
    for f in ziel.iterdir():
        os.chmod(f, stat.S_IREAD)


def folge_lesen(pfad: Path) -> list[list[str]]:
    schritte = []
    for nr, zeile in enumerate(pfad.read_text(encoding="utf-8-sig").splitlines(), 1):
        zeile = zeile.split("#", 1)[0].strip()
        if not zeile:
            continue
        teile = zeile.split()
        teile[0] = teile[0].upper()
        if teile[0] not in {"TASTE", "DRUECKE", "LOSLASSEN", "WARTE", "BIS", "WARTEFARBE", "MITSCHNITT", "BILD", "START", "ENDE"}:
            raise SystemExit(f"{pfad}:{nr}: unbekannte Anweisung {teile[0]}")
        if teile[0] in {"TASTE", "DRUECKE", "LOSLASSEN"}:
            n = teile[1].upper()
            if n not in SCANCODES and n not in ERWEITERT:
                raise SystemExit(f"{pfad}:{nr}: unbekannte Taste {teile[1]}")
        if teile[0] == "MITSCHNITT" and teile[1].upper() not in MITSCHNITT_TASTEN:
            raise SystemExit(f"{pfad}:{nr}: unbekannter Mitschnitt {teile[1]}")
        schritte.append(teile + [str(nr)])
    return schritte


class Lauf:
    def __init__(self, hwnd: int, t0: float, protokoll):
        self.prozess = None  # das gesteuerte Programm; nach seinem Ende wird nichts mehr gesendet
        self.hwnd = hwnd
        self.t0 = t0
        self.protokoll = protokoll
        self.mitschnitte: set[str] = set()
        self.gehalten: set[str] = set()

    def druecke(self, name: str) -> None:
        if not self.sendebereit(name):
            return
        taste_senden(name, False)
        self.gehalten.add(name.upper())
        self.log("DRUECKE", name.upper())

    def loslassen(self, name: str) -> None:
        # Nur selbst gedrückte Tasten; das geschieht auch ohne Fokus oder Programm, sonst bliebe die Taste in Windows hängen.
        if name.upper() not in self.gehalten:
            return
        taste_senden(name, True)
        self.gehalten.discard(name.upper())
        self.log("LOSLASSEN", name.upper())

    def ms(self) -> int:
        return round((time.perf_counter() - self.t0) * 1000)

    def log(self, ereignis: str, detail: str = "") -> None:
        zeile = f"{self.ms()}\t{ereignis}\t{detail}"
        self.protokoll.write(zeile + "\n")
        self.protokoll.flush()
        print(zeile, flush=True)

    def fokus(self) -> bool:
        for _ in range(20):
            if nach_vorn(self.hwnd):
                return True
            time.sleep(0.1)
        self.log("WARNUNG", "Programmfenster hat keinen Fokus")
        return False

    def sendebereit(self, was: str) -> bool:
        """Gesendet wird nur an das laufende Programm mit Fokus; sonst träfe die Taste ein fremdes Fenster (#411)."""
        if self.prozess is not None and self.prozess.poll() is not None:
            grund = "Programm beendet"
        elif not self.fokus():
            grund = "kein Fokus"
        else:
            return True
        self.log("WARNUNG", f"nicht gesendet ({grund}): {was.upper()}")
        return False

    def kombination(self, tasten: list[str], halten_ms: int = 80) -> bool:
        if not self.sendebereit("+".join(tasten)):
            return False
        for t in tasten:
            taste_senden(t, False)
            time.sleep(0.02)
        time.sleep(halten_ms / 1000)
        for t in reversed(tasten):
            taste_senden(t, True)
            time.sleep(0.02)
        return True

    def taste(self, name: str, halten_ms: int, pause_ms: int) -> None:
        if not self.sendebereit(name):
            time.sleep((halten_ms + pause_ms) / 1000)  # der Zeitablauf der Folge bleibt
            return
        self.log("TASTE", f"{name.upper()} halten={halten_ms}")
        taste_senden(name, False)
        time.sleep(halten_ms / 1000)
        taste_senden(name, True)
        self.log("LOS", name.upper())
        time.sleep(pause_ms / 1000)

    def mitschnitt(self, art: str) -> None:
        art = art.upper()
        if not self.kombination(MITSCHNITT_TASTEN[art]):
            return  # nicht gesendet: der Mitschnitt bleibt, wie er war
        if art in self.mitschnitte:
            self.mitschnitte.remove(art)
            self.log("MITSCHNITT", f"{art} aus")
        else:
            self.mitschnitte.add(art)
            self.log("MITSCHNITT", f"{art} an")
        time.sleep(0.3)


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dosbox", required=True, type=Path, help="Pfad zu DOSBox.exe (0.74-3)")
    ap.add_argument("--original", required=True, type=Path, help="original/dos/ aus dem Referenz-Repo")
    ap.add_argument("--folge", required=True, type=Path, help="Tastenfolge (folgen/<name>.txt)")
    ap.add_argument("--ausgabe", required=True, type=Path, help="Ausgabeordner (Laufordner, Mitschnitte, Protokoll)")
    ap.add_argument("--name", help="Name der Aufnahme (Vorgabe: Dateiname der Folge)")
    ap.add_argument("--conf", type=Path, default=HIER / "traders-aufnahme.conf")
    ap.add_argument("--summen", type=Path, default=HIER.parent / "originale" / "SHA256SUMS.dos")
    ap.add_argument("--cycles", help="cycles-Wert statt dem der Konfiguration (nur für Probeläufe)")
    a = ap.parse_args()
    user32.SetProcessDPIAware()  # Bildschirmkoordinaten ohne Skalierung (WARTEFARBE)

    name = a.name or a.folge.stem
    schritte = folge_lesen(a.folge)
    ausgabe = a.ausgabe.resolve()
    laufordner = ausgabe / f"{name}-lauf"
    spiel = laufordner / "spiel"
    captures = laufordner / "captures"
    laufordner.mkdir(parents=True, exist_ok=True)
    if captures.exists():
        shutil.rmtree(captures)
    captures.mkdir()
    spiel_kopieren(a.original.resolve(), spiel, a.summen)

    conf = a.conf.read_text(encoding="utf-8").replace("@SPIEL@", str(spiel)).replace("@CAPTURES@", str(captures))
    if a.cycles:
        conf = "\n".join(f"cycles={a.cycles}" if z.startswith("cycles=") else z for z in conf.splitlines()) + "\n"
    lauf_conf = laufordner / "lauf.conf"
    lauf_conf.write_text(conf, encoding="utf-8")

    protokoll_pfad = ausgabe / f"{name}-protokoll.tsv"
    with open(protokoll_pfad, "w", encoding="utf-8", newline="\n") as protokoll:
        protokoll.write("# ms seit Start von DOSBox, nach START seit Spielstart\tEreignis\tDetail\n")
        protokoll.write(f"# Folge {a.folge.name} (SHA-256 {sha256(a.folge)}), Konfiguration {a.conf.name} "
                        f"(SHA-256 {sha256(a.conf)}), DOSBox {a.dosbox.name} (SHA-256 {sha256(a.dosbox)})"
                        f"{', cycles=' + a.cycles if a.cycles else ''}\n")
        t0 = time.perf_counter()
        prozess = subprocess.Popen([str(a.dosbox), "-conf", str(lauf_conf), "-noconsole"], cwd=laufordner)
        hwnd = None
        while hwnd is None and time.perf_counter() - t0 < 30:
            time.sleep(0.05)
            hwnd = fenster_von(prozess.pid)
        if hwnd is None:
            prozess.kill()
            raise SystemExit("DOSBox-Fenster nicht gefunden")
        lauf = Lauf(hwnd, t0, protokoll)
        lauf.prozess = prozess
        lauf.log("FENSTER", fenstertitel(hwnd))
        lauf.fokus()

        try:
            for s in schritte:
                art = s[0]
                if prozess.poll() is not None:
                    lauf.log("FEHLER", f"DOSBox beendet vor Zeile {s[-1]}")
                    break
                if art == "TASTE":
                    halten = int(s[2]) if len(s) > 3 else 100
                    pause = int(s[3]) if len(s) > 4 else 300
                    lauf.taste(s[1], halten, pause)
                elif art == "DRUECKE":
                    lauf.druecke(s[1])
                elif art == "LOSLASSEN":
                    lauf.loslassen(s[1])
                elif art == "WARTE":
                    time.sleep(int(s[1]) / 1000)
                elif art == "BIS":
                    rest = int(s[1]) / 1000 - (time.perf_counter() - lauf.t0)
                    if rest > 0:
                        time.sleep(rest)
                    else:
                        lauf.log("WARNUNG", f"BIS {s[1]} schon vorbei (Zeile {s[-1]})")
                elif art == "WARTEFARBE":
                    punkte, soll, frist = [], [], 600000
                    for teil in s[1:-1]:
                        if teil.lower().startswith("max="):
                            frist = int(teil[4:])
                            continue
                        ort, farbe = teil.split("=")
                        x, y = (int(v) for v in ort.split(","))
                        punkte.append((x, y))
                        soll.append(tuple(int(farbe[i:i + 2], 16) for i in (0, 2, 4)))
                    lauf.log("WARTEFARBE", " ".join(s[1:-1]))
                    ende = time.perf_counter() + frist / 1000
                    while True:
                        ist = bildpunkte(lauf.hwnd, punkte)
                        if all(abs(a - b) <= 24 for f, g in zip(ist, soll) for a, b in zip(f, g)):
                            lauf.log("FARBE", "erreicht")
                            break
                        if time.perf_counter() > ende or prozess.poll() is not None:
                            lauf.log("WARNUNG", "Farbe nicht erreicht: " + " ".join(f"{a:02x}{b:02x}{c:02x}" for a, b, c in ist))
                            break
                        time.sleep(0.05)
                elif art == "MITSCHNITT":
                    lauf.mitschnitt(s[1])
                elif art == "BILD":
                    if lauf.kombination(["CTRL", "F5"]):
                        lauf.log("BILD")
                elif art == "START":
                    lauf.taste("SPACE", 100, 0)  # beendet PAUSE im Autoexec, TRADERS.BAT startet
                    lauf.log("START", "Zeitnullpunkt: ab hier zählen die Zeiten ab Spielstart")
                    lauf.t0 = time.perf_counter()
                    lauf.log("START", "0")
                elif art == "ENDE":
                    break
        finally:
            for t in sorted(lauf.gehalten):
                lauf.loslassen(t)
            for art in sorted(lauf.mitschnitte):
                lauf.mitschnitt(art)
            time.sleep(1.0)
            lauf.log("ENDE", "DOSBox schließen")
            user32.PostMessageW(hwnd, WM_CLOSE, 0, 0)
            try:
                prozess.wait(15)
            except subprocess.TimeoutExpired:
                lauf.log("WARNUNG", "DOSBox reagiert nicht auf WM_CLOSE, wird beendet")
                prozess.kill()

        # Mitschnitte umbenennen: <name>.<endung>, Bildschirmfotos <name>-bild-<n>.png
        zaehler: dict[str, int] = {}
        for f in sorted(captures.iterdir(), key=lambda p: p.stat().st_mtime):
            endung = f.suffix.lower()
            n = zaehler.get(endung, 0)
            zaehler[endung] = n + 1
            if endung == ".png":
                neu = ausgabe / f"{name}-bild-{n + 1:02d}.png"
            else:
                neu = ausgabe / (f"{name}{endung}" if n == 0 else f"{name}-{n + 1}{endung}")
            if neu.exists():
                neu.unlink()
            shutil.move(str(f), neu)
            protokoll.write(f"# Datei {neu.name}\t{neu.stat().st_size}\t{sha256(neu)}\n")
    print(f"Protokoll: {protokoll_pfad}")
    return 0


if __name__ == "__main__":
    if sys.platform != "win32":
        raise SystemExit("steuern.py läuft nur unter Windows (SendInput).")
    sys.exit(main())
