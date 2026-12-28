using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The floor in front of the people of a new ground, where Spyro stands while they talk.
/// <para>The game always talks to a person from one spot: <see cref="InFront"/> units in front of them, the way they face
/// (1,664 world units: 13/32 of the game's 4,096-unit sine; the ordinary talk at 0x80031468 walks Spyro there, and every
/// scripted talk in the levels' own code - Bounsa's in Glimmer after the first lizard, the Gemcutters', the bosses' keepers'
/// - fades out and puts him there with the routine at 0x8001F524). The code never looks whether a floor is there: the
/// landing (0x800211D4) searches 160 units down for one and, finding none, leaves Spyro in the air at the person's height.
/// On the games' own grounds there always is one; a new ground can end beside a person, and Spyro then fell out of the
/// level in the middle of the talk.</para>
/// So a person on a new ground faces where there is plain floor (<see cref="Facing"/>), and the landing itself leaves Spyro
/// where he is when there is no floor at the spot (<see cref="SafeLanding"/>).</summary>
public static class Spyro2TalkGround
{
    /// <summary>How far in front of a person Spyro stands to talk (editor units; 1,664 world units).</summary>
    public const float InFront = 104;

    /// <summary>The spot Spyro is put at to talk to a person at <paramref name="at"/> facing <paramref name="heading"/>
    /// (256 to a turn).</summary>
    public static Vector3f Spot(Vector3f at, int heading)
    {
        double way = heading / 128.0 * Math.PI;
        return new(at.X + InFront * (float)Math.Cos(way), at.Y + InFront * (float)Math.Sin(way), at.Z);
    }

    /// <summary>Whether Spyro stands safely at a person's talking spot: plain floor all the way from the person to the spot,
    /// no step higher than Spyro's shins, no wall between, and floor round his feet there.</summary>
    internal static bool Clear(Spyro2ScatterFloor floor, Vector3f at, int heading, float front = InFront)
    {
        if (floor.Under(at, 40, 72) is not { } under) return false;
        double way = heading / 128.0 * Math.PI;
        float dx = (float)Math.Cos(way), dy = (float)Math.Sin(way), z = floor.Point(under).Z;
        int steps = (int)(front / 13);
        for (int i = 1; i <= steps; i++)
        {
            var p = new Vector3f(at.X + dx * front * i / steps, at.Y + dy * front * i / steps, z);
            if (Plain(floor, p) is not float here || i > 1 && floor.WallNear(p with { Z = here }, 10, 24, 70)) return false;
            z = here;
        }
        float x = at.X + dx * front, y = at.Y + dy * front;
        return Enumerable.Range(0, 4).All(k => Plain(floor, new(x + 18 * (k == 0 ? 1 : k == 1 ? -1 : 0), y + 18 * (k == 2 ? 1 : k == 3 ? -1 : 0), z)) is not null);
    }

    private static float? Plain(Spyro2ScatterFloor floor, Vector3f p) =>
        floor.Under(p, 28, 28) is { } place && floor.IsPlain(place) ? floor.Point(place).Z : null;

    /// <summary>The way nearest to <paramref name="heading"/> a person at <paramref name="at"/> can face with safe floor to talk
    /// on in front of them (null: no way has it): one the talk's camera sees both of them in, when there is one.
    /// <paramref name="may"/>: ways that are allowed at all.</summary>
    internal static int? Facing(Spyro2ScatterFloor floor, Vector3f at, int heading, IReadOnlyList<(Vector3f A, Vector3f B, Vector3f C)>? walls = null,
        float front = InFront, Func<int, bool>? may = null)
    {
        int? clear = null;
        for (int turn = 0; turn <= 128; turn += 8)
            foreach (int way in turn is 0 or 128 ? [heading + turn & 0xFF] : new[] { heading + turn & 0xFF, heading - turn & 0xFF })
                if (may?.Invoke(way) != false && Clear(floor, at, way, front))
                {
                    if (walls is null || Seen(walls, at, way)) return way;
                    clear ??= way;
                }
        return clear;
    }

