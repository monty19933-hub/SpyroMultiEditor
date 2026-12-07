"""The repository holds none of the games' own machine code (2026-12-06, for the public source).

tools/tests/data/game-code-fingerprints.dat holds 36-bit hashes of runs of eight instructions of the three USA discs'
executables and Spyro the Dragon's level code (tools/Make-SpyroGameCodeFingerprints.py), not the code. Every tracked text
file is read as the streams copied code would take there: its number literals in order as 32-bit words (all of them,
the large ones, and those after each name), and its hex, base64 and byte-list runs as bytes. Any run of eight words of a
stream whose hash is one of the games' is copied code: the editor reads the code it needs from the user's disc instead
(src/Spyro.Editor.Core/Exporting/RetailCode.cs)."""

import base64
import bisect
import importlib.util
import re
import struct
import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / "tools" / "tests" / "data" / "game-code-fingerprints.dat"
SPEC = importlib.util.spec_from_file_location("code_fingerprints", ROOT / "tools" / "Make-SpyroGameCodeFingerprints.py")
FINGERPRINTS = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(FINGERPRINTS)
SKIP_SUFFIXES = {".png", ".ico", ".icns", ".bin", ".jpg", ".jpeg", ".bmp"}

NUMBER = re.compile(rb"(?<![A-Za-z0-9_.$#])(-?)(0[xX][0-9A-Fa-f]+|\d+)(?:[uUlL]{0,3})(?![A-Za-z0-9_.])")
NAME = re.compile(rb"(?:\"([A-Za-z_][A-Za-z0-9_]*)\"\s*:|\b([A-Za-z_][A-Za-z0-9_]*)\s*[=:])\s*$")
HEX = re.compile(rb"(?<![0-9A-Za-z])((?:[0-9A-Fa-f]{2}[ _-]?){32,})(?![0-9A-Za-z])")
BASE64 = re.compile(rb"(?<![A-Za-z0-9+/])([A-Za-z0-9+/]{44,}={0,2})(?![A-Za-z0-9+/=])")
BYTE_LIST = re.compile(rb"(?:(?<![A-Za-z0-9_.])(?:0[xX][0-9A-Fa-f]{1,2}|\d{1,3})(?![A-Za-z0-9_.])[\s,]*){32,}")
BYTE = re.compile(rb"0[xX][0-9A-Fa-f]{1,2}|\d{1,3}")


def load_fingerprints():
    return FINGERPRINTS.decode(DATA.read_bytes())


def tracked_files():
    out = subprocess.run(["git", "-C", str(ROOT), "ls-files", "-z"], capture_output=True, check=True).stdout
    for name in out.split(b"\0"):
        if name:
            path = ROOT / name.decode("utf-8")
            if path.suffix.lower() not in SKIP_SUFFIXES and path.is_file():
                yield path


def words(values):
    """Little-endian 32-bit words of a list of numbers (a number no word holds ends the code)."""
    out = bytearray()
    for v in values:
        out += struct.pack("<I", v & 0xFFFFFFFF) if -0x80000000 <= v <= 0xFFFFFFFF else b"\xff\xff\xff\xff"
    return bytes(out)


