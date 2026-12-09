#!/usr/bin/env python3
"""DOSBox raw OPL capture (DRO 2.0) reader, standard library only.

A DRO file holds the OPL register writes DOSBox saw while the capture was on (Ctrl+Alt+F7), with delays in milliseconds.
Format (DOSBox 0.74 `hardware.cpp`, `RawHeader`): magic "DBRAWOPL", u16 major = 2, u16 minor = 0, u32 number of pairs,
u32 length in ms, u8 hardware type (0 = OPL2, 1 = dual OPL2, 2 = OPL3), u8 format (0 = interleaved), u8 compression (0),
u8 short delay code, u8 long delay code, u8 size of the code map, code map (index -> register). Then pairs (index, value):
short delay code -> wait value + 1 ms, long delay code -> wait (value + 1) * 256 ms, else register codemap[index & 0x7F]
(bit 7 = second chip) gets value.

Use as a module (`read`, `Dro.writes`) or from the shell:

    python3 -I tools/dosbox/dro.py <file.dro>                 summary
    python3 -I tools/dosbox/dro.py <file.dro> --liste [--bis S]   writes as "ms register value" (hex), like the port traces
"""
from __future__ import annotations

import argparse
import struct
import sys
from dataclasses import dataclass, field

MAGIC = b"DBRAWOPL"


@dataclass(frozen=True)
class Write:
    ms: int          # milliseconds since the first write of the capture
    chip: int        # 0 or 1 (dual OPL2 / OPL3 high bank)
    register: int
    value: int


@dataclass
class Dro:
    version: tuple[int, int]
    pairs: int
    length_ms: int
    hardware: int
    writes: list[Write] = field(default_factory=list)


class DroError(ValueError):
    pass


def parse(data: bytes) -> Dro:
    if data[:8] != MAGIC:
        raise DroError("keine DRO-Datei (Kennung DBRAWOPL fehlt)")
    major, minor = struct.unpack_from("<HH", data, 8)
    if (major, minor) != (2, 0):
        raise DroError(f"nur DRO 2.0 unterstützt, Datei hat {major}.{minor}")
    pairs, length_ms = struct.unpack_from("<II", data, 12)
    hardware, fmt, compression, short_code, long_code, map_size = struct.unpack_from("<6B", data, 20)
    if fmt != 0 or compression != 0:
        raise DroError(f"Format {fmt}/Kompression {compression} nicht unterstützt")
    codemap = data[26:26 + map_size]
    if len(codemap) != map_size:
        raise DroError("Code-Tabelle abgeschnitten")
    pos = 26 + map_size
    body = data[pos:pos + 2 * pairs]
    if len(body) != 2 * pairs:
        raise DroError(f"{pairs} Paare angekündigt, nur {len(body) // 2} vorhanden")
    dro = Dro((major, minor), pairs, length_ms, hardware)
    ms = 0
    for i in range(0, len(body), 2):
        index, value = body[i], body[i + 1]
        if index == short_code:
            ms += value + 1
        elif index == long_code:
            ms += (value + 1) << 8
        else:
            code = index & 0x7F
            if code >= map_size:
                raise DroError(f"Index {index:#x} außerhalb der Code-Tabelle ({map_size})")
            dro.writes.append(Write(ms, index >> 7, codemap[code], value))
    if ms != length_ms:
        # DOSBox counts the length up to the end of the capture; the last delay may not be written as a pair
        dro.length_ms = max(length_ms, ms)
    return dro


def read(path: str) -> Dro:
    with open(path, "rb") as f:
        return parse(f.read())


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description="DRO 2.0 lesen (DOSBox-OPL-Mitschnitt)")
    ap.add_argument("datei")
    ap.add_argument("--liste", action="store_true", help="Schreibungen ausgeben: ms Register Wert (hex)")
    ap.add_argument("--bis", type=float, help="nur bis zu dieser Zeit in s")
    a = ap.parse_args(argv)
    try:
        dro = read(a.datei)
    except (OSError, DroError) as e:
        print(f"Fehler: {e}", file=sys.stderr)
        return 1
    if a.liste:
        out = sys.stdout
        for w in dro.writes:
            if a.bis is not None and w.ms > a.bis * 1000:
                break
            chip = f"{w.chip}:" if dro.hardware else ""
            out.write(f"{w.ms} {chip}{w.register:02X} {w.value:02X}\n")
        return 0
    keyon = [w for w in dro.writes if 0xB0 <= w.register <= 0xB8 and w.value & 0x20]
    print(f"DRO {dro.version[0]}.{dro.version[1]}, Hardware {dro.hardware}, {dro.pairs} Paare, "
          f"{len(dro.writes)} Schreibungen, Länge {dro.length_ms / 1000:.3f} s")
    if dro.writes:
        print(f"erste Schreibung {dro.writes[0].ms} ms, letzte {dro.writes[-1].ms} ms, Key-on {len(keyon)}"
              + (f", erstes Key-on {keyon[0].ms} ms" if keyon else ""))
    return 0


if __name__ == "__main__":
    sys.exit(main())
