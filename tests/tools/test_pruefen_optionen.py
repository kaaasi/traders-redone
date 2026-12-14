"""Option errors of tools/pruefen.sh end at once with exit 64 (review B-5, PR #435), before any step runs."""
import os
import subprocess
import unittest

SCRIPT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "tools", "pruefen.sh")


def run(*args):
    return subprocess.run(["bash", SCRIPT, *args], capture_output=True, text=True, timeout=60)


class PruefenOptionenTests(unittest.TestCase):
    def test_part_without_value_is_an_error(self):
        for args in (["--teil"], ["--teil", ""]):
            r = run(*args)
            self.assertEqual(r.returncode, 64, args)
            self.assertIn("--teil", r.stdout)
            self.assertNotIn("==", r.stdout)  # no step started

    def test_unknown_part_and_combination_are_errors(self):
        self.assertEqual(run("--teil", "x").returncode, 64)
        self.assertEqual(run("--teil", "1", "--schnell").returncode, 64)


if __name__ == "__main__":
    unittest.main()