def streams(raw):
    """(byte offset in the file, bytes) of every stream copied code could take in a text file."""
    numbers = []
    for m in NUMBER.finditer(raw):
        body = m.group(2)
        value = int(body, 16) if body[:2].lower() == b"0x" else int(body)
        name = NAME.search(raw[max(0, m.start() - 48):m.start()])
        numbers.append((m.start(), -value if m.group(1) else value,
                        (name.group(1) or name.group(2)) if name else None))
    if len(numbers) >= FINGERPRINTS.WORDS:
        yield numbers[0][0], words(v for _, v, _ in numbers), [p for p, _, _ in numbers]
        large = [(p, v) for p, v, _ in numbers if abs(v) >= 0x10000]
        if len(large) >= FINGERPRINTS.WORDS:
            yield large[0][0], words(v for _, v in large), [p for p, _ in large]
        named = {}
        for p, v, n in numbers:
            if n:
                named.setdefault(n, []).append((p, v))
        for run in named.values():
            if len(run) >= FINGERPRINTS.WORDS:
                yield run[0][0], words(v for _, v in run), [p for p, _ in run]
    for m in HEX.finditer(raw):
        digits = re.sub(rb"[ _-]", b"", m.group(1))
        for shift in range(4):
            yield m.start(), bytes.fromhex(digits[:len(digits) // 2 * 2].decode())[shift:], None
    for m in BASE64.finditer(raw):
        text = m.group(1)
        try:
            data = base64.b64decode(text + b"=" * (-len(text) % 4))
        except ValueError:
            continue
        for shift in range(4):
            yield m.start(), data[shift:], None
    for m in BYTE_LIST.finditer(raw):
        values = [int(b, 16) if b[:2].lower() == b"0x" else int(b) for b in BYTE.findall(m.group(0))]
        if all(v <= 255 for v in values):
            for shift in range(4):
                yield m.start(), bytes(values[shift:]), None


def copied_code(raw, prints):
    """Byte offsets in a text file where a run of eight words of the games' code starts."""
    for start, data, positions in streams(raw):
        for i, p in enumerate(FINGERPRINTS.code_runs(data)):
            if p is not None and p in prints:
                yield positions[i] if positions else start


class NoGameCodeTests(unittest.TestCase):
    def test_fingerprints_are_hashes_only(self):
        prints = load_fingerprints()
        self.assertGreater(len(prints), 50000, "the three games' code is fingerprinted")
        self.assertTrue(all(0 <= p < 1 << FINGERPRINTS.BITS for p in prints), "the file holds 36-bit hashes and nothing else")
        self.assertEqual(prints, FINGERPRINTS.decode(FINGERPRINTS.encode(prints)))

    def test_streams_and_runs(self):
        code = [0x27BDFFE8, 0xAFBF0010, 0x3C028007, 0x8C425B50, 0x24420001, 0x3C018007, 0xAC225B50, 0x8FBF0010,
                0x03E00008, 0x27BD0018]
        self.assertTrue(all(map(FINGERPRINTS.instruction, code)))
        self.assertFalse(FINGERPRINTS.instruction(0xFC000000))
        self.assertFalse(FINGERPRINTS.instruction(32), "a small number is not an add to the zero register")
        data = words(code)
        runs = FINGERPRINTS.code_runs(data)
        self.assertEqual(3, len(runs))
        self.assertTrue(all(r is not None for r in runs))
        self.assertEqual([None], FINGERPRINTS.code_runs(words([1, 2, 3, 4, 5, 6, 7, 8])))
        prints = {runs[1]}
        # The same eight words found as a list of numbers, a hex string, a base64 string and a byte list.
        as_list = ("uint[] w = [" + ", ".join(f"0x{w:08X}" for w in code) + "];").encode()
        self.assertEqual([as_list.index(b"0xAFBF0010")], sorted(set(copied_code(as_list, prints))))
        self.assertTrue(list(copied_code(('h = "' + data.hex() + '"').encode(), prints)))
        self.assertTrue(list(copied_code(("b = '" + base64.b64encode(b"\x00\x00" + data).decode() + "'").encode(), prints)))
        self.assertTrue(list(copied_code(("[" + ", ".join(str(b) for b in data) + "]").encode(), prints)))
        named = ('{"Word": ' + ', "Fix": 0}, {"Word": '.join(str(w) for w in code) + "}").encode()
        self.assertTrue(list(copied_code(named, prints)))
        self.assertEqual([], list(copied_code(as_list.replace(b"0x3C028007", b"0x3C028008"), {runs[0]})))

    def test_no_tracked_file_holds_the_games_code(self):
        prints = load_fingerprints()
        found = []
        for path in tracked_files():
            if path == DATA:
                continue
            raw = path.read_bytes()
            if b"\0" in raw[:8192]:
                continue
            lines = [0] + [m.end() for m in re.finditer(rb"\n", raw)]
            for at in sorted(set(copied_code(raw, prints))):
                found.append(f"{path.relative_to(ROOT)}:{bisect.bisect_right(lines, at)}: the games' own code")
        self.assertEqual([], found, "game code in the repository (read it from the user's disc: RetailCode)")


if __name__ == "__main__":
    unittest.main()
