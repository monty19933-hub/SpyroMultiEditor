using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using static Spyro.Editor.Spyro2ScatterSmoke.Synthetic;

namespace Spyro.Editor.Spyro2ScatterSmoke;

/// <summary>The floor the people of a new ground talk to Spyro on (<see cref="Spyro2TalkGround"/>), without a disc: a person
/// whose floor ends in front of them turns, one with no floor any way is moved onto the walk, Bounsa's first and last stops
/// have floor both ways he faces there, and the game's landing leaves Spyro where he is when a spot has no floor.</summary>
internal static class TalkGroundCases
{
    private const int Foreman = 578, Lizard = 559, Burrow = 574;
    private static readonly Vector3f Start = new(400, 400, 325.6f);

    internal static void Run(Action<bool, string> check)
    {
        People(check);
        Bounsa(check);
        Landing(check);
    }

    private static Spyro2ScatterFloor Floors(IEnumerable<Tri> ground) =>
        new(ground.Select(t => (t.A, t.B, t.C, t.Water ? Spyro2ScatterFloor.Ground.Water : Spyro2ScatterFloor.Ground.Plain)));

    private static void People(Action<bool, string> check)
    {
        var level = Spyro2Levels.Find("Glimmer");
        var spot = Spyro2TalkGround.Spot(new(1000, 1000, 300), 0);
        check(MathF.Abs(spot.X - 1104) < 0.01f && MathF.Abs(spot.Y - 1000) < 0.01f && MathF.Abs(Spyro2TalkGround.Spot(new(1000, 1000, 300), 64).Y - 1104) < 0.01f,
            "Spyro talks to a person from 104 units in front of them (1,664 of the game's units)");
        // A floor with a sea along its east side, a wall and a small rock of its own.
        List<Tri> ground = [.. Floor(200, 200, 1800, 1800, 300), .. Floor(1800, 200, 2300, 1800, 300, water: true), .. Wall(500, 1300, 900, 1300, 300, 500), .. Floor(2600, 700, 2700, 800, 300)];
        var floor = Floors(ground);
        check(Spyro2TalkGround.Clear(floor, new(1000, 900, 300), 0) && !Spyro2TalkGround.Clear(floor, new(1750, 900, 300), 0), "floor in front is safe, the sea is not");
        check(!Spyro2TalkGround.Clear(floor, new(1000, 260, 300), 192), "past the ground's edge is not safe");
        check(!Spyro2TalkGround.Clear(floor, new(700, 1240, 300), 64) && Spyro2TalkGround.Clear(floor, new(700, 1240, 300), 192), "nor is the other side of a wall");
        check(Spyro2TalkGround.Facing(floor, new(1000, 900, 300), 17) == 17, "a person with floor in front keeps the way they face");
        check(Spyro2TalkGround.Facing(floor, new(1750, 900, 300), 0) is int way && way != 0 && Spyro2TalkGround.Clear(floor, new(1750, 900, 300), way), "one at the shore turns to where there is floor");
        check(Spyro2TalkGround.Facing(floor, new(2650, 750, 300), 0) is null, "one on a rock of their own has no way to turn");

        // As Create BIN writes it: only the way the person faces changes, and the person on the rock is moved onto the walk.
        List<Obj> objects = [new(0, Start), new(Foreman, new(1750, 900, 300)), new(Foreman, new(1000, 900, 300)), new(272, new(1750, 600, 420)), new(Foreman, new(2650, 750, 300))];
        byte[] entry = Entry(ground, objects, Start);
        byte[] written = Spyro2TalkGround.Apply(level, entry);
        var data = Spyro2LevelData.Parse(level, written);
        check(Spyro2TalkGround.Clear(floor, data.Objects[1].Position, data.Objects[1].Heading) && data.Objects[2].Heading == 0 && data.Objects[3].Heading == 0
            && entry.Zip(written).Count(p => p.First != p.Second) == 1, "Create BIN turns the person at the shore and nothing else (the fairy flies)");
        check(ReferenceEquals(Spyro2TalkGround.Apply(level, written), written), "once turned, nothing changes again");
        var reach = Spyro2GameLogic.Reach(data);
        check(reach.PeopleOff.Any(p => p.Thing.Index == 4 && p.Spot is { } to && Spyro2TalkGround.Facing(floor, to, 0) is not null) && reach.PeopleOff.All(p => p.Thing.Index is 4 or 3),
            "the person on the rock goes onto the walk, where there is floor to talk on");
        var islet = Floors([.. Floor(200, 200, 1800, 1800, 300), .. Floor(1100, 1000, 1160, 1060, 420)]);
        check(Spyro2TalkGround.Facing(islet, new(1130, 1030, 420), 0) is null, "a post with room for the person only is no place to talk");

        // The camera stands to the person's right: a wall there hides them, and turning picks a way that is seen.
        List<Tri> walled = [.. Floor(200, 200, 1800, 1800, 300), .. Wall(600, 900, 1500, 900, 300, 500)];
        List<(Vector3f A, Vector3f B, Vector3f C)> walls = [.. walled.Select(t => (t.A, t.B, t.C))];
        var hall = Floors(walled);
        var beside = new Vector3f(1000, 1000, 300);
        check(Spyro2TalkGround.Clear(hall, beside, 0) && !Spyro2TalkGround.Seen(walls, beside, 0) && Spyro2TalkGround.Seen(walls, beside, 128), "a wall between the talk's camera and the person hides them");
        check(Spyro2TalkGround.Facing(hall, beside, 0, walls) is int seen && Spyro2TalkGround.Clear(hall, beside, seen) && Spyro2TalkGround.Seen(walls, beside, seen), "a person who turns faces a way the camera sees them");
    }

