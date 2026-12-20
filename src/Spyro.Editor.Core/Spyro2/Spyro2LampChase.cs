using System.Buffers.Binary;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The three lamp thieves' native routes in Shady Oasis. Points are in editor units.</summary>
public sealed record Spyro2LampRun(int Index, Vector3f At, Vector3f[] Run, Vector3f[] Return);
public sealed record Spyro2LampHunt(Vector3f Start, Vector3f Bruno, Spyro2LampRun[] Thieves)
{
    internal bool Includes(int index) => index == Spyro2LampChase.Bruno || Thieves.Any(t => t.Index == index);
}

internal static class Spyro2LampChase
{
    internal const int Level = 16, Bruno = 12, LampClass = 264;
    // The secondary path returns the lamp to its starting spot. The two path headers
    // store count, closing node, and direction. No control word is synthesized.
    private static readonly (int Id, int Count, int Close, int Direction)[] Scripts =
        [(35, 45, 31, 1), (34, 20, 19, -1), (13, 38, 37, -1)];

    internal static Spyro2LampHunt? Active(Spyro2Level level, Spyro2LevelEdits? edits)
    {
        if (level.TemplateIndex != Level || edits?.NewGround?.LampHunt is not { Thieves.Length: 3 } hunt ||
            edits.Start?.Position != hunt.Start || !Stays(Bruno, hunt.Bruno)) return null;
        for (int i = 0; i < Scripts.Length; i++)
        {
            var t = hunt.Thieves[i];
            if (t is not { Return.Length: 3 } || t.Index != Scripts[i].Id || t.Run?.Length != Scripts[i].Count ||
                !Stays(t.Index, t.At)) return null;
        }
        return hunt;

        bool Stays(int id, Vector3f at) =>
            edits.Find(id) is { Removed: false, PlacesFollow: true } c && c.Position == at;
    }

    internal static ChaseLanes Lanes(Spyro2Level level, Spyro2LevelEdits? edits)
    {
        var lanes = new ChaseLanes();
        if (Spyro2GlimmerHunt.Active(level, edits) is { } guide)
            lanes.Add(guide.Actors[Spyro2GlimmerHunt.Guide], guide.Waypoints);
        if (Active(level, edits) is { } hunt)
            for (int i = 0; i < hunt.Thieves.Length; i++)
            {
                var t = hunt.Thieves[i];
                lanes.Add(t.At, t.Run, Scripts[i].Close);
                lanes.Add(t.At, t.Return);
            }
        return lanes;
    }

