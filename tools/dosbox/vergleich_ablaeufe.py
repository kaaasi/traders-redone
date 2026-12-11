#!/usr/bin/env python3
"""Frame-change distances per sequence: RefEmu (original) against the port in the same partie, standard library only.

Input: two frame-change lists in the format of `tools/dosbox/bildwechsel.py` with two extra columns, `abschnitt` (the week-loop
call running at the change, `w<week>c<call>`, a trailing `k` once the robot combat 0EDE:0009 has started; `ende` from 20B3:008E
on) and `bild_hash` (hash of the shown picture as 6-bit RGB). The probe of lane dosbox-vergleich writes them (PR #425 comment,
extended in lane fix/ladepausen, PR text).

Pairing: per section (call; end check and end screens together) the picture hashes of both lists are aligned with difflib.
Equal pictures are pairs; in a replaced block of the same length on both sides the changes are paired by position (same count,
pictures not equal: e.g. a line drawn across the retrace in the original). Changes only one side has (the original builds a
picture over several frames, shows an intermediate palette step, or the port draws something the original does not) are not
paired; the distance is then measured between the paired changes around them.

For each two consecutive pairs: dA, dB = frames between them in A (RefEmu) and B (port), delta = dA − dB. A movement is a run of
at least `--min` consecutive pairs with dA ≤ `--takt` and dB ≤ `--takt` (frames). Within a movement the drift is the running sum
of delta from the movement's first change on (the distance into the movement is a pause before it, not part of it). Drift ≤ 1
means: the original shows every picture of the movement at most one frame later than the port ("same speed"); a drift that grows
beyond 1 means the original's computing time makes the movement itself slower. Every other non-zero delta is a pause (scene
change, loading, picture build) and is reported per section with its largest value.

    python3 -I tools/dosbox/vergleich.py ablaeufe <refemu-bildwechsel.csv> <port-bildwechsel.csv> [--takt 8] [--min 4] [--details N]
"""
from __future__ import annotations

import csv
import difflib
from dataclasses import dataclass, field

CALLS = {
    "3": "Wochenbilanz", "4": "Katastrophen", "8": "Anbau (Feld)", "9": "Wochenereignisse",
    "11": "Stationen, Rakete, Piraten", "16": "Ernte", "18": "Roboterphase (Kauf, Feld)", "18k": "Roboterkampf",
    "23": "Handel", "24": "Zusatzphase", "26": "Fat Mike", "29": "Einkauf", "30": "Wettbewerb",
    "ende": "Endprüfung, Endbilder, Rang",
}


@dataclass(frozen=True)
class Change:
    frame: int
    label: str
    hash: str
    rows: int


def load(path: str) -> list[Change]:
    with open(path, encoding="utf-8", newline="") as f:
        return [Change(int(r["bild"]), r["abschnitt"], r["bild_hash"], int(r["geaenderte_zeilen"])) for r in csv.DictReader(f)]


def section(label: str) -> str:
    """Pairing section: one call of one week; end check (call 19) and end screens together."""
    base = label.rstrip("k")
    return "ende" if base == "ende" or base.endswith("c19") else base


def sequence(label: str) -> str:
    """Reporting sequence: the call without week, robot combat separate (taken from the RefEmu label)."""
    s = section(label)
    s = s.split("c", 1)[1] if s.startswith("w") and "c" in s else s
    return s + "k" if s == "18" and label.endswith("k") else s


@dataclass
class Row:
    name: str
    a: int = 0
    b: int = 0
    paired: int = 0
    same_picture: int = 0
    intervals: int = 0
    equal: int = 0
    moves: int = 0
    move_intervals: int = 0
    move_equal: int = 0
    max_drift: int = 0
    slower: list = field(default_factory=list)   # (drift, length, frame A, frame B, rows)
    pauses: int = 0
    max_pause: int = 0
    min_delta: int = 0


def pairs_of(a: list[Change], b: list[Change]) -> list[tuple[int, int, bool]]:
    sm = difflib.SequenceMatcher(None, [c.hash for c in a], [c.hash for c in b], autojunk=False)
    out = []
    for op, i1, i2, j1, j2 in sm.get_opcodes():
        if op == "equal":
            out += [(i1 + k, j1 + k, True) for k in range(i2 - i1)]
        elif op == "replace" and i2 - i1 == j2 - j1:
            out += [(i1 + k, j1 + k, False) for k in range(i2 - i1)]
    return out


