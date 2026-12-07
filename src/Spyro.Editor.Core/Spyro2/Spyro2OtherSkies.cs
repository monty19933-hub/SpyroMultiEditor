using Spyro.Editor.Core.Sky;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Skies of the other games in Spyro 2 levels (Look › Sky on the Spyro 2 tab, and random levels in a Year of the
/// Dragon look). Year of the Dragon keeps a level's sky in the same layout as Spyro 2 (<see cref="Spyro2Sky"/>), so its block
/// goes into the Spyro 2 level's terrain file as it is (<see cref="Spyro2Sky.Replace"/>), exactly as another Spyro 2 level's
/// sky does: a larger sky costs the level free memory, and one the level has no memory for is refused.</summary>
public static class Spyro2OtherSkies
{
    /// <summary>The level's data entry with another game's sky, with the memory check.</summary>
    public static byte[] Entry(Spyro2Disc disc, Spyro2Level level, byte[] entry, OtherGameSky sky)
    {
        byte[] block = sky.Bytes();
        byte[] result = Spyro2Sky.Replace(level, entry, block);
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, result);
        if (room < Spyro2LevelWriter.MemoryMargin)
        {
            int own = Spyro2Sky.Read(level, entry).Bytes;
            int before = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, entry);
            throw new InvalidDataException($"{level.Name} has no memory for the sky of {sky.Name}: it is {block.Length - own:N0} bytes larger than {Spyro2LookWriter.Possessive(level.Name)} own and the level leaves only {Math.Max(0, before - Spyro2LevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Choose a smaller sky.");
        }
        return result;
    }

    /// <summary>Gives the level another game's sky (null: back to its own sky; a Spyro 2 level's sky is <see cref="Spyro2LookEditing.SetSky"/>).</summary>
    public static void SetSky(Spyro2Edits all, Spyro2Level level, OtherGameSky? sky)
    {
        if (sky != null) _ = sky.Bytes();
        var look = all.For(level).EnsureLook();
        look.OtherSky = sky;
        look.SkyFrom = null;
        if (look.IsEmpty) all.For(level).Look = null;
    }

    /// <summary>The sky of another game the level shows with the edits (null: a Spyro 2 level's).</summary>
    public static OtherGameSky? SkyOf(Spyro2Edits all, Spyro2Level level) => all.Find(level.Index)?.Look?.OtherSky;

    /// <summary>A Year of the Dragon level's sky kept in the editor's cache of its looks (editor-cache/yotd-looks, made from the
    /// user's disc: <c>s3-LL.s2sky</c>), for a random level in that look; null when it isn't there.</summary>
    public static OtherGameSky? FromYotdCache(string? path, int yotdLevel, string yotdName)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try { return OtherGameSky.Of(OtherGameSky.YearOfTheDragon, yotdLevel, $"{yotdName} (Year of the Dragon)", File.ReadAllBytes(path)); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>A Spyro 2 level's sky from the user's disc, for a Year of the Dragon level to take.</summary>
    public static OtherGameSky Sky(Spyro2Disc disc, Spyro2Level level) =>
        OtherGameSky.Of(OtherGameSky.Spyro2, level.Index, $"{level.Name} (Spyro 2)", Spyro2Sky.Read(disc, level).Block);
}
