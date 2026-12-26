using System.Buffers.Binary;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab (disc needed; not in the gate): <c>--yotd-homeworld-facts YOTD.bin level</c>: a homeworld's ground kinds
/// (type, parameters, where their triangles lie), its doorway table, its objects (class, place, heading, role) and the
/// executable's return places for its levels (<see cref="YearOfTheDragonHomeworlds"/>).</summary>
static class HomeworldLab
{
    public static int Facts(string yotd, int index)
    {
        var disc = new YearOfTheDragonDisc(yotd);
        var level = YearOfTheDragonLevels.All[index];
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
        var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
        Console.WriteLine($"{level.Name}: start {data.Start} heading {data.StartHeading}, {data.Objects.Count} objects");
        for (int k = 0; k < data.GroundKinds.Count; k++)
        {
            var tris = data.Collision.Where(t => t.Kind == k).ToList();
            if (tris.Count == 0) { Console.WriteLine($"  kind {k}: type {data.GroundKinds[k].Type} [{string.Join(",", data.GroundKinds[k].Parameters)}] unused"); continue; }
            var c = tris.SelectMany(t => new[] { t.A, t.B, t.C }).ToList();
            Console.WriteLine($"  kind {k}: type {data.GroundKinds[k].Type} [{string.Join(",", data.GroundKinds[k].Parameters)}] {tris.Count} tris x {c.Min(v => v.X):0}..{c.Max(v => v.X):0} y {c.Min(v => v.Y):0}..{c.Max(v => v.Y):0} z {c.Min(v => v.Z):0}..{c.Max(v => v.Z):0}");
        }
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        var file = YearOfTheDragonTerrainCompiler.Terrain(level, entry);
        if (file.PortalTable() is var (at, count))
            for (int r = 0; r < count; r++)
            {
                var o = file.PortalOutline(r);
                int id = BinaryPrimitives.ReadInt32LittleEndian(file.Rest.AsSpan(at + 8 + 68 * r + 64)) >> 16;
                Console.WriteLine($"  record {r}: level id {id} outline {string.Join(" ", o.Select(v => $"({v.X:0},{v.Y:0},{v.Z:0})"))}");
            }
        var doors = YearOfTheDragonTerrainCompiler.Doorways(data, file);
        var own = YearOfTheDragonEverythingNew.OwnWords(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), level.Name, 3);
        var named = YearOfTheDragonTerrainCompiler.MarkerDoorways(data.Objects, doors, file, own); var near = YearOfTheDragonTerrainCompiler.MarkerDoorways(data.Objects, doors, file, new Dictionary<int, int[]>());
        foreach (var (o, door) in named)
            Console.WriteLine($"  marker {o} at ({data.Objects.First(x => x.Index == o).Position}) names level id {own[o][0]}, needs {own[o][2]} eggs: doorway {door}{(near[o] == door ? "" : $" (the nearest is {near[o]})")}");
        byte[] exe = disc.Executable();
        foreach (var l in YearOfTheDragonHomeworlds.LevelsOf(level))
        {
            var t = YearOfTheDragonHomeworlds.ReturnOf(exe, l);
            Console.WriteLine($"  return from {l.Name}: {(t is { } v ? $"({v.At.X:0},{v.At.Y:0},{v.At.Z:0}) heading {v.Heading} flag {v.Flag}" : "none")}");
        }
        if (YearOfTheDragonHomeworlds.BossReturnOf(exe, level) is { } b) Console.WriteLine($"  return from the boss: ({b.At.X:0},{b.At.Y:0},{b.At.Z:0}) heading {b.Heading}");
        foreach (var o in data.Objects)
            Console.WriteLine($"  obj {o.Index} 0x{o.Class:X3} {YearOfTheDragonClasses.Find(o.Class).Name} ({o.Position.X:0},{o.Position.Y:0},{o.Position.Z:0}) h {o.Heading} role {YearOfTheDragonNewGroundObjects.Role(o)}{(o.Remembered ? " remembered" : "")}");
        return 0;
    }
}
