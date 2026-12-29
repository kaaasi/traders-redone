#!/usr/bin/env python3
"""Coverage of T.EXE: generates the porting tables in STATUS.md from the original, findings, code markers and tests.

Sources (none of them is entered into the tables by hand):
  - gamedata/dos/T.EXE           segments and far entry points (same method as tools/segmap.py); gamedata/ is the link
                                 created by tools/claude/fetch-reference.sh, or set TRADERS_GAMEDATA
  - docs/routines/SSSS_OOOO_*.md findings; covered are the addresses SSSS:OOOO in the title line
  - src/**/*.cs                  markers "[ORIGINAL] SSSS:OOOO" at the ported code
  - tests/**/*.cs                explicit tags "[DIFFERENTIAL] SSSS:OOOO" in differential tests against the RefEmu;
                                 plain addresses in comments do not count

Every [ORIGINAL] in src/ and every [DIFFERENTIAL] in tests/ must be followed by a valid address (4+4 upper-case hex
digits); anything else is an error, so a marker in another spelling cannot be ignored silently.

Collective markers and tags count with every address of their list: the first address after the tag, then further
entries separated by "/" or ",", each a full address SSSS:OOOO or a bare offset OOOO in the segment of the entry before
(e.g. "[ORIGINAL] 192D:0698 / 06C2 / 0702" or "[DIFFERENTIAL] 11A3:007D, 11A3:0180"). The list ends at the first other
text, so addresses later in a sentence ("… then 0609:1A61") do not count. The parser checks itself on every run.
A further entry of a collective [ORIGINAL] without its own finding inherits the finding of the list head only if it is a
far entry point of the head's segment (otherwise: error "ohne Befund"); the differential test is never inherited, so such
an entry is ✅ only with its own [DIFFERENTIAL] (else 🟢 "über <head>", no error). The segment table counts only addresses
with their own finding. The inheritance checks itself on every run (counter-checks A/A'/C/C' of review R5PL-1).

FXDRIVER.EXE (spur musik R9, additive): markers "[ORIGINAL-FX] OOOO" in src/ and tags "[DIFFERENTIAL-FX] OOOO" in tests/
name byte offsets in the unpacked load image of FXDRIVER.EXE V1.06 (tools/fxdriver.py, docs/analyse/FXDRIVER.md §1);
lists with "/" or "," as above, bare offsets only. They are counted in a table of their own. An offset is valid only
with 4 upper-case hex digits inside the image; it needs its finding (the offset as `OOOO` in docs/analyse/FXDRIVER.md)
and its own [DIFFERENTIAL-FX] tag. The FX parser and the range check check themselves on every run.

Usage:
  python3 tools/abdeckung.py --write   renew the tables between <!-- abdeckung:anfang --> and <!-- abdeckung:ende -->
  python3 tools/abdeckung.py --check   exit 1 if STATUS.md is stale, a marker has no finding, a ported finding has no
                                       differential test or a marker/tag has no valid address (part of tools/pruefen.sh)

Exception lists (spur sammel R10, #268): a finding in docs/routines/ that declares a list of fields the port holds differently
(`Ignored`, `Owned`, ...) writes it as a line "Ausnahmeliste `<Name>` – Test: `<TestMethod>`" (docs/routines/_vorlage.md). A line
with "Ausnahmeliste" but without a test name that exists as a method in tests/ is only a WARNING ("WARNUNG:", exit code unchanged).
"""
import collections
import os
import pathlib
import re
import struct
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
STATUS = ROOT / "STATUS.md"
BEGIN, END = "<!-- abdeckung:anfang -->", "<!-- abdeckung:ende -->"
ADDR = re.compile(r"\b([0-9A-F]{4}):([0-9A-F]{4})\b")
TAG_ADDR = r"\s+([0-9A-F]{4}):([0-9A-F]{4})\b"
MARKER = re.compile(r"\[ORIGINAL\]" + TAG_ADDR)
DIFF_TAG = re.compile(r"\[DIFFERENTIAL\]" + TAG_ADDR)
# further entry of a collective list: separator, then SSSS:OOOO or a bare OOOO (not followed by another word character)
LIST_NEXT = re.compile(r"\s*[/,]\s*(?:([0-9A-F]{4}):)?([0-9A-F]{4})\b(?!:)")
DGROUP = 0x28DC
FX_TAG_ADDR = r"\s+([0-9A-F]{4})\b(?!:)"
FX_MARKER = re.compile(r"\[ORIGINAL-FX\]" + FX_TAG_ADDR)
FX_DIFF_TAG = re.compile(r"\[DIFFERENTIAL-FX\]" + FX_TAG_ADDR)
FX_NEXT = re.compile(r"\s*[/,]\s*([0-9A-F]{4})\b(?!:)")
# a bare number directly followed by a known quantity word ("1000 seeds", "/ 2000 runs") is a quantity, not an offset of the
# list (R12P5-3, #402; only known words since #411, so "0149 draws the box" stays an offset). An explicit SSSS: prefix is
# deliberate and stays an address.
QUANTITY_TAIL = re.compile(r"\s+(?:seeds?|runs?|cases?|bytes?|bits?|words?|frames?|images?|steps?|ticks?|rounds?|weeks?|"
                           r"games?|players?|robots?|pixels?|rows?|columns?|lines?|values?|samples?|iterations?|"
                           r"times|ms)\b")


