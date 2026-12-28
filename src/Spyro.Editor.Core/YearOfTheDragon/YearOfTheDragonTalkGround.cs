using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The floor in front of the people of a new ground in Year of the Dragon, as <see cref="Spyro2TalkGround"/> for Spyro 2:
/// the game talks to a person from one spot in front of them (0x80047D20: <see cref="Spyro2TalkGround.InFront"/> units, or
/// <see cref="FarFront"/> for a line whose head asks for it; the levels' own code fades him there with 0x80013D58) and never
/// looks whether there is floor. The executable guards its own code with a checksum, so nothing there changes: the people are
/// turned to where there is floor.</summary>
public static class YearOfTheDragonTalkGround
{
    /// <summary>How far in front of a person Spyro stands for a line that asks for more room (39/64 of the game's sine).</summary>
    public const float FarFront = 156;

    /// <summary>The checkpoint fairy talks from where she flies.</summary>
    private const int Zoe = 0x110;

    /// <summary>A hidden helper of Frozen Altars whose own data looks like lines.</summary>
    private const int Helper = 0x3EB;

    /// <summary>The pine trees of Sheila's Alp, whose records name the goats' own data.</summary>
    private const int PineTree = 0x082;

    private const int FirstLine = 0x10, MostLines = 12, LongestHead = 60;

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    /// <summary>How far in front of an object of an object file Spyro stands to talk to it (null: it says nothing). A person's own
    /// data (record +0x00) lists their lines from +0x10; a line starts with the length of its head, whose first pairs name a
    /// condition (1-9) and, not 0, the farther spot.</summary>
    internal static float? Front(ReadOnlySpan<byte> file, int recordAt, int ownAt, int ownEnd)
    {
        if (BinaryPrimitives.ReadUInt16LittleEndian(file[(recordAt + 0x36)..]) is Zoe or Helper or PineTree) return null;
        int own = I32(file, recordAt);
        if (own <= ownAt || own >= ownEnd) return null;
        float? front = null;
        for (int k = 0; k < MostLines && own + FirstLine + 4 * k + 4 <= ownEnd; k++)
        {
            int line = I32(file, own + FirstLine + 4 * k);
            if (line <= ownAt || line + 1 >= ownEnd) break;
            int head = file[line], text = line + head;
            if (head is 0 or > LongestHead || text + 12 > ownEnd) break;
            int letters = 0;
            foreach (byte c in file.Slice(text, 12)) if (c is >= (byte)'A' and <= (byte)'z' or (byte)' ' or (byte)'\'' or (byte)',') letters++;
            if (letters < 9) break;
            front ??= Spyro2TalkGround.InFront;
            for (int at = line + 1; at + 1 < text && file[at] is >= 1 and <= 9; at += 2)
                if (file[at + 1] != 0) front = FarFront;
        }
        return front;
    }

    /// <summary>A written level with every person of its main area whose floor ends in front of them turned to the nearest way
    /// that has floor to talk on. People who would speak to Spyro as he arrives (<see cref="YearOfTheDragonArrivalTalk"/>) only
    /// turn to ways that keep them quiet. The same array when nobody has to turn.</summary>
    internal static byte[] Apply(YearOfTheDragonLevel level, byte[] entry)
    {
        var area = new YearOfTheDragonArea(level, 0);
        var data = YearOfTheDragonAreaData.Parse(area, entry);
        int records = RecordsAt(entry, area);
        byte[]? turned = null;
        foreach (var (person, heading) in Blocked(data, entry))
            if (heading is int way) { turned ??= [.. entry]; turned[records + person.Index * YotdAreaObject.RecordBytes + 0x46] = (byte)way; }
        return turned ?? entry;
    }

    /// <summary>The people of a main area who talk to Spyro, with how far in front of them he stands.</summary>
    public static IReadOnlyList<(YotdAreaObject Person, float Front)> People(YearOfTheDragonAreaData data, byte[] entry) =>
        [.. Read(data, entry).Select(p => (p.Person, p.Front))];

    /// <summary>Whether a place on a new ground (<paramref name="floor"/>) has floor in front of an object of the level, some way
    /// it can face there; true for whatever says nothing.</summary>
    internal static Func<YotdAreaObject, Vector3f, bool> Spots(YearOfTheDragonAreaData data, byte[] entry, Spyro2ScatterFloor floor, Vector3f start)
    {
        var people = Read(data, entry).ToDictionary(p => p.Person.Index);
        return (o, at) => !people.TryGetValue(o.Index, out var p) || Facing(p, floor, at, o.Heading, start) is not null;
    }

