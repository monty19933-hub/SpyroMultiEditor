using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A homeworld's doorways each with the look of the level behind it (<see cref="DoorwayStyles"/>, 2026-12-22), checked
/// without the discs: every shape keeps the release doorway's width at the foot and its height, holds all of its opening
/// and is one the games can draw; an arch made to the doorway's size leaves that way through clear; the looks are those of
/// the levels behind, a Random Game's dealt ones included. Part of the "branches" part (after the arches).</summary>
internal static class DoorwayStyleCases
{
    internal static void Run(LevelCatalog catalog, SceneryPiece arch, SceneryLibrary library, PictureCarriers carriers, Action<bool, string> check)
    {
        // 1. The shapes, at the size of every doorway of the two games.
        var homes = Spyro2Levels.All.Where(l => Spyro2Homeworlds.DoorwayCount(l) > 0 && !l.IsExtraPlace).Select(l => (l.Name, Behind: Spyro2Homeworlds.Behind(l), Doors: Spyro2Homeworlds.DoorwayCount(l), Yotd: false))
            .Concat(YearOfTheDragonLevels.All.Where(l => YearOfTheDragonTerrainCompiler.DoorwayCount(l) > 0).Select(l => (l.Name, Behind: YearOfTheDragonHomeworlds.Behind(l), Doors: YearOfTheDragonTerrainCompiler.DoorwayCount(l), Yotd: true))).ToList();
        var sizes = homes.SelectMany(h => Enumerable.Range(0, h.Doors).Select(k => DoorwayStyles.SizeOf(h.Behind, k, h.Yotd))).Distinct().ToList();
        static YotdDoorway Release((double Width, double Height) s)
        {
            float foot = (float)s.Width / 2, top = (float)s.Height;
            return new YotdDoorway(0, 0, default, 0, 0, 0, [new(foot, 0, 0), new(foot * 1.3f, 0, top * 0.62f), new(0, 0, top), new(-foot * 1.3f, 0, top * 0.62f), new(-foot, 0, 0)]);
        }
        int wrong = 0, small = 0;
        foreach (var size in sizes)
        {
            var own = YearOfTheDragonTerrainCompiler.OpeningShape(Release(size));
            foreach (var shape in DoorwayShapes.Five)
            {
                var o = DoorwayShapes.Sized(shape, own).Opening;
                if (DoorwayShapes.Check(o) != null || o.Count != 5 || Math.Abs(o[0].U - o[4].U - size.Width) > 0.5 || Math.Abs(o[2].V - size.Height) > 0.5) wrong++;
                // (The doorway as it was, inside: its corners on the inner side of every edge.)
                foreach (var p in own.Opening)
                    for (int e = 0; e < 5; e++)
                    {
                        var a = o[e]; var b = o[(e + 1) % 5];
                        if ((b.U - a.U) * (p.V - a.V) - (b.V - a.V) * (p.U - a.U) < -0.01) { small++; break; }
                    }
            }
        }
        check(sizes.Count >= 10 && wrong == 0, $"doorway looks: every shape at every doorway's size has five points, its width at the foot and its height ({DoorwayShapes.Five.Count} shapes, {sizes.Count} sizes, {wrong} wrong)");
        check(small == 0, $"doorway looks: no doorway is narrower or lower anywhere than it was ({small} corners outside)");

        // 2. The levels behind the doorways.
        check(homes.Count == 7 && homes.All(h => h.Behind!.Split('|').Length == h.Doors) && Spyro2Homeworlds.Behind(Spyro2Levels.All[21])!.Split('|').Select(e => e.Split('=')[0]).SequenceEqual(["22", "23", "25", "26", "24", "27"]),
            "doorway looks: a level behind each doorway, Winter Tundra's speedway behind its fifth");
        check(homes.All(h => DoorwayStyles.Looks(h.Behind).Take(h.Doors).All(l => l != SceneryLook.None)), "doorway looks: each of those levels has a look");
        check(DoorwayStyles.WithLooks("1=spyro2:glimmer|2=spyro2:idolsprings", place => place == 2 ? "spyro2:wintertundra" : null) == "1=spyro2:glimmer|2=spyro2:wintertundra", "doorway looks: a new level's own look in its doorway's place");

        // 3. The looks: by the level behind, side by side seldom alike.
        SceneryLook[] looks = [SceneryLook.Snowy, SceneryLook.Snowy, SceneryLook.Desert, SceneryLook.Magical, SceneryLook.Grassy, SceneryLook.Dark, SceneryLook.Seaside];
        int alike = 0, pairs = 0; bool follow = true;
        for (long seed = 1; seed <= 60; seed++)
        {
            var styles = DoorwayStyles.For(looks, true, new LevelRandom(seed));
            follow &= styles.Select(s => s.Look).SequenceEqual(looks) && styles.All(s => DoorwayShapes.FindFive(s.Shape.Id) != null);
            for (int k = 1; k < styles.Count; k++) { pairs++; if (styles[k].Shape.Id == styles[k - 1].Shape.Id) alike++; }
        }
        check(follow && alike <= pairs / 20, $"doorway looks: by the level behind, neighbours seldom of one shape ({alike} of {pairs})");
        check(looks.Distinct().Select(DoorwayStyles.Tint).Distinct().Count() == looks.Distinct().Count(), "doorway looks: a colour for each look");

        // 4. An arch made to a doorway's size: the way under it is that wide over its lower half, and that high.
        var five = RealArches.Measure(arch, five: true);
        check(five != null && five.Shape.Opening.Count == 5 && Math.Abs(five.Clear.Width - 200) <= 24 && Math.Abs(five.Clear.Height - 240) <= 12, $"doorway arches: the way under a made-up arch measured ({five?.Clear.Width:0} by {five?.Clear.Height:0} of 200 by 240)");
        if (five != null)
        {
            foreach (var size in new[] { (Width: 92.0, Height: 163.0), (Width: 128.0, Height: 144.0) })
            {
                var fit = RealArches.Sized(five, size);
                var stood = fit == null ? [] : RealArches.Stand(fit, 5000, 4000, 600, 1, 0, "doorway arch 1").SelectMany(p => p.Corners).ToList();
                double foot = fit?.Shape.Opening[0].U ?? 0, inner = stood.Where(c => c.Z - 600 < size.Height * 0.8).Select(c => (double)Math.Abs(c.Y - 4000)).DefaultIfEmpty(0).Min();
                check(fit != null && inner >= size.Width / 2 - 2 && inner <= foot && foot < size.Width / 2 + 30 && fit.Shape.Height >= size.Height - 1 && DoorwayShapes.Check(fit.Shape.Opening) == null,
                    $"doorway arches: made to a doorway {size.Width:0} by {size.Height:0}, its way {2 * inner:0} wide, the opening's edge inside its stone ({2 * foot:0})");
            }
            check(RealArches.Sized(five, (40, 300)) == null, "doorway arches: none is stretched out of its shape");
        }
        // (The fronts and backs of its legs end 40 over the ground, as Misty Bog's do where they stood on blocks of their own.)
        var raised = arch with { Id = "s1:test:raised", Faces = [.. arch.Faces.Select(f => f.Corners.Select(c => c.Y).Distinct().Count() > 1 ? f : f with { Corners = [.. f.Corners.Select(c => c.Z > 0 ? c : c with { Z = 40 })] })] };
        check(ReferenceEquals(RealArches.Footed(arch), arch) && RealArches.Footed(raised) is { } footed && Math.Abs(footed.Faces.SelectMany(f => f.Corners).Min(c => c.Z) + 40) < 0.5, "doorway arches: one whose legs end in the air is let into the ground, others stay");

        // An arch painted with the level's own textures, its left half in the shade: a picture is one surface on both sides of the way.
        double split = arch.Faces.SelectMany(f => f.Corners).Average(c => c.Y);
        ColorRgba lit = new(150, 150, 150), dark = new(40, 40, 40);
        var shaded = arch with { Id = "s1:test:shaded", Faces = [.. arch.Faces.Select(f => f with { Picture = 0, Paint = [.. f.Corners.Select(_ => f.Corners.Average(c => c.Y) < split ? dark : lit)] })] };
        var surfaces = new Dictionary<SurfaceRole, ColorRgba> { [SurfaceRole.Brick] = new(150, 150, 150), [SurfaceRole.Rock] = new(40, 40, 40) };
        int Surfaces() => SceneryPalette.PaintedWith(shaded, surfaces, _ => new(128, 128, 128), timber: true)
            .Where(f => Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) <= 0.45).Select(f => f.Picture).Distinct().Count();
        int now1 = Surfaces(), was1; DoorwayStyles.Off = true; try { was1 = Surfaces(); } finally { DoorwayStyles.Off = false; }
        check(now1 == 1 && was1 == 2, $"doorway arches: one half in the shade, both painted alike ({now1} surface; by each face's own light {was1})");

