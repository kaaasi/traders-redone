"""Tests for tools/dosbox/ton_pruefen.py (window bounds in the JSON, #451 F3) and aufnahme.py (port output file, #465)."""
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


if __name__ == "__main__":
    unittest.main()