    /// <summary>People and things carried to a new ground with their doorway (<paramref name="places"/>, those of
    /// <paramref name="attached"/>), stood on its floor: they come with the height they had over the old doorway's floor, and the
    /// new floor beside a doorway can lie higher or lower. Whoever stood on the old floor is lifted or lowered to the new; whoever
    /// talks goes to the nearest place that has floor for Spyro in front of them when their own has none, off the places Spyro
    /// arrives at (<paramref name="keepOff"/>), and so does whatever can be seen whose own place is over a drop (one of Enchanted
    /// Towers' resting beasts hung over the edge beside its doorway).</summary>
    internal static void StandAttached(YearOfTheDragonAreaData data, byte[] entry, Spyro2ScatterFloor floor, Vector3f start,
        IEnumerable<int> attached, Dictionary<int, (Vector3f At, int Heading)> places, IReadOnlyList<(Vector3f At, float Clear)> keepOff)
    {
        static float Flat(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        const float near = 200, reach = 480;
        var people = Read(data, entry).ToDictionary(p => p.Person.Index);
        var old = YearOfTheDragonRandomObjects.FloorOf(data);
        Spyro2ScatterSurvey? survey = null;
        // The nearest floor Spyro reaches that has room for an object.
        Vector3f? Beside(int i, Vector3f at, Func<Vector3f, bool> may)
        {
            survey ??= floor.Survey(start, requireReturn: true);
            var others = places.Where(q => q.Key != i).Select(q => q.Value.At).ToList();
            return survey.Order.Select(floor.Point).Where(q => MathF.Abs(q.Z - at.Z) <= near && Flat(q, at) <= reach && !floor.NearDoorway(q, 96) && !floor.WallNear(q, 32)
                    && keepOff.All(k => Flat(q, k.At) >= k.Clear) && others.All(k => MathF.Abs(k.Z - q.Z) > 64 || Flat(q, k) >= 64))
                .OrderBy(q => Flat(q, at)).Select(q => (Vector3f?)q).FirstOrDefault(q => may(q!.Value));
        }
        foreach (int i in attached.Where(places.ContainsKey).Order().ToList())
        {
            var o = data.Objects[i];
            if (old.Under(o.Position, 24, 48) is not { } stood) continue;
            float over = o.Position.Z - old.Point(stood).Z;
            var (at, heading) = places[i];
            var here = floor.Under(at with { Z = at.Z - over }, near, 2 * near);
            if (people.TryGetValue(i, out var p) && Spyro2TalkGround.Clear(old, o.Position, o.Heading, p.Front))
            {
                survey ??= floor.Survey(start, requireReturn: true);
                if (here is not { } own || !survey.Reached(own) || Facing(p, floor, floor.Point(own), heading, start) is null)
                {
                    if (Beside(i, at, q => Facing(p, floor, q, heading, start) is not null) is { } found) { places[i] = (found with { Z = found.Z + over }, heading); continue; }
                }
            }
            if (here is { } under) places[i] = (at with { Z = floor.Point(under).Z + over }, heading);
            else if (Grounding.ObjectRest.Find(Grounding.RestGame.Yotd, o.Class) is { Model: not null } && Beside(i, at, _ => true) is { } land)
                places[i] = (land with { Z = land.Z + over }, heading);
        }
    }

    private static int? Facing((YotdAreaObject Person, float Front, bool Watches) p, Spyro2ScatterFloor floor, Vector3f at, int heading, Vector3f start) =>
        Spyro2TalkGround.Facing(floor, at, heading, front: p.Front,
            may: p.Watches ? way => !YearOfTheDragonArrivalTalk.Talks(at, way, start, YearOfTheDragonArrivalTalk.Margin) : null);

    private static IEnumerable<(YotdAreaObject Person, float Front, bool Watches)> Read(YearOfTheDragonAreaData data, byte[] entry)
    {
        var (offset, size) = YearOfTheDragonAreaData.Subfiles(entry, data.Level.Name)[data.Area.LogicSubfile];
        byte[] logic = entry.AsSpan(offset, size).ToArray();
        var (ownAt, ownLength) = YearOfTheDragonLogicFile.Parse(logic, data.Area.Name).Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int records = RecordsAt(entry, data.Area) - offset;
        foreach (var o in data.Objects)
        {
            int record = records + o.Index * YotdAreaObject.RecordBytes;
            if (logic[record + 0x48] == YearOfTheDragonLevelWriter.RemovedState || Front(logic, record, ownAt, ownAt + ownLength) is not { } front) continue;
            yield return (o, front, YearOfTheDragonArrivalTalk.Watches(logic.AsSpan(record, YotdAreaObject.RecordBytes), logic, ownAt, ownAt + ownLength));
        }
    }

    /// <summary>The people of a main area whose talking spot is not safe floor, with the way they can turn to (null: none).</summary>
    public static IReadOnlyList<(YotdAreaObject Person, int? Heading)> Blocked(YearOfTheDragonAreaData data, byte[] entry)
    {
        var people = Read(data, entry).ToList();
        if (people.Count == 0) return [];
        var floor = YearOfTheDragonRandomObjects.FloorOf(data);
        return [.. people.Where(p => !Spyro2TalkGround.Clear(floor, p.Person.Position, p.Person.Heading, p.Front)).Select(p =>
            (p.Person, Facing(p, floor, p.Person.Position, p.Person.Heading, data.Start)))];
    }

    internal static int RecordsAt(byte[] entry, YearOfTheDragonArea area)
    {
        var (offset, size) = YearOfTheDragonAreaData.Subfiles(entry, area.Level.Name)[area.LogicSubfile];
        return offset + YearOfTheDragonAreaData.Blocks(entry.AsSpan(offset, size).ToArray(), area.Name)[YearOfTheDragonAreaData.ObjectBlockIndex].At + 8;
    }
}
