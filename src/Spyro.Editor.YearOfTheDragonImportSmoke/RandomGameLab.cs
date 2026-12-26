using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab (discs needed; not in the gate): <c>--yotd-relay-all YOTD.bin S1.bin catalog-folder S2.bin [seed] [levels]</c>:
/// every ordinary level's objects re-laid over its own ground with the seed and the other games' kinds mixed in as far as
/// the level has room (<see cref="YearOfTheDragonRandomObjects"/>), each checked as Create BIN checks it (memory, models,
/// textures, its gems adding up); one line per level, then a total. The discs are only read.</summary>
static class RandomGameLab
{
    /// <summary><c>--yotd-doorways YOTD.bin level</c>: the level's doorway ground (kind type 6): each kind's parameters and
    /// where its triangles lie (for the emulator proofs: Spyro carried there enters the level the doorway leads to).</summary>
    public static int Doorways(string yotd, int index)
    {
        var level = YearOfTheDragonLevels.All[index];
        var data = YearOfTheDragonAreaData.Read(new YearOfTheDragonDisc(yotd), new YearOfTheDragonArea(level, 0));
        Console.WriteLine($"{level.Name}: start {data.Start} heading {data.StartHeading}");
        for (int k = 0; k < data.GroundKinds.Count; k++)
        {
            if (data.GroundKinds[k].Type != 6) continue;
            var tris = data.Collision.Where(t => t.Kind == k).ToList();
            var c = tris.SelectMany(t => new[] { t.A, t.B, t.C }).ToList();
            Console.WriteLine($"  kind {k}: [{string.Join(",", data.GroundKinds[k].Parameters)}] {tris.Count} triangles, x {c.Min(v => v.X):0}..{c.Max(v => v.X):0} y {c.Min(v => v.Y):0}..{c.Max(v => v.Y):0} z {c.Min(v => v.Z):0}..{c.Max(v => v.Z):0}");
            foreach (var t in tris) Console.WriteLine($"     ({t.A.X:0},{t.A.Y:0},{t.A.Z:0}) ({t.B.X:0},{t.B.Y:0},{t.B.Z:0}) ({t.C.X:0},{t.C.Y:0},{t.C.Z:0}) sound {t.Sound}");
            // The faces drawn there (the doorway's own picture).
            var lo = new Spyro.Editor.Core.Primitives.Vector3f(c.Min(v => v.X) - 8, c.Min(v => v.Y) - 8, c.Min(v => v.Z) - 8);
            var hi = new Spyro.Editor.Core.Primitives.Vector3f(c.Max(v => v.X) + 8, c.Max(v => v.Y) + 8, c.Max(v => v.Z) + 8);
            var drawn = data.Sectors.SelectMany(x => x.NearFaces).Where(f => f.DrawnCorners().All(i => f.Corners[i].X >= lo.X && f.Corners[i].X <= hi.X && f.Corners[i].Y >= lo.Y && f.Corners[i].Y <= hi.Y && f.Corners[i].Z >= lo.Z && f.Corners[i].Z <= hi.Z)).ToList();
            Console.WriteLine($"     drawn faces there: {drawn.Count}, textures {string.Join(",", drawn.GroupBy(f => f.Texture).Select(g => $"{g.Key}x{g.Count()}"))}");
        }
        return 0;
    }

    public static int RelayAll(string yotd, string s1, string catalog, string s2, long seed, string? only)
    {
        var disc = new YearOfTheDragonDisc(yotd);
        var sources = new YotdForeignSources(new UniversalSourceLibrary(s1, LevelCatalog.Load(catalog)), new Spyro2Disc(s2));
        byte[] exe = disc.Executable();
        int ok = 0, bad = 0;
        var levels = only is null ? YotdRandomGame.Ordinary : [.. only.Split(',').Select(n => YearOfTheDragonLevels.All[int.Parse(n)])];
        foreach (var level in levels)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
            var main = new YotdAreaEdits { Level = level.Index, Area = 0 };
            try
            {
                var data = YearOfTheDragonRandomObjects.MainArea(level, entry, main);
                var placed = YearOfTheDragonRandomObjects.Fill(main, data, seed, YearOfTheDragonTerrainCompiler.FallHeight(exe, level));
                string? Refusal()
                {
                    try
                    {
                        var r = YearOfTheDragonExport.Preview(disc, level, [main], sources);
                        return r.Gems == r.ReleaseGems ? null : $"gems {r.Gems}/{r.ReleaseGems}";
                    }
                    catch (InvalidDataException e) { return e.Message; }
                }
                if (Refusal() is { } own) throw new InvalidDataException("re-laid alone: " + own);
                var choices = YearOfTheDragonForeignWriter.ForArea(level, entry, disc.WadEntry(level.WadEntry + 1), 0, sources);
                var (mixed, refused) = YearOfTheDragonRandomObjects.MixWithin(main, data.Objects, choices, seed, Refusal, data: data);
                var final = YearOfTheDragonExport.Preview(disc, level, [main], sources);
                Console.WriteLine($"{level.Name}: placed {placed.Placed}, swapped {mixed.Swapped} [{mixed.KindWords}], gems {final.Gems}/{final.ReleaseGems}, memory {final.MemoryGrowth:N0}/{final.MemoryRoom:N0}" +
                    $"{(refused.Count > 0 ? $", {refused.Count} refused tries: " + string.Join(" | ", refused.Select(r => r.Length > 90 ? r[..90] : r)) : "")} ({watch.Elapsed.TotalSeconds:0.0}s)");
                if (final.Gems == final.ReleaseGems) ok++; else bad++;
            }
            catch (InvalidDataException e)
            {
                Console.WriteLine($"{level.Name}: REFUSED {e.Message}"); bad++;
                var data = YearOfTheDragonRandomObjects.MainArea(level, entry, null);
                float fall = YearOfTheDragonTerrainCompiler.FallHeight(exe, level);
                var near = data.Collision.Select(t => (t, d: MathF.Abs((t.A.X + t.B.X + t.C.X) / 3 - data.Start.X) + MathF.Abs((t.A.Y + t.B.Y + t.C.Y) / 3 - data.Start.Y))).OrderBy(x => x.d).Take(3)
                    .Select(x => $"z {x.t.A.Z:0}/{x.t.B.Z:0}/{x.t.C.Z:0} at {x.d:0}");
                Console.WriteLine($"   start {data.Start}, fall {fall:0.0}; reached cells: none {YearOfTheDragonRandomObjects.FloorOf(data).Survey(data.Start).Order.Count}, over fall {YearOfTheDragonRandomObjects.FloorOf(data, fall).Survey(data.Start).Order.Count}, +64 {YearOfTheDragonRandomObjects.FloorOf(data, fall + 64).Survey(data.Start).Order.Count}; nearest: {string.Join("; ", near)}");
            }
        }
        Console.WriteLine($"YOTD_RELAY_ALL ok={ok} refused={bad}");
        return bad == 0 ? 0 : 1;
    }
}