    private static int Int(byte[] data, int at) => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at));

    // Match the USA route layout before reading or rewriting anything. Limit each
    // path to its actor's own data and reject embedded pointers in coordinate fields.
    private static bool Matches(byte[] data, int origin, int own, int end, IReadOnlySet<int> fixups, int index)
    {
        var (_, count, close, direction) = Scripts.Single(s => s.Id == index);
        int a = own + 32, b = a + 12 + count * 16;
        if (own <= origin || end > origin + data.Length || b + 60 != end ||
            !fixups.Contains(own) || !fixups.Contains(own + 20) ||
            Int(data, own - origin) != a || Int(data, own - origin + 20) != b ||
            Int(data, a - origin) != (count | close << 16) || Int(data, a - origin + 4) != 0 ||
            Int(data, a - origin + 8) != direction << 16 || (Int(data, b - origin) & 65535) != 3 ||
            Int(data, b - origin + 4) != 0) return false;
        for (int j = a; j < end; j += 4) if (fixups.Contains(j)) return false;
        return true;
    }

    internal static Spyro2LampHunt? Fit(Spyro2LevelData data, byte[] entry, Spyro2ScatterFloor floor, Vector3f start,
        IReadOnlyList<(int Index, Vector3f To)> moved, IReadOnlyCollection<int> removed)
    {
        if (data.Level.TemplateIndex != Level || data.Objects.Count <= 35 ||
            data.Objects[Bruno] is not { Class: 392, Removed: false } || removed.Contains(Bruno)) return null;
        var (offset, length) = Spyro2LevelData.Subfile(entry, data.Level.Name)[3];
        var bytes = entry.AsSpan(offset, length).ToArray();
        var file = Spyro2LogicFile.Parse(bytes, data.Level.Name);
        var (begin, len) = file.Block(Spyro2LogicFile.OwnDataBlock);
        var pointers = file.Fixups.ToHashSet();
        var survey = floor.Survey(start, requireReturn: true);
        var course = new ChaseGround(survey, 620, 36);
        var fixedAt = moved.ToDictionary(p => p.Index, p => p.To);
        foreach (var o in data.Objects.Where(o => !o.Removed && !removed.Contains(o.Index) && o.Index != Bruno &&
            (o.Class == Spyro2RewardGround.ExitClass || o.Class == 0x40F ||
                Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Npc && o.Class != LampClass)))
            course.Reserve(fixedAt.GetValueOrDefault(o.Index, o.Position), 150);

        // The player meets Bruno before the chase, with a clear approach to his dialogue.
        var guide = survey.Order.Where(c => survey.Depth(c) is >= 0.18 and <= 0.56 && survey.Openness(c) >= 4)
            .OrderBy(c => Math.Abs(survey.Depth(c) - 0.33) - 0.012 * survey.Openness(c))
            .Select(c => (Vector3f?)floor.Point(c)).FirstOrDefault(p => p is { } a && Far(a, start, 560) &&
                data.Objects.All(o => o.Index == Bruno || o.Removed || removed.Contains(o.Index) ||
                Spyro2Scatter.Role(o.Class) != Spyro2ScatterRole.Fixed || Far(a, fixedAt.GetValueOrDefault(o.Index, o.Position), 130)));
        if (guide is not { } bruno) return null;
        course.Reserve(bruno, 175);
        List<Spyro2LampRun> result = [];
        foreach (var (id, count, close, _) in Scripts)
        {
            var o = data.Objects[id];
            int own = (int)o.PropertiesOffset;
            int end = data.Objects.Select(a => (int)a.PropertiesOffset).Where(p => p > own).Append(begin + len).Min();
            if (o.Class != LampClass || o.Removed || removed.Contains(id) || own <= begin ||
                !Matches(bytes, 0, own, end, pointers, id)) return null;
            Vector3f[] Read(int at, int n) => [.. Enumerable.Range(0, n).Select(k =>
            {
                int j = at + 12 + k * 16;
                return new Vector3f(Int(bytes, j) / 16f, Int(bytes, j + 4) / 16f, Int(bytes, j + 8) / 16f);
            })];
            var run = Read(own + 32, count);
            var back = Read(Int(bytes, own + 20), 3);
            var route = course.Place(o.Position, o.Position, run, close, back, 2, 0.82 - result.Count * 0.21, id, compact: false);
            if (route == null) return null;
            // Preserve the vertical drop of the lamp into its home, measured relative to the last node.
            var drop = route.Other.Select((p, k) => p with { Z = p.Z + (back[k].Z - back[^1].Z) }).ToArray();
            var at = route.At with { Z = route.At.Z + (o.Position.Z - back[^1].Z) };
            result.Add(new(id, at, route.Main, drop));
            foreach (var p in route.Main.Concat(route.Other)) course.Reserve(p, 112);
            course.Reserve(route.At, 300);
        }
        return new(start, bruno, [.. result]);

        static bool Far(Vector3f a, Vector3f b, float r) =>
            MathF.Abs(a.Z - b.Z) > 100 || (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) >= r * r;
    }

    internal static void Write(Spyro2LampRun run, byte[] block, int origin, int own, IReadOnlyList<int> starts, IReadOnlyCollection<int> fixups)
    {
        if (!Matches(block, origin, own, starts.FirstOrDefault(s => s > own), fixups.ToHashSet(), run.Index))
            throw new InvalidDataException("The lamp thief's routes do not match Shady Oasis. Rebuild this stage from the original disc.");
        Put(own + 32, run.Run);
        Put(Int(block, own + 20 - origin), run.Return);
        void Put(int path, Vector3f[] points)
        {
            for (int j = 0; j < points.Length; j++)
            {
                int at = path + 12 + j * 16 - origin;
                var (x, y, z) = Spyro2LevelWriter.World(points[j], "Shady Oasis lamp chase");
                BinaryPrimitives.WriteInt32LittleEndian(block.AsSpan(at), x);
                BinaryPrimitives.WriteInt32LittleEndian(block.AsSpan(at + 4), y);
                BinaryPrimitives.WriteInt32LittleEndian(block.AsSpan(at + 8), z);
            }
        }
    }
}
