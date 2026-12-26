using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>A homeworld's doorways each with a look of their own, by the level behind them (owner, 2026-12-22: "In homeworlds,
/// Portal variety can be enhanced a bit"). Before, a homeworld of Spyro 2 or Year of the Dragon had the same gable in the same
/// stone at every doorway, and one of Spyro the Dragon the same arch. The shape, the colour of the stone and, where one of the
/// games' own arches suits it (<see cref="RealArches"/>), the arch follow the look of the level the doorway leads to
/// (<see cref="RandomLevelOptions.DoorwayLooks"/>); two doorways to levels of the same look still differ.</summary>
public static class DoorwayStyles
{
    /// <summary>The doorways as they were before 2026-12-22 (for the tests' pinned levels).</summary>
    [ThreadStatic] internal static bool Off;
    internal static bool On => !Off && TrueSpyro.On;

    /// <summary>The most doorways a homeworld has (Autumn Plains: ten).</summary>
    internal const int Most = 12;

    /// <summary>One doorway's look: its shape (of <see cref="DoorwayShapes.All"/>, or of <see cref="DoorwayShapes.Five"/> for the
    /// sequels' homeworlds), its size, and the colour its stone is painted under (128 grey: as it is).</summary>
    public sealed record Style(SceneryLook Look, DoorwayShape Shape, float Scale, ColorRgba Tint)
    {
        /// <summary>What the front and the sides of a made frame are painted under in this level's stone (<see cref="Greyed"/>).</summary>
        public ColorRgba Front { get; init; }
        public ColorRgba Sides { get; init; }
    }

    // ---- The level behind a doorway ----

    /// <summary>The levels behind a homeworld's doorways, in the doorways' order, as <see cref="RandomLevelOptions.DoorwayLooks"/>
    /// holds them: each level's place in its game and the key of its look ("11=stonehill|12=darkhollow").</summary>
    public static string Behind(IEnumerable<(int Place, string Look)> levels) => string.Join('|', levels.Select(l => FormattableString.Invariant($"{l.Place}={l.Look}")));

    /// <summary>The same with the looks a Random Game gave the levels it makes anew.</summary>
    public static string? WithLooks(string? behind, Func<int, string?> madeLook) => behind is not { Length: > 0 } ? behind : string.Join('|', behind.Split('|').Select(entry =>
        entry.Split('=', 2) is [var place, _] && int.TryParse(place, out int at) && madeLook(at) is { } look ? $"{place}={look}" : entry));

    /// <summary>The kinds of look behind the doorways, by doorway; <see cref="SceneryLook.None"/> where it is not known.</summary>
    internal static IReadOnlyList<SceneryLook> Looks(string? behind)
    {
        var known = behind is { Length: > 0 } ? behind.Split('|').Select(entry => LookOf(entry.Split('=', 2)[^1])).ToList() : [];
        return [.. Enumerable.Range(0, Most).Select(k => k < known.Count ? known[k] : SceneryLook.None)];
    }

    /// <summary>The kind of look of a level of any of the three games, by its look's key ("stonehill", "spyro2:glimmer",
    /// "yotd:sunnyvilla", a mix: its floors').</summary>
    internal static SceneryLook LookOf(string? key)
    {
        if (string.IsNullOrEmpty(key)) return SceneryLook.None;
        if (RandomLevelLooks.IsMixKey(key)) key = key[RandomLevelLooks.MixPrefix.Length..].Split('+')[0];
        if (Kinds.FirstOrDefault(k => k.Keys.Contains(key.ToLowerInvariant())) is { Keys: not null } kind) return kind.Look;
        return RandomLevelLooks.IsCrossKey(key) ? SceneryLook.None : SceneryPalette.LookOf(LevelThemes.Find(key)?.Key ?? key);
    }

