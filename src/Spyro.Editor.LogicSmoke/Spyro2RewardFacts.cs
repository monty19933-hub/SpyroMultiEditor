using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Where an all-new Spyro 2 game's placed rewards stand (Spyro2RewardGround, Spyro2Rewards.Place; source-free, on
/// made-up floors): Spyro 2's own shares (few on ledges, spread along the walk, off the start and the main way), the same
/// seed the same spots, and a reward with no spot by those rules easing them step by step — or, with no floor for it at
/// all, said (the Random Game then makes the level again from another seed); the placed talisman's look.</summary>
static class Spyro2RewardFacts
{
    static IEnumerable<(Vector3f, Vector3f, Vector3f, Spyro2ScatterFloor.Ground)> Square(float x0, float y0, float x1, float y1, float z)
    {
        for (float x = x0; x < x1; x += 250)
            for (float y = y0; y < y1; y += 250)
            {
                float xa = Math.Min(x + 250, x1), ya = Math.Min(y + 250, y1);
                yield return (new(x, y, z), new(xa, ya, z), new(xa, y, z), Spyro2ScatterFloor.Ground.Plain);
                yield return (new(x, y, z), new(x, ya, z), new(xa, ya, z), Spyro2ScatterFloor.Ground.Plain);
            }
    }

