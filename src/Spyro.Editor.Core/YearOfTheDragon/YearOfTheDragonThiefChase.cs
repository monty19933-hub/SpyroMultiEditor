using System.Buffers.Binary;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A native thief, its carried egg, and the two runs remapped onto the new ground.</summary>
public sealed record YotdThiefChase(int Thief, int Egg, int EggNumber, Vector3f Start, Vector3f EggAt, int Heading,
    IReadOnlyList<Vector3f> Run, IReadOnlyList<Vector3f> Alternate)
{
    /// <summary>Bamboo Terrace switches between two circuits. Older homeworld
    /// runs have a single circuit and a short escape path.</summary>
    public bool TwoCircuits { get; init; }

    public bool Contains(int index) => index == Thief || index == Egg;
}

/// <summary>Relocates a level's own thief and its paths together. The game's original chase, capture and egg code stays in use.</summary>
internal static class YearOfTheDragonThiefChase
{
    private const int NodeBytes = 16;
    private const float Across = 40, FromStart = 640, FromDoor = 192, MaxTrackGrade = 0.4f;

    internal static ChaseLanes Lanes(IReadOnlyList<YotdThiefChase>? chases)
    {
        var lanes = new ChaseLanes();
        foreach (var t in chases ?? [])
        {
            lanes.Add(t.Start, t.Run, 0);
            lanes.Add(t.Start, t.Alternate, t.TwoCircuits ? 0 : -1);
            if (t.TwoCircuits && t.Run.Count > 15 && t.Alternate.Count > 4)
            {
                lanes.Add(t.Run[15], [t.Alternate[4]]);
                if (HatchStand(t.Run) is { } stand) lanes.Add(t.Run[^1], [stand]);
            }
        }
        return lanes;
    }

    // The capture sequence stages Pee-wee on the last main node and
    // Spyro 104 units back along the final tangent, even on a branch catch.
    internal static Vector3f? HatchStand(IReadOnlyList<Vector3f> main)
    {
        if (main.Count < 2) return null;
        var end = main[^1];
        float length = MathF.Sqrt(Distance2(main[^2], end));
        if (length < 1) return null;
        return new(end.X + 104 * (main[^2].X - end.X) / length,
            end.Y + 104 * (main[^2].Y - end.Y) / length, end.Z);
    }

    private sealed record Run(int Pointer, int Source, bool Shared, int Cursor, byte[] Data, IReadOnlyList<Vector3f> Points);
    private sealed record Thief(int Index, int Egg, int EggNumber, Vector3f At, Vector3f EggAt, int Heading, Run Main, Run Alternate, bool TwoCircuits);

    private static int Word(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    private static void Write(byte[] b, int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), value);

