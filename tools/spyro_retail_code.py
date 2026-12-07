"""The games' own code is not in this repository (2026-12-06): a tool or test that needs a piece of it reads it from the
user's own Spyro the Dragon (USA) disc image, as the editor does (src/Spyro.Editor.Core/Exporting/RetailCode.cs), and
knows it here only by address, length and hash.

    import spyro_retail_code as retail
    code = retail.spyro1(0x8005A898, 0x98, sha256="fe46...")      # None when no disc was given
    data = retail.spyro1_file("WAD.WAD", 0x2F6742C, 96, fnv=0xC3...)

The disc is the one passed as image=, else the one the SPYRO_EDITOR_RETAIL_IMAGE environment variable names. A check
that needs the code and finds no disc is skipped (the caller says so); a disc whose bytes are not the ones named here is
refused."""

import hashlib
import os
import struct

IMAGE_VARIABLE = "SPYRO_EDITOR_RETAIL_IMAGE"
EXE_BASE = 0x8000F800
EXE_NAME = "SCUS_942.28"
EXE_SHA256 = "a533d75cab8afaae6107ec35a02a9a5fe979a92c7c955f9cf1ee50f693a1b998"
NEEDS_DISC = ("this needs the game's own code, read from an unchanged Spyro the Dragon (USA) disc image: "
              "set " + IMAGE_VARIABLE + " (the repository carries none of the games' code)")


def fnv1a64(data):
    """FNV-1a 64 over bytes, as RetailBytes hashes them."""
    h = 14695981039346656037
    for b in data:
        h = ((h ^ b) * 1099511628211) & 0xFFFFFFFFFFFFFFFF
    return h


def image(path=None):
    """The disc image to read: the one given, else SPYRO_EDITOR_RETAIL_IMAGE's, else None."""
    path = path or os.environ.get(IMAGE_VARIABLE) or None
    return str(path) if path else None


def _reader(stream):
    stream.seek(0)
    sector = 2352 if stream.read(12) == b"\x00" + b"\xff" * 10 + b"\x00" else 2048
    header = 24 if sector == 2352 else 0

    def read(lba, offset, length):
        out = bytearray()
        while len(out) < length:
            at = offset + len(out)
            take = min(length - len(out), 2048 - at % 2048)
            stream.seek((lba + at // 2048) * sector + header + at % 2048)
            out += stream.read(take)
        return bytes(out)
    return read


def _root_file(read, name):
    pvd = read(16, 0, 2048)
    root = pvd[156:156 + 34]
    table = read(struct.unpack_from("<I", root, 2)[0], 0, struct.unpack_from("<I", root, 10)[0])
    p = 0
    while p < len(table):
        length = table[p]
        if length == 0:
            p = (p // 2048 + 1) * 2048
            continue
        record = table[p:p + length]
        p += length
        if record[33:33 + record[32]].decode("latin-1").split(";")[0].upper() == name.upper():
            return struct.unpack_from("<I", record, 2)[0], struct.unpack_from("<I", record, 10)[0]
    raise FileNotFoundError(name + " is not on the disc")


def _check(data, what, sha256=None, fnv=None):
    if sha256 is not None and hashlib.sha256(data).hexdigest() != sha256:
        raise ValueError(what + " is not the game's code these checks know (SHA-256)")
    if fnv is not None and fnv1a64(data) != fnv:
        raise ValueError(what + " is not the game's code these checks know (FNV-1a 64)")
    return data


def spyro1_file(name, offset, length, sha256=None, fnv=None, path=None):
    """length bytes at offset of a root file of the Spyro the Dragon disc, checked; None without a disc."""
    disc = image(path)
    if disc is None:
        return None
    with open(disc, "rb") as stream:
        read = _reader(stream)
        lba, size = _root_file(read, name)
        if offset < 0 or offset + length > size:
            raise ValueError(f"{name}+0x{offset:X} is outside the file")
        return _check(read(lba, offset, length), f"{name}+0x{offset:X}", sha256, fnv)


def spyro1(address, length, sha256=None, fnv=None, path=None):
    """length bytes of Spyro the Dragon (USA)'s executable at RAM address, checked; None without a disc."""
    disc = image(path)
    if disc is None:
        return None
    with open(disc, "rb") as stream:
        read = _reader(stream)
        lba, size = _root_file(read, EXE_NAME)
        exe = read(lba, 0, size)
    if hashlib.sha256(exe).hexdigest() != EXE_SHA256:
        raise ValueError("the disc's executable is not unchanged Spyro the Dragon (USA)")
    at = address - EXE_BASE
    if at < 0x800 or at + length > len(exe):
        raise ValueError(f"0x{address:08X}+{length} is outside the executable")
    return _check(exe[at:at + length], f"0x{address:08X}", sha256, fnv)