    // The sequels' levels, and those of Spyro the Dragon's no random level takes its look from.
    private static readonly (SceneryLook Look, HashSet<string> Keys)[] Kinds =
    [
        (SceneryLook.Grassy, ["wildflight", "toasty", "spyro2:summerforest", "spyro2:fracturehills", "spyro2:roboticafarms", "yotd:sunrisespringhome", "yotd:sunrisespring", "yotd:sunnyvilla", "yotd:sheilasalp",
            "yotd:middaygardenhome", "yotd:middaygarden", "yotd:bambooterrace", "yotd:countryspeedway", "yotd:honeyspeedway"]),
        (SceneryLook.Dark, ["nightflight", "beastmakers", "metalhead", "gnastysworld", "gnastygnorc", "spyro2:crushsdungeon", "spyro2:gulpsoverlook", "spyro2:mysticmarsh", "spyro2:riptosarena",
            "yotd:buzzsdungeon", "yotd:spookyswamp", "yotd:spikesarena", "yotd:spidertown", "yotd:fireworksfactory", "yotd:midnightmountainhome", "yotd:midnightmountain", "yotd:hauntedtomb", "yotd:agent9slab", "yotd:sorceressslair", "yotd:bugbotfactory"]),
        (SceneryLook.Desert, ["doctorshemp", "gnastysloot", "spyro2:skelosbadlands", "spyro2:zephyr", "spyro2:scorch", "spyro2:shadyoasis", "spyro2:magmacone", "spyro2:canyonspeedway",
            "yotd:moltencrater", "yotd:sgtbyrdsbase", "yotd:scorchspit", "yotd:desertruins", "yotd:dinomines"]),
        (SceneryLook.Seaside, ["sunnyflight", "gnorccove", "spyro2:idolsprings", "spyro2:aquariatowers", "spyro2:sunnybeach", "spyro2:oceanspeedway", "spyro2:breezeharbor", "spyro2:dragonshores",
            "yotd:seashellshore", "yotd:crawdadfarm", "yotd:lostfleet", "yotd:starfishreef", "yotd:harborspeedway"]),
        (SceneryLook.Snowy, ["icyflight", "alpineridge", "blowhard", "spyro2:crystalglacier", "spyro2:icyspeedway", "spyro2:wintertundra", "yotd:icypeak", "yotd:frozenaltars", "yotd:bentleysoutpost"]),
        (SceneryLook.Magical, ["crystalflight", "jacques", "spyro2:glimmer", "spyro2:hurricos", "spyro2:cloudtemples", "spyro2:metropolis", "yotd:cloudspires", "yotd:mushroomspeedway",
            "yotd:crystalislands", "yotd:superbonusround"]),
        (SceneryLook.Castle, ["spyro2:colossus", "spyro2:autumnplains", "spyro2:metrospeedway", "yotd:enchantedtowers", "yotd:eveninglakehome", "yotd:eveninglake", "yotd:charmedridge"]),
    ];

    /// <summary>The kind of look of the level a piece of scenery was cut from.</summary>
    internal static SceneryLook LookOf(SceneryPiece piece) => LookOf(piece.Game switch
    {
        SceneryGame.Spyro2 => RandomLevelLooks.KeyFor(piece.LevelName),
        SceneryGame.YearOfTheDragon => RandomLevelLooks.YotdKeyFor(piece.LevelName),
        _ => piece.Level,
    });

    // ---- The looks ----

    /// <summary>The shapes that suit the look of the level behind, the likeliest first.</summary>
    private static (string Shape, double Weight)[] Shapes(SceneryLook look) => look switch
    {
        SceneryLook.Grassy => [("stone-arch", 4), ("wide-arch", 3), ("gable-gate", 2), ("tall-arch", 1)],
        SceneryLook.Dark => [("pointed-arch", 4), ("gable-gate", 3), ("hex-gate", 2), ("slanted-gate", 1)],
        SceneryLook.Desert => [("slanted-gate", 5), ("square-gate", 3), ("wide-arch", 1)],
        SceneryLook.Seaside => [("wide-arch", 3), ("round-ring", 3), ("square-gate", 2), ("stone-arch", 1)],
        SceneryLook.Snowy => [("hex-gate", 4), ("tall-arch", 3), ("pointed-arch", 2), ("slanted-gate", 1)],
        SceneryLook.Magical => [("round-ring", 5), ("pointed-arch", 2), ("hex-gate", 2)],
        SceneryLook.Castle => [("castle-gate", 5), ("square-gate", 2), ("tall-arch", 2), ("pointed-arch", 1)],
        _ => [("stone-arch", 1), ("wide-arch", 1), ("tall-arch", 1), ("gable-gate", 1), ("square-gate", 1), ("hex-gate", 1), ("pointed-arch", 1), ("round-ring", 1), ("slanted-gate", 1)],
    };

    /// <summary>The colour the stone is painted under: moss, dusk, sand, bleached wood, ice, violet, grey.</summary>
    internal static ColorRgba Tint(SceneryLook look) => look switch
    {
        SceneryLook.Grassy => new(124, 140, 104),
        SceneryLook.Dark => new(96, 88, 124),
        SceneryLook.Desert => new(164, 128, 84),
        SceneryLook.Seaside => new(152, 148, 124),
        SceneryLook.Snowy => new(132, 156, 184),
        SceneryLook.Magical => new(152, 108, 172),
        SceneryLook.Castle => new(120, 122, 132),
        _ => new(128, 128, 128),
    };