def analyse(xa: list[Change], xb: list[Change], takt: int, minimum: int, details: int = 0, out=print) -> dict[str, Row]:
    rows: dict[str, Row] = {}

    def row(name: str) -> Row:
        return rows.setdefault(name, Row(name))

    order = []
    for c in xa:
        s = section(c.label)
        if s not in order:
            order.append(s)
    for s in order:
        a = [c for c in xa if section(c.label) == s]
        b = [c for c in xb if section(c.label) == s]
        for c in a:
            row(sequence(c.label)).a += 1
        if not b:
            continue
        # B changes are counted under the sequence of the A change they are paired with (B has no combat label)
        ps = pairs_of(a, b)
        names = [sequence(a[i].label) for i, _, _ in ps]
        for (i, j, same), n in zip(ps, names):
            r = row(n)
            r.paired += 1
            r.same_picture += same
        row(sequence(a[0].label)).b += len(b) - len(ps)  # unpaired port changes
        for n in names:
            row(n).b += 1
        steps = []  # (name, dA, dB, frame A, frame B)
        for (i1, j1, _), (i2, j2, _), n in zip(ps, ps[1:], names[1:]):
            steps.append((n, a[i2].frame - a[i1].frame, b[j2].frame - b[j1].frame, a[i2].frame, b[j2].frame, b[j2].rows))
        # movements: runs of >= minimum consecutive steps with dB <= takt; the first step leads into the run
        in_move = [False] * len(steps)
        k = 0
        while k < len(steps):
            e = k
            while e < len(steps) and max(steps[e][1], steps[e][2]) <= takt and steps[e][0] == steps[k][0]:
                e += 1
            if e - k >= minimum:
                for m in range(k + 1, e):
                    in_move[m] = True
                r = row(steps[k][0])
                r.moves += 1
                drift, worst = 0, 0
                for m in range(k + 1, e):
                    drift += steps[m][1] - steps[m][2]
                    worst = max(worst, drift)
                    r.move_intervals += 1
                    r.move_equal += steps[m][1] == steps[m][2]
                r.max_drift = max(r.max_drift, worst)
                if worst > 1:
                    r.slower.append((worst, e - k, steps[k][3], steps[k][4], steps[k][5]))
                k = e
            else:
                k += 1
        for m, (n, da, db, fa, fb, _) in enumerate(steps):
            r = row(n)
            r.intervals += 1
            r.equal += da == db
            r.min_delta = min(r.min_delta, da - db)
            if not in_move[m] and da != db:
                r.pauses += 1
                r.max_pause = max(r.max_pause, da - db)
        shown = 0
        for m, (n, da, db, fa, fb, _) in enumerate(steps):
            if da != db and shown < details:
                shown += 1
                out(f"  {CALLS.get(n, n):28} A Bild {fa:7} B Bild {fb:7}: dA {da:4} dB {db:4} "
                    f"{'Bewegung' if in_move[m] else 'Pause'}")
    return rows


def report(rows: dict[str, Row], out=print) -> None:
    out("| Ablauf | Bildwechsel RefEmu / Port | gepaart (gleiches Bild) | Abstände gleich | Bewegungen (Abstände, gleich) "
        "| größte Drift in einer Bewegung | Bewegungen mit Drift > 1 | Pausen ≠ (größte) |")
    out("|---|---|---|---|---|---|---|---|")
    for key in sorted(rows, key=lambda k: list(CALLS).index(k) if k in CALLS else 99):
        r = rows[key]
        if not r.paired:  # only in one run (loading picture, code request, menu: the probe's port starts in the menu)
            continue
        slow = ", ".join(f"{d} ({n})" for d, n, *_ in sorted(r.slower, reverse=True)[:3])
        out(f"| {CALLS.get(key, key)} | {r.a} / {r.b} | {r.paired} ({r.same_picture}) | {r.equal} von {r.intervals} "
            f"| {r.moves} ({r.move_intervals}, {r.move_equal}) | {r.max_drift} | {len(r.slower)}{': ' + slow if slow else ''} "
            f"| {r.pauses} ({r.max_pause:+d}) |")


def merge(into: dict[str, Row], rows: dict[str, Row]) -> None:
    for k, r in rows.items():
        t = into.setdefault(k, Row(k))
        for f in ("a", "b", "paired", "same_picture", "intervals", "equal", "moves", "move_intervals", "move_equal", "pauses"):
            setattr(t, f, getattr(t, f) + getattr(r, f))
        t.max_drift = max(t.max_drift, r.max_drift)
        t.max_pause = max(t.max_pause, r.max_pause)
        t.min_delta = min(t.min_delta, r.min_delta)
        t.slower += r.slower


def cmd(a) -> int:
    total: dict[str, Row] = {}
    files = a.dateien
    if len(files) % 2:
        raise SystemExit("Paare <refemu.csv> <port.csv> erwartet")
    for fa, fb in zip(files[::2], files[1::2]):
        if a.details:
            print(f"{fa} – {fb}")
        merge(total, analyse(load(fa), load(fb), a.takt, a.min, a.details))
    report(total)
    if a.folgen:
        for r in total.values():
            for d, n, fa_, fb_, rows_ in sorted(r.slower, reverse=True)[:a.folgen]:
                print(f"  {CALLS.get(r.name, r.name)}: Drift {d} in {n} Abständen ab RefEmu-Bild {fa_} / Port-Bild {fb_} "
                      f"({rows_} Zeilen)")
    return 0


def add_parser(sub) -> None:
    p = sub.add_parser("ablaeufe", help="Abstände der Bildwechsel je Ablauf: RefEmu gegen Port (dieselbe Partie)")
    p.add_argument("dateien", nargs="+", help="Paare <refemu-bildwechsel.csv> <port-bildwechsel.csv>")
    p.add_argument("--takt", type=int, default=8, help="Bewegung: Abstand in beiden Läufen höchstens so viele Bilder")
    p.add_argument("--min", type=int, default=4, help="Bewegung: mindestens so viele Wechsel in Folge")
    p.add_argument("--details", type=int, default=0, help="je Abschnitt so viele abweichende Abstände zeigen")
    p.add_argument("--folgen", type=int, default=0, help="je Ablauf so viele Bewegungen mit Drift > 1 zeigen")
