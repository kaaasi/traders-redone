#!/usr/bin/env python3
"""Compare the OPL write sequence of a DOSBox capture (DRO 2.0) with a trace of the port or the RefEmu, standard library only.

Trace format (ToneProbe `<name>-opl.txt` and the probe of lane dosbox-vergleich): one write per line, "seconds register value"
(register and value hex), lines starting with '#' are comments.

Alignment: DOSBox starts a DRO capture at the first key-on (Bxh bit 5) after the capture key and writes the register cache
(all non-zero registers except B0h–B8h) in front of it at 0 ms. The marker is that first key-on, in the trace the first
key-on after the trace's own start of the comparison (`--ab`). The cache block becomes a snapshot that is compared with the
trace's register state at its marker; the writes after the marker are compared as a sequence of (register, value) and, for the
matched writes, by their time relative to the marker. Timer registers 02h–04h never reach a DRO (DOSBox handles them in its
chip timers) and are dropped from the trace. DOSBox 0.74-3 also leaves out every write whose value equals the register's
current value (no DRO of the recordings has one; checked by `pruefe`), so the trace is reduced the same way (`redundant`)
before the comparison; such a write changes nothing on the chip.

    python3 -I tools/dosbox/vergleich.py folge <file.dro> <trace-opl.txt> [--ab S] [--bis S] [--dro-bis S]
"""
from __future__ import annotations

import argparse
import bisect
import difflib
import statistics
import sys
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))  # dro.py next to this file (also under python3 -I)
import dro as dro_mod  # noqa: E402

TIMER_REGISTERS = {0x02, 0x03, 0x04}


@dataclass(frozen=True)
class W:
    t: float      # seconds
    reg: int
    val: int


def is_key_on(w: W) -> bool:
    return 0xB0 <= w.reg <= 0xB8 and bool(w.val & 0x20)


def load_trace(path: str) -> list[W]:
    out = []
    with open(path, encoding="utf-8") as f:
        for line in f:
            if not line.strip() or line.startswith("#"):
                continue
            t, reg, val = line.split()[:3]
            r = int(reg, 16)
            if r in TIMER_REGISTERS:
                continue
            out.append(W(float(t), r, int(val, 16)))
    return out


def load_dro(path: str) -> tuple[dict[int, int], list[W]]:
    """Snapshot (cache block in front of the first key-on) and all writes from the first key-on, seconds since it."""
    d = dro_mod.read(path)
    writes = [W(w.ms / 1000, w.register | (w.chip << 8), w.value) for w in d.writes]
    first = next(i for i, w in enumerate(writes) if is_key_on(w))
    snapshot = {w.reg: w.val for w in writes[:first]}
    return snapshot, writes[first:]


def redundant_dropped(trace: list[W]) -> list[W]:
    """The writes that change a register (all registers 0 at the start, as DOSBox's cache after power-on)."""
    regs: dict[int, int] = {}
    out = []
    for w in trace:
        if regs.get(w.reg, 0) != w.val:
            out.append(w)
        regs[w.reg] = w.val
    return out


def redundant_in_dro(snapshot: dict[int, int], ws: list[W]) -> int:
    regs = dict(snapshot)
    n = 0
    for w in ws:
        n += regs.get(w.reg, 0) == w.val
        regs[w.reg] = w.val
    return n


def state_before(trace: list[W], index: int) -> dict[int, int]:
    regs: dict[int, int] = {}
    for w in trace[:index]:
        regs[w.reg] = w.val
    return regs


def marker(trace: list[W], after: float = 0.0) -> int:
    return next(i for i, w in enumerate(trace) if w.t >= after and is_key_on(w))


def window(ws: list[W], t0: float, until: float | None) -> list[W]:
    if until is None:
        return ws
    return ws[:bisect.bisect_right([w.t - t0 for w in ws], until)]


@dataclass
class Result:
    dro_writes: int
    trace_writes: int
    equal: int
    opcodes: list
    snapshot_diff: list
    timing: list[float]           # DRO time − trace time of matched writes, seconds (both relative to their marker)
    first_difference: tuple | None
    dro_span: float
    trace_span: float


