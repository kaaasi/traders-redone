#!/usr/bin/env python3
"""Port bzw. DOSBox mit derselben Tastenfolge fahren und dabei Bildschirm (ffmpeg, Zeitstempel = Wanduhr) und Systemton
(loopback.exe, WASAPI-Loopback ohne Adminrechte) mitschneiden. Tasten, Folgenformat und DOSBox-Ablauf: steuern.py.

  py -3 aufnahme.py port   --name <n> --folge <f> --paket <Paketordner> [--bereich x,y,b,h] [--] [Argumente für Traders.exe]
  py -3 aufnahme.py dosbox --name <n> --folge <f> --dosbox <DOSBox.exe> --original <original/dos>
  gemeinsam: --ausgabe <ordner> --ffmpeg <ffmpeg.exe> --loopback <loopback.exe> [--grab ddagrab|gdigrab] [--rate 120]
             [--ohne-eichung]

Folge: wie steuern.py, zusätzlich gilt eine Zeile mit Vorsatz `DOSBOX:` nur für DOSBox, mit `PORT:` nur für den Port
(z. B. die Code-Abfrage „INSERT COIN!“, die der Port auslässt). Im Port wirken START (neuer Zeitnullpunkt) und ENDE;
MITSCHNITT wird dort übergangen (der Port hat keine eigenen Mitschnitte).

Ausgabe je Lauf in <ausgabe>: <name>.mkv (verlustfrei, Zeitstempel in µs Wanduhr ab Epoche, nur geänderte Bilder bei ddagrab),
<name>-loopback.wav (+ .json mit Epoche des ersten Samples; DOSBox-eigene Mitschnitte heißen <name>.wav usw.), <name>-protokoll.tsv (Tasten mit ms und Epoche), <name>-ffmpeg.log,
beim Port zusätzlich <name>-port.txt (stdout und stderr von Traders.exe, z. B. die Zeilen von TRADERS_TON_LOG; unter Windows
erbt die WinExe ohne eigene Umleitung keine Ausgabe, #465).
Eichung des Zeitankers (eichung.py, #451): Vor dem Programmstart (DOSBox: vor der ersten Taste) wechselt der
Aufnahmebereich achtmal die Farbe. <name>-marken.csv und <name>-eichung.json halten das Ergebnis fest, das Protokoll nennt
den Anker und die geeichte Epoche des ersten Videobilds; bildfolge.py zieht den Anker ab. Beim Port nur mit --bereich (ohne
läuft das Programm schon, wenn die Aufnahme beginnt).
Das Fenster wird an die Ecke ECKE gelegt; der Port läuft am besten mit --scale 2 (640×400 wie DOSBox normal2x).
"""
from __future__ import annotations

import argparse
import ctypes
import json
import os
import subprocess
import sys
import tempfile
import time
from ctypes import wintypes
from pathlib import Path

HIER = Path(__file__).resolve().parent
sys.path.insert(0, str(HIER))
import eichung  # noqa: E402
import steuern  # noqa: E402

ECKE = (40, 40)                                          # Fensterposition (Bildschirmkoordinaten, Client-Ecke ungefähr)

user32 = steuern.user32
user32.SetWindowPos.argtypes = [wintypes.HWND, wintypes.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int,
                                ctypes.c_int, wintypes.UINT]


def client_rect(hwnd):
    r = steuern.RECT()
    user32.GetClientRect(hwnd, ctypes.byref(r))
    p = wintypes.POINT(0, 0)
    user32.ClientToScreen(hwnd, ctypes.byref(p))
    return p.x, p.y, r.right, r.bottom


def port_ausgabe(ausgabe: Path, name: str):
    """File for stdout/stderr of the port. Without its own redirection Traders.exe (WinExe) inherits no output under
    Windows and the sound log (TRADERS_TON_LOG) is lost (measurement #447, #465)."""
    ausgabe.mkdir(parents=True, exist_ok=True)
    # binary: the port writes its own bytes (console code page, e.g. cp1252 under Windows); Python never writes here
    return open(ausgabe / f"{name}-port.txt", "wb")