    /// <summary>Whether the talk's camera sees the person and Spyro. The game puts it 128 units ahead of the person, 154 to their
    /// right and 60 up, whatever stands there (read from the running game; 95 of the 106 people of the release with floor in
    /// front of them are seen from there).</summary>
    internal static bool Seen(IReadOnlyList<(Vector3f A, Vector3f B, Vector3f C)> walls, Vector3f at, int heading)
    {
        double way = heading / 128.0 * Math.PI;
        float dx = (float)Math.Cos(way), dy = (float)Math.Sin(way);
        var camera = new Vector3(at.X + 128 * dx + 154 * dy, at.Y + 128 * dy - 154 * dx, at.Z + 60);
        var person = new Vector3(at.X, at.Y, at.Z + 40);
        var spyro = new Vector3(at.X + InFront * dx, at.Y + InFront * dy, at.Z + 24);
        foreach (var (a, b, c) in walls)
        {
            var corner = new Vector3(a.X, a.Y, a.Z);
            var u = new Vector3(b.X, b.Y, b.Z) - corner;
            var v = new Vector3(c.X, c.Y, c.Z) - corner;
            if (Hit(person - camera) || Hit(spyro - camera)) return false;
            bool Hit(Vector3 look)
            {
                var across = Vector3.Cross(look, v);
                float scale = Vector3.Dot(u, across);
                if (MathF.Abs(scale) < 0.00001f) return false;
                var offset = camera - corner;
                float side = Vector3.Dot(offset, across) / scale;
                if (side is < 0 or > 1) return false;
                var cross = Vector3.Cross(offset, u);
                float along = Vector3.Dot(look, cross) / scale;
                return along >= 0 && side + along <= 1 && Vector3.Dot(v, cross) / scale is > 0 and < 1;
            }
        }
        return true;
    }

    /// <summary>Whether a talk Spyro walks up to is seen well from either side: the game's camera then settles 165 units ahead of
    /// the person, 70 to the side it came from and 20 to 40 up (read from the running game). Nothing drawn may stand there or between
    /// it and the two of them (<paramref name="faces"/>: what is drawn has more than the collision, a plant's leaves for one), and
    /// none of the level's things (<paramref name="things"/>).</summary>
    internal static bool SeenWell(IReadOnlyList<(Vector3f A, Vector3f B, Vector3f C)> faces, IEnumerable<Vector3f> things, Vector3f at, int heading)
    {
        const float Reach = 330;
        double way = heading / 128.0 * Math.PI;
        float dx = (float)Math.Cos(way), dy = (float)Math.Sin(way);
        var near = faces.Where(f => MathF.Min(f.A.X, MathF.Min(f.B.X, f.C.X)) < at.X + Reach && MathF.Max(f.A.X, MathF.Max(f.B.X, f.C.X)) > at.X - Reach
            && MathF.Min(f.A.Y, MathF.Min(f.B.Y, f.C.Y)) < at.Y + Reach && MathF.Max(f.A.Y, MathF.Max(f.B.Y, f.C.Y)) > at.Y - Reach).ToList();
        var close = things.Where(o => MathF.Abs(o.X - at.X) < Reach && MathF.Abs(o.Y - at.Y) < Reach && MathF.Abs(o.Z - at.Z) < 150).ToList();
        var person = new Vector3(at.X, at.Y, at.Z + 40);
        var spyro = new Vector3(at.X + InFront * dx, at.Y + InFront * dy, at.Z + 24);
        foreach (int side in new[] { -1, 1 })
        {
            var camera = new Vector3(at.X + 165 * dx - side * 70 * dy, at.Y + 165 * dy + side * 70 * dx, at.Z + 36);
            // (Room round the camera, so that it does not look out of a leaf.)
            Vector3[] room = [new(34, 0, 0), new(-34, 0, 0), new(0, 34, 0), new(0, -34, 0), new(0, 0, 40)];
            if (Cut(near, camera, person) || Cut(near, camera, spyro) || room.Any(r => Cut(near, camera, camera + r))) return false;
            if (close.Any(o => Beside(o, camera, spyro) < 62 || Beside(o, camera, person) < 48 && Away(o, person) > 60)) return false;
        }
        return true;

        static float Away(Vector3f o, Vector3 p) => MathF.Sqrt((o.X - p.X) * (o.X - p.X) + (o.Y - p.Y) * (o.Y - p.Y));
        static float Beside(Vector3f o, Vector3 from, Vector3 to)
        {
            float x = to.X - from.X, y = to.Y - from.Y, k = Math.Clamp(((o.X - from.X) * x + (o.Y - from.Y) * y) / (x * x + y * y), 0, 1);
            return Away(o, new(from.X + k * x, from.Y + k * y, 0));
        }
    }

