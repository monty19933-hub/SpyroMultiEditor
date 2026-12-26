using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Where a flying balloon's model waits while the next homeworld loads (USA game).
/// <para>At take-off the game keeps two things for the ride: the sky (the loader's first step copies it to the end of the
/// level memory, below the draw buffers at 0x80187BB0) and, in the 16 KB below that sky, the balloon's model (the homeworlds'
/// talk routine, tick +0x1804). Meanwhile the next homeworld loads from below: its level data, its models, and only then
/// (loader step 10, 0x80015A84) does the balloon take the new level's own model. In the original game no homeworld's models
/// reach that high (the closest pass 6 KB below), but a homeworld made anew, or one with objects added, may be larger: its
/// models then load over the balloon that is being drawn, and the game stops in the middle of the ride (seen at 0x80020450,
/// exception 12, and 0x8001F918, exception 4, flying into a made Beast Makers).</para>
/// <para>So the model waits in the second draw buffer instead (0x801A3BB0, 0x1C000 bytes, filled from its start), where no
/// level loads: a ride's frames hold only the sky, the balloon and the world's name. The name's letters are kept at the very
/// end of the buffer (0x80075710 downward, 0x58 bytes each), so <see cref="LettersRoom"/> bytes stay free above the model.
/// The picture drawn from that buffer last must be finished first, hence the wait (DrawSync, 0x8005F764).</para></summary>
public static class NativeBalloonModelRoom
{
    public const int ModelBytes = 0x4000, LettersRoom = 0x2000;
    /// <summary>Where the model waits: below the letters at the end of the second draw buffer.</summary>
    public const uint Place = UniversalMobyComposer.NormalBufferFloor + 2 * NativeDrawLoad.FrameBufferBytes - LettersRoom - ModelBytes;
    private const uint DrawSync = 0x8005F764;
    private const int Words = 14, JumpWord = 11;

    /// <summary>The game's choice of the place: fourteen instructions, known by their first and their hash (the one jump, to
    /// the word after them, taken without its target).</summary>
    private const uint First = 0x3C02801F;
    private const string GamesOwn = "6022a4dc209fb1d23419ce0df00005fb4a01ed38a056c67025cf461b00ddc8d2";
    private static readonly uint[] Changed =
    [
        0x3C018007, 0xAC307850,                                    // the flying balloon's object, as the game sets it
        0x0C000000 | (DrawSync >> 2 & 0x3FFFFFF), 0x00002021,      // DrawSync(0)
        0x3C110000 | (Place >> 16), 0x36310000 | (Place & 0xFFFF), // s1 = the place
        0, 0, 0, 0, 0, 0, 0, 0,
    ];

    private static uint Word(byte[] overlay, int at) => BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at));

    /// <summary>Where the overlay chooses the place (bytes from its start) and whether it already chooses this one, or null.</summary>
    public static (int At, bool Changed)? Find(byte[] overlay)
    {
        byte[] words = new byte[4 * Words];
        for (int at = 0; at + 4 * Words <= overlay.Length; at += 4)
        {
            uint first = Word(overlay, at);
            if (first == Changed[0] && Enumerable.Range(0, Words).All(k => Word(overlay, at + 4 * k) == Changed[k])) return (at, true);
            uint after = UniversalOverlay.Base + (uint)at + 4 * Words;
            if (first != First || Word(overlay, at + 4 * JumpWord) != (0x08000000 | (after >> 2 & 0x3FFFFFF))) continue;
            overlay.AsSpan(at, 4 * Words).CopyTo(words);
            BinaryPrimitives.WriteUInt32LittleEndian(words.AsSpan(4 * JumpWord), 0x08000000);
            if (Convert.ToHexStringLower(SHA256.HashData(words)) == GamesOwn) return (at, false);
        }
        return null;
    }

    /// <summary>Changes a homeworld's overlay in place; false when it is changed already.</summary>
    public static bool Patch(byte[] overlay, string homeworld)
    {
        if (Find(overlay) is not { } found)
            throw new InvalidDataException($"{homeworld}'s code does not hold the game's balloon take-off, so a balloon ride from it could stop the game.");
        if (found.Changed) return false;
        for (int k = 0; k < Words; k++) BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(found.At + 4 * k), Changed[k]);
        return true;
    }

    public static bool IsHomeworld(int levelId) => levelId is >= 10 and <= 60 && levelId % 10 == 0;

    /// <summary>Whether any of the game's homeworlds differs from the original game's.</summary>
    public static bool Needed(Func<int, byte[]> now, Func<int, byte[]> original, IEnumerable<LevelDefinition> levels) =>
        levels.Any(l => IsHomeworld(l.LevelId) && !now(l.SourceWadEntry).AsSpan().SequenceEqual(original(l.SourceWadEntry)));

    /// <summary>The export step: once any of the game's homeworlds differs from the original game (or
    /// <paramref name="always"/>: a new world joins them), a balloon may leave every one of them for it, so all of them are
    /// changed. Returns how many overlays were.</summary>
    public static int ApplyForExport(IDictionary<int, byte[]> replacements, Func<int, byte[]> entryBytes, Func<int, byte[]> original,
        IEnumerable<LevelDefinition> levels, bool always = false)
    {
        byte[] Now(int entry) => replacements.TryGetValue(entry, out var bytes) ? bytes : entryBytes(entry);
        if (!always && !Needed(Now, original, levels)) return 0;
        int changed = 0;
        foreach (var home in levels.Where(l => IsHomeworld(l.LevelId)))
        {
            byte[] overlay = Now(home.SourceWadEntry - 1).ToArray();
            if (!Patch(overlay, home.DisplayName)) continue;
            replacements[home.SourceWadEntry - 1] = overlay;
            changed++;
        }
        return changed;
    }
}