    private static Thief? Read(byte[] logic, YearOfTheDragonLogicFile file, int actor)
    {
        if (actor < 0 || actor >= file.ObjectCount) return null;
        var (objects, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var (own, ownSize) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int end = own + ownSize;
        int Record(int i) => objects + 8 + i * YotdAreaObject.RecordBytes;
        int Type(int i) => BinaryPrimitives.ReadUInt16LittleEndian(logic.AsSpan(Record(i) + 0x36));
        Vector3f Point(int at) => new(Word(logic, at) / 16f, Word(logic, at + 4) / 16f, Word(logic, at + 8) / 16f);

        var fields = Type(actor) switch
        {
            0x207 or 0x1FA => (Egg: 1, Main: 0, Alternate: 5),
            0x246 => (Egg: 3, Main: 1, Alternate: 2),
            _ => (Egg: -1, Main: -1, Alternate: -1),
        };
        if (fields.Egg < 0) return null;
        int at = Word(logic, Record(actor));
        if (at <= own || at > end - 24) return null;
        int egg = Word(logic, at + 4 * fields.Egg);
        if (egg < 0 || egg >= file.ObjectCount || Type(egg) != YearOfTheDragonEverythingNew.EggClass) return null;
        int eggData = Word(logic, Record(egg));
        if (eggData <= own || eggData > end - 4) return null;
        int number = Word(logic, eggData);
        if (number is < 0 or > 7) return null;

        Run? Path(int field)
        {
            int headerWord = at + 4 * field, header = Word(logic, headerWord);
            if (!file.Fixups.Contains(headerWord) || header <= own || header > end - 16
                || Word(logic, header + 4) != 0 || Word(logic, header + 8) != 0x10000) return null;
            int size = Word(logic, header), count = size & 0xFFFF, cursor = (int)((uint)size >> 16);
            int pointer = header + 12, data = Word(logic, pointer);
            if (count is < 2 or > 256 || cursor >= count || data <= own || data > end - count * NodeBytes
                || !file.Fixups.Contains(pointer)) return null;
            bool shared = file.Fixups.Any(f => f != pointer && Word(logic, f) >= data && Word(logic, f) < data + count * NodeBytes);
            return new(pointer, data, shared, cursor, logic.AsSpan(data, count * NodeBytes).ToArray(),
                [.. Enumerable.Range(0, count).Select(i => Point(data + i * NodeBytes))]);
        }

        if (Path(fields.Main) is not { } main || Path(fields.Alternate) is not { } alternate) return null;
        // The upper halfword is a moving cursor, not a return node.
        // Only accept the known branch topology for this scripted chase.
        bool both = Type(actor) == 0x246;
        if (both && (number != 5 || main.Points.Count != 50 || main.Cursor != 48 ||
            alternate.Points.Count != 169 || alternate.Cursor != 165)) return null;
        return new(actor, egg, number, Point(Record(actor) + 0x0C), Point(Record(egg) + 0x0C),
            logic[Record(actor) + 0x46], main, alternate, both);
    }

    // Check the final pointers after the writer has moved the object blocks and
    // separated any shared path data. A valid egg number alone cannot prove a chase.
    internal static void Verify(byte[] logic, string name, YotdThiefChase chase, Action<Vector3f> require)
    {
        var file = YearOfTheDragonLogicFile.Parse(logic, name);
        if (Read(logic, file, chase.Thief) is not { } thief ||
            !Ready(thief.Index) || !Ready(thief.Egg) || thief.TwoCircuits != chase.TwoCircuits ||
            thief.Egg != chase.Egg || thief.EggNumber != chase.EggNumber || !Same(thief.At, chase.Start) ||
            !Same(thief.EggAt, chase.EggAt) || !Matches(thief.Main, chase.Run) || !Matches(thief.Alternate, chase.Alternate))
            throw new InvalidDataException($"The egg thief in {name} lost its egg or chase path. Make this layout again.");
        require(thief.At);
        foreach (var p in thief.Main.Points.Concat(thief.Alternate.Points)) require(p);

        bool Ready(int index)
        {
            int state = file.Block(YearOfTheDragonLogicFile.ObjectBlock).Item1 + 8 + index * YotdAreaObject.RecordBytes + 0x48;
            return logic[state] == 0 && logic[state + 1] == 0;
        }
        bool Same(Vector3f a, Vector3f b) =>
            YearOfTheDragonLevelWriter.World(a, name) == YearOfTheDragonLevelWriter.World(b, name);
        bool Matches(Run run, IReadOnlyList<Vector3f> saved) =>
            run.Points.Count == saved.Count && run.Points.Select((v, i) => Same(v, saved[i])).All(ok => ok);
    }

    public static IReadOnlyList<YotdThiefChase> Plan(byte[] logic, string name, IReadOnlyList<YotdAreaObject> objects,
        Spyro2ScatterFloor floor, Vector3f start, IEnumerable<Vector3f> reserved, long seed)
    {
        var actors = objects.Where(o => YearOfTheDragonEverythingNew.ThiefClasses.Contains(o.Class)).ToArray();
        if (actors.Length == 0) return [];
        var file = YearOfTheDragonLogicFile.Parse(logic, name);
        var spots = reserved.ToList();
        var survey = floor.Survey(start, requireReturn: true);
        List<YotdThiefChase> routes = [];
        foreach (var actor in actors)
        {
            if (Read(logic, file, actor.Index) is not { } thief || Place(thief, survey, start, spots, seed) is not { } chase) continue;
            routes.Add(chase with { TwoCircuits = thief.TwoCircuits });
            spots.AddRange(chase.Run);
            spots.AddRange(chase.Alternate);
        }
        return routes;
    }

    private static YotdThiefChase? Place(Thief thief, Spyro2ScatterSurvey survey, Vector3f start, IReadOnlyList<Vector3f> avoid, long seed)
    {
        var floor = survey.Floor;
        var stock = thief.Main.Points.Concat(thief.Alternate.Points).ToList();
        float midX = (stock.Min(p => p.X) + stock.Max(p => p.X)) / 2;
        float midY = (stock.Min(p => p.Y) + stock.Max(p => p.Y)) / 2;
        bool Away(Vector3f p) => Distance2(p, start) >= FromStart * FromStart
            && avoid.All(q => MathF.Abs(p.Z - q.Z) > 96 || Distance2(p, q) >= FromDoor * FromDoor);

        var roomy = survey.Order.Where(c => Away(floor.Point(c)))
            .Select(c => (Cell: c, Room: floor.Openness(c), Distance: survey.Walk[c]))
            .Where(c => c.Room >= 4)
            .OrderByDescending(c => c.Room).ThenByDescending(c => c.Distance)
            .GroupBy(c => (c.Cell.X >> 2, c.Cell.Y >> 2, c.Cell.Layer))
            .Select(g => g.First()).ToArray();
        var far = roomy.Take(144);
        // Room scores saturate in a large courtyard. Check its middle too when the far corners lack clearance.
        var middle = roomy.OrderByDescending(c => c.Room).ThenBy(c => MathF.Abs(c.Distance - survey.Far * 0.55f)).Take(144);
        var centers = new[] { far.Select(c => floor.Point(c.Cell)).ToArray(),
            middle.Select(c => floor.Point(c.Cell)).Except(far.Select(c => floor.Point(c.Cell))).ToArray() };

        // Preserve the two branches and the native jumps and turning points. Fit the chase at a scale that leaves room
        // for both Spyro and the thief. Every segment and its inside and outside edges must stay over walkable ground.
        int firstTurn = (int)(unchecked((ulong)seed + (uint)thief.Index) & 7);
        foreach (var group in centers)
        foreach (float scale in new[] { 1f, 0.82f, 0.67f, 0.55f, 0.46f })
            foreach (var center in group)
                for (int turn = 0; turn < 8; turn++)
                {
                    int eighths = (firstTurn + turn) & 7;
                    double radians = eighths * Math.PI / 4;
                    float cos = (float)Math.Cos(radians) * scale, sin = (float)Math.Sin(radians) * scale;
                    Vector3f Turn(Vector3f p) => new(center.X + (p.X - midX) * cos - (p.Y - midY) * sin,
                        center.Y + (p.X - midX) * sin + (p.Y - midY) * cos, center.Z);
                    if (Snap(Turn(thief.At)) is not { } at || Snap(Turn(thief.EggAt)) is not { } eggAt) continue;
                    if (Track(thief.Main, Turn) is not { } main || Track(thief.Alternate, Turn) is not { } alternate) continue;
                    if (!Leg(at, main[0]) || !Leg(at, alternate[0]) || !Links(main, alternate)) continue;
                    return new(thief.Index, thief.Egg, thief.EggNumber, at, eggAt, (thief.Heading + eighths * 32) & 0xFF, main, alternate);
                }
        // Long courses can fit a narrower valley if the two axes are adjusted
        // together across both branches. Keep every native movement flag and junction.
        var adapted = new ChaseGround(survey, FromStart, Across);
        foreach (var p in avoid) adapted.Reserve(p, FromDoor);
        var fit = adapted.Place(thief.At, thief.EggAt, thief.Main.Points, 0,
            thief.Alternate.Points, thief.TwoCircuits ? 0 : thief.Alternate.Points.Count - 1,
            0.59, firstTurn, compact: true, extraClearance: thief.TwoCircuits ? Links : null);
        return fit == null ? null : new(thief.Index, thief.Egg, thief.EggNumber, fit.At, fit.Cargo,
            (thief.Heading + fit.Rotation) & 255, fit.Main, fit.Other);

        bool Links(IReadOnlyList<Vector3f> a, IReadOnlyList<Vector3f> b)
        {
            if (!thief.TwoCircuits) return true;
            return HatchStand(a) is { } stand && Leg(a[^1], stand) && Leg(a[15], b[4]);
        }

        Vector3f? Snap(Vector3f p)
        {
            if (!Away(p) || floor.Under(p, 48, 48) is not { } place || !survey.Reached(place)
                || !floor.IsPlain(place) || !floor.IsLevel(place)) return null;
            float z = floor.Point(place).Z;
            return floor.WallIn(place.X, place.Y, z + 4, z + 72) ? null : p with { Z = z };
        }

        IReadOnlyList<Vector3f>? Track(Run run, Func<Vector3f, Vector3f> turn)
        {
            List<Vector3f> points = [];
            foreach (var source in run.Points)
            {
                if (Snap(turn(source)) is not { } next || points.Count > 0 && !Leg(points[^1], next)) return null;
                points.Add(next);
            }
            if (run == thief.Alternate && !thief.TwoCircuits) return points;
            return Leg(points[^1], points[0]) ? points : null;
        }

        bool Leg(Vector3f a, Vector3f b)
        {
            float len = MathF.Sqrt(Distance2(a, b));
            if (len < 0.25f) return MathF.Abs(a.Z - b.Z) < 2;
            if (MathF.Abs(a.Z - b.Z) > MathF.Max(10, len * MaxTrackGrade)) return false;
            float nx = (a.Y - b.Y) / len * Across, ny = (b.X - a.X) / len * Across;
            int samples = (int)MathF.Ceiling(len / (Spyro2ScatterFloor.Cell / 2));
            for (int k = 0; k <= samples; k++)
            {
                float t = k / (float)samples;
                var p = new Vector3f(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
                if (Snap(p) is not { } middle || MathF.Abs(middle.Z - p.Z) > 16
                    || Snap(p with { X = p.X + nx, Y = p.Y + ny }) is not { } left || MathF.Abs(left.Z - middle.Z) > 20
                    || Snap(p with { X = p.X - nx, Y = p.Y - ny }) is not { } right || MathF.Abs(right.Z - middle.Z) > 20)
                    return false;
            }
            return true;
        }
    }

    private static float Distance2(Vector3f a, Vector3f b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    /// <summary>Replacement node arrays, with a private copy where another object refers to the original.</summary>
    public static IReadOnlyList<(int Pointer, int Source, bool Shared, byte[] Nodes)> WriteRuns(byte[] logic, YearOfTheDragonLogicFile file, YotdThiefChase chase, string name)
    {
        if (Read(logic, file, chase.Thief) is not { } thief || thief.Egg != chase.Egg || thief.EggNumber != chase.EggNumber || thief.TwoCircuits != chase.TwoCircuits)
            throw new InvalidDataException($"The thief and its egg in {name} do not match their chase data. Make its ground again.");
        return [WriteRun(thief.Main, chase.Run), WriteRun(thief.Alternate, chase.Alternate)];

        (int, int, bool, byte[]) WriteRun(Run original, IReadOnlyList<Vector3f> track)
        {
            if (track is null || track.Count != original.Points.Count)
                throw new InvalidDataException($"The thief's path in {name} has the wrong number of points. Make its ground again.");
            var data = original.Data;
            for (int i = 0; i < track.Count; i++)
            {
                var (x, y, z) = YearOfTheDragonLevelWriter.World(track[i], $"The thief's path in {name}");
                Write(data, i * NodeBytes, x); Write(data, i * NodeBytes + 4, y); Write(data, i * NodeBytes + 8, z);
            }
            return (original.Pointer, original.Source, original.Shared, data);
        }
    }
}