    /// <summary>Whether a triangle cuts the line between two points (from either side).</summary>
    private static bool Cut(IReadOnlyList<(Vector3f A, Vector3f B, Vector3f C)> faces, Vector3 from, Vector3 to)
    {
        var look = to - from;
        foreach (var (a, b, c) in faces)
        {
            var corner = new Vector3(a.X, a.Y, a.Z);
            var u = new Vector3(b.X, b.Y, b.Z) - corner;
            var v = new Vector3(c.X, c.Y, c.Z) - corner;
            var across = Vector3.Cross(look, v);
            float scale = Vector3.Dot(u, across);
            if (MathF.Abs(scale) < 0.00001f) continue;
            var offset = from - corner;
            float side = Vector3.Dot(offset, across) / scale;
            if (side is < 0 or > 1) continue;
            var cross = Vector3.Cross(offset, u);
            float along = Vector3.Dot(look, cross) / scale;
            if (along >= 0 && side + along <= 1 && Vector3.Dot(v, cross) / scale is > 0 and < 1) return true;
        }
        return false;
    }

    /// <summary>What a level draws near Spyro, and what stops him, as triangles (<see cref="SeenWell"/>).</summary>
    internal static List<(Vector3f A, Vector3f B, Vector3f C)> Drawn(Spyro2LevelData data)
    {
        List<(Vector3f, Vector3f, Vector3f)> list = [.. data.Collision.Select(t => (t.A, t.B, t.C))];
        foreach (var face in data.Sectors.SelectMany(s => s.NearFaces))
        {
            var k = face.DrawnCorners();
            for (int i = 2; i < k.Length; i++) list.Add((face.Corners[k[0]], face.Corners[k[i - 1]], face.Corners[k[i]]));
        }
        return list;
    }

    /// <summary>The fairy at the checkpoints and in the arenas: she flies and talks from where she is.</summary>
    private static readonly HashSet<int> Fairies = [272, 648];

    /// <summary>Whether an object is a person Spyro talks to (an NPC of the level's own, not the fairy, not one of its hidden
    /// helpers).</summary>
    internal static bool Talks(Spyro2Object o) => !o.Removed && o.Position.Z > -4096 && !Fairies.Contains(o.Class) &&
        Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Npc && !Spyro2TerrainCompiler.Helpers.Contains(o.Class);

    /// <summary>The people of a level whose talking spot is not safe floor, with the way they can turn to (null: no way).</summary>
    public static IReadOnlyList<(Spyro2Object Person, int? Heading)> Blocked(Spyro2LevelData data)
    {
        if (!data.Objects.Any(Talks)) return [];
        var floor = Spyro2ScatterFloor.From(data);
        List<(Vector3f, Vector3f, Vector3f)> walls = [.. data.Collision.Select(t => (t.A, t.B, t.C))];
        return [.. data.Objects.Where(o => Talks(o) && !Clear(floor, o.Position, o.Heading)).Select(o => (o, Facing(floor, o.Position, o.Heading, walls)))];
    }

