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
        check(spots.Count == 4 && spots.All(s => s.Stage == 0), $"Spyro 2 rewards: four rewards find spots by Spyro 2's own rules on an open field ({string.Join("; ", spots.Select(s => $"{s.At.X:0},{s.At.Y:0},{s.At.Z:0} {s.Where} s{s.Stage}"))})");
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
    }
}
