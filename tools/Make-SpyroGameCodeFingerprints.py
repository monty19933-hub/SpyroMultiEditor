#!/usr/bin/env python3
"""Fingerprints of the games' own machine code, so the gate can tell that none of it is in the repository without the
repository holding any of it (tools/tests/test_no_game_code.py). The editor reads the code it needs from the user's own
disc instead (src/Spyro.Editor.Core/Exporting/RetailCode.cs).

Run it with your own disc images (USA Spyro the Dragon, Spyro 2: Ripto's Rage!, Spyro: Year of the Dragon, Rev 1):

    python3 tools/Make-SpyroGameCodeFingerprints.py SPYRO1.bin SPYRO2.bin YOTD.bin

It reads each disc's executable, Spyro the Dragon's level code (the WAD.WAD entries that are code) and the level code
of the other two games (WAD.WAD's 2 KB blocks that read as code) and looks at every run of eight instructions (32 bytes, word-aligned) that reads as code. Of those it keeps a winnowed share: in every nine
runs in a row, the one with the smallest hash. A copy of 64 bytes or more of that code (sixteen words) always holds a
kept run; most shorter copies of 32 bytes or more do too. Only 36-bit BLAKE2b hashes are written, sorted and
delta-coded (tools/tests/data/game-code-fingerprints.dat): no instruction can be read back from them.
"""

import hashlib
import struct
import sys
from pathlib import Path

WORDS = 8
WINNOW = 9
BITS = 36
MAGIC = b"SPYROCODE1"
OUT = Path(__file__).resolve().parent / "tests" / "data" / "game-code-fingerprints.dat"
SECTOR = 2352

# MIPS I opcodes and SPECIAL functions the games' code uses: a word outside them is data, not an instruction.
OPCODES = {1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 18, 32, 33, 34, 35, 36, 37, 38, 40, 41, 42, 43, 46, 50, 58}
FUNCTIONS = {0, 2, 3, 4, 6, 7, 8, 9, 12, 13, 16, 17, 18, 19, 24, 25, 26, 27, 32, 33, 34, 35, 36, 37, 38, 39, 42, 43}


# SPECIAL functions that write no register (jr, syscall, break, mthi, mtlo, mult, div): the others name one.
NO_DESTINATION = {8, 12, 13, 17, 19, 24, 25, 26, 27}


def instruction(word):
    """Whether a word reads as a MIPS I instruction (nop included). A SPECIAL one that writes a register names it, and
    a load or store has a base register (the games never address memory from zero), so a small number or a pointer (a
    table's entry) is not taken for an instruction."""
    if word == 0:
        return True
    op = word >> 26
    if op:
        return op in OPCODES and (op < 32 or (word >> 21) & 31 != 0)
    function = word & 63
    return function in FUNCTIONS and (function in NO_DESTINATION or (word >> 11) & 31 != 0)


def fingerprint(window):
    """The 36-bit hash of eight words (32 bytes)."""
    return int.from_bytes(hashlib.blake2b(window, digest_size=8).digest(), "big") >> (64 - BITS)


def code_runs(data):
    """For every word-aligned run of eight words of data: its fingerprint when it reads as code (all eight are
    instructions, at most three are nops, at least five differ, at least two are not SPECIAL ones, and they are not a
    count such as a table of 1, 2, 3...), else None."""
    count = len(data) // 4
    words = struct.unpack_from(f"<{count}I", data)
    good = [instruction(w) for w in words]
    bad_before = [0]
    for g in good:
        bad_before.append(bad_before[-1] + (not g))
    out = []
    for i in range(count - WORDS + 1):
        if bad_before[i + WORDS] != bad_before[i]:
            out.append(None)
            continue
        run = words[i:i + WORDS]
        if (run.count(0) > 3 or len(set(run)) < 5 or sum(1 for w in run if w >> 26) < 2
                or len({(b - a) & 0xFFFFFFFF for a, b in zip(run, run[1:])}) == 1):
            out.append(None)
            continue
        out.append(fingerprint(data[4 * i:4 * i + 4 * WORDS]))
    return out


def winnow(prints):
    """The smallest fingerprint of every WINNOW runs in a row (the rightmost when equal)."""
    kept = set()
    for i in range(max(0, len(prints) - WINNOW + 1)):
        best = None
        for p in prints[i:i + WINNOW]:
            if p is not None and (best is None or p <= best):
                best = p
        if best is not None:
            kept.add(best)
    return kept