    static float Dist(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    public static void Check(Action<bool, string> check)
    {
        // A field 4,000 across with Spyro's start in a corner, and a small raised terrace (220 up) reached by steps of 44.
        var tris = Square(1000, 1000, 5000, 5000, 1000).ToList();
        for (int k = 0; k < 4; k++) tris.AddRange(Square(3800 + 100 * k, 4250, 3900 + 100 * k, 4450, 1044 + 44 * k));
        tris.AddRange(Square(4200, 4200, 4500, 4500, 1220));
        var start = new Vector3f(1300, 1300, 1000);
        var ground = new Spyro2RewardGround(new Spyro2ScatterFloor(tris), start, []);
        var spots = ground.Spots(4, 7, []);
        check(spots.Count == 4 && spots.All(s => s.Stage <= 1), $"Spyro 2 rewards: four rewards find spots by Spyro 2's own rules on an open field ({string.Join("; ", spots.Select(s => $"{s.At.X:0},{s.At.Y:0},{s.At.Z:0} {s.Where} s{s.Stage}"))})");
        check(spots.All(s => Dist(s.At, start) >= Spyro2Rewards.ClearOfStart) && spots.All(s => spots.All(t => t == s || Dist(s.At, t.At) >= Spyro2Rewards.Apart)),
            "Spyro 2 rewards: never near the start, and apart from each other");
        check(ground.Spots(4, 7, []).SequenceEqual(spots) && !ground.Spots(4, 8, []).SequenceEqual(spots), "Spyro 2 rewards: the same seed gives the same spots, another seed others");
        var profile = spots.Select(s => ground.Floor.Under(s.At, 8, 40) is { } p ? ground.Spot(p) : null).ToList();
        check(profile.All(p => p is { OnWay: false, NearStart: false, Depth: >= Spyro2RewardGround.MinDepth }), "Spyro 2 rewards: off the main way, past the first fifth of the walk");
        // A generated side-path landmark attracts a reward on the playable floor.
        var nook = new Vector3f(2416, 4656, 1000);
        var guided = ground.Spots(4, 7, [], landmarks: [new("end", nook, nook, 2)]);
        check(guided.Count == 4 && guided.Any(s => Dist(s.At, nook) < 100 && s.At.Z == nook.Z),
            "Spyro 2 rewards: a planned side-path end gets a reward on the same floor");
        var upper = Square(1000, 1000, 2400, 2400, 1000);
        var lower = Square(2400, 1000, 4200, 2400, 750);
        var drop = new Spyro2ScatterFloor(upper.Concat(lower).ToList());
        var trap = new Vector3f(3216, 1712, 750);
        var safe = new Spyro2RewardGround(drop, start, [], requireReturn: true);
        check(new Spyro2RewardGround(drop, start, []).Survey.Order.Any(c => drop.Point(c).Z == trap.Z),
            "Spyro 2 rewards: the lower floor is reachable across a one-way drop");
        var safeSpots = safe.Spots(2, 7, [], landmarks: [new("end", trap, trap, 3)]);
        check(safeSpots.Count == 2 && safeSpots.All(s => s.At.Z > trap.Z),
            "Spyro 2 rewards: a landmark beyond a one-way drop keeps the reward on returnable ground");

        // Over many seeds: about one in four on the terrace or its steps (a ledge), the rest on the field (measured: 24%).
        int ledges = 0, all = 0;
        for (int seed = 0; seed < 60; seed++)
            foreach (var s in ground.Spots(3, seed, []))
            {
                all++;
                if (ground.Floor.Under(s.At, 8, 40) is { } p && ground.Spot(p).Ledge) ledges++;
            }
        check(all == 180 && ledges >= 180 * 0.12 && ledges <= 180 * 0.36, $"Spyro 2 rewards: about one in four on a ledge, as Spyro 2's own ({ledges} of {all})");
        check(Spyro2RewardGround.DepthAt(0) == Spyro2RewardGround.DepthSpread[0].Depth && Spyro2RewardGround.DepthAt(0.5) == 0.6 && Spyro2RewardGround.DepthAt(1) == 0.95, "Spyro 2 rewards: the depths spread as measured");
        // Things in the way: a spot is never on another object.
        var crate = new Spyro2Object(500, 200, spots[0].At, 0, new byte[Spyro2Object.RecordBytes]);
        var around = ground.Spots(4, 7, [crate]);
        check(around.All(s => Dist(s.At, crate.Position) >= Spyro2Rewards.ClearOfObjects), "Spyro 2 rewards: never on top of another object");

        int enemyClass = Spyro2Classes.All.First(c => c.Category == Spyro2ClassCategory.Enemy).Id;
        var guard = new Spyro2Object(501, enemyClass, nook, 0, new byte[Spyro2Object.RecordBytes]);
        var scenes = ground.Spots(3, 7, [guard], landmarks: [new("end", nook, nook, 2)], forCutscene: true);
        check(scenes.Count == 3 && scenes.All(s => Dist(s.At, guard.Position) >= 500),
            "Spyro 2 rewards: an open, guarded landmark gives way to a quiet spot for a rescue or hatch");

        // Four side ways from one room: each reward has one of its own, none lies by the level's end, and only a fourth reward beside
        // the end's own way has to share.
        var star = Square(2600, 2600, 3400, 3400, 1000).ToList();
        (int X, int Y)[] arms = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        foreach (var (x, y) in arms)
        {
            int cx = 3000 + 1150 * x, cy = 3000 + 1150 * y, ex = 3000 + 2150 * x, ey = 3000 + 2150 * y;
            star.AddRange(x != 0 ? Square(cx - 760, 2880, cx + 760, 3120, 1000) : Square(2880, cy - 760, 3120, cy + 760, 1000));
            star.AddRange(Square(ex - 420, ey - 420, ex + 420, ey + 420, 1000));
        }
        var crossing = new Spyro2RewardGround(new Spyro2ScatterFloor(star), new Vector3f(3000, 3000, 1000), []);
        int Arm(Vector3f p) => Array.FindIndex(arms, a => (p.X - 3000) * a.X + (p.Y - 3000) * a.Y > 900);
        var wayOut = new Spyro2Object(502, Spyro2RewardGround.ExitClass, new Vector3f(5150, 3000, 1000), 0, new byte[Spyro2Object.RecordBytes]);
        bool own = true, clear = true, shared = true;
        for (int seed = 1; seed <= 12; seed++)
        {
            var three = crossing.Spots(3, seed, [wayOut]);
            own &= three.Count == 3 && three.Select(s => Arm(s.At)).Distinct().Count() == 3 && three.All(s => Arm(s.At) >= 0);
            clear &= three.All(s => Dist(s.At, wayOut.Position) > 700);
            shared &= crossing.Spots(5, seed, [wayOut]).Count == 5;
        }
        check(own, "Spyro 2 rewards: with a side way for each, no two lie in the same one");
        check(clear, "Spyro 2 rewards: none lies by the level's end");
        check(shared, "Spyro 2 rewards: more rewards than side ways still all find a spot");
        var again = crossing.Spots(3, 5, [wayOut]);
        check(crossing.Spots(3, 99, [wayOut], kept: [.. again.Select(s => s.At)]).Select(s => s.At).SequenceEqual(again.Select(s => s.At)),
            "Spyro 2 rewards: the places kept free for them when the level was arranged are the ones they get");

        // No spot by the rules: a small yard (everything near the start) eases them step by step and still finds one.
        var yard = new Spyro2RewardGround(new Spyro2ScatterFloor(Square(1000, 1000, 1800, 1800, 500).ToList()), new Vector3f(1400, 1400, 500), []);
        var eased = yard.Spots(2, 3, []);
        check(eased.Count == 2 && eased.All(s => s.Stage == Spyro2RewardGround.Stages.Length - 1) && eased.All(s => Dist(s.At, new Vector3f(1400, 1400, 500)) >= Spyro2Rewards.ClearOfStart / 2),
            $"Spyro 2 rewards: in a small yard (no spot off the start) the rules are eased and the rewards still stand ({string.Join("; ", eased.Select(s => $"{s.Where} s{s.Stage}"))})");
        // No floor for it at all: said, nothing placed (the Random Game makes the level again from another seed).
        var tiny = new Spyro2RewardGround(new Spyro2ScatterFloor(Square(1000, 1000, 1250, 1250, 500).ToList()), new Vector3f(1100, 1100, 500), []);
        var edits = new Spyro2LevelEdits { Level = 5 };
        var (placed, noRoom) = Spyro2Rewards.Place(Spyro2Levels.All[5], edits, [], tiny, ["aquariatowers.talisman", "aquariatowers.orb1"], 1);
        check(placed.Count == 0 && noRoom.Order().SequenceEqual(["aquariatowers.orb1", "aquariatowers.talisman"]) && Spyro2Rewards.Placed(Spyro2Levels.All[5], edits).Count == 0,
            "Spyro 2 rewards: with no floor for them at all the rewards are said, not placed");
        var (onField, none) = Spyro2Rewards.Place(Spyro2Levels.All[5], edits, [], ground, ["aquariatowers.talisman", "aquariatowers.orb1"], 1);
        check(onField.Count == 2 && none.Count == 0 && Spyro2Rewards.Placed(Spyro2Levels.All[5], edits).Order().SequenceEqual(["aquariatowers.orb1", "aquariatowers.talisman"]),
            "Spyro 2 rewards: on a level with room they are placed (the talisman and the orb)");

        // The placed talisman's look: the level's own picture from the Guidebook as a card; a page without one is none.
        var pages = new byte[(Spyro2TalismanModel.PageBytes) * 3];
        int at = 2 * Spyro2TalismanModel.PageBytes;
        void Half(int x, int y, ushort v) { pages[at + (y * Spyro2TalismanModel.PageWidth + x) * 2] = (byte)v; pages[at + (y * Spyro2TalismanModel.PageWidth + x) * 2 + 1] = (byte)(v >> 8); }
        Half(1, Spyro2TalismanModel.PaletteRow, 0x7C1F); Half(2, Spyro2TalismanModel.PaletteRow, 0x03FF);
        for (int y = 8; y < 40; y++)
            for (int x = 8; x < 56; x += 2) Half(Spyro2TalismanModel.PictureX + x / 2, y, (ushort)(x < 32 ? 0x0101 : 0x0202));
        var picture = Spyro2TalismanModel.Picture(pages, 1);
        check(picture is not null && picture[0] == 0 && picture[10 * 64 + 10] == 0x7C1F && picture[10 * 64 + 40] == 0x03FF, "Spyro 2 talisman: the picture is read from its Guidebook page (level + 1), see-through round it");
        check(Spyro2TalismanModel.Picture(pages, 0) is null, "Spyro 2 talisman: a page without a talisman gives none");
        var (texels, palette) = Spyro2TalismanModel.FourBit(picture!);
        check(palette[0] == 0 && palette.Skip(1).Count(c => c != 0) == 2 && (texels[(10 * 64 + 10) / 2] & 15) != 0 && texels[0] == 0, "Spyro 2 talisman: brought down to 4-bit texels, index 0 see-through");
        var spec = Spyro2TalismanModel.Spec(picture!, (cx, cy) => (9, cx * 8, cy * 8), 0x7800);
        var ys = spec.Animations[0].Frames[0].Select(v => v.Y).ToList();
        var zs = spec.Animations[0].Frames[0].Select(v => v.Z).ToList();
        check(spec.Faces.Count == 2 * 6 * 4 && spec.Faces.All(f => f.TwoSided && f.Texture is not null) && spec.FarColours?.Count == 3 * spec.Faces.Count,
            "Spyro 2 talisman: a two-sided square for each 8 x 8 cell holding the picture, far colours of its own");
        check(ys.Max() - ys.Min() <= Spyro2TalismanModel.Width && zs.Max() <= 0 && zs.Min() >= -Spyro2TalismanModel.Height && spec.Animations[0].Frames[0].All(v => v.X == 0),
            "Spyro 2 talisman: an upright card standing on its origin, within its size");

        // On a random level's ground: the same talisman small on a plate of the land's theme, told by the land's name.
        var themes = Enum.GetValues<Spyro2ThemedTalisman.Theme>();
        var made = Spyro.Editor.Core.Generation.LevelThemes.All.SelectMany(t => t.Adjectives.SelectMany(a => t.Nouns.Select(n => Spyro2ThemedTalisman.Of($"a random level ({a} {n}, seed -5)")))).ToList();
        check(made.All(t => t != null) && made.Distinct().Count() == themes.Length && Spyro2ThemedTalisman.Of("a random level (SNOWY PASS, seed 956227834)") == Spyro2ThemedTalisman.Theme.Ice
            && Spyro2ThemedTalisman.Of("a random level (MOSSY BOG, seed 1)") == Spyro2ThemedTalisman.Theme.Swamp && Spyro2ThemedTalisman.Of("Spyro the Dragon's Dark Hollow") == null && Spyro2ThemedTalisman.Of(null) == null,
            $"Spyro 2 themed talisman: every random level's name tells its theme ({made.Distinct().Count()} themes), other grounds keep the game's talisman");
        var pattern = Enumerable.Range(0, 1024).Select(i => (i / 32 / 4 + i % 32 / 4) % 2 * 1f).ToArray();
        var worn = themes.Select(t => Spyro2ThemedTalisman.Make(picture!, t, pattern)).ToList();
        check(worn.All(w => w.Length == picture!.Length && w_Colours(w) >= 6) && worn.All(w => new[] { 0, 63, 47 * 64, 48 * 64 - 1 }.All(i => w[i] == 0) && w_Filled(w) is > 500 and < 2300),
            $"Spyro 2 themed talisman: a plate with the talisman on it, see-through round it ({string.Join(", ", worn.Select(w => $"{w_Filled(w)} texels in {w_Colours(w)} colours"))})");
        static int w_Colours(ushort[] w) => Spyro2TalismanModel.FourBit(w).Palette.Skip(1).Count(c => c != 0);
        static int w_Filled(ushort[] w) => w.Count(c => (c & 0x7FFF) != 0);
        check(themes.SelectMany((_, a) => Enumerable.Range(a + 1, themes.Length - a - 1).Select(b => Enumerable.Range(0, picture!.Length).Count(i => (worn[a][i] & 0x7FFF) != 0 != ((worn[b][i] & 0x7FFF) != 0)))).Min() >= 60,
            "Spyro 2 themed talisman: no two themes' plates of one shape");
        // (The page's own 15 greys for the hollow.)
        int greys = at + (Spyro2TalismanModel.HollowPaletteRow * Spyro2TalismanModel.PageWidth + Spyro2TalismanModel.HollowPaletteX) * 2;
        for (int i = 1; i < 16; i++) { int g = 12 + i; BitConverter.TryWriteBytes(pages.AsSpan(greys + 2 * i), (ushort)(g | g << 5 | g << 10)); }
        var guide = Spyro2ThemedTalisman.WithTalismans(pages, new Dictionary<int, ushort[]> { [1] = worn[4] });
        bool only = Enumerable.Range(0, pages.Length / 2).All(i => pages[2 * i] == guide[2 * i] && pages[2 * i + 1] == guide[2 * i + 1] || 2 * i >= at && 2 * i < at + Spyro2TalismanModel.PageBytes && (2 * i - at) / 2 is var h
            && (h / 256 == Spyro2TalismanModel.PaletteRow || h / 256 < 48 && h % 256 is >= Spyro2TalismanModel.PictureX and < Spyro2TalismanModel.PictureX + 32 or >= Spyro2TalismanModel.HollowX and < Spyro2TalismanModel.HollowX + 16));
        check(only && Spyro2TalismanModel.Picture(guide, 1)!.SequenceEqual(worn[4]), "Spyro 2 themed talisman: its Guidebook page shows it, nothing else of the page changed");
        int Grey(int x, int y) => BitConverter.ToUInt16(guide, at + (y * Spyro2TalismanModel.PageWidth + Spyro2TalismanModel.HollowX + x / 4) * 2) >> 4 * (x & 3) & 15;
        var inside = Enumerable.Range(0, 64 * 48).Where(i => worn[4][i] != 0).ToList();
        check(Enumerable.Range(0, 64 * 48).All(i => Grey(i % 64, i / 64) != 0 == (worn[4][i] != 0)) && inside.Select(i => Grey(i % 64, i / 64)).Distinct().Count() >= 6
            && inside.Where(i => i % 64 > 38 && i / 64 < 20).Average(i => Grey(i % 64, i / 64)) < inside.Where(i => i % 64 < 26 && i / 64 > 28).Average(i => Grey(i % 64, i / 64)) - 1,
            "Spyro 2 themed talisman: until the player has it, the page shows its hollow, of the same outline and lit from the upper right side's shadow to the lower left's light");
        // The pause screen's pair, in the level's data after its texture memory.
        const int panel = 0x80800; byte[] level = new byte[0x90000]; Random dice = new(5); dice.NextBytes(level);
        int Place(int x, int y) => panel + (y * 192 + x) * 2;
        for (int i = 0; i < 16; i++) { BitConverter.TryWriteBytes(level.AsSpan(Place(160 + i, 60)), (ushort)((10 + i / 2) | (11 + i / 2) << 5 | (15 + i / 2) << 10)); }
        for (int y = 0; y < 32; y++) for (int x = 0; x < 10; x++) { int shade = 2 + x / 2; BitConverter.TryWriteBytes(level.AsSpan(Place(182 + x, y)), (ushort)(shade * 0x1111)); }
        var paused = Spyro2ThemedTalisman.OnPauseScreen(level, picture!, Spyro2ThemedTalisman.Theme.Ice, pattern);
        bool Theirs(int at) { int h = (at - panel) / 2, x = h % 192, y = h / 192; return at >= panel && (y < 32 && x is >= 172 and < 192 || y is 60 or 61 && x is >= 160 and < 176); }
        int Small(int u, int row, int x, int y) => BitConverter.ToUInt16(paused, Place(160 + (BitConverter.ToUInt16(paused, Place(128 + (u + x) / 4, y)) >> 4 * (u + x & 3) & 15), row));
        var had = Enumerable.Range(0, 40 * 32).Select(i => Small(176, 61, i % 40, i / 40)).ToList(); var bare = Enumerable.Range(0, 40 * 32).Select(i => Small(216, 60, i % 40, i / 40)).ToList();
        check(Enumerable.Range(0, level.Length).All(i => level[i] == paused[i] || Theirs(i)) && had.All(c => c != 0) && bare.All(c => c != 0) && had.Distinct().Count() >= 10
            && new[] { 0, 39, 31 * 40, 32 * 40 - 1 }.All(i => Math.Abs((had[i] & 31) - (bare[i] & 31)) <= 2) && Enumerable.Range(0, had.Count).Count(i => had[i] != bare[i]) is > 300 and < 1200,
            "Spyro 2 themed talisman: the pause screen shows its hollow and it on the panel's own colour, nothing else of the level's data changed");
    }
}