    /// <summary>Glimmer's Bounsa: his start at the east edge of the ground (as in the 1.0.4 game where Spyro fell out of the
    /// level after the first lizard), room for the hunt to the west.</summary>
    private static void Bounsa(Action<bool, string> check)
    {
        var level = Spyro2Levels.Find("Glimmer");
        int[] lizards = [38, 41, 43, 45, 47, 49], burrows = [39, 40, 42, 44, 46, 50];
        var ground = Floor(200, 200, 5200, 4700, 300).ToList();
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++)
        {
            // Two steps of 55: raised targets for his lesson in aiming up, which Spyro climbs.
            for (int step = 0; step < 2; step++)
            {
                float x = 700 + 1250 * i + 90 * step, y = 700 + 1100 * j + 90 * step, side = 530 - 180 * step, low = 300 + 55 * step, high = low + 55;
                ground.AddRange(Floor(x, y, x + side, y + side, high));
                ground.AddRange(Wall(x, y, x + side, y, low, high)); ground.AddRange(Wall(x + side, y, x + side, y + side, low, high));
                ground.AddRange(Wall(x + side, y + side, x, y + side, low, high)); ground.AddRange(Wall(x, y + side, x, y, low, high));
            }
        }
        var objects = Enumerable.Range(0, 51).Select(i => new Obj(1, new(300 + 20 * i, 250, 300), 1)).ToList();
        objects[37] = new(Foreman, new(5150, 2400, 300));
        for (int i = 0; i < 6; i++)
        {
            var hole = new Vector3f(4500 - 640 * i, 1700 + i % 2 * 700, 300);
            int[] trail = Enumerable.Repeat(0, 22).ToArray();
            (trail[5], trail[6], trail[7], trail[4]) = (burrows[i], -1, 2, -1);
            for (int k = 0; k < 2; k++) (trail[10 + 4 * k], trail[11 + 4 * k], trail[12 + 4 * k]) = ((int)((hole.X + 20 + 40 * k) * 16), (int)((hole.Y + 30) * 16), (int)(hole.Z * 16));
            objects[burrows[i]] = new(Burrow, hole, Own: [0]);
            objects[lizards[i]] = new(Lizard, hole with { Y = hole.Y + 16 }, Own: trail);
        }
        var start = new Vector3f(3000, 400, 325.6f);
        byte[] entry = Entry(ground, objects, start);
        var data = Spyro2LevelData.Parse(level, entry);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        var file = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
        var fitted = Spyro2GlimmerHunt.Fit(data, entry, file.Collision, file.Kinds, start with { Z = 300 }, [], []);
        check(fitted?.Escort is not null, $"Bounsa's hunt fits a wide ground with raised places (lizards {(fitted is null ? "not placed" : "placed")})");
        if (fitted?.Escort is not { } hunt) return;
        var floor = Floors(ground);
        var first = hunt.Actors[Spyro2GlimmerHunt.Guide];
        var last = hunt.Waypoints[^1];
        check(Spyro2TalkGround.Clear(floor, first, 0) && Spyro2TalkGround.Clear(floor, first, Spyro2Scatter.Facing(first, hunt.Actors[38])),
            $"Bounsa's first place has floor in front of him, where the game puts Spyro after the first lizard ({first.X:0}, {first.Y:0})");
        check(Spyro2TalkGround.Clear(floor, last, 0) && Spyro2TalkGround.Clear(floor, last, Spyro2Scatter.Facing(last, hunt.Actors[49])),
            $"so has his last stop, where he gives the orb ({last.X:0}, {last.Y:0})");
        // The same hunt as 1.0.4 could leave it: a gap in front of his first place. Create BIN stands him beside it.
        var (gx, gy) = (first.X + 104, first.Y);
        float sx = 200 + 250 * MathF.Floor((gx - 200) / 250), sy = 200 + 250 * MathF.Floor((gy - 200) / 250);
        float x0 = MathF.Max(sx, gx - 48), x1 = MathF.Min(sx + 250, gx + 48), y0 = MathF.Max(sy, gy - 48), y1 = MathF.Min(sy + 250, gy + 48);
        List<Tri> gap = [.. ground.Where(t => t.A != new Vector3f(sx, sy, 300)), .. Floor(sx, sy, x0, sy + 250, 300), .. Floor(x1, sy, sx + 250, sy + 250, 300),
            .. Floor(x0, sy, x1, y0, 300), .. Floor(x0, y1, x1, sy + 250, 300)];
        var old = new Spyro2Edits().For(level);
        old.SetStart(start, 0);
        foreach (var (i, at) in hunt.Actors) { old.Move(i, at); old.Change(i).PlacesFollow = true; }
        old.NewGround = new Spyro2NewGround { Name = "made-up", Level = 1, Sectors = [1], GlimmerHunt = hunt with { Start = start }, Collision = Collision(level, gap, objects, start) };
        check(Spyro2GlimmerHunt.Active(level, old) is not null && !Spyro2TalkGround.Clear(Floors(gap), first, 0), "a hunt from 1.0.4 with a gap in front of Bounsa");
        var mended = Spyro2GlimmerHunt.Mended(level, old, () => file.Kinds);
        var stood = Spyro2GlimmerHunt.Active(level, mended)?.Actors[Spyro2GlimmerHunt.Guide];
        check(stood is { } now && now != first && Spyro2TalkGround.Clear(Floors(gap), now, 0) && Spyro2GlimmerHunt.Active(level, old)!.Actors[Spyro2GlimmerHunt.Guide] == first,
            $"Create BIN stands him where Spyro can talk to him, and leaves the project as it is ({first} to {stood})");
        old.NewGround.Collision = Collision(level, ground, objects, start);
        check(ReferenceEquals(Spyro2GlimmerHunt.Mended(level, old, () => file.Kinds), old), "a safe hunt is written as it is");
    }

    private static byte[] Collision(Spyro2Level level, List<Tri> ground, List<Obj> objects, Vector3f start)
    {
        byte[] entry = Entry(ground, objects, start);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        return Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name).Collision.Build();
    }

    /// <summary>The landing's own instructions run: where Spyro ends up with and without floor at the spot, in a level on a new
    /// ground and in one on its own.</summary>
    private static void Landing(Action<bool, string> check)
    {
        var edits = new Spyro2Edits();
        byte[] exe = new byte[0x60000];
        check(ReferenceEquals(Spyro2TalkGround.SafeLanding(exe, edits), exe), "a game without new grounds keeps the landing as released");
        edits.For(Spyro2Levels.Find("Glimmer")).NewGround = new Spyro2NewGround { Name = "made-up", Level = 1, Sectors = [1] };
        try { _ = Spyro2TalkGround.SafeLanding(exe, edits); check(false, "another executable is refused"); }
        catch (InvalidDataException e) { check(e.Message.Contains("landing"), "another executable is refused"); }
        uint[] code = Spyro2TalkGround.LandingCode(1u << 1);
        (int, int, int) spot = (1000, 2000, 3000), spyro = (70, 80, 90);
        check(Land(code, 1, spot, spyro, 2900) == (1000, 2000, 2900 + 0x164) && Land(code, 5, spot, spyro, 2900) == (1000, 2000, 2900 + 0x164), "with floor at the spot Spyro stands on it, in every level");
        check(Land(code, 1, spot, spyro, 0) == spyro, "without floor there he stays where he is in a level on a new ground");
        check(Land(code, 5, spot, spyro, 0) == spot, "and is put there as released in a level on its own ground");
    }

    private static (int, int, int) Land(uint[] code, int level, (int X, int Y, int Z) spot, (int X, int Y, int Z) spyro, int floor)
    {
        const uint at = 0x800211D4, sp = 0x801FF000, state = 0x8006A22C;
        var r = new uint[32]; var memory = new Dictionary<uint, uint>();
        void Put(uint a, (int X, int Y, int Z) p) { memory[a] = (uint)p.X; memory[a + 4] = (uint)p.Y; memory[a + 8] = (uint)p.Z; }
        uint Get(uint a) => memory.TryGetValue(a, out uint v) ? v : 0;
        Put(0x8006A21C, spot); Put(0x80069FF0, spyro); memory[0x80066F54] = (uint)level;
        (r[29], r[17], r[16]) = (sp, state, sp + 0x38);
        uint pc = at, next = at + 4;
        for (int steps = 0; pc != at + 4 * (uint)code.Length && steps < 200; steps++)
        {
            if (pc == 0x8001BDB0) { for (uint k = 0; k < 12; k += 4) memory[r[4] + k] = Get(r[5] + k); (pc, next) = (r[31], r[31] + 4); continue; }
            if (pc == 0x8003EE84) { r[2] = (int)Get(r[4] + 8) == spot.Z + 0x200 && r[5] == 0x800 ? (uint)floor : 0xBAD; (pc, next) = (r[31], r[31] + 4); continue; }
            uint w = code[(pc - at) / 4], to = next + 4;
            int rs = (int)(w >> 21) & 31, rt = (int)(w >> 16) & 31, rd = (int)(w >> 11) & 31; uint imm = w & 0xFFFF, simm = (uint)(short)imm;
            switch (w >> 26)
            {
                case 0: r[rd] = (w & 63) switch { 0 => r[rt] << (int)((w >> 6) & 31), 6 => r[rt] >> (int)(r[rs] & 31), 0x21 => r[rs] + r[rt], _ => throw new InvalidOperationException($"{w:X8}") }; break;
                case 3: r[31] = pc + 8; to = 0x80000000 | (w & 0x3FFFFFF) << 2; break;
                case 5: if (r[rs] != r[rt]) to = pc + 4 + (simm << 2); break;
                case 9: r[rt] = r[rs] + simm; break;
                case 0xC: r[rt] = r[rs] & imm; break;
                case 0xD: r[rt] = r[rs] | imm; break;
                case 0xF: r[rt] = imm << 16; break;
                case 0x23: r[rt] = Get(r[rs] + simm); break;
                case 0x2B: memory[r[rs] + simm] = r[rt]; break;
                default: throw new InvalidOperationException($"{w:X8}");
            }
            r[0] = 0; (pc, next) = (next, to);
        }
        return r[4] == 0x10010000 ? ((int)Get(0x80069FF0), (int)Get(0x80069FF4), (int)Get(0x80069FF8)) : default;
    }
}