def encode(prints):
    out = bytearray(MAGIC) + struct.pack("<BBBI", BITS, WORDS, WINNOW, len(prints))
    last = 0
    for p in sorted(prints):
        delta = p - last
        last = p
        while True:
            byte = delta & 0x7F
            delta >>= 7
            out.append(byte | (0x80 if delta else 0))
            if not delta:
                break
    return bytes(out)


def decode(data):
    if not data.startswith(MAGIC):
        raise ValueError("not a game-code fingerprint file")
    bits, words, winnow_, count = struct.unpack_from("<BBBI", data, len(MAGIC))
    if (bits, words, winnow_) != (BITS, WORDS, WINNOW):
        raise ValueError("fingerprint rules changed; make the file again")
    prints, value, shift, last = [], 0, 0, 0
    for byte in data[len(MAGIC) + 7:]:
        value |= (byte & 0x7F) << shift
        shift += 7
        if not byte & 0x80:
            last += value
            prints.append(last)
            value, shift = 0, 0
    if len(prints) != count:
        raise ValueError("fingerprint file is cut short")
    return set(prints)


def disc_files(path):
    """{name: bytes} of the root folder's files of a Mode 2 (2352-byte sector) disc image."""
    with open(path, "rb") as f:
        def sector(lba):
            f.seek(lba * SECTOR + 24)
            return f.read(2048)

        def read(lba, size):
            return b"".join(sector(lba + k) for k in range((size + 2047) // 2048))[:size]

        root = sector(16)[156:156 + 34]
        table = read(struct.unpack_from("<I", root, 2)[0], struct.unpack_from("<I", root, 10)[0])
        files, p = {}, 0
        while p < len(table):
            length = table[p]
            if length == 0:
                p = (p // 2048 + 1) * 2048
                continue
            record = table[p:p + length]
            p += length
            name = record[33:33 + record[32]]
            if name in (b"\0", b"\1") or record[25] & 2:
                continue
            files[name.decode("latin-1").split(";")[0]] = (struct.unpack_from("<I", record, 2)[0],
                                                           struct.unpack_from("<I", record, 10)[0])
        return {name: read(lba, size) for name, (lba, size) in files.items()
                if name.startswith("SCUS_94") or name == "WAD.WAD"}


def level_code(wad):
    """Spyro the Dragon's WAD.WAD entries that are code (the levels' own routines)."""
    out = []
    for i in range(0, 0x800, 8):
        offset, size = struct.unpack_from("<II", wad, i)
        if size == 0:
            break
        if size > 0x20000 or offset + size > len(wad):
            continue
        words = struct.unpack_from(f"<{size // 4}I", wad, offset)
        if sum(map(instruction, words)) >= 0.97 * len(words):
            out.append(wad[offset:offset + size])
    return out


# The first byte of a word (opcode and part of the first register) that can begin a MIPS I instruction.
_FIRST_BYTES = bytes(1 if b >> 2 in OPCODES or b >> 2 == 0 else 0 for b in range(256))


def code_blocks(wad):
    """The 2 KB blocks of a WAD.WAD whose words nearly all begin as instructions (at least 92%, under 60% zero) and
    that hold a return (jr ra): Spyro 2's and Year of the Dragon's level code sits inside their levels' entries."""
    for at in range(0, len(wad) - 2047, 2048):
        block = wad[at:at + 2048]
        first = block[3::4]
        if (first.translate(_FIRST_BYTES).count(1) >= 0.92 * 512 and first.count(0) < 0.6 * 512
                and any(block[i:i + 4] == b"\x08\x00\xe0\x03" for i in range(0, 2048, 4))):
            yield block


def corpus(discs):
    for disc in discs:
        files = disc_files(disc)
        for name, data in files.items():
            if name.startswith("SCUS_94"):
                yield data[0x800:]
        if "WAD.WAD" in files:
            if "SCUS_942.28" in files:
                yield from level_code(files["WAD.WAD"])
            else:
                yield from code_blocks(files["WAD.WAD"])


def main(discs):
    prints = set()
    for code in corpus(discs):
        prints |= winnow(code_runs(code))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_bytes(encode(prints))
    print(f"GAME_CODE_FINGERPRINTS {len(prints)} -> {OUT}")


if __name__ == "__main__":
    if len(sys.argv) != 4:
        sys.exit(__doc__)
    main(sys.argv[1:])