    /// <summary>A written level with every person on its new ground turned, when the floor ends in front of them, to the
    /// nearest way that has floor to talk on (the way they face in the objects' records).</summary>
    internal static byte[] Apply(Spyro2Level level, byte[] entry)
    {
        var data = Spyro2LevelData.Parse(level, entry);
        int records = Spyro2LevelData.Subfile(entry, level.Name)[3].Offset + data.ObjectBlockOffset + 8;
        byte[]? turned = null;
        foreach (var (person, heading) in Blocked(data))
            if (heading is int way) { turned ??= [.. entry]; turned[records + person.Index * Spyro2Object.RecordBytes + 0x46] = (byte)way; }
        return turned ?? entry;
    }

    // ---- The landing itself ----

    /// <summary>The landing's words this replaces (28), their fingerprint in the release, and the routines it calls: copy a
    /// position, the floor under a point.</summary>
    private const uint Landing = 0x800211D4, CopyPosition = 0x8001BDB0, FloorUnder = 0x8003EE84, LevelIndex = 0x80066F54;
    private const int LandingWords = 28;
    private const string LandingSha256 = "7ee51283825a41b1f3f5515a0ae54c9947b1a5dd2e27e7fc689da2b798f5a453";

    /// <summary>The executable whose fade to a talking spot (or any scripted spot) leaves Spyro where he stands when there is no
    /// floor there, in the levels the edits give a new ground; every other level, and every spot with a floor, as in the
    /// release. The same array when no level has a new ground.</summary>
    public static byte[] SafeLanding(byte[] exe, Spyro2Edits edits)
    {
        uint levels = edits.Levels.Where(l => l.NewGround is { IsEmpty: false } && l.Level is >= 0 and < 32).Aggregate(0u, (mask, l) => mask | 1u << l.Level);
        if (levels == 0) return exe;
        int at = Spyro2Homeworlds.Offset(Landing);
        if (exe.Length < at + 4 * LandingWords || Convert.ToHexStringLower(SHA256.HashData(exe.AsSpan(at, 4 * LandingWords))) != LandingSha256)
            throw new InvalidDataException("The Spyro 2 executable's landing after a fade is not the release's.");
        byte[] result = [.. exe];
        uint[] words = LandingCode(levels);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * i), words[i]);
        return result;
    }

    /// <summary>The landing written anew in the release's own room: s1 = the state word of the fade (its spot 16 bytes before),
    /// s0 = a position on the stack (at 0x38).</summary>
    internal static uint[] LandingCode(uint levels)
    {
        const int spotZ = 0x40, state = 0x22C, spyro = 0x9FF0 - 0xA22C;
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Landing");
        c.Move("a0", "s0").Jal(CopyPosition).Addiu("a1", "s1", 0x21C - state);
        c.Move("a0", "s0").Lw("v0", spotZ, "sp").Addiu("a1", "zero", 0x800).Addiu("v0", "v0", 0x200).Jal(FloorUnder).Sw("v0", spotZ, "sp");
        c.Bnez("v0", "Put").Addiu("v0", "v0", 0x164);
        // No floor there: in a level on a new ground Spyro stays where he is, elsewhere he is put there as in the release.
        c.LuiHi("v1", LevelIndex).LoLoad(0x23, "v1", "v1", LevelIndex);
        c.Lui("a0", (int)(levels >> 16)).Ori("a0", "a0", (int)(levels & 0xFFFF)).Srlv("a0", "a0", "v1").Andi("a0", "a0", 1);
        c.Bnez("a0", "Stay").Lw("v0", 0x224 - state, "s1").Nop();
        c.Label("Put").Sw("v0", spotZ, "sp").Addiu("a0", "s1", spyro).Jal(CopyPosition).Move("a1", "s0");
        c.Label("Stay").Nop().Nop().Nop().Lui("a0", 0x1001);
        if (c.Items.Count != LandingWords) throw new InvalidOperationException("The landing's code is laid out wrongly.");
        return c.Encode(asm.Place([new(Landing, Landing + 4 * LandingWords, "landing")]));
    }
}