def ton_warnung(rc: int, wav: Path) -> str | None:
    """Warning if loopback.exe did not end because of the stop file (#526): after its maximum duration the rest of the sound is missing."""
    try:
        ende = json.loads(Path(f"{wav}.json").read_text(encoding="utf-8-sig"))["ended_by"]
    except (OSError, ValueError, KeyError, TypeError):
        ende = "unbekannt"
    if rc == 0 and ende == "stop":
        return None
    grund = "Höchstdauer erreicht, der Ton danach fehlt" if ende == "timeout" else f"ended_by {ende}, Exitcode {rc}"
    return f"Ton unvollständig oder fehlerhaft: {grund} (siehe {Path(wav).name}.json)"


def folge_fuer(folge: Path, ziel: str) -> Path:
    """Kopie der Folge nur mit den Zeilen für `ziel` (dosbox|port), Vorsätze entfernt."""
    zeilen = []
    for zeile in folge.read_text(encoding="utf-8-sig").splitlines():
        kopf = zeile.lstrip()
        if kopf.upper().startswith("DOSBOX:"):
            zeile = kopf[7:] if ziel == "dosbox" else "# " + kopf
        elif kopf.upper().startswith("PORT:"):
            zeile = kopf[5:] if ziel == "port" else "# " + kopf
        zeilen.append(zeile)
    tmp = Path(tempfile.gettempdir()) / f"aufnahme-{ziel}-{os.getpid()}-{folge.name}"
    tmp.write_text("\n".join(zeilen) + "\n", encoding="utf-8")
    return tmp


