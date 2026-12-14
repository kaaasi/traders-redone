"""Tests for tools/ci-teile.py (exactly-once check of the split CI run)."""
import contextlib
import importlib.util
import io
import os
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("ci_teile", os.path.join(HERE, "..", "..", "tools", "ci-teile.py"))
ci = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ci)

TRX = """<?xml version="1.0" encoding="UTF-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult testId="1" testName="A" outcome="Passed" />
    <UnitTestResult testId="2" testName="B(x: 1)" outcome="Passed" />
    <UnitTestResult testId="2" testName="B(x: 2)" outcome="NotExecuted" />
  </Results>
  <TestDefinitions>
    <UnitTest id="1" name="A"><TestMethod className="N.C1" name="A" /></UnitTest>
    <UnitTest id="2" name="B"><TestMethod className="N.C2" name="B" /></UnitTest>
  </TestDefinitions>
</TestRun>
"""


def write(directory, name, lines):
    path = os.path.join(directory, name)
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    return path


def quiet_pruefen(expected, parts):
    """ci.pruefen with its output captured (review B-6, PR #435: the expected FEHLER lines stay out of the log of pruefen.sh)."""
    out = io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
        rc = ci.pruefen(expected, parts)
    return rc, out.getvalue()


class CiTeileTests(unittest.TestCase):
    def assertFails(self, expected, parts):
        rc, text = quiet_pruefen(expected, parts)
        self.assertEqual(rc, 1)
        self.assertIn("FEHLER", text)

    def test_liste_reads_class_and_name_of_every_result(self):
        with tempfile.TemporaryDirectory() as d:
            with open(os.path.join(d, "a.trx"), "w", encoding="utf-8") as f:
                f.write(TRX)
            self.assertEqual(ci.liste(d), ["N.C1\tA", "N.C2\tB(x: 1)", "N.C2\tB(x: 2)"])

    def test_exactly_once_passes(self):
        with tempfile.TemporaryDirectory() as d:
            exp = write(d, "e.txt", ["a", "b", "c"])
            p1 = write(d, "1.txt", ["a"])
            p2 = write(d, "2.txt", ["b", "c"])
            self.assertEqual(quiet_pruefen(exp, [p1, p2])[0], 0)

    def test_missing_test_fails(self):
        with tempfile.TemporaryDirectory() as d:
            exp = write(d, "e.txt", ["a", "b", "c"])
            self.assertFails(exp, [write(d, "1.txt", ["a"]), write(d, "2.txt", ["b"])])

    def test_duplicate_test_fails(self):
        with tempfile.TemporaryDirectory() as d:
            exp = write(d, "e.txt", ["a", "b"])
            self.assertFails(exp, [write(d, "1.txt", ["a", "b"]), write(d, "2.txt", ["b"])])

    def test_extra_test_fails(self):
        with tempfile.TemporaryDirectory() as d:
            exp = write(d, "e.txt", ["a"])
            self.assertFails(exp, [write(d, "1.txt", ["a", "z"])])

    def test_all_parts_without_data_skip_the_check_but_a_mix_fails(self):
        with tempfile.TemporaryDirectory() as d:
            exp = write(d, "e.txt", ["a"])
            n1 = write(d, "1.txt", [ci.NO_DATA])
            n2 = write(d, "2.txt", [ci.NO_DATA])
            self.assertEqual(quiet_pruefen(exp, [n1, n2])[0], 0)
            self.assertFails(exp, [n1, write(d, "3.txt", ["a"])])


if __name__ == "__main__":
    unittest.main()
