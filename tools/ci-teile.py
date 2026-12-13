#!/usr/bin/env python3
"""Test-list helper for the split CI run (.github/workflows/build.yml, tools/pruefen.sh --teil).

  ci-teile.py liste <trx-dir>                    print one line per test result of all TRX files in <trx-dir>
                                                 ("<class>\\t<test name>", sorted, duplicates kept)
  ci-teile.py pruefen <erwartet> <teil>...       check that the lists of the parts together are exactly the expected list:
                                                 every test exactly once, none missing, none extra. Exit code 0 = ok.

Expected list = the TRX of the mandatory run without data (it enumerates every test row, also the ones that need original
data and fail there). A part list that starts with the line "#ohne-daten" comes from a run without original data and carries
no tests; if all parts are like that the check is skipped (like the old single job: "original data not checked"), a mix is an error.
"""
import glob
import sys
import xml.etree.ElementTree as ET
from collections import Counter

NO_DATA = "#ohne-daten"


def liste(trx_dir):
    """Sorted "<class>\\t<test name>" lines of every UnitTestResult in <trx-dir>/*.trx."""
    files = sorted(glob.glob(trx_dir + "/*.trx"))
    if not files:
        sys.exit(f"keine TRX-Ergebnisse in {trx_dir}")
    rows = []
    for fn in files:
        root = ET.parse(fn).getroot()
        defs = {}
        for e in root.iter():
            if e.tag.endswith("UnitTest") and e.get("id"):
                for m in e:
                    if m.tag.endswith("TestMethod"):
                        defs[e.get("id")] = m.get("className", "")
        for e in root.iter():
            if e.tag.endswith("UnitTestResult"):
                rows.append(f"{defs.get(e.get('testId'), '?')}\t{e.get('testName')}")
    return sorted(rows)


def read(path):
    with open(path, encoding="utf-8") as f:
        return [line.rstrip("\n") for line in f if line.strip()]


def pruefen(expected_path, part_paths):
    parts = [read(p) for p in part_paths]
    no_data = [bool(p) and p[0] == NO_DATA for p in parts]
    if all(no_data):
        print(f"Originaldaten nicht geprüft: {len(parts)} Teile ohne Daten, Zählprüfung entfällt")
        return 0
    if any(no_data):
        print("FEHLER: ein Teil lief ohne Originaldaten, andere mit")
        return 1
    expected = Counter(read(expected_path))
    seen = Counter()
    for p in parts:
        seen.update(p)
    sizes = " + ".join(str(len(p)) for p in parts)
    print(f"Tests je Teil: {sizes} = {sum(len(p) for p in parts)}; erwartet {sum(expected.values())}")
    missing = expected - seen
    extra = seen - expected
    for k, n in sorted(missing.items())[:30]:
        print(f"FEHLT ({n}x): {k.replace(chr(9), ' ')}")
    for k, n in sorted(extra.items())[:30]:
        print(f"ZUVIEL oder doppelt ({n}x): {k.replace(chr(9), ' ')}")
    if missing or extra:
        print(f"FEHLER: {sum(missing.values())} fehlende, {sum(extra.values())} überzählige oder doppelte Tests")
        return 1
    print("ok: jeder Test genau einmal")
    return 0


def main(argv):
    if len(argv) == 3 and argv[1] == "liste":
        print("\n".join(liste(argv[2])))
        return 0
    if len(argv) >= 4 and argv[1] == "pruefen":
        return pruefen(argv[2], argv[3:])
    print(__doc__)
    return 64


if __name__ == "__main__":
    sys.exit(main(sys.argv))