class Mitschnitt:
    def __init__(self, a, x: int, y: int, w: int, h: int, eichen: bool):
        a.ausgabe.mkdir(parents=True, exist_ok=True)
        self.stop = a.ausgabe / f"{a.name}.stop"
        self.stop.unlink(missing_ok=True)
        self.wav = a.ausgabe / f"{a.name}-loopback.wav"
        self.video = a.ausgabe / f"{a.name}.mkv"
        hoch = subprocess.HIGH_PRIORITY_CLASS
        self.ton = subprocess.Popen([str(a.loopback), str(self.wav), str(self.stop)], creationflags=hoch)
        self.log = open(a.ausgabe / f"{a.name}-ffmpeg.log", "w", encoding="utf-8")
        if a.grab == "ddagrab":
            # Desktop Duplication: je zusammengesetztem Bildschirmbild eins (dup_frames=0: nur geänderte), Zeitstempel = Wanduhr
            eingabe = ["-f", "lavfi", "-i", f"ddagrab=framerate={a.rate}:dup_frames=0:draw_mouse=0:offset_x={x}:offset_y={y}"
                                           f":video_size={w}x{h}"]
            filter_ = ["-vf", "hwdownload,format=bgra,settb=1/1000000,"
                              "setpts='(if(eq(N,0),st(0,RTCTIME/1000000-T),ld(0))+T)/TB'"]
        else:
            eingabe = ["-f", "gdigrab", "-framerate", str(a.rate), "-draw_mouse", "0", "-offset_x", str(x), "-offset_y",
                       str(y), "-video_size", f"{w}x{h}", "-use_wallclock_as_timestamps", "1", "-i", "desktop"]
            filter_ = []
        self.bild = subprocess.Popen(
            [str(a.ffmpeg), "-hide_banner", "-y", *eingabe, *filter_, "-fps_mode", "passthrough", "-copyts",
             "-c:v", "libx264rgb", "-preset", "ultrafast", "-qp", "0", str(self.video)],
            stdin=subprocess.PIPE, stderr=self.log, stdout=self.log, creationflags=hoch)
        time.sleep(1.0)  # ffmpeg und WASAPI anlaufen lassen
        self.ffmpeg, self.marken, self.fehler = a.ffmpeg, [], "ohne Eichung"
        self.eichdatei = a.ausgabe / f"{a.name}-eichung.json"
        self.eichdatei.unlink(missing_ok=True)  # nie den Anker eines früheren Laufs übrig lassen
        if eichen and not a.ohne_eichung:
            time.sleep(3.0)  # erst wenn ffmpeg sicher aufnimmt
            try:
                self.marken = eichung.marken_zeigen(x, y, w, h)
                eichung.marken_schreiben(a.ausgabe / f"{a.name}-marken.csv", self.marken)
            except Exception as e:  # der Lauf selbst geht auch ohne Eichung weiter
                self.fehler = f"Marken nicht gezeigt: {e}"

    def eichen(self) -> str:
        """Anker aus Marken und Video; schreibt <name>-eichung.json und liefert die Zeile fürs Protokoll."""
        if not self.marken:
            return f"WARNUNG: {self.fehler}; Videozeiten ungeeicht (Ton erscheint um die ffmpeg-Anlaufzeit zu früh)"
        try:
            bilder = eichung.video_punkte(self.video, self.ffmpeg)
            anker, einzeln = eichung.anker(self.marken, bilder)
        except (OSError, ValueError, subprocess.CalledProcessError) as e:
            return f"WARNUNG: Eichung fehlgeschlagen: {e}; Videozeiten ungeeicht"
        erstes = bilder[0][0] - anker / 1000
        self.eichdatei.write_text(json.dumps({"anker_ms": round(anker, 1), "marken_ms": [round(d, 1) for d in einzeln],
                                              "erstes_bild_epoche": round(erstes, 3)}), encoding="utf-8")
        return (f"Video minus Wanduhr {anker:.1f} ms ({len(einzeln)} Marken, {min(einzeln):.0f}–{max(einzeln):.0f}); "
                f"erstes Videobild geeicht Epoche {erstes:.3f}")

    def ende(self) -> str | None:
        """Ends video and sound; returns the warning about the sound, if any."""
        try:
            self.bild.communicate(b"q", timeout=120)
        except subprocess.TimeoutExpired:
            self.bild.kill()
        self.stop.write_text("")
        warnung = ton_warnung(self.ton.wait(60), self.wav)
        self.stop.unlink()
        self.log.close()
        return warnung


def fenster(pid: int, titel: str):
    gefunden = []

    def rueckruf(hwnd, _):
        p = wintypes.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid and user32.IsWindowVisible(hwnd) and steuern.fenstertitel(hwnd).startswith(titel):
            gefunden.append(hwnd)
        return True

    user32.EnumWindows(steuern.WNDENUMPROC(rueckruf), 0)
    return gefunden[0] if gefunden else None


class EpochLauf(steuern.Lauf):
    """Lauf mit zusätzlicher Wanduhr (Epoche in s) je Protokollzeile, damit Tasten, Video und Ton zusammenpassen."""

    def log(self, ereignis: str, detail: str = "") -> None:
        zeile = f"{self.ms()}\t{time.time():.3f}\t{ereignis}\t{detail}"
        self.protokoll.write(zeile + "\n")
        self.protokoll.flush()
        print(zeile, flush=True)


