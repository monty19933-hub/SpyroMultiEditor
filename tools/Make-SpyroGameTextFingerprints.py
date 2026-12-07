#!/usr/bin/env python3
"""Fingerprints of the games' own sentences, so the gate can tell that none of their text is in the repository without
the repository holding any of it (tools/tests/test_no_game_text.py).

Run it with your own disc images (USA Spyro the Dragon, Spyro 2: Ripto's Rage!, Spyro: Year of the Dragon, Rev 1):

    python3 tools/Make-SpyroGameTextFingerprints.py SPYRO1.bin SPYRO2.bin YOTD.bin

It reads every printable run of each disc's data sectors, splits the runs into sentences (the games' text marks a sentence
with . ! ? and a question's answers with &), and keeps, for each sentence of six words or more, a 48-bit BLAKE2b hash of its
first six words (lower case, the games' colour codes and number marks left out). A string that is one sentence of seven
words or fewer is a name or a title (the egg names, menus), which the editor may use as a label: it is left out. Only the
hashes are written (tools/tests/data/game-text-fingerprints.txt): a sentence's opening cannot be read back from them, and
no run of the games' text can be grown from them, since no hash spans two sentences.
"""

import hashlib
import re
import sys
from pathlib import Path

WORDS = 6
TITLE_WORDS = 7
OPENING_LETTERS = 14
OUT = Path(__file__).resolve().parent / "tests" / "data" / "game-text-fingerprints.txt"
SECTOR = 2352


def words(text):
    """The words of a text as the fingerprints count them (lower case letters and digits, inner apostrophes kept)."""
    text = re.sub(r"@[0-9]", "", text)
    return re.findall(r"[a-z0-9]+(?:'[a-z]+)*", text.lower())


def fingerprint(run):
    return hashlib.blake2b(" ".join(run).encode("ascii"), digest_size=6).hexdigest()


def sentences(text):
    for piece in re.split(r"[.!?&]+|\.\.\.", text):
        yield words(piece)


def disc_text(path):
    data = bytearray()
    with open(path, "rb") as f:
        while True:
            s = f.read(SECTOR)
            if len(s) < SECTOR:
                break
            if s[15] != 2 or s[18] & 0x20:  # Mode 2 Form 1 only
                continue
            data += s[24:24 + 2048]
    for run in re.findall(rb"[\x20-\x7e]{20,}", bytes(data)):
        text = run.decode("ascii")
        letters = sum(c.isalpha() for c in text)
        if text.count(" ") >= WORDS - 1 and (letters + text.count(" ")) / len(text) >= 0.85:
            yield text


def main(discs):
    prints = set()
    for disc in discs:
        for text in disc_text(disc):
            found = [s for s in sentences(text) if s]
            # A string of one short sentence is a name or a title (Year of the Dragon's egg names, menus): the editor may
            # use those as labels.
            if len(found) == 1 and len(found[0]) <= TITLE_WORDS:
                continue
            for sentence in found:
                # Six words with some letters to them (not a font's letter list).
                if len(sentence) >= WORDS and sum(len(w) for w in sentence[:WORDS]) >= OPENING_LETTERS:
                    prints.add(fingerprint(sentence[:WORDS]))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    with open(OUT, "w", encoding="ascii", newline="\n") as f:
        f.write("# Fingerprints of the games' sentences (tools/Make-SpyroGameTextFingerprints.py): 48-bit BLAKE2b of each\n")
        f.write("# sentence's first six words. No text of the games is in this file.\n")
        for p in sorted(prints):
            f.write(p + "\n")
    print(f"GAME_TEXT_FINGERPRINTS {len(prints)} -> {OUT}")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    main(sys.argv[1:])
