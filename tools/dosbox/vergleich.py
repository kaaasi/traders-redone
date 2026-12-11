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
current value (none of the five DRO of the recordings has one, `redundant_in_dro`), so a trace compared with a DRO is reduced
the same way (`redundant_dropped`); such a write changes nothing on the chip. A trace compared with another trace (e.g. RefEmu
against the port in the same partie) keeps all writes.

    python3 -I tools/dosbox/vergleich.py folge <file.dro|ref-opl.txt> <trace-opl.txt> [--ab S] [--dro-ab S] [--bis S] [--details N]
    python3 -I tools/dosbox/vergleich.py anschlaege <file.dro|opl.txt> … [--bibliothek <opl.txt> …]
    python3 -I tools/dosbox/vergleich.py bildtakt <a-bildwechsel.csv> <b-bildwechsel.csv> [--bis S] [--details N]
    python3 -I tools/dosbox/vergleich.py ablaeufe <refemu-bildwechsel.csv> <port-bildwechsel.csv> … [--takt 8] [--min 4]

`anschlaege` counts the key-ons (Bxh bit 5 rising, rhythm BDh bits 4–0 rising with bit 5) per channel and the instrument of
each melodic key-on (C0h and both operators' 20h/40h (TL only)/60h/80h/E0h at the key-on); with --bibliothek it reports the
key-ons whose (channel, instrument) occurs in none of the library traces. `bildtakt` aligns two frame-change lists
(`tools/dosbox/bildwechsel.py` format: frame, time, distance in frames, changed rows) by the tokens (distance if ≤ 40 else
long, changed rows) and reports the equal changes, the runs of distances 4–6 (wait loops) and the differing blocks.
`ablaeufe` compares the distances per sequence of the same partie in RefEmu and port (`vergleich_ablaeufe.py`).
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
import vergleich_ablaeufe  # noqa: E402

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


def details(res: Result, dws: list[W], tr: list[W], limit: int, out=sys.stdout) -> None:
    t0d, t0t = dws[0].t, tr[0].t
    n = 0
    for tag, i1, i2, j1, j2 in res.opcodes:
        if tag == "equal":
            continue
        n += 1
        if n > limit:
            out.write(f"… weitere {sum(1 for o in res.opcodes if o[0] != 'equal') - limit} Blöcke\n")
            break
        td = f"{dws[i1].t - t0d:.3f}" if i1 < len(dws) else "-"
        tt = f"{tr[j1].t - t0t:.3f}" if j1 < len(tr) else "-"
        out.write(f"  {tag:7} DRO #{i1}–{i2} ({td} s): {fmt_pairs((w.reg, w.val) for w in dws[i1:min(i2, i1 + 12)])}\n"
                  f"          Spur #{j1}–{j2} ({tt} s): {fmt_pairs((w.reg, w.val) for w in tr[j1:min(j2, j1 + 12)])}\n")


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


OPERATORS = [(0, 3), (1, 4), (2, 5), (8, 11), (9, 12), (10, 13), (16, 19), (17, 20), (18, 21)]
RHYTHM = ((0x10, "BD"), (0x08, "SD"), (0x04, "TT"), (0x02, "CY"), (0x01, "HH"))


def key_ons(ws: list[W]) -> list[tuple[float, str, tuple]]:
    """(time, channel, instrument) of each rising key-on; rhythm instruments get an empty instrument tuple."""
    regs: dict[int, int] = {}
    out = []
    for w in ws:
        r = w.reg
        before = regs.get(r, 0)
        regs[r] = w.val
        if 0xB0 <= r <= 0xB8 and w.val & 0x20 and not before & 0x20:
            ch = r - 0xB0
            a, b = OPERATORS[ch]
            inst = (regs.get(0xC0 + ch, 0),) + tuple(
                regs.get(base + op, 0) & (0x3F if base == 0x40 else 0xFF) for op in (a, b) for base in (0x20, 0x40, 0x60, 0x80, 0xE0))
            out.append((w.t, str(ch), inst))
        elif r == 0xBD and w.val & 0x20:
            for bit, name in RHYTHM:
                if w.val & bit and not (before & 0x20 and before & bit):
                    out.append((w.t, name, ()))
    return out


def load_any(path: str) -> list[W]:
    if path.endswith(".dro"):
        snapshot, ws = load_dro(path)
        return [W(-1.0, r, v) for r, v in snapshot.items()] + ws
    return load_trace(path)


def cmd_anschlaege(a) -> int:
    library = set()
    for path in a.bibliothek or []:
        library |= {(ch, inst) for _, ch, inst in key_ons(load_any(path))}
    for path in a.dateien:
        ko = key_ons(load_any(path))
        per = {}
        for _, ch, _ in ko:
            per[ch] = per.get(ch, 0) + 1
        line = f"{Path(path).name}: {len(ko)} Anschläge, je Kanal " + " ".join(f"{k}:{v}" for k, v in sorted(per.items()))
        line += f", {len({(ch, i) for _, ch, i in ko})} Instrumente"
        if library:
            unknown = [(t, ch) for t, ch, inst in ko if (ch, inst) not in library]
            line += f", unbekannt {len(unknown)}" + (f" (erste bei {unknown[0][0]:.3f} s)" if unknown else "")
        print(line)
    return 0


def load_changes(path: str) -> list[tuple[int, float, int, int]]:
    import csv
    with open(path, encoding="utf-8", newline="") as f:
        return [(int(r["bild"]), float(r["zeit_s"]), int(r["abstand_bilder"]), int(r["geaenderte_zeilen"]))
                for r in csv.DictReader(f)]


def wait_runs(changes, allowed=(4, 5, 6), minimum=8):
    runs, cur = [], []
    for c in changes + [(0, 0.0, 0, 0)]:
        if c[2] in allowed:
            cur.append(c)
        else:
            if len(cur) >= minimum:
                runs.append(cur)
            cur = []
    return runs


def cmd_bildtakt(a) -> int:
    xa, xb = load_changes(a.a), load_changes(a.b)
    if a.bis is not None:
        xa = [c for c in xa if c[1] <= a.bis]
        xb = [c for c in xb if c[1] <= a.bis]

    def tok(c):
        return (c[2] if c[2] <= 40 else "L", c[3])

    sm = difflib.SequenceMatcher(None, [tok(c) for c in xa], [tok(c) for c in xb], autojunk=False)
    ops = sm.get_opcodes()
    equal = sum(i2 - i1 for t, i1, i2, _, _ in ops if t == "equal")
    print(f"Wechsel: A {len(xa)}, B {len(xb)}; gleich (Abstand und Zeilen) {equal}; abweichende Blöcke "
          f"{sum(1 for o in ops if o[0] != 'equal')}")
    for name, xs in (("A", xa), ("B", xb)):
        runs = wait_runs(xs)
        hist: dict[int, int] = {}
        for r in runs:
            for c in r:
                hist[c[2]] = hist.get(c[2], 0) + 1
        total = sum(hist.values())
        mean = sum(k * v for k, v in hist.items()) / total if total else 0
        print(f"{name}: Wartefolgen mit Abstand 4–6 (≥ 8 Wechsel): {len(runs)}, Wechsel {total}, Abstände "
              + " ".join(f"{k}:{v}" for k, v in sorted(hist.items())) + f", Mittel {mean:.3f}")
        for r in runs[:a.folgen]:
            print(f"   {r[0][1]:8.2f} s  n={len(r):3d} Zeilen {r[0][3]:3d}: {''.join(str(c[2]) for c in r)[:60]}")
    n = 0
    for t, i1, i2, j1, j2 in ops:
        if t == "equal":
            continue
        n += 1
        if n > a.details:
            break
        print(f"  {t:7} A {[(round(c[1], 2), c[2], c[3]) for c in xa[i1:i2]][:6]}\n"
              f"          B {[(round(c[1], 2), c[2], c[3]) for c in xb[j1:j2]][:6]}")
    return 0


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description="OPL-Schreibfolge DOSBox (DRO) gegen Port/RefEmu (Spur)")
    sub = ap.add_subparsers(dest="cmd", required=True)
    f = sub.add_parser("folge", help="Schreibung für Schreibung ab dem ersten Key-on")
    f.add_argument("dro")
    f.add_argument("spur")
    f.add_argument("--ab", type=float, default=0.0, help="Marker der Spur: erstes Key-on ab dieser Zeit (s)")
    f.add_argument("--bis", type=float, help="nur bis zu dieser Zeit nach dem Marker (s), beide Seiten")
    f.add_argument("--dro-ab", type=float, default=0.0, help="Marker der DRO: erstes Key-on ab dieser Zeit (s)")
    f.add_argument("--details", type=int, default=0, help="so viele abweichende Blöcke ausgeben")
    k = sub.add_parser("anschlaege", help="Anschläge je Kanal und Instrumente, gegen eine Bibliothek")
    k.add_argument("dateien", nargs="+")
    k.add_argument("--bibliothek", nargs="*")
    b = sub.add_parser("bildtakt", help="Bildwechsel zweier Läufe ausrichten (Abstände, Wartefolgen)")
    b.add_argument("a")
    b.add_argument("b")
    b.add_argument("--bis", type=float)
    b.add_argument("--details", type=int, default=0)
    b.add_argument("--folgen", type=int, default=0, help="so viele Wartefolgen je Lauf zeigen")
    vergleich_ablaeufe.add_parser(sub)
    a = ap.parse_args(argv)
    if a.cmd == "ablaeufe":
        return vergleich_ablaeufe.cmd(a)
    if a.cmd == "anschlaege":
        return cmd_anschlaege(a)
    if a.cmd == "bildtakt":
        return cmd_bildtakt(a)
    if a.dro.endswith(".dro"):
        snapshot, dws = load_dro(a.dro)
    else:  # a second trace as reference (e.g. RefEmu against the port: same partie with the same clock value)
        ref = load_trace(a.dro)  # trace against trace: all writes, nothing dropped
        k = marker(ref)
        snapshot, dws = {r: v for r, v in state_before(ref, k).items() if v and not 0xB0 <= r <= 0xB8}, ref[k:]
    if a.dro_ab:
        k = marker(dws, a.dro_ab)
        snapshot = {**snapshot, **state_before(dws, k)}
        dws = dws[k:]
    trace = load_trace(a.spur)
    if a.dro.endswith(".dro"):
        trace = redundant_dropped(trace)
    start = marker(trace, a.ab)
    dws = window(dws, dws[0].t, a.bis)
    tr = trace[:start] + window(trace[start:], trace[start].t, a.bis)
    res = compare(snapshot, dws, tr, start)
    report(res)
    if a.details:
        details(res, dws, tr[start:], a.details)
    return 0


if __name__ == "__main__":
    sys.exit(main())