def schritte_ausfuehren(lauf, prozess, schritte) -> None:
    for s in schritte:
        art = s[0]
        if prozess.poll() is not None:
            lauf.log("FEHLER", f"Programm beendet vor Zeile {s[-1]} (Exitcode {prozess.returncode})")
            return
        if art == "TASTE":
            lauf.taste(s[1], int(s[2]) if len(s) > 3 else 100, int(s[3]) if len(s) > 4 else 300)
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
                punkte.append(tuple(int(v) for v in ort.split(",")))
                soll.append(tuple(int(farbe[i:i + 2], 16) for i in (0, 2, 4)))
            lauf.log("WARTEFARBE", " ".join(s[1:-1]))
            ende = time.perf_counter() + frist / 1000
            while True:
                ist = steuern.bildpunkte(lauf.hwnd, punkte)
                if all(abs(a - b) <= 24 for f, g in zip(ist, soll) for a, b in zip(f, g)):
                    lauf.log("FARBE", "erreicht")
                    break
                if time.perf_counter() > ende or prozess.poll() is not None:
                    lauf.log("WARNUNG", "Farbe nicht erreicht: " + " ".join(f"{a:02x}{b:02x}{c:02x}" for a, b, c in ist))
                    break
                time.sleep(0.05)
        elif art == "START":
            lauf.t0 = time.perf_counter()
            lauf.log("START", "0")
        elif art == "ENDE":
            return
        elif art in {"MITSCHNITT", "BILD"}:
            lauf.log("UEBERGANGEN", f"{art} (Port)")


def port(a, rest: list[str]) -> None:
    folge = folge_fuer(a.folge, "port")
    schritte = steuern.folge_lesen(folge)
    exe = a.paket / "Traders.exe"
    a.ausgabe.mkdir(parents=True, exist_ok=True)
    with open(a.ausgabe / f"{a.name}-protokoll.tsv", "w", encoding="utf-8", newline="\n") as protokoll:
        protokoll.write("# ms ab Programmstart (nach START ab START)\tEpoche s\tEreignis\tDetail\n")
        protokoll.write(f"# Folge {a.folge.name} (SHA-256 {steuern.sha256(a.folge)}), Traders.exe {steuern.sha256(exe)}, "
                        f"Argumente {rest}, Aufnahme {a.grab} {a.rate}\n")
        mit = None
        if a.bereich:
            # Mitschnitt vor dem Programmstart, damit Ladebild und Blende drin sind; das Fenster bleibt, wo Windows es hinlegt
            mit = Mitschnitt(a, *a.bereich, eichen=True)
        t0 = time.perf_counter()
        start_epoch = time.time()
        port_log = port_ausgabe(a.ausgabe, a.name)
        prozess = subprocess.Popen([str(exe), *rest], cwd=a.paket, stdout=port_log, stderr=subprocess.STDOUT)
        hwnd = None
        while hwnd is None and time.perf_counter() - t0 < 60:
            time.sleep(0.02)
            hwnd = fenster(prozess.pid, "Traders")
        if hwnd is None:
            prozess.kill()
            raise SystemExit("Port-Fenster nicht gefunden")
        if mit is None:
            user32.SetWindowPos(hwnd, None, ECKE[0], ECKE[1], 0, 0, 0x0001 | 0x0004)  # NOSIZE | NOZORDER
        lauf = EpochLauf(hwnd, t0, protokoll)
        lauf.prozess = prozess
        lauf.log("PROZESS", f"Start Epoche {start_epoch:.3f}")
        x, y, w, h = client_rect(hwnd)
        if mit is None:
            mit = Mitschnitt(a, x, y, w, h, eichen=False)
            mit.fehler = "Port ohne --bereich"
        elif [x, y, w, h] != a.bereich:
            lauf.log("WARNUNG", f"Fenster liegt nicht im Bereich {a.bereich}")
        lauf.log("FENSTER", f"{steuern.fenstertitel(hwnd)} client={x},{y},{w}x{h}")
        lauf.fokus()
        try:
            schritte_ausfuehren(lauf, prozess, schritte)
        finally:
            for t in sorted(lauf.gehalten):
                lauf.loslassen(t)
            if warnung := mit.ende():
                lauf.log("WARNUNG", warnung)
            lauf.log("MITSCHNITT", "Ende")
            lauf.log("EICHUNG", mit.eichen())
            if prozess.poll() is None:
                lauf.log("ENDE", "Fenster schließen (WM_CLOSE)")
                user32.PostMessageW(hwnd, steuern.WM_CLOSE, 0, 0)
            try:
                lauf.log("ENDE", f"Exitcode {prozess.wait(20)}")
            except subprocess.TimeoutExpired:
                lauf.log("WARNUNG", "Port reagiert nicht, wird beendet")
                prozess.kill()
            port_log.close()
    folge.unlink()