def is_quantity(line: str, m: re.Match) -> bool:
    """True if the bare offset match `m` (no segment prefix) is a number with a known quantity word after it."""
    return QUANTITY_TAIL.match(line, m.end()) is not None
FX_FINDING = ROOT / "docs/analyse/FXDRIVER.md"


def segments(exe: pathlib.Path):
    """Code segments (paragraph -> size) and far entry points per segment, as in tools/segmap.py."""
    d = exe.read_bytes()
    hdr_para, nrel, relo = struct.unpack_from("<H", d, 8)[0], struct.unpack_from("<H", d, 6)[0], struct.unpack_from("<H", d, 0x18)[0]
    img = d[hdr_para * 16:]
    sites, refs = set(), collections.Counter()
    for i in range(nrel):
        off, seg = struct.unpack_from("<HH", d, relo + i * 4)
        lin = seg * 16 + off
        sites.add(lin)
        refs[struct.unpack_from("<H", img, lin)[0]] += 1
    code_end = DGROUP * 16
    segs = sorted(s for s in refs if s * 16 < code_end)
    size = {s: ((segs[i + 1] * 16) if i + 1 < len(segs) else code_end) - s * 16 for i, s in enumerate(segs)}
    far = collections.defaultdict(set)
    for lin in sites:
        if 3 <= lin < code_end and img[lin - 3] == 0x9A:
            far[struct.unpack_from("<H", img, lin)[0]].add(struct.unpack_from("<H", img, lin - 2)[0])
    return size, far


def findings():
    """Findings with an address: address -> file name (relative to docs/routines)."""
    result = {}
    for f in sorted((ROOT / "docs/routines").glob("*.md")):
        if f.name.startswith("_"):
            continue
        title = f.read_text(encoding="utf-8").splitlines()[0]
        for s, o in ADDR.findall(title):
            result[(int(s, 16), int(o, 16))] = f.name
    return result


EXCEPTION_LIST = re.compile(r"Ausnahmeliste", re.IGNORECASE)
EXCEPTION_TEST = re.compile(r"Test:\s*`([A-Za-z_][A-Za-z0-9_]*)`")
# A test method: a [Fact]/[Theory]/[GameDataFact]/[GameDataTheory] attribute line, further attribute or comment lines, then the
# declaration (helpers without such an attribute are no tests, #321).
# Brackets inside an attribute (`new[] { ... }`, `new string[0]`, nested up to two levels) do not end it (#342).
BRACKETED = r"(?:[^\[\]\n]|\[(?:[^\[\]\n]|\[[^\[\]\n]*\])*\])*"
ATTRIBUTE = r"\[" + BRACKETED + r"\]"
TEST_METHOD = re.compile(
    r"\[(?:Fact|Theory|GameDataFact|GameDataTheory)\b" + BRACKETED + r"\](?:\s*" + ATTRIBUTE + r"|\s*//[^\n]*)*"
    r"\s*(?:\w+\s+)*?(?:void|Task)\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(")


