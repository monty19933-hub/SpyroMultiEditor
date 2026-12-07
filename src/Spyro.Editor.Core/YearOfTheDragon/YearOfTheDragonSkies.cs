using System.Buffers.Binary;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Skies of the other games in Year of the Dragon levels, and Year of the Dragon's skies for the other games. A Year of
/// the Dragon level keeps its sky in its main ground file (sub-file 1 of its data entry), after the collision: the same block
/// Spyro 2 keeps (<see cref="Spyro2Sky"/>), so a Spyro 2 sky (or another Year of the Dragon level's) goes in as it is. The
/// level's sub-areas show the main area's sky (sub-file 1 stays loaded), so they take it too. A larger sky moves what the game
/// loads after the ground file (the area's models, then its objects), so it costs the level free memory; the level's entry is
/// re-laid out as the writer lays out any grown sub-file (<see cref="YearOfTheDragonLevelWriter"/>).</summary>
public static class YearOfTheDragonSkies
{
    /// <summary>Where the sky block lies in a level's main ground file (its length word) and how long it is.</summary>
    public static (int At, int Length) Locate(byte[] terrain, string name)
    {
        var textures = YearOfTheDragonLevelData.ReadTextures(terrain, 0, name, out int textureBytes);
        _ = textures;
        int kindBlock = textureBytes + YearOfTheDragonLevelData.Block(terrain, textureBytes, name);
        _ = YearOfTheDragonLevelData.ReadGroundKinds(terrain, kindBlock, name, out int kindBytes);
        for (int o = kindBlock + kindBytes; o + 16 <= terrain.Length; o += 4)
        {
            int size = BinaryPrimitives.ReadInt32LittleEndian(terrain.AsSpan(o)), n = BinaryPrimitives.ReadInt32LittleEndian(terrain.AsSpan(o + 8));
            if (n is < 1 or > 255 || BinaryPrimitives.ReadInt32LittleEndian(terrain.AsSpan(o + 12)) != 8 + 4 * n || size is < 32 or > 0x20000 || size % 4 != 0 || (long)o + size > terrain.Length || terrain[o + 7] != 0) continue;
            try { _ = Spyro2Sky.Decode(terrain.AsSpan(o, size).ToArray()); return (o, size); }
            catch (InvalidDataException) { }
        }
        throw new InvalidDataException($"{name}'s sky is not where the game keeps it.");
    }