def dosbox(a) -> None:
    folge = folge_fuer(a.folge, "dosbox")
    os.environ["SDL_VIDEO_WINDOW_POS"] = f"{ECKE[0]},{ECKE[1]}"
    # SDL 1.2 (DOSBox 0.74-3) bricht auf manchen Rechnern mit „DirectInput::CreateDevice: Device not registered“ ab;
    # der GDI-Treiber windib braucht kein DirectX (Windows-Abschlussprüfung, i5-10500T/UHD 630)
    os.environ.setdefault("SDL_VIDEODRIVER", "windib")
    original = steuern.fenster_von
    mit: list[Mitschnitt] = []

    def mit_aufnahme(pid):
        hwnd = original(pid)
        if hwnd is not None and not mit:
            time.sleep(0.5)
            x, y, w, h = client_rect(hwnd)
            mit.append(Mitschnitt(a, x, y, 640, 400, eichen=True))
            (a.ausgabe / f"{a.name}-fenster.json").write_text(json.dumps({"client": [x, y, w, h], "epoch": time.time()}))
        return hwnd

    steuern.fenster_von = mit_aufnahme
    steuern.Lauf = EpochLauf
    sys.argv = ["steuern.py", "--dosbox", str(a.dosbox), "--original", str(a.original), "--folge", str(folge),
                "--ausgabe", str(a.ausgabe), "--name", a.name]
    try:
        steuern.main()
    finally:
        if mit:
            warnung = mit[0].ende()
            zeile = mit[0].eichen()
            with open(a.ausgabe / f"{a.name}-protokoll.tsv", "a", encoding="utf-8", newline="\n") as protokoll:
                if warnung:
                    protokoll.write(f"# WARNUNG: {warnung}\n")
                    print(f"WARNUNG: {warnung}", flush=True)
                protokoll.write(f"# Eichung: {zeile}\n")
            print(zeile, flush=True)
        folge.unlink()


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("ziel", choices=["port", "dosbox"])
    ap.add_argument("--name", required=True)
    ap.add_argument("--folge", required=True, type=Path)
    ap.add_argument("--ausgabe", required=True, type=Path)
    ap.add_argument("--ffmpeg", required=True, type=Path)
    ap.add_argument("--loopback", required=True, type=Path, help="loopback.exe (aus loopback.cs gebaut)")
    ap.add_argument("--paket", type=Path, help="entpacktes Paket mit Traders.exe und gamedata/dos/")
    ap.add_argument("--dosbox", type=Path, help="DOSBox.exe 0.74-3")
    ap.add_argument("--original", type=Path, help="original/dos/ aus dem Referenz-Repo")
    ap.add_argument("--grab", choices=["ddagrab", "gdigrab"], default="ddagrab")
    ap.add_argument("--bereich", type=lambda t: [int(v) for v in t.split(",")],
                    help="Port: x,y,b,h des Fensterinneren (ohne Verschieben); Mitschnitt beginnt vor dem Programmstart")
    ap.add_argument("--ohne-eichung", action="store_true", help="keine Farbmarken vor dem Programmstart")
    ap.add_argument("--rate", type=int, default=120, help="höchste Aufnahmerate (Bilder/s), am besten = Monitor")
    a, rest = ap.parse_known_args()
    if rest[:1] == ["--"]:
        rest = rest[1:]
    a.folge, a.ausgabe = a.folge.resolve(), a.ausgabe.resolve()
    user32.SetProcessDPIAware()
    if a.ziel == "port":
        port(a, rest)
    else:
        dosbox(a)


if __name__ == "__main__":
    if sys.platform != "win32":
        raise SystemExit("aufnahme.py läuft nur unter Windows.")
    main()