def test_method_names(text):
    """Names of the test methods in C# source text (see TEST_METHOD)."""
    return set(TEST_METHOD.findall(text))


def exception_list_warnings(lines_by_file=None, test_names=None):
    """Warnings for findings with an exception list but no test that exists (arguments only for the self-check)."""
    if lines_by_file is None:
        lines_by_file = {f.name: f.read_text(encoding="utf-8").splitlines()
                         for f in sorted((ROOT / "docs/routines").glob("*.md")) if not f.name.startswith("_")}
    if test_names is None:
        text = "\n".join(f.read_text(encoding="utf-8", errors="replace") for f in (ROOT / "tests").rglob("*.cs")
                         if "bin" not in f.parts and "obj" not in f.parts)
        test_names = test_method_names(text)
    warnings = []
    for name, lines in lines_by_file.items():
        for n, line in enumerate(lines, 1):
            if not EXCEPTION_LIST.search(line):
                continue
            named = EXCEPTION_TEST.findall(line)
            if not named:
                warnings.append(f"{name}:{n}: Ausnahmeliste ohne Testangabe (Test: `<Methode>`)")
            for t in named:
                if t not in test_names:
                    warnings.append(f"{name}:{n}: Ausnahmeliste nennt Test `{t}`, den es in tests/ nicht gibt")
    return warnings


def exception_list_self_check(errors):
    """Counter-checks of the exception-list warning: no test named, unknown test, known test (no warning)."""
    got = exception_list_warnings({"a.md": ["Ausnahmeliste `Ignored`", "Ausnahmeliste `Owned` - Test: `Nope`",
                                            "Ausnahmeliste `X` - Test: `Real`", "no list here"]}, {"Real"})
    if [w.split(": ", 1)[1].split(" ")[0] for w in got] != ["Ausnahmeliste", "Ausnahmeliste"] or len(got) != 2 \
            or ":1:" not in got[0] or ":2:" not in got[1]:
        errors.append(f"Selbsttest der Ausnahmelisten-Prüfung: unerwartetes Ergebnis {got}")
    # only attributed methods count as tests: a helper with the same shape does not (#321)
    source = ("public class T {\n  [Fact]\n  public void A() {}\n  [GameDataTheory]\n  [MemberData(nameof(X))]\n"
              "  // note\n  public async Task B(int i) {}\n  [Theory, MemberData(nameof(X))] public void C(int i) {}\n"
              "  private static void Helper() {}\n  public Task Other(int x) { return null; }\n"
              # brackets inside attributes (#342): the test is found, the helper behind them still is not
              "  [Theory]\n  [InlineData(new[] { \"a\" }, true)]\n  [InlineData(new string[0], false)]\n  public void D(string[] a, bool b) {}\n"
              "  [Theory]\n  [MemberData(nameof(Rows), new[] { new[] { 1 } })]\n  public void E(int i) {}\n"
              "  [InlineData(new[] { 1 })]\n  public void NotATest(int i) {}\n}\n")
    names = test_method_names(source)
    if names != {"A", "B", "C", "D", "E"}:
        errors.append(f"Selbsttest der Testnamensuche: erwartet A, B, C, D, E, erhalten {sorted(names)}")