def compare(snapshot: dict[int, int], dro_ws: list[W], trace: list[W], start: int) -> Result:
    regs = state_before(trace, start)
    snap_diff = []
    for r in sorted(set(snapshot) | {r for r, v in regs.items() if v and not 0xB0 <= r <= 0xB8}):
        a, b = snapshot.get(r, 0), regs.get(r, 0)
        if a != b:
            snap_diff.append((r, a, b))
    tr = trace[start:]
    t0d, t0t = dro_ws[0].t, tr[0].t
    a = [(w.reg, w.val) for w in dro_ws]
    b = [(w.reg, w.val) for w in tr]
    sm = difflib.SequenceMatcher(None, a, b, autojunk=False)
    timing, equal, first = [], 0, None
    ops = sm.get_opcodes()
    for tag, i1, i2, j1, j2 in ops:
        if tag == "equal":
            equal += i2 - i1
            for k in range(i2 - i1):
                timing.append((dro_ws[i1 + k].t - t0d) - (tr[j1 + k].t - t0t))
        elif first is None:
            first = (tag, i1, j1, dro_ws[i1].t - t0d if i1 < len(dro_ws) else None,
                     tr[j1].t - t0t if j1 < len(tr) else None, a[i1:i1 + 6], b[j1:j1 + 6])
    return Result(len(a), len(b), equal, ops, snap_diff, timing, first,
                  dro_ws[-1].t - t0d, tr[-1].t - t0t)


def fmt_pairs(ps) -> str:
    return " ".join(f"{r:02X}={v:02X}" for r, v in ps)


def report(res: Result, out=sys.stdout) -> None:
    out.write(f"Schreibungen ab Marker: DRO {res.dro_writes} ({res.dro_span:.3f} s), Spur {res.trace_writes} ({res.trace_span:.3f} s)\n")
    out.write(f"gleich in Folge: {res.equal} ({100 * res.equal / max(1, res.dro_writes):.2f} % der DRO, "
              f"{100 * res.equal / max(1, res.trace_writes):.2f} % der Spur)\n")
    blocks = [(t, i2 - i1, j2 - j1) for t, i1, i2, j1, j2 in res.opcodes if t != "equal"]
    out.write(f"abweichende Blöcke: {len(blocks)}\n")
    out.write("Registerstand am Marker (Abweichungen Register DRO Spur): "
              + (", ".join(f"{r:02X} {a:02X} {b:02X}" for r, a, b in res.snapshot_diff) or "keine") + "\n")
    if res.timing:
        ab = [abs(x) for x in res.timing]
        out.write(f"Zeit DRO − Spur (gleiche Schreibungen): Median {1000 * statistics.median(res.timing):+.1f} ms, "
                  f"|max| {1000 * max(ab):.1f} ms, 95 % ≤ {1000 * sorted(ab)[int(0.95 * (len(ab) - 1))]:.1f} ms, "
                  f"am Ende {1000 * res.timing[-1]:+.1f} ms\n")
    if res.first_difference:
        tag, i, j, td, tt, a, b = res.first_difference
        out.write(f"erste Abweichung ({tag}) bei DRO #{i} ({td if td is None else f'{td:.3f} s'}) / Spur #{j} "
                  f"({tt if tt is None else f'{tt:.3f} s'}): DRO {fmt_pairs(a)} | Spur {fmt_pairs(b)}\n")


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description="OPL-Schreibfolge DOSBox (DRO) gegen Port/RefEmu (Spur)")
    sub = ap.add_subparsers(dest="cmd", required=True)
    f = sub.add_parser("folge", help="Schreibung für Schreibung ab dem ersten Key-on")
    f.add_argument("dro")
    f.add_argument("spur")
    f.add_argument("--ab", type=float, default=0.0, help="Marker der Spur: erstes Key-on ab dieser Zeit (s)")
    f.add_argument("--bis", type=float, help="nur bis zu dieser Zeit nach dem Marker (s), beide Seiten")
    f.add_argument("--dro-ab", type=float, default=0.0, help="Marker der DRO: erstes Key-on ab dieser Zeit (s)")
    a = ap.parse_args(argv)
    snapshot, dws = load_dro(a.dro)
    if a.dro_ab:
        k = marker(dws, a.dro_ab)
        snapshot = {**snapshot, **state_before(dws, k)}
        dws = dws[k:]
    trace = redundant_dropped(load_trace(a.spur))
    start = marker(trace, a.ab)
    dws = window(dws, dws[0].t, a.bis)
    tr = trace[:start] + window(trace[start:], trace[start].t, a.bis)
    report(compare(snapshot, dws, tr, start))
    return 0


if __name__ == "__main__":
    sys.exit(main())
