"""Tests for tools/dosbox/ton_pruefen.py (window bounds in the JSON, #451 F3), aufnahme.py (port output file, #465; end of the sound,
#526), the README's test run and the build of loopback.cs (#526)."""
import contextlib
import importlib.util
import io
import json
import os
import struct
import subprocess
import sys
import tempfile
import types
import unittest
import wave
from pathlib import Path
from unittest import mock

HERE = os.path.dirname(os.path.abspath(__file__))
DOSBOX = os.path.join(HERE, "..", "..", "tools", "dosbox")


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


ton = load("ton_pruefen", os.path.join(DOSBOX, "ton_pruefen.py"))


def load_aufnahme():
    """aufnahme.py imports steuern.py, which needs user32 (Windows only): replace it by a stub."""
    stub = types.ModuleType("steuern")
    stub.user32 = mock.MagicMock()
    stub.Lauf = object
    with mock.patch.dict(sys.modules, {"steuern": stub}):
        return load("aufnahme", os.path.join(DOSBOX, "aufnahme.py"))


class TonPruefenJson(unittest.TestCase):
    def test_json_holds_window_bounds_and_start(self):
        with tempfile.TemporaryDirectory() as d:
            wav = Path(d) / "x.wav"
            rate = 8000
            with wave.open(str(wav), "wb") as w:
                w.setnchannels(1)
                w.setsampwidth(2)
                w.setframerate(rate)
                # 0.5 s silence, then 0.5 s square tone (one onset at 0.5 s)
                frames = [0] * (rate // 2) + [12000 if (i // 20) % 2 else -12000 for i in range(rate // 2)]
                w.writeframes(struct.pack(f"<{len(frames)}h", *frames))
            out = Path(d) / "e.json"
            with contextlib.redirect_stdout(io.StringIO()):
                rc = ton.main([str(wav), "--start", "100.0", "--fenster", "a=100.0,101.0", "b=100.25,100.75",
                               "--json", str(out)])
            self.assertEqual(rc, 0)
            data = json.loads(out.read_text(encoding="utf-8"))
            self.assertEqual(data["a"]["fenster_epoche"], [100.0, 101.0])
            self.assertEqual(data["b"]["fenster_epoche"], [100.25, 100.75])
            self.assertEqual(data["a"]["start_epoche"], 100.0)
            self.assertEqual(data["a"]["einsaetze"], [0.5])
            self.assertEqual(data["b"]["einsaetze"], [0.25])


class AufnahmePortAusgabe(unittest.TestCase):
    def test_port_output_file_receives_child_output(self):
        aufnahme = load_aufnahme()
        with tempfile.TemporaryDirectory() as d:
            ausgabe = Path(d) / "neu"
            f = aufnahme.port_ausgabe(ausgabe, "lauf")
            try:
                p = subprocess.Popen([sys.executable, "-c", "import sys; print('Ton: x'); print('err', file=sys.stderr)"],
                                     stdout=f, stderr=subprocess.STDOUT)
                p.wait(30)
            finally:
                f.close()
            text = (ausgabe / "lauf-port.txt").read_text(encoding="utf-8")
            self.assertIn("Ton: x", text)
            self.assertIn("err", text)

    def test_port_start_redirects_stdout(self):
        source = Path(DOSBOX, "aufnahme.py").read_text(encoding="utf-8")
        self.assertIn("stdout=port_log, stderr=subprocess.STDOUT", source)


class AufnahmeTonEnde(unittest.TestCase):
    """#526 F4, and B2 of the review of PR #530."""

    def test_only_the_stop_file_ends_the_sound_without_a_warning(self):
        aufnahme = load_aufnahme()
        with tempfile.TemporaryDirectory() as d:
            wav = Path(d) / "x.wav"
            for ended_by, rc, expected in (("stop", 0, None), ("timeout", 0, "Höchstdauer"), ("error", 1, "ended_by error"),
                                           ("stop", 1, "Exitcode 1"), (None, 0, "unbekannt")):
                json_file = Path(f"{wav}.json")
                json_file.unlink(missing_ok=True)
                if ended_by:
                    json_file.write_text(json.dumps({"ended_by": ended_by}), encoding="utf-8")
                warning = aufnahme.ton_warnung(rc, wav)
                if expected is None:
                    self.assertIsNone(warning)
                else:
                    self.assertIn(expected, warning)

    def test_end_of_the_recording_reports_a_timeout(self):
        aufnahme = load_aufnahme()
        with tempfile.TemporaryDirectory() as d:
            m = object.__new__(aufnahme.Mitschnitt)
            m.bild, m.log, m.ton = mock.MagicMock(), mock.MagicMock(), mock.MagicMock()
            m.ton.wait.return_value = 0
            m.stop, m.wav = Path(d) / "x.stop", Path(d) / "x.wav"
            Path(f"{m.wav}.json").write_text('{"ended_by": "timeout"}', encoding="utf-8")
            self.assertIn("Höchstdauer", m.ende())

    @staticmethod
    def protocol(target, warning):
        """Protocol of aufnahme.port or aufnahme.dosbox with recording, window and program replaced; the recording ends with `warning`."""
        aufnahme = load_aufnahme()
        steuern, recording = mock.MagicMock(), mock.MagicMock()
        aufnahme.steuern = steuern
        recording.ende.return_value, recording.eichen.return_value = warning, "calibrated"
        steuern.folge_lesen.return_value, steuern.sha256.return_value, steuern.fenstertitel.return_value = [], "0", "Traders"
        with tempfile.TemporaryDirectory() as d:
            sequence = Path(d) / "f.txt"
            sequence.write_text("", encoding="utf-8")
            a = types.SimpleNamespace(folge=sequence, ausgabe=Path(d), name="x", paket=Path(d), bereich=None, grab="ddagrab", rate=120,
                                      dosbox="d", original="o")
            file = Path(d) / "x-protokoll.tsv"

            def dosbox_run():
                file.write_text("run\n", encoding="utf-8")
                steuern.fenster_von(1)  # opens the window: the recording starts

            def run_log(hwnd, t0, protocol):
                run = mock.MagicMock(gehalten=set())
                run.log.side_effect = lambda event, detail="": protocol.write(f"{event}\t{detail}\n")
                return run

            steuern.main.side_effect = dosbox_run
            with (mock.patch.object(aufnahme, "Mitschnitt", return_value=recording), mock.patch.object(aufnahme, "EpochLauf", run_log),
                  mock.patch.object(aufnahme, "client_rect", return_value=(0, 0, 640, 400)), mock.patch.object(aufnahme, "fenster", return_value=1),
                  mock.patch.object(aufnahme.subprocess, "Popen"), mock.patch.object(aufnahme.time, "sleep"),
                  mock.patch.dict(os.environ), mock.patch.object(sys, "argv", ["aufnahme.py"]), contextlib.redirect_stdout(io.StringIO())):
                if target == "port":
                    aufnahme.port(a, [])
                else:
                    aufnahme.dosbox(a)
            recording.ende.assert_called_once_with()
            return file.read_text(encoding="utf-8")

    def test_both_callers_write_the_warning_into_the_protocol(self):
        for target, line in (("port", "WARNUNG\tsound cut\n"), ("dosbox", "# WARNUNG: sound cut\n")):
            with self.subTest(target=target):
                self.assertIn(line, self.protocol(target, "sound cut"))
                self.assertNotIn("WARNUNG", self.protocol(target, None))


class Probelauf(unittest.TestCase):
    def test_commands_use_single_backslashes(self):
        readme = Path(DOSBOX, "README.md").read_text(encoding="utf-8")
        table = readme.split("## Probelauf", 1)[1].split("\n## ", 1)[0]
        self.assertIn("\\bin\\loopback.exe", table)
        self.assertNotIn("\\\\", table)

    def test_build_of_loopback_leaves_no_untracked_lock_file(self):
        source = Path(DOSBOX, "loopback.cs").read_text(encoding="utf-8")
        self.assertIn("#:property RestorePackagesWithLockFile=false\n", source)


if __name__ == "__main__":
    unittest.main()