def scan(tag: str, pattern: re.Pattern, files, errors):
    """
    Addresses after `tag` (address -> files) and, for the further entries of collective lists, their list head
    (address -> head); a `tag` without a valid address is reported in `errors`.
    """
    hits = collections.defaultdict(set)
    heads = {}
    for f in files:
        if "bin" in f.parts or "obj" in f.parts:
            continue
        rel = f.relative_to(ROOT).as_posix()
        for n, line in enumerate(f.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
            valid = list(pattern.finditer(line))
            for m in valid:
                head, *rest = collective(line, m)
                hits[head].add(rel)
                for addr in rest:
                    hits[addr].add(rel)
                    heads.setdefault(addr, head)
            if line.count(tag) > len(valid):
                errors.append(f"{tag} ohne gültige Adresse SSSS:OOOO (Großbuchstaben) in {rel}:{n}: {line.strip()}")
    return hits, heads


def collective(line: str, first: re.Match):
    """All addresses of the list that starts with the tag match `first` (first address, then LIST_NEXT entries)."""
    seg = int(first.group(1), 16)
    result = [(seg, int(first.group(2), 16))]
    pos = first.end()
    while (m := LIST_NEXT.match(line, pos)) is not None:
        if not m.group(1) and is_quantity(line, m):
            break
        if m.group(1):
            seg = int(m.group(1), 16)
        result.append((seg, int(m.group(2), 16)))
        pos = m.end()
    return result


def parser_errors():
    """Self-check of the marker parser (counter-check: taking only the first address of a list fails here)."""
    cases = [
        ("// [ORIGINAL] 192D:0698 / 06C2 / 06E2 – one option", [(0x192D, 0x0698), (0x192D, 0x06C2), (0x192D, 0x06E2)]),
        ("/// [ORIGINAL] 192D:0D10 / 0D42 (delta) – columns", [(0x192D, 0x0D10), (0x192D, 0x0D42)]),
        ("// [ORIGINAL] 11A3:007D, 135D:000E, 0100", [(0x11A3, 0x007D), (0x135D, 0x000E), (0x135D, 0x0100)]),
        ("/// [ORIGINAL] 0609:1854(x, y): emblem, then 0609:1A61", [(0x0609, 0x1854)]),
        ("// [ORIGINAL] 21FD:0687 – random(0); 186C:0002([08DA])", [(0x21FD, 0x0687)]),
        ("// [ORIGINAL] 22A3:0750 / 0d42 / 12345", [(0x22A3, 0x0750)]),
        ("// [ORIGINAL] 1777:01F8 / 02DC:x", [(0x1777, 0x01F8)]),
        ("// [ORIGINAL] 192D:0698, 1000 seeds, 2 cases", [(0x192D, 0x0698)]),
        ("// [ORIGINAL] 192D:0698 / 2000 runs", [(0x192D, 0x0698)]),
        ("// [ORIGINAL] 192D:0698 / 0149 and 06C2 / 1000 seeds", [(0x192D, 0x0698), (0x192D, 0x0149)]),
        # #411: any other word after the number keeps it in the list
        ("// [ORIGINAL] 192D:0698 / 0149 draws the box", [(0x192D, 0x0698), (0x192D, 0x0149)]),
        # #526: "calls" and "entry" are verbs or descriptions, too
        ("// [ORIGINAL] 192D:0698 / 0999 calls the driver", [(0x192D, 0x0698), (0x192D, 0x0999)]),
        ("// [ORIGINAL] 192D:0698 / 0999 entry point", [(0x192D, 0x0698), (0x192D, 0x0999)]),
        ("// [ORIGINAL] 192D:0698 / 06C2 only on the second path", [(0x192D, 0x0698), (0x192D, 0x06C2)]),
        ("// [ORIGINAL] 0E31:0003 and [ORIGINAL] 0E31:0465 / 0149", [(0x0E31, 0x0003), (0x0E31, 0x0465), (0x0E31, 0x0149)]),
    ]
    errors = []
    for line, expected in cases:
        got = [a for m in MARKER.finditer(line) for a in collective(line, m)]
        if got != expected:
            hexed = lambda xs: ", ".join(f"{a:04X}:{b:04X}" for a, b in xs)
            errors.append(f"Selbsttest Sammelmarker: {line!r} ergibt [{hexed(got)}], erwartet [{hexed(expected)}]")
    return errors


def inherit(found, markers, marker_heads, tests, size, far, errors):
    """
    Finding inheritance of collective markers and the marker errors; returns address -> list head for inherited findings.

    A further list entry without its own finding inherits the finding of its list head only if it lies in the head's
    segment and is a far entry point of that segment (from segments()); anything else stays without finding and is an
    error like a single marker. The differential test is never inherited: an inherited entry without its own
    [DIFFERENTIAL] is shown as 🟢 ("über <head>"), never as ✅. Every marker with its own finding still needs its own
    differential test. `found` is extended in place.
    """
    via = {}
    for addr, head in sorted(marker_heads.items()):
        if addr in found or head not in found:
            continue
        if addr[0] == head[0] and addr[0] in size and addr[1] < size[addr[0]] and addr[1] in far.get(addr[0], ()):
            found[addr] = found[head]
            via[addr] = head
    for s, o in sorted(markers):
        where = ", ".join(sorted(markers[(s, o)]))
        if (s, o) not in found:
            hint = ""
            if (s, o) in marker_heads:
                h = marker_heads[(s, o)]
                hint = f"; kein Erbe von {h[0]:04X}:{h[1]:04X}: nur Far-Einsprünge im Segment des Listenkopfs"
            errors.append(f"Marker [ORIGINAL] {s:04X}:{o:04X} ohne Befund in docs/routines/ ({where}{hint})")
        elif (s, o) not in tests and (s, o) not in via:
            errors.append(f"{s:04X}:{o:04X} ist portiert (Marker), aber ohne Differenztest ([DIFFERENTIAL] in tests/**/*.cs)")
    return via


def inherit_errors():
    """
    Self-check of the inheritance with the counter-checks of review R5PL-1 (taking the head's segment, size, far entry
    or test for granted fails here). Synthetic segment 192D (size 0x1D60, far entries 0698/06C2), finding at 192D:0698
    with test, finding 0DFD:0074 without test.
    """
    size, far = {0x192D: 0x1D60, 0x0DFD: 0x100}, {0x192D: {0x0698, 0x06C2}, 0x0DFD: {0x0074, 0x0080}}
    head, own = (0x192D, 0x0698), (0x0DFD, 0x0074)
    cases = [
        # (name, list entries after the head (None: own single marker), expected via, expected error count)
        ("Erbe 06C2", [(0x192D, 0x06C2)], {(0x192D, 0x06C2): head}, 0),
        ("A: 192D:1F00 hinter Segmentende", [(0x192D, 0x1F00)], {}, 1),
        ("A': 192D:1F00 einzeln", None, {}, 1),
        ("Near-Adresse 192D:06C3", [(0x192D, 0x06C3)], {}, 1),
        ("Far-Einsprung 0DFD:0080 fremdes Segment, ohne Befund", [(0x0DFD, 0x0080)], {}, 1),
        ("C: 0DFD:0074 fremdes Segment, eigener Befund", [own], {}, 1),
        ("C': 0DFD:0074 einzeln", None, {}, 1),
    ]
    errors = []
    for name, rest, want_via, want_errors in cases:
        entries = rest if rest is not None else ([own] if "0DFD" in name else [(0x192D, 0x1F00)])
        found = {head: "192D_0007_menues.md", own: "0DFD_0074_x.md"}
        markers = {a: {"src/x.cs"} for a in [head] + entries}
        heads = {a: head for a in entries} if rest is not None else {}
        got = []
        tests = {head: {"tests/x.cs"}}
        via = inherit(found, markers, heads, tests, size, far, got)
        if via != want_via or len(got) != want_errors:
            errors.append(f"Selbsttest Erbe {name}: über [{', '.join(f'{a:04X}:{b:04X}' for a, b in sorted(via))}], "
                          f"Fehler {got}")
        for addr in via:
            if (st := status_of(addr, markers, tests, via)) != "🟢 über `192D:0698`":
                errors.append(f"Selbsttest Erbe {name}: Status {st!r}, erwartet 🟢 (Differenztest wird nicht geerbt)")
    return errors


def status_of(addr, markers, tests, via):
    """Status column: ✅ only with an own [DIFFERENTIAL] of this address; "über <head>" marks an inherited finding."""
    status = "✅" if addr in markers and addr in tests else ("🟢" if addr in markers else "🔍")
    if addr in via:
        status += f" über `{via[addr][0]:04X}:{via[addr][1]:04X}`"
    return status


def fx_image_length(exe: pathlib.Path) -> int:
    """Length of the unpacked load image of FXDRIVER.EXE (unpacker of tools/fxdriver.py, loaded by path)."""
    import importlib.util
    spec = importlib.util.spec_from_file_location("fxdriver", ROOT / "tools" / "fxdriver.py")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return len(mod.unpack(exe.read_bytes())[1])


def fx_offsets(line: str, pattern: re.Pattern):
    """All offsets of the FX lists in `line` (first offset after the tag, then FX_NEXT entries)."""
    result = []
    for m in pattern.finditer(line):
        result.append(int(m.group(1), 16))
        pos = m.end()
        while (n := FX_NEXT.match(line, pos)) is not None and not is_quantity(line, n):
            result.append(int(n.group(1), 16))
            pos = n.end()
    return result


def fx_scan(tag: str, pattern: re.Pattern, files, length: int, errors):
    """Offsets after `tag` (offset -> files); invalid spellings and offsets outside the image go to `errors`."""
    hits = collections.defaultdict(set)
    for f in files:
        if "bin" in f.parts or "obj" in f.parts:
            continue
        rel = f.relative_to(ROOT).as_posix() if f.is_absolute() else str(f)
        for n, line in enumerate(f.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
            fx_line(tag, pattern, line, f"{rel}:{n}", length, hits, rel, errors)
    return hits


def fx_line(tag, pattern, line, where, length, hits, rel, errors):
    if line.count(tag) > len(list(pattern.finditer(line))):
        errors.append(f"{tag} ohne gültigen Offset OOOO (Großbuchstaben) in {where}: {line.strip()}")
    for o in fx_offsets(line, pattern):
        if o >= length:
            errors.append(f"{tag} {o:04X} liegt außerhalb des entpackten FXDRIVER-Abbilds (0x{length:X} Bytes) in {where}")
        else:
            hits[o].add(rel)


def fx_self_errors(length: int):
    """Self-check of the FX parser and range check (counter-check: an invalid offset must be an error)."""
    cases = [
        ("// [ORIGINAL-FX] 427D / 4287 – entry", [0x427D, 0x4287], 0),
        ("// [ORIGINAL-FX] 0B8D, 0C79 and then 1262", [0x0B8D, 0x0C79], 0),
        (f"// [ORIGINAL-FX] {length:04X} behind the image", [], 1),
        ("// [ORIGINAL-FX] 427d lower case", [], 1),
        ("// [ORIGINAL-FX] 0292:1262 with segment", [], 1),
        ("// [ORIGINAL] 0292:1262 is not an FX marker", [], 0),
    ]
    errors = []
    for line, want, want_errors in cases:
        hits, got = collections.defaultdict(set), []
        fx_line("[ORIGINAL-FX]", FX_MARKER, line, "selbsttest", length, hits, "x", got)
        if sorted(hits) != sorted(want) or len(got) != want_errors:
            errors.append(f"Selbsttest FX-Marker: {line!r} ergibt {[f'{o:04X}' for o in sorted(hits)]}, Fehler {got}")
    return errors


def fx_build(errors):
    """Table of the FXDRIVER markers and the errors of their checks."""
    exe = exe_path().parent / "FXDRIVER.EXE"
    if not exe.exists():
        errors.append(f"{exe} fehlt – FXDRIVER-Marker nicht prüfbar")
        return []
    length = fx_image_length(exe)
    errors.extend(fx_self_errors(length))
    markers = fx_scan("[ORIGINAL-FX]", FX_MARKER, sorted((ROOT / "src").rglob("*.cs")), length, errors)
    tests = fx_scan("[DIFFERENTIAL-FX]", FX_DIFF_TAG, sorted((ROOT / "tests").rglob("*.cs")), length, errors)
    finding = FX_FINDING.read_text(encoding="utf-8") if FX_FINDING.exists() else ""
    lines = ["", "### FXDRIVER.EXE (`[ORIGINAL-FX]`, Offset im entpackten Abbild)", ""]
    if not markers:
        return lines + ["Noch keine Marker."]
    lines += ["| Offset | C# (`[ORIGINAL-FX]`) | Differenztest | Status |", "|---|---|---|---|"]
    for o in sorted(markers):
        if f"`{o:04X}`" not in finding:
            errors.append(f"Marker [ORIGINAL-FX] {o:04X} ohne Befund (`{o:04X}` fehlt in docs/analyse/FXDRIVER.md)")
        elif o not in tests:
            errors.append(f"FX {o:04X} ist portiert (Marker), aber ohne Differenztest ([DIFFERENTIAL-FX] in tests/**/*.cs)")
        t = sorted(tests.get(o, ()))
        lines.append(f"| `{o:04X}` | {', '.join(f'`{x}`' for x in sorted(markers[o]))} | "
                     f"{', '.join(f'`{pathlib.PurePosixPath(x).name}`' for x in t) or '–'} | {'✅' if t else '🟢'} |")
    lines += ["", f"{len(markers)} Offsets mit Marker, davon {sum(1 for o in markers if o in tests)} mit Differenztest."]
    return lines


def exe_path() -> pathlib.Path:
    base = os.environ.get("TRADERS_GAMEDATA")
    return (pathlib.Path(base) if base else ROOT / "gamedata") / "dos" / "T.EXE"


def build():
    size, far = segments(exe_path())
    found = findings()
    errors = parser_errors() + inherit_errors()
    markers, marker_heads = scan("[ORIGINAL]", MARKER, sorted((ROOT / "src").rglob("*.cs")), errors)
    tests, _ = scan("[DIFFERENTIAL]", DIFF_TAG, sorted((ROOT / "tests").rglob("*.cs")), errors)
    via = inherit(found, markers, marker_heads, tests, size, far, errors)

    def seg_of(addr):
        return max((s for s in size if s <= addr[0]), default=addr[0])

    lines = [BEGIN, "<!-- Erzeugt von tools/abdeckung.py --write; nicht von Hand ändern. -->", "",
             "### Routinen mit Befund", "",
             "| Adresse | Befund | C# (`[ORIGINAL]`) | Differenztest | Status |", "|---|---|---|---|---|"]
    for addr in sorted(found):
        m, t = sorted(markers.get(addr, ())), sorted(tests.get(addr, ()))
        status = status_of(addr, markers, tests, via)
        lines.append(f"| `{addr[0]:04X}:{addr[1]:04X}` | [{found[addr]}](docs/routines/{found[addr]}) | "
                     f"{', '.join(f'`{x}`' for x in m) or '–'} | {', '.join(f'`{pathlib.PurePosixPath(x).name}`' for x in t) or '–'} | {status} |")
    lines += ["", "Status: ✅ portiert mit eigenem Differenztest (`[DIFFERENTIAL]`) · 🟢 portiert, Differenztest fehlt · 🔍 nur Befund · "
              "„über `X`“: Befund vom Listenkopf `X` geerbt (nur Far-Einsprünge desselben Segments; Differenztest wird nie geerbt, "
              "nicht in der Segmenttabelle gezählt).", "",
              "### Abdeckung je Segment", "",
              "| Segment | Größe | Far-Einsprünge | mit Befund | portiert | mit Differenztest |", "|---|---:|---:|---:|---:|---:|"]
    total = collections.Counter()
    for s in sorted(size):
        f = [a for a in found if seg_of(a) == s and a not in via]
        p = [a for a in f if a in markers]
        t = [a for a in p if a in tests]
        row = (len(far[s]), len(f), len(p), len(t))
        total.update(dict(zip("ebpt", row)))
        total["g"] += size[s]
        lines.append(f"| `{s:04X}` | 0x{size[s]:X} | {row[0]} | {row[1]} | {row[2]} | {row[3]} |")
    lines.append(f"| **Summe** | **0x{total['g']:X}** | **{total['e']}** | **{total['b']}** | **{total['p']}** | **{total['t']}** |")
    lines += fx_build(errors)
    lines += ["", END]
    return "\n".join(lines), errors


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "--check"
    if not exe_path().exists():
        # Without the original files the segment table cannot be computed; report it instead of passing silently.
        print(f"Abdeckung nicht geprüft: {exe_path()} fehlt (tools/claude/fetch-reference.sh original)")
        return 4
    block, errors = build()
    text = STATUS.read_text(encoding="utf-8")
    if BEGIN not in text or END not in text:
        print(f"STATUS.md: Markierungen {BEGIN} … {END} fehlen")
        return 1
    new = text[:text.index(BEGIN)] + block + text[text.index(END) + len(END):]
    if mode == "--write":
        STATUS.write_text(new, encoding="utf-8")
        print("STATUS.md erneuert.")
    elif new != text:
        errors.append("STATUS.md ist veraltet – python3 tools/abdeckung.py --write ausführen und mitcommitten")
    exception_list_self_check(errors)
    for w in exception_list_warnings():
        print(f"WARNUNG: {w}")
    for e in errors:
        print(f"FEHLER: {e}")
    if not errors and mode != "--write":
        print("Abdeckung aktuell.")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
