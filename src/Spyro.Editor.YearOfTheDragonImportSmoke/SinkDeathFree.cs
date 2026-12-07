using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Spyro drowns in Spyro the Dragon's deadly water in Spyro 2 and Year of the Dragon levels (2026-11-29): the
/// sinking program (<see cref="SinkProgram"/>) put into a level's code takes over the level's state hooks for state 30
/// and does what Mystic Marsh's and Charmed Ridge's own code does (run here on a small R3000: he goes in with the splash,
/// sinks about half a unit a frame for about 72 frames, the game's life-lost routine runs once); Spyro's sinking piece is
/// brought into the level's model list; every other state still runs the level's own code. Before 2026-11-29 none of
/// this existed: such a level had no sinking (Spyro fell into the liquid instead).</summary>
static class SinkDeathFree
{
    static uint J(uint t) => (2u << 26) | ((t >> 2) & 0x03FFFFFF);
    static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
    static void W32(byte[] b, int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), v);

    public static void Run(Action<bool, string> check)
    {
        Spyro2(check);
        Yotd(check);
        Pieces(check);
    }

    /// <summary>The game's state for a sinking test: Spyro in state 30 at height 5,000 with no health left, one frame a
    /// tick, the animation table (entry 31 his falling over; entry 30 a pointer left by another level), the level's sound
    /// slots (slot 14 none) and particle spawner.</summary>
    static ObjectivesCpu Machine(SinkGame g, uint particles, IEnumerable<uint> stubs)
    {
        var cpu = new ObjectivesCpu();
        cpu.SetWord(g.State, 30); cpu.SetWord(g.Health, 0xFFFFFFFF); cpu.SetWord(g.SpyroZ, 5000 * 16); cpu.SetWord(g.Frames, 1);
        cpu.SetWord(g.AnimTable, 0x801DD088); cpu.SetWord(0x801DD088 + 4 * 31, 0x801DE580); cpu.SetWord(0x801DD088 + 4 * 30, 0x800C8E50);
        cpu.SetWord(g.Sounds, 0x800FC708); cpu.SetByte(0x800FC708 + 14, 0xFF);
        cpu.SetWord(g.ParticleSpawn, particles); cpu.SetWord(g.SoundHandle, 0xFFFFFFFF);
        foreach (uint s in new[] { g.ZeroVector, g.CopyVector, g.Step1, g.Step2, g.PlaySound, g.Die, g.SetState, particles }.Concat(stubs)) cpu.Stubs[s] = null;
        cpu.Stubs[g.FindFloor] = 0x1234;
        if (g.Extra is { } x) cpu.Stubs[x.Routine] = null;
        return cpu;
    }

    /// <summary>Frames of the three per-frame hooks until the life-lost routine runs (or 200); the height then.</summary>
    static (int Frames, int Z) Sink(ObjectivesCpu cpu, SinkGame g, uint speeds, uint moves, uint checks, uint? extra = null)
    {
        for (int f = 1; f <= 200; f++)
        {
            cpu.Call(speeds); cpu.Call(moves); if (extra is { } e) cpu.Call(e); cpu.Call(checks);
            if (cpu.Calls.Any(c => c.At == g.Die)) return (f, (int)cpu.Word(g.SpyroZ));
        }
        return (200, (int)cpu.Word(g.SpyroZ));
    }

    static void Spyro2(Action<bool, string> check)
    {
        var g = Spyro2SinkDeath.Game;
        var glimmer = Spyro2Levels.All[1];
        uint[] h = [.. Spyro2SinkDeath.Hooks[1]];
        check(Spyro2SinkDeath.Hooks.Count == Spyro2Levels.Count && Spyro2SinkDeath.Hooks.All(x => x.Length == 4 && x.All(a => a >= Spyro2Overlay.Base && a < 0x80080000)),
            "sinking (Spyro 2): every level's four state hooks are known (the loading overlay's constants)");
        check(Spyro2SinkDeath.Supported(1) && !Spyro2SinkDeath.Supported(22) && !Spyro2SinkDeath.Supported(16) && !Spyro2SinkDeath.Supported(11) && !Spyro2SinkDeath.Supported(15),
            "sinking (Spyro 2): Glimmer takes the program; Crystal Glacier, Scorch, Shady Oasis and Mystic Marsh sink Spyro with their own code");
        // Glimmer's code as released (its size, its hooks' first words; its last word where its own is).
        byte[] release = new byte[83968];
        uint[][] starts = [[0x27BDFFE8, 0xAFB00010], [0x27BDFF68, 0x00042100], [0x3C028007, 0x8C42A040], [0x3C028007, 0x8C42A040]];
        for (int k = 0; k < 4; k++) { W32(release, (int)(h[k] - Spyro2Overlay.Base), starts[k][0]); W32(release, (int)(h[k] - Spyro2Overlay.Base) + 4, starts[k][1]); }
        W32(release, 82380, 0x03E00008);
        byte[] code = Spyro2SinkDeath.AddToOverlay(release, release, glimmer, piece: false);
        int at = SinkProgram.Find(code);
        check(code.Length == release.Length && at == 82384, $"sinking (Spyro 2): the program lies in Glimmer's zero padding after its last word ({at}); the code keeps its size");
        uint start = Spyro2Overlay.Base + (uint)at;
        check(Enumerable.Range(0, 4).All(k => U32(code, (int)(h[k] - Spyro2Overlay.Base)) >> 26 == 2 && U32(code, (int)(h[k] - Spyro2Overlay.Base) + 4) == 0),
            "sinking (Spyro 2): each of the four hooks now starts with a jump to its wrapper");
        check(ReferenceEquals(Spyro2SinkDeath.AddToOverlay(code, release, glimmer, false), code) && Spyro2SinkDeath.Carries(code) && !Spyro2SinkDeath.Carries(release),
            "sinking (Spyro 2): a level carrying the program is left as it is");
        // No padding left (the last word at the end): one whole sector added; code other edits appended keeps its place.
        byte[] full = (byte[])release.Clone(); W32(full, full.Length - 4, 0x03E00008);
        byte[] grown = Spyro2SinkDeath.AddToOverlay(full, full, glimmer, false);
        check(grown.Length == full.Length + 2048 && SinkProgram.Find(grown) == full.Length, "sinking (Spyro 2): without room in the padding the program goes in a whole sector added at the end");
        byte[] longer = [.. release, .. new byte[2048]]; W32(longer, release.Length + 16, 0x12345678);
        byte[] after = Spyro2SinkDeath.AddToOverlay(longer, release, glimmer, false);
        check(after.Length == longer.Length && SinkProgram.Find(after) == 82384 && U32(after, release.Length + 16) == 0x12345678, "sinking (Spyro 2): code other edits added after the release is kept; the program still uses the padding");
        byte[] changed = (byte[])release.Clone(); W32(changed, (int)(h[2] - Spyro2Overlay.Base), J(0x80090000));
        check(Throws(() => Spyro2SinkDeath.AddToOverlay(changed, release, glimmer, false), "changed by another edit"), "sinking (Spyro 2): a hook another edit changed is refused in words");
        check(Throws(() => Spyro2SinkDeath.AddToOverlay(release, release, Spyro2Levels.All[22], false), "own code"), "sinking (Spyro 2): Mystic Marsh is never given the program");

        // Run it: the enter hook on state 30, then the three per-frame hooks every frame.
        var cpu = Machine(g, 0x80080290, h.Select(x => x + 8));
        foreach (uint a in h) cpu.Put(a, code.AsSpan((int)(a - Spyro2Overlay.Base), 8));
        cpu.Put(start, code.AsSpan(at, Math.Min(4096, code.Length - at)));
        cpu.SetWord(g.Medium, 0); cpu.SetWord(g.Fall, 777);
        cpu.Regs[4] = 30; cpu.Call(h[0]);
        check(cpu.Word(g.Medium) == 7 && cpu.Byte(g.Sinking) == 1 && cpu.Word(g.CameraHold) == 15 && cpu.Word(g.Fall) == 0 && cpu.Word(g.Moving) == 0,
            "sinking (Spyro 2): entering state 30 sets the sinking medium (7), the fall speed 0 and the camera hold, as Mystic Marsh's code");
        check(cpu.Calls.Any(c => c.At == 0x80080290 && c.A0 == 5 && c.A1 == 10) && !cpu.Calls.Any(c => c.At == g.PlaySound),
            "sinking (Spyro 2): the splash (the level's particle kind 5); no sound where the level has none in Spyro's slot 14");
        check(cpu.Word(0x801DD088 + 4 * 30) == 0x801DE580, "sinking (Spyro 2): without the sinking piece Spyro shows his falling over (animation 31), never another level's piece");
        int before = cpu.Calls.Count;
        cpu.Regs[4] = 5; cpu.SetWord(g.Medium, 0); cpu.Call(h[0]);
        check(cpu.Calls.Skip(before).Any(c => c.At == h[0] + 8) && cpu.Word(g.Medium) == 0, "sinking (Spyro 2): entering any other state runs the level's own enter hook (its first two words, then the rest)");
        var (frames, z) = Sink(cpu, g, h[1], h[2], h[3]);
        int down = 5000 * 16 - z;
        check(frames is >= 70 and <= 75 && cpu.Calls.Count(c => c.At == g.Die) == 1 && cpu.Word(g.SoundHandle) == 0xFFFFFFFF,
            $"sinking (Spyro 2): the life-lost routine runs once, after {frames} frames (Mystic Marsh: about 72)");
        check(down is > 32 * 16 and < 40 * 16 && cpu.Word(g.Floor) == 0x1234, $"sinking (Spyro 2): he went down {down / 16f:0.#} units under the surface (Mystic Marsh: 36); the floor under him looked up each frame");
        check(cpu.Calls.Count(c => c.At == g.ZeroVector && c.A0 == g.Speed1) >= frames && cpu.Calls.Count(c => c.At == g.ZeroVector && c.A0 == g.Speed2) >= frames,
            "sinking (Spyro 2): his speeds are held at nothing each frame");
        cpu.SetWord(g.State, 0); before = cpu.Calls.Count; int z0 = (int)cpu.Word(g.SpyroZ);
        cpu.Call(h[1]); cpu.Call(h[2]); cpu.Call(h[3]);
        check(cpu.Calls.Skip(before).Select(c => c.At).SequenceEqual([h[1] + 8, h[2] + 8, h[3] + 8]) && cpu.Word(g.SpyroZ) == z0,
            "sinking (Spyro 2): in any other state the three per-frame hooks are the level's own");
        // Sinking ground that is not deadly (health left), as the games' own: X between his 16th and 60th frame throws him
        // out (state 5); from his 61st his health is taken.
        cpu.SetWord(g.State, 30); cpu.SetWord(g.Health, 2); cpu.SetWord(g.Fall, 0); cpu.SetByte(g.Jumped, 0);
        cpu.SetWord(g.StateTime, 10); before = cpu.Calls.Count; cpu.Call(h[3]);
        check(cpu.Word(g.Health) == 2 && cpu.Calls.Count == before, "sinking (Spyro 2): on sinking ground with health left nothing happens in his first frames");
        cpu.SetWord(g.StateTime, 30); cpu.SetWord(0x800683A4, 0x40); cpu.Call(h[3]); cpu.SetWord(0x800683A4, 0);
        check(cpu.Calls.Skip(before).Any(c => c.At == g.SetState && c.A0 == 5) && cpu.Word(g.Health) == 2, "sinking (Spyro 2): X pressed while he sinks with health left throws him out (state 5)");
        cpu.SetByte(g.Jumped, 0); cpu.SetWord(g.StateTime, 61); cpu.Call(h[3]);
        check(cpu.Word(g.Health) == 0xFFFFFFFF, "sinking (Spyro 2): from his 61st frame in it his health is taken (he goes on sinking and loses the life)");
        // With the sinking piece brought, the program leaves the animation table to the level.
        byte[] withPiece = Spyro2SinkDeath.AddToOverlay(release, release, glimmer, piece: true);
        var cpu2 = Machine(g, 0x80080290, []);
        foreach (uint a in h) cpu2.Put(a, withPiece.AsSpan((int)(a - Spyro2Overlay.Base), 8));
        cpu2.Put(start, withPiece.AsSpan(at, Math.Min(4096, withPiece.Length - at)));
        cpu2.Regs[4] = 30; cpu2.Call(h[0]);
        check(cpu2.Word(0x801DD088 + 4 * 30) == 0x800C8E50, "sinking (Spyro 2): with his sinking piece brought, the level's own animation 30 is shown");
        // The splash (2026-11-30): with the spray sprite's entry given, kind 0's sprite is the spray while the splash lasts and
        // one kind-0 particle goes off at Spyro for each of the splash's speeds; kind 0's own sprite is back after 40 frames.
        (uint, uint) sprayWords = (0x7FE0E060, 0x0038FF7F);
        byte[] splashCode = Spyro2SinkDeath.AddToOverlay(release, release, glimmer, piece: false, sprayWords);
        var cpu3 = Machine(g, 0x80080290, h.Select(x => x + 8));
        foreach (uint a in h) cpu3.Put(a, splashCode.AsSpan((int)(a - Spyro2Overlay.Base), 8));
        cpu3.Put(start, splashCode.AsSpan(at, Math.Min(4096, splashCode.Length - at)));
        cpu3.SetWord(g.ParticleTable, 0x800FC6C0);
        cpu3.Regs[4] = 30; cpu3.Call(h[0]);
        uint desc = cpu3.Word(g.ParticleTable);
        var sparks = cpu3.Calls.Where(c => c.At == 0x80080290).ToList();
        check(desc != 0x800FC6C0 && cpu3.Word(desc + 4) == sprayWords.Item1 && cpu3.Word(desc + 8) == sprayWords.Item2 && sparks.Count == SinkProgram.SplashVelocities.Count
                && sparks.All(c => c.A0 == 1 && c.A1 == 0 && c.A2 == g.SpyroPos) && sparks.Select(c => c.A3).Distinct().Count() == sparks.Count
                && sparks.Select((c, k) => (int)cpu3.Word(c.A3 + 8) == SinkProgram.SplashVelocities[k].Z).All(x => x),
            "drowning splash (Spyro 2): entering the water, kind 0's sprite is the spray and 12 sparks go off at Spyro, each at its speed (out and up)");
        cpu3.SetWord(g.StateTime, 39); cpu3.Call(h[3]);
        bool still = cpu3.Word(g.ParticleTable) == desc;
        cpu3.SetWord(g.StateTime, 40); cpu3.Call(h[3]);
        check(still && cpu3.Word(g.ParticleTable) == 0x800FC6C0, "drowning splash (Spyro 2): kind 0's own sprite is back once the sparks are gone (40 frames)");
        var cpu4 = Machine(g, 0x80080290, h.Select(x => x + 8));
        foreach (uint a in h) cpu4.Put(a, splashCode.AsSpan((int)(a - Spyro2Overlay.Base), 8));
        cpu4.Put(start, splashCode.AsSpan(at, Math.Min(4096, splashCode.Length - at)));
        cpu4.SetWord(g.ParticleTable, 0x800FC6C0); cpu4.SetWord(g.ParticleTable + 4 * 46, 0x800FC700); cpu4.SetWord(0x800FC704, 0x11112222); cpu4.SetWord(0x800FC708, 0x33334444);
        cpu4.Regs[4] = 30; cpu4.Call(h[0]);
        check(cpu4.Word(cpu4.Word(g.ParticleTable) + 4) == 0x11112222 && cpu4.Word(cpu4.Word(g.ParticleTable) + 8) == 0x33334444,
            "drowning splash (Spyro 2): a level with a spray of its own (its swimming splash, kind 46) splashes with that one");
        var cpu5 = Machine(g, 0x80080290, h.Select(x => x + 8));
        foreach (uint a in h) cpu5.Put(a, code.AsSpan((int)(a - Spyro2Overlay.Base), 8));
        cpu5.Put(start, code.AsSpan(at, Math.Min(4096, code.Length - at)));
        cpu5.SetWord(g.ParticleTable, 0x800FC6C0);
        cpu5.Regs[4] = 30; cpu5.Call(h[0]);
        check(cpu5.Word(g.ParticleTable) == 0x800FC6C0 && cpu5.Calls.Any(c => c.At == 0x80080290 && c.A0 == 5 && c.A1 == 10),
            "drowning splash (Spyro 2): with no spray at all the program does what the games' own sinking does (the level's stars)");
        // Wanted: a Glimmer ground that brought deadly sinking ground; not Mystic Marsh's, not one without it.
        var ground = new Spyro2NewGround { Kinds = [[8], [0, 1, 0]] };
        check(Spyro2SinkDeath.Wanted(glimmer, ground) && !Spyro2SinkDeath.Wanted(glimmer, new Spyro2NewGround()) && !Spyro2SinkDeath.Wanted(Spyro2Levels.All[16], ground),
            "sinking (Spyro 2): Create BIN gives the program to a level whose new ground brought deadly sinking ground (not to a sinking level)");
    }

    static void Yotd(Action<bool, string> check)
    {
        var g = YearOfTheDragonSinkDeath.Game;
        uint b = YearOfTheDragonSinkDeath.OverlayBase;
        // A level's code: two sectors, the header's hooks (one of them none), the end word, the particle spawner.
        byte[] release = new byte[4096];
        W32(release, 0, 0x22); W32(release, 4, b + 4000); W32(release, 0x14, 0x80090000);
        uint enter = b + 0x800, speeds = b + 0x880, moves = b + 0x900, checks = b + 0x980;
        W32(release, 0x2C, enter); W32(release, 0x1C, speeds); W32(release, 0x20, moves); W32(release, 0x28, 0); W32(release, 0x30, checks);
        byte[] code = YearOfTheDragonSinkDeath.AddToOverlay(release, "Sunny Villa", piece: false);
        uint start = b + (uint)release.Length;
        check(code.Length == release.Length + 2048 && SinkProgram.Find(code) == release.Length && code.AsSpan(0x34, release.Length - 0x34).SequenceEqual(release.AsSpan(0x34)),
            "sinking (Year of the Dragon): the program lies in one whole sector added after the level's code; its code and data are as they were");
        check(new[] { 0x1C, 0x20, 0x28, 0x2C, 0x30 }.All(o => U32(code, o) > start && U32(code, o) < start + 2048) && U32(code, 0x14) == 0x80090000 && U32(code, 4) == b + 4000,
            "sinking (Year of the Dragon): the header's five state hooks name the wrappers (the end word, which unscrambles the code, kept)");
        check(ReferenceEquals(YearOfTheDragonSinkDeath.AddToOverlay(code, "Sunny Villa", false), code), "sinking (Year of the Dragon): a level carrying the program is left as it is");
        var cpu = Machine(g, 0x80090000, [enter, speeds, moves, checks]);
        cpu.Put(b, code.AsSpan(0, 0x40));
        cpu.Put(start, code.AsSpan(release.Length, 2048));
        foreach (uint a in g.AlsoCleared) cpu.SetWord(a, 99);
        cpu.Regs[4] = 30; cpu.Call(cpu.Word(b + 0x2C));
        check(cpu.Word(g.Medium) == 7 && cpu.Byte(g.Sinking) == 1 && cpu.Word(g.CameraHold) == 15 && g.AlsoCleared.All(a => cpu.Word(a) == 0) && cpu.Calls.Any(c => c.At == 0x80090000 && c.A0 == 5),
            "sinking (Year of the Dragon): entering state 30 as Charmed Ridge's code (medium 7, its two words cleared, the splash)");
        int before = cpu.Calls.Count;
        cpu.Regs[4] = 12; cpu.Call(cpu.Word(b + 0x2C));
        check(cpu.Calls.Skip(before).Any(c => c.At == enter), "sinking (Year of the Dragon): any other state goes on to the level's own enter hook");
        var (frames, z) = Sink(cpu, g, cpu.Word(b + 0x1C), cpu.Word(b + 0x20), cpu.Word(b + 0x30), cpu.Word(b + 0x28));
        check(frames is >= 70 and <= 75 && cpu.Calls.Count(c => c.At == g.Die) == 1 && 5000 * 16 - z is > 32 * 16 and < 40 * 16,
            $"sinking (Year of the Dragon): he sinks {(5000 * 16 - z) / 16f:0.#} units and the life-lost routine (0x800498E4) runs once after {frames} frames");
        check(cpu.Calls.Count(c => c.At == g.Extra!.Value.Routine && c.A0 == g.Extra.Value.Argument) >= frames, "sinking (Year of the Dragon): the third hook's call for the state each frame");
        cpu.SetWord(g.State, 3); before = cpu.Calls.Count;
        cpu.Call(cpu.Word(b + 0x28));
        check(cpu.Calls.Count == before, "sinking (Year of the Dragon): a hook the level has none of does nothing in other states");
        // Native: an enter hook whose jump table sends state 30 to its own case.
        byte[] native = (byte[])release.Clone();
        uint table = b + 0xC00;
        uint[] fn = [0x27BDFFE0, 0x2483FFED, 0x2C62005B, 0x00031080, 0x3C018007, 0x00220821, 0x8C220000 | (table & 0xFFFF), 0x00400008, 0];
        for (int i = 0; i < fn.Length; i++) W32(native, 0x800 + 4 * i, fn[i]);
        for (int i = 0; i < 91; i++) W32(native, 0xC00 + 4 * i, b + 0x900);
        check(!YearOfTheDragonSinkDeath.Native(native), "sinking (Year of the Dragon): a level whose enter hook has no case of its own for state 30 takes the program");
        W32(native, 0xC00 + 4 * (30 - 19), b + 0x940);
        check(YearOfTheDragonSinkDeath.Native(native), "sinking (Year of the Dragon): a level whose enter hook has its own case for state 30 (Charmed Ridge) sinks Spyro itself");
        check(YearOfTheDragonSinkDeath.Wanted(new YotdNewGround { Kinds = [[3, 0], [0, 1, 0]] }) && !YearOfTheDragonSinkDeath.Wanted(new YotdNewGround()),
            "sinking (Year of the Dragon): Create BIN gives the program where the new ground brought deadly sinking ground");
    }

    static void Pieces(Action<bool, string> check)
    {
        // Spyro 2: a level file whose model list holds Spyro's piece 18 then a model (class 5), and Mystic Marsh's with piece 30.
        static byte[] S2Entry(int pieceId, int pieceBytes)
        {
            byte[] e = new byte[0x2100];
            int[][] subs = [[0x800, 0x800], [0x1000, 0x800], [0x1800, 0x800], [0x2000, 0x100]];
            for (int k = 0; k < 4; k++) { BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(8 * k), subs[k][0]); BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(8 * k + 4), subs[k][1]); }
            int at = 0x1800;
            BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(at), pieceId); BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(at + 4), pieceBytes);
            for (int i = 0; i < pieceBytes; i++) e[at + 8 + i] = (byte)(0x40 + i);
            int end = at + 8 + pieceBytes;
            BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(end), -1);
            for (int i = 0; i < 16; i++) e[end + 4 + i] = (byte)(0xA0 + i);
            int[] regs = [0x1800, end + 4, end + 20];
            ushort[] classes = [0, 5, 0];
            for (int i = 0; i < 3; i++) { BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(Spyro2Models.RegistrationOffsets + 4 * i), regs[i]); BinaryPrimitives.WriteUInt16LittleEndian(e.AsSpan(Spyro2Models.RegistrationClasses + 2 * i), classes[i]); }
            e[end + 20] = 0x77;
            for (int i = 0; i < 0x100; i++) e[0x2000 + i] = (byte)i;
            return e;
        }
        byte[] host = S2Entry(18, 8), marsh = S2Entry(30, 12);
        byte[]? with = Spyro2SinkDeath.WithSinkPiece(host, marsh, "Glimmer");
        check(with is not null, "sinking piece (Spyro 2): brought into a level without it");
        if (with is null) return;
        var subs = Spyro2LevelData.Subfile(with, "Glimmer");
        var (pieces, end) = SinkProgram.Pieces(with.AsSpan(subs[2].Offset, subs[2].Size), 0, subs[2].Size);
        var regs = Spyro2Models.Registered(with);
        check(pieces.Select(p => p.Id).SequenceEqual([18, 30]) && end == 8 + 8 + 8 + 12 && with.AsSpan(subs[2].Offset + 16 + 8, 12).SequenceEqual(marsh.AsSpan(0x1800 + 8, 12)),
            "sinking piece (Spyro 2): Spyro's pieces are 18 then Mystic Marsh's 30, before the list's end word");
        check(regs.Count == 3 && regs[0].EntryOffset == subs[2].Offset && regs[1].Class == 5 && with[regs[1].EntryOffset] == 0xA0 && with[regs[2].EntryOffset] == 0x77,
            "sinking piece (Spyro 2): the model after the pieces and the end slot moved with them (their registrations too)");
        check(with.AsSpan(subs[3].Offset, subs[3].Size).SequenceEqual(host.AsSpan(0x2000, 0x100)) && subs[3].Offset % 2048 == 0 && subs[2].Size % 2048 == 0,
            "sinking piece (Spyro 2): the object file follows on the next sector boundary, as it was");
        check(Spyro2SinkDeath.WithSinkPiece(with, marsh, "Glimmer") is null && Spyro2SinkDeath.WithSinkPiece(marsh, marsh, "Mystic Marsh") is null,
            "sinking piece (Spyro 2): a level carrying it is left as it is");

        // Year of the Dragon: the main area's model file: its first word (the end slot's place), the pieces, a model, the end.
        static byte[] Y3Entry(int pieceId, int pieceBytes)
        {
            byte[] e = new byte[0x2100];
            int[][] subs = [[0x800, 0x800], [0x1000, 0x800], [0x1800, 0x800], [0x2000, 0x100]];
            for (int k = 0; k < 4; k++) { BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(8 * k), subs[k][0]); BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(8 * k + 4), subs[k][1]); }
            int at = 0x1804;
            BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(at), pieceId); BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(at + 4), pieceBytes);
            for (int i = 0; i < pieceBytes; i++) e[at + 8 + i] = (byte)(0x40 + i);
            int end = at + 8 + pieceBytes;
            BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(end), -1);
            for (int i = 0; i < 16; i++) e[end + 4 + i] = (byte)(0xA0 + i);
            BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(0x1800), end + 20 - 0x1800);
            int[] regs = [at, end + 4, end + 20];
            ushort[] classes = [0, 7, 0];
            for (int i = 0; i < 3; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(YearOfTheDragonAreaData.RegistrationOffsets + 4 * i), regs[i]);
                BinaryPrimitives.WriteUInt16LittleEndian(e.AsSpan(YearOfTheDragonAreaData.RegistrationClasses + 2 * i), classes[i]);
            }
            e[end + 20] = 0x77;
            for (int i = 0; i < 0x100; i++) e[0x2000 + i] = (byte)i;
            return e;
        }
        byte[] villa = Y3Entry(19, 8), ridge = Y3Entry(30, 12);
        byte[]? y = YearOfTheDragonSinkDeath.WithSinkPiece(villa, ridge, "Sunny Villa");
        check(y is not null && YearOfTheDragonSinkDeath.Carries(y, "Sunny Villa") && !YearOfTheDragonSinkDeath.Carries(villa, "Sunny Villa"), "sinking piece (Year of the Dragon): brought into a level without it");
        if (y is null) return;
        var ys = YearOfTheDragonAreaData.Subfiles(y, "Sunny Villa");
        var yr = YearOfTheDragonAreaData.Registered(y, YearOfTheDragonAreaData.RegistrationOffsets, YearOfTheDragonAreaData.RegistrationClasses);
        check(yr.Count == 3 && yr[0].Offset == ys[2].Offset + 4 && y[yr[1].Offset] == 0xA0 && y[yr[2].Offset] == 0x77 && BinaryPrimitives.ReadInt32LittleEndian(y.AsSpan(ys[2].Offset)) == yr[2].Offset - ys[2].Offset,
            "sinking piece (Year of the Dragon): the model after the pieces, the end slot and the model file's first word moved with them");
        check(y.AsSpan(ys[3].Offset, ys[3].Size).SequenceEqual(villa.AsSpan(0x2000, 0x100)) && YearOfTheDragonSinkDeath.WithSinkPiece(y, ridge, "Sunny Villa") is null,
            "sinking piece (Year of the Dragon): the object file as it was; a level carrying it is left as it is");
    }

    static bool Throws(Action a, string words)
    {
        try { a(); return false; }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException) { return e.Message.Contains(words, StringComparison.OrdinalIgnoreCase); }
    }
}