    /// <summary>Each doorway's look in turn: a shape of the look behind it, those already used less likely, so doorways side by
    /// side seldom share one; the same look's second doorway a little lighter or darker.</summary>
    internal static IReadOnlyList<Style> For(IReadOnlyList<SceneryLook> looks, bool five, LevelRandom rnd)
    {
        List<Style> styles = [];
        foreach (var look in looks)
        {
            var from = Shapes(look).Select(s => (Shape: five ? DoorwayShapes.FindFive("five-" + s.Shape) : DoorwayShapes.Find(s.Shape), s.Weight)).Where(s => s.Shape != null)
                .Select(s => (Shape: s.Shape!, Weight: s.Weight / (1 + 5.0 * styles.Count(u => u.Shape.Id == s.Shape!.Id)) * (styles.Count > 0 && styles[^1].Shape.Id == s.Shape!.Id ? 0.05 : 1))).ToList();
            var shape = rnd.Pick<DoorwayShape>(from);
            double light = 1 + 0.12 * (styles.Count(u => u.Look == look) % 3 switch { 0 => 0, 1 => 1, _ => -1 });
            var tint = Tint(look);
            styles.Add(new(look, shape, (float)(Math.Round((0.9 + 0.25 * rnd.NextDouble()) * 20) / 20), new(Lit(tint.R, light), Lit(tint.G, light), Lit(tint.B, light))));
        }
        return styles;
    }

    private static byte Lit(byte value, double by) => (byte)Math.Clamp(Math.Round(value * by), 0, 255);

    /// <summary>What a stone is painted under to look grey, as light as it was, where it has a strong colour of its own (a level
    /// all of green rock: a doorway in it was lost against the cliff); 128 grey for one that has not.</summary>
    internal static ColorRgba Greyed(ColorRgba? stone)
    {
        if (stone is not { } c || TextureCoherence.Lab(c) is var lab && Math.Sqrt(lab.A * lab.A + lab.B * lab.B) < 20) return new(128, 128, 128);
        double light = 0.3 * c.R + 0.59 * c.G + 0.11 * c.B;
        byte By(byte channel) => (byte)Math.Clamp(Math.Round(128 * light / Math.Max((byte)1, channel)), 48, 240);
        return new(By(c.R), By(c.G), By(c.B));
    }

    /// <summary>A colour painted under another (128 grey leaves it as it is).</summary>
    internal static ColorRgba Under(ColorRgba shade, ColorRgba tint) => new((byte)Math.Clamp(shade.R * tint.R / 128, 0, 255), (byte)Math.Clamp(shade.G * tint.G / 128, 0, 255),
        (byte)Math.Clamp(shade.B * tint.B / 128, 0, 255), shade.A);

    /// <summary>How wide at the foot and how high the release's doorway to a level is (measured on the discs, 2026-12-22): an arch
    /// that is to stand round it is brought to that size (<see cref="RealArches.Sized"/>). Spyro 2's are all alike but the one
    /// to Winter Tundra's last level.</summary>
    internal static (double Width, double Height) SizeOf(string? behind, int doorway, bool yearOfTheDragon)
    {
        var entries = behind is { Length: > 0 } ? behind.Split('|') : [];
        int level = doorway < entries.Length && int.TryParse(entries[doorway].Split('=')[0], out int at) ? at : -1;
        // (Since 2026-12-25 as wide as the release's openings are over most of their height, not at their foot, and none so small that
        // it is lost on its platform: DoorwayShapes.Sized.)
        if (DoorCourt.On)
            return yearOfTheDragon ? YearOfTheDragonSizes.GetValueOrDefault(level, (128, 144)) is var (wide, high) ? (Math.Max(128, wide), Math.Max(144, high)) : default : level == 27 ? (170, 250) : (132, 172);
        return yearOfTheDragon ? YearOfTheDragonSizes.GetValueOrDefault(level, (128, 144)) : level == 27 ? (106, 244) : (92, 163);
    }

    private static readonly Dictionary<int, (double Width, double Height)> YearOfTheDragonSizes = new()
    {
        [1] = (128, 144), [2] = (128, 144), [3] = (128, 144), [4] = (128, 144), [5] = (159, 224), [6] = (96, 96),
        [10] = (145, 153), [11] = (128, 123), [12] = (65, 116), [13] = (128, 144), [14] = (100, 109), [15] = (79, 112),
        [19] = (166, 224), [20] = (144, 173), [21] = (128, 160), [22] = (168, 223), [23] = (120, 221), [24] = (112, 131),
        [28] = (133, 173), [29] = (128, 141), [30] = (133, 173), [31] = (133, 175), [32] = (103, 135), [33] = (96, 112), [36] = (133, 173),
    };
}