    /// <summary>The sky block of a level's data entry (its main ground file's).</summary>
    public static byte[] Read(YearOfTheDragonLevel level, byte[] entry)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        var (at, length) = Locate(terrain, level.Name);
        return terrain.AsSpan(at, length).ToArray();
    }

    /// <summary>A level's sky from the user's disc, ready for another level to take.</summary>
    public static OtherGameSky Sky(YearOfTheDragonDisc disc, YearOfTheDragonLevel level) =>
        OtherGameSky.Of(OtherGameSky.YearOfTheDragon, level.Index, $"{level.Name} (Year of the Dragon)", Read(level, YearOfTheDragonLevels.ReadEntry(disc, level)));

    /// <summary>A level's data entry with its sky replaced by <paramref name="block"/>: the ground file keeps everything before
    /// and after its sky, moved by the difference; it keeps its stored size when the result fits (zeros after it, as the
    /// release's), else the entry is re-laid out (later sub-files move, with the table and the model registrations). Where the
    /// level lists which of its sky's parts are drawn from where, every part of the new sky is drawn from everywhere
    /// (<see cref="DrawEveryPart"/>).</summary>
    public static byte[] Replace(YearOfTheDragonLevel level, byte[] entry, byte[] block)
    {
        _ = Spyro2Sky.Decode(block);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        var (at1, size1) = subs[1];
        byte[] terrain = entry.AsSpan(at1, size1).ToArray();
        var (skyAt, skyLength) = Locate(terrain, level.Name);
        if (terrain.AsSpan(skyAt, skyLength).SequenceEqual(block)) return entry;
        int kept = YearOfTheDragonMemory.Kept(terrain);
        if (kept < skyAt + skyLength) throw new InvalidDataException($"{level.Name}'s ground file ends inside its sky.");
        int newKept = kept - skyLength + block.Length;
        byte[] newTerrain = new byte[Math.Max(size1, (newKept + 3) & ~3)];
        terrain.AsSpan(0, skyAt).CopyTo(newTerrain);
        block.CopyTo(newTerrain, skyAt);
        terrain.AsSpan(skyAt + skyLength, kept - skyAt - skyLength).CopyTo(newTerrain.AsSpan(skyAt + block.Length));
        var changed = new Dictionary<int, byte[]> { [1] = newTerrain };
        if (subs.Length > 2 && DrawEveryPart(entry.AsSpan(subs[2].Offset, subs[2].Size).ToArray()) is { } models) changed[2] = models;
        return YearOfTheDragonLevelWriter.Relayout(entry, subs, changed, level.Name);
    }

    /// <summary>The main area's model file (sub-file 2: [offset of its picture][block A, which sectors are drawn from where]
    /// [block B, which sky parts are drawn from where]…, read at 0x8002B3DC) with block B drawing every part from everywhere,
    /// at its own length (what follows stays where it was); null when the level draws every part anyway (block A or B empty:
    /// the game then culls nothing by place). Block B names the level's own sky's parts (a tree of 2,048-unit cells walked at
    /// 0x8002D0FC, setting one byte a part at 0x1F8003C0): with another sky the wrong parts would be left out (seen in the
    /// emulator: Sunny Villa hid 19 of Night Flight's 40 parts at its start).</summary>
    internal static byte[]? DrawEveryPart(byte[] models)
    {
        if (models.Length < 16) return null;
        int a = BinaryPrimitives.ReadInt32LittleEndian(models.AsSpan(4));
        if (a < 9 || a % 4 != 0 || 4L + a + 8 > models.Length) return null;
        int b = BinaryPrimitives.ReadInt32LittleEndian(models.AsSpan(4 + a));
        if (b < 9 || b % 4 != 0 || 4L + a + b > models.Length) return null;
        byte[] all = Spyro2TerrainCompiler.AllSkyParts();
        if (all.Length > b) return null;
        byte[] result = (byte[])models.Clone();
        result.AsSpan(4 + a + 4, b - 4).Clear();
        all.AsSpan(4).CopyTo(result.AsSpan(4 + a + 4));
        return result.AsSpan().SequenceEqual(models) ? null : result;
    }

    /// <summary>Where block B (the sky parts drawn from where) lies in the main area's model file and its length (null: none).</summary>
    public static (int At, int Length)? SkyPartsBlock(byte[] models)
    {
        if (models.Length < 16) return null;
        int a = BinaryPrimitives.ReadInt32LittleEndian(models.AsSpan(4));
        if (a < 4 || a % 4 != 0 || 4L + a + 8 > models.Length) return null;
        int b = BinaryPrimitives.ReadInt32LittleEndian(models.AsSpan(4 + a));
        return b < 4 || b % 4 != 0 || 4L + a + b > models.Length ? null : (4 + a, b);
    }

    /// <summary>The level's entry with the look's sky written (the entry as given when there is none).</summary>
    public static byte[] Apply(YearOfTheDragonLevel level, byte[] entry, OtherGameSky? sky) => sky == null ? entry : Replace(level, entry, sky.Bytes());

    /// <summary>Why the level can't take <paramref name="sky"/> with its other edits (no memory for it; null: it can).
    /// <paramref name="foreign"/>: the other games' discs, for a level holding their objects (without them such a level is
    /// refused for want of them, not for its sky).</summary>
    public static string? Refusal(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, IEnumerable<YotdAreaEdits> edits, OtherGameSky sky, YotdForeignSources? foreign = null)
    {
        try { _ = YearOfTheDragonExport.WriteLevel(disc, level, edits, sky, foreign); return null; }
        catch (InvalidDataException e) { return e.Message; }
    }

    /// <summary>Gives the level another game's sky (null: back to its own).</summary>
    public static void SetSky(YotdEdits edits, YearOfTheDragonLevel level, OtherGameSky? sky)
    {
        if (sky != null) _ = sky.Bytes();
        edits.Look(level).Sky = sky is { Game: OtherGameSky.YearOfTheDragon } own && own.Level == level.Index ? null : sky;
        edits.TidyLooks();
    }
}