        // 5. A homeworld of each sequel made with them, no arch and with the made-up one.
        foreach (var (host, index, yotd) in new[] { ("Summer Forest", 0, false), ("Sunrise Spring Home", 0, true) })
        {
            string behind = yotd ? YearOfTheDragonHomeworlds.Behind(YearOfTheDragonLevels.All[index])! : Spyro2Homeworlds.Behind(Spyro2Levels.All[index])!;
            int doors = behind.Split('|').Length;
            var options = new RandomLevelOptions { Seed = 8200, Style = LevelStyle.Valley, Size = LevelSize.Medium, Theme = "artisans", Doorways = doors + 1, DoorwayLooks = behind, ForGame = SceneryGame.Spyro2, SceneryHome = yotd ? SceneryGame.YearOfTheDragon : null, HostLevel = yotd ? null : host };
            var made = RandomLevelGenerator.Generate(options, catalog, null, compile: false);
            var spots = Spyro2Homeworlds.PlacesFor(made, doors + 1); int have = Math.Min(doors, spots.Count);
            var releases = Enumerable.Range(0, have).Select(k => Release(DoorwayStyles.SizeOf(behind, k, yotd)) with { Param = k }).ToList();
            var (scene, openings) = YearOfTheDragonTerrainCompiler.WithDoorways(made.Scene, releases, spots);
            bool sized = have >= 4 && openings.All(o => { var (w, h) = DoorwayStyles.SizeOf(behind, o.Key, yotd); var q = o.Value.Outline; return Math.Abs(Math.Sqrt(Math.Pow(q[0].X - q[4].X, 2) + Math.Pow(q[0].Y - q[4].Y, 2)) - w) <= 2 && Math.Abs(q[2].Z - q[0].Z - h) <= 1; });
            check(sized, $"doorway looks: {host}'s new doorways are as wide at the foot and as high as they are to be ({have})");
            check(made.DoorwayLooks.Take(have).Select(s => s.Look).SequenceEqual(DoorwayStyles.Looks(behind).Take(have)) && spots.Take(have).Select(s => (s.Shape, s.Tint)).Distinct().Count() >= Math.Min(4, have),
                $"doorway looks: {host}'s follow the levels behind them ({string.Join(", ", spots.Take(have).Select(s => s.Shape))})");
            DoorCourt.Off = true;
            try
            {
                // (Without their platforms: those change the ground round them.)
                var made2 = RandomLevelGenerator.Generate(options, catalog, null, compile: false);
                var (_, bare) = YearOfTheDragonTerrainCompiler.WithDoorways(made2.Scene, releases, Spyro2Homeworlds.PlacesFor(made2, doors + 1));
                DoorwayStyles.Off = true;
                var before = RandomLevelGenerator.Generate(options, catalog, null, compile: false);
                var (_, plain) = YearOfTheDragonTerrainCompiler.WithDoorways(before.Scene, releases, Spyro2Homeworlds.PlacesFor(before, doors + 1));
                check(before.DoorwayLooks.Count == 0 && before.Scene.Surfaces.Count == made2.Scene.Surfaces.Count && plain.All(o => bare.TryGetValue(o.Key, out var now) && now.At == o.Value.At && now.Heading == o.Value.Heading),
                    $"doorway looks: {host}'s ground, places and ways out are as without them");
            }
            finally { DoorwayStyles.Off = false; DoorCourt.Off = false; }
        }
        DoorCourtCases.Run(catalog, check);
        SetPieceCases.Run(catalog, check);
        var arched = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 8200, Style = LevelStyle.Valley, Size = LevelSize.Medium, Theme = "artisans", Doorways = 8, ForGame = SceneryGame.Spyro2, SceneryHome = SceneryGame.SpyroTheDragon, HostLevel = "Summer Forest", SceneryFrom = SceneryFrom.AllGames,
            DoorwayLooks = string.Join('|', Enumerable.Range(1, 7).Select(k => $"{k}={(k % 2 == 0 ? "artisans" : "spyro2:wintertundra")}")) }, catalog, carriers, compile: false, scenery: library);
        int stands = arched.Doorways.Count(d => d.Arch != null), twice = arched.Doorways.Select((d, k) => (d, k)).Count(x => x.d.Arch != null && x.k % 2 == 0);
        check(stands is 1 or 2 && twice == 0 && arched.Doorways.All(d => d.Arch == null == (d.Opening == null)) && arched.Doorways[^1].Arch == null, $"doorway arches: only at doorways to levels of its look, never at more than two ({stands})");
    }
}
