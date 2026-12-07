"""The repository holds none of the games' own sentences (2026-12-06, for the public source).

tools/tests/data/game-text-fingerprints.txt holds a 48-bit hash of the first six words of every sentence of six words or
more on the three USA discs (tools/Make-SpyroGameTextFingerprints.py), not the words. Every tracked text file is read as
a stream of words; any six words in a row whose hash is a sentence's opening is the start of a copied sentence."""

import hashlib
import importlib.util
import re
import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / "tools" / "tests" / "data" / "game-text-fingerprints.txt"
SPEC = importlib.util.spec_from_file_location("fingerprints", ROOT / "tools" / "Make-SpyroGameTextFingerprints.py")
FINGERPRINTS = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(FINGERPRINTS)
WORDS = FINGERPRINTS.WORDS
# Binary and generated files the words are not read from.
SKIP_SUFFIXES = {".png", ".ico", ".icns", ".bin", ".jpg", ".jpeg", ".bmp"}


def load_fingerprints():
    return {line.strip() for line in DATA.read_text(encoding="ascii").splitlines() if line and not line.startswith("#")}


def tracked_files():
    out = subprocess.run(["git", "-C", str(ROOT), "ls-files", "-z"], capture_output=True, check=True).stdout
    for name in out.split(b"\0"):
        if name:
            path = ROOT / name.decode("utf-8")
            if path.suffix.lower() not in SKIP_SUFFIXES and path != DATA and path.is_file():
                yield path


def copied_openings(text, prints):
    """(first word index, the six words) of every run of six words in a text that opens one of the games' sentences."""
    words = FINGERPRINTS.words(text)
    for i in range(len(words) - WORDS + 1):
        run = words[i:i + WORDS]
        if FINGERPRINTS.fingerprint(run) in prints:
            yield i, " ".join(run)


class NoGameTextTests(unittest.TestCase):
    def test_fingerprints_are_hashes_only(self):
        prints = load_fingerprints()
        self.assertGreater(len(prints), 2000, "the three games' sentences are fingerprinted")
        self.assertTrue(all(re.fullmatch(r"[0-9a-f]{12}", p) for p in prints), "the file holds 48-bit hashes and nothing else")

    def test_words_and_fingerprint_rules(self):
        # The games' colour codes are not words; an apostrophe inside a word is part of it; six words hash as one line.
        self.assertEqual(["press", "to", "climb", "you'll"], FINGERPRINTS.words("Press } to @4climb@0. You'll"))
        self.assertEqual(hashlib.blake2b(b"a b c d e f", digest_size=6).hexdigest(), FINGERPRINTS.fingerprint(list("abcdef")))
        prints = {FINGERPRINTS.fingerprint("one two three four five six".split())}
        self.assertEqual([(2, "one two three four five six")],
                         list(copied_openings('x = "Zero, ONE two. Three four five six!"', prints)))
        self.assertEqual([], list(copied_openings("one two three four five", prints)))

    def test_no_tracked_file_holds_a_sentence_of_the_games(self):
        prints = load_fingerprints()
        found = []
        for path in tracked_files():
            raw = path.read_bytes()
            if b"\0" in raw[:8192]:
                continue
            text = raw.decode("utf-8", "replace")
            for at, run in copied_openings(text, prints):
                found.append(f"{path.relative_to(ROOT)}: a sentence of the games opens at word {at}")
        self.assertEqual([], found, "game text in the repository (quote it in your own words instead)")


if __name__ == "__main__":
    unittest.main()
