using System.Collections.Concurrent;

namespace Spyro.Editor.Core.Sky;

/// <summary>Spyro the Dragon's 35 level skies for the other two games: each read from the user's Spyro the Dragon disc (the
/// project's own) and turned into Spyro 2's and Year of the Dragon's sky layout (<see cref="Spyro1SkyConvert"/>), kept as an
/// <see cref="OtherGameSky"/> ("spyro1:&lt;n&gt;", n the level's place in the game's order, Artisans 0 … Gnasty's Loot 34), so
/// Look › Sky, random levels in a Spyro the Dragon look and Random Game give a Spyro 2 or Year of the Dragon level one. Each
/// sky is turned once per disc (a second or so) and then kept in memory.</summary>
public static class Spyro1Skies
{
    /// <summary>A Spyro the Dragon level with a sky: its place in the game's order, its look key, name and data entry.</summary>
    public sealed record Level(int Index, string Key, string Name, int WadEntry);

    public static IReadOnlyList<Level> All { get; } =
    [
        .. new (string Key, string Name)[]
        {
            ("artisans", "Artisans"), ("stonehill", "Stone Hill"), ("darkhollow", "Dark Hollow"), ("townsquare", "Town Square"),
            ("toasty", "Toasty"), ("sunnyflight", "Sunny Flight"), ("peacekeepers", "Peace Keepers"), ("drycanyon", "Dry Canyon"),
            ("clifftown", "Cliff Town"), ("icecavern", "Ice Cavern"), ("doctorshemp", "Doctor Shemp"), ("nightflight", "Night Flight"),
            ("magiccrafters", "Magic Crafters"), ("alpineridge", "Alpine Ridge"), ("highcaves", "High Caves"), ("wizardpeak", "Wizard Peak"),
            ("blowhard", "Blowhard"), ("crystalflight", "Crystal Flight"), ("beastmakers", "Beast Makers"), ("terracevillage", "Terrace Village"),
            ("mistybog", "Misty Bog"), ("treetops", "Tree Tops"), ("metalhead", "Metalhead"), ("wildflight", "Wild Flight"),
            ("dreamweavers", "Dream Weavers"), ("darkpassage", "Dark Passage"), ("loftycastle", "Lofty Castle"), ("hauntedtowers", "Haunted Towers"),
            ("jacques", "Jacques"), ("icyflight", "Icy Flight"), ("gnastysworld", "Gnasty's World"), ("gnorccove", "Gnorc Cove"),
            ("twilightharbor", "Twilight Harbor"), ("gnastygnorc", "Gnasty Gnorc"), ("gnastysloot", "Gnasty's Loot"),
        }.Select((l, i) => new Level(i, l.Key, l.Name, 10 + 2 * i))
    ];

    /// <summary>The level of a look key or name ("stonehill", "Stone Hill"); null: none.</summary>
    public static Level? Find(string? keyOrName) =>
        keyOrName == null ? null : All.FirstOrDefault(l => string.Equals(l.Key, keyOrName, StringComparison.OrdinalIgnoreCase) || string.Equals(l.Name, keyOrName, StringComparison.OrdinalIgnoreCase));

    /// <summary>The name a sky of the level goes by in lists and sentences.</summary>
    public static string NameOf(Level level) => $"{level.Name} (Spyro the Dragon)";

    private static readonly ConcurrentDictionary<(string Disc, long Length, DateTime Written, int Entry), OtherGameSky> Made = new();

    /// <summary>The level's sky from the user's Spyro the Dragon disc in the other games' layout. Throws
    /// <see cref="InvalidDataException"/> (in words) when the disc can't be read or the sky can't be turned.</summary>
    public static OtherGameSky Sky(string spyro1Disc, Level level)
    {
        if (string.IsNullOrEmpty(spyro1Disc) || !File.Exists(spyro1Disc))
            throw new InvalidDataException("It is read from your Spyro the Dragon (USA) disc, which this project can't find.");
        var info = new FileInfo(spyro1Disc);
        var key = (info.FullName, info.Length, info.LastWriteTimeUtc, level.WadEntry);
        if (Made.TryGetValue(key, out var made)) return made;
        byte[] block;
        try { block = LevelSkyResolver.Original(spyro1Disc, level.WadEntry) ?? throw new InvalidDataException($"{level.Name} has no sky on your Spyro the Dragon disc."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { throw new InvalidDataException($"{level.Name}'s sky could not be read from your Spyro the Dragon disc: {e.Message}"); }
        var sky = OtherGameSky.Of(OtherGameSky.Spyro1, level.Index, NameOf(level), Spyro1SkyConvert.ToSpyro2(block).Block);
        Made[key] = sky;
        return sky;
    }
}
