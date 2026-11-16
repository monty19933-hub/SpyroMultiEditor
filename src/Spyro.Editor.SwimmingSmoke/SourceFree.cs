using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

/// <summary>Checks without any disc: the swim-water kind, which levels swim, the scene Create BIN compiles (swim floors on,
/// deadly water off, byte for byte the old water), the importer's marking and the controller's code.</summary>
static class SourceFree
{
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new InvalidOperationException(what); }
    static void Refuse(Action a, string what) { try { a(); } catch (InvalidDataException) { checks++; return; } throw new InvalidOperationException(what); }

    public static int Run()
    {
        Kind();
        Rule();
        Prepare();
        Mark();
        Compile();
        Controller();
        Console.WriteLine($"SWIM_FREE_OK checks={checks}");
        return 0;
    }

    static void Kind()
    {
        var k = AuthoredSurfaceKind.SwimWater;
        Check(k.Type == NativeSwimming.SwimRecordType && k.Type == 3 && k.Param1 == 0 && k.Param2 == 0, "swim water is the native type-3 record");
        Check(k.NativeRecord().SequenceEqual(new byte[] { 3, 0, 0, 0 }), "its record is the type word alone, as the game's type-3 records");
        Check(k.IsSupported && !AuthoredSurfaceKind.All.Contains(k), "a built level may have it, but it is not a Tile Type choice");
        Check(k != AuthoredSurfaceKind.Water && AuthoredSurfaceKind.Water.Type == 0, "it is not the water that costs a life");
        var json = System.Text.Json.JsonSerializer.Serialize(k);
        Check(System.Text.Json.JsonSerializer.Deserialize<AuthoredSurfaceKind>(json) == k, "it is saved and read back with the scene");
    }

    static SceneDocument Scene(string? game, params AuthoredSurface[] surfaces) =>
        SceneDocument.New("Swim Test") with { Surfaces = surfaces, SourceGame = game,
            TargetBinding = new SceneTargetBinding("drycanyon", 21, 24, 23, UniversalSourceLibrary.OriginalUsaSha256, 177) };

    static AuthoredSurface Face(string id, float z, AuthoredSurfaceKind? kind, bool textured = true, float tilt = 0) =>
        new(new Guid(id.PadLeft(32, '0')).ToString("N"), [new(0, 0, z), new(256, 0, z + tilt), new(256, 256, z + tilt), new(0, 256, z)], new(90, 90, 200, 255),
            textured ? new AuthoredMaterial(10, 1) : null) { Kind = kind };

    static void Rule()
    {
        Check(NativeSwimming.MadeForSwimming("Spyro 2") && NativeSwimming.MadeForSwimming("Year of the Dragon"), "Spyro 2's and Year of the Dragon's levels swim");
        Check(!NativeSwimming.MadeForSwimming(null) && !NativeSwimming.MadeForSwimming("Crash Bandicoot 3") && !NativeSwimming.MadeForSwimming(""), "no other level swims");
        var swim = Face("1", 100, AuthoredSurfaceKind.SwimWater);
        Check(NativeSwimming.Applies(Scene("Year of the Dragon", swim)), "a level from Year of the Dragon with swim water swims");
        Check(!NativeSwimming.Applies(Scene(null, swim)), "the same water in a Spyro the Dragon level does not");
        Check(!NativeSwimming.Applies(Scene("Spyro 2", Face("2", 0, null))), "a level without swim water needs nothing");
        Check(NativeSwimming.WhyNot(Scene("Spyro 2", swim)) == null, "a ground level's place can swim");
        string? fresh = NativeSwimming.WhyNot(Scene("Spyro 2", swim) with { TargetBinding = null });
        Check(fresh != null && fresh.Contains("new level slot"), "the new level slot cannot, and says so");
        foreach (int world in new[] { 70, 71, 74 })
            Check(NativeSwimming.WhyNot(Scene("Spyro 2", swim) with { TargetBinding = null, WorldLevelId = world }) == null,
                $"a level of the new world (slot {world}) can swim");
        string? flight = NativeSwimming.WhyNot(Scene("Year of the Dragon", swim) with
            { TargetBinding = new SceneTargetBinding("sunnyflight", 15, 20, 19, UniversalSourceLibrary.OriginalUsaSha256, 0) });
        Check(flight != null && flight.Contains("flight level"), "a flight level's place cannot, and says so");
        Check(NativeSwimming.WhyNot(Scene(null, swim) with { TargetBinding = null }) == null, "a level that does not swim is never refused for it");
    }

    static void Prepare()
    {
        var ground = Face("10", 0, null);
        var lava = Face("11", 0, AuthoredSurfaceKind.Lava);
        var plain = Scene("Year of the Dragon", ground, lava);
        Check(ReferenceEquals(NativeSwimming.Prepare(plain), plain), "a level without swim water is compiled exactly as it is");
        Check(ReferenceEquals(NativeSwimming.Prepare(Scene(null, ground)), Scene(null, ground)) || NativeSwimming.Prepare(Scene(null, ground)).Surfaces.SequenceEqual([ground]),
            "a Spyro the Dragon level too");

        var flat = Face("12", 100, AuthoredSurfaceKind.SwimWater);
        var steep = Face("13", 100, AuthoredSurfaceKind.SwimWater, tilt: 200);
        var bare = Face("14", 100, AuthoredSurfaceKind.SwimWater, textured: false);
        var on = NativeSwimming.Prepare(Scene("Spyro 2", ground, flat, steep, bare));
        Check(on.Surfaces.Count == 4 && on.Surfaces[0] == ground, "every face stays, in its place");
        Check(on.Surfaces[1].Kind == null && on.Surfaces[1].NoCollision && on.Surfaces[1].Vertices.SequenceEqual(flat.Vertices), "the water is drawn where it was, Spyro passes through it");
        Check(on.Surfaces[1].CloseDetail, "the water is cut up close, so the water in front of Spyro is drawn over him");
        // See-through water (the importers' AuthoredMaterial.SeeThrough) stays see-through when it is drawn only, so a diving
        // Spyro shows through it; its swim floor is collision only (nothing drawn).
        var glass = flat with { Material = flat.Material! with { SeeThrough = 1, Image = "/water.png" } };
        var seen = NativeSwimming.Prepare(Scene("Spyro 2", ground, glass));
        Check(seen.Surfaces[1].Material?.SeeThrough == 1 && seen.Surfaces[1].NoCollision && seen.CollisionFaces!.Single().Kind == AuthoredSurfaceKind.SwimWater,
            "see-through swim water stays see-through, drawn only, over its swim floor");
        // Drain its water (the owner's choice): the swim water goes, drawn and undrawn; other ground and deadly water stay.
        var deadly = Face("15", 100, AuthoredSurfaceKind.Water);
        var swimUndrawn = new AuthoredCollisionFace([new(0, 0, 50), new(10, 0, 50), new(10, 10, 50)], AuthoredSurfaceKind.SwimWater);
        var full = Scene("Spyro 2", ground, flat, deadly) with { CollisionFaces = [swimUndrawn] };
        var drained = NativeSwimming.Drain(full);
        Check(drained.Surfaces.SequenceEqual([ground, deadly]) && (drained.CollisionFaces?.Count ?? 0) == 0 && !NativeSwimming.Applies(drained),
            "drained: no swim water left (pools are dips to walk in), the rest as it was, no swimming");
        Check(ReferenceEquals(NativeSwimming.Drain(plain), plain), "draining a level without swim water changes nothing");
        Check(on.Surfaces[2].Kind == null && on.Surfaces[2].NoCollision, "steep water (a fall) is drawn only");
        Check(on.Surfaces[3] == bare, "untextured water keeps its collision (its drawing comes from it) and is the swim floor itself");
        Check(on.CollisionFaces is { Count: 1 } floors && floors[0].Kind == AuthoredSurfaceKind.SwimWater &&
              floors[0].Vertices.Zip(flat.Vertices).All(p => p.First.X == p.Second.X && p.First.Y == p.Second.Y && p.First.Z == p.Second.Z - NativeSwimming.SwimDepth),
            "one swim floor under the flat water, SwimDepth below it");
        Check(NativeSwimming.SwimDepth is >= 8 and <= 22, "Spyro (22 units up from his feet) is sunk to his shoulders, not under");
        var undrawn = new AuthoredCollisionFace([new(0, 0, 50), new(10, 0, 50), new(10, 10, 50)], AuthoredSurfaceKind.SwimWater);
        var withUndrawn = NativeSwimming.Prepare(Scene("Spyro 2", ground) with { CollisionFaces = [undrawn] });
        Check(withUndrawn.CollisionFaces!.Single().Vertices.All(v => v.Z == 50 - NativeSwimming.SwimDepth), "undrawn swim water goes down as deep");

        var off = NativeSwimming.Prepare(Scene(null, ground, flat) with { CollisionFaces = [undrawn] });
        Check(off.Surfaces[1] == flat with { Kind = AuthoredSurfaceKind.Water } && off.CollisionFaces!.Single().Kind == AuthoredSurfaceKind.Water,
            "in a level that does not swim, swim water costs a life (the game's water), drawn and undrawn");
        Check(off.Surfaces[0] == ground && off.Surfaces.Count == 2, "and nothing else changes");
    }

    static void Mark()
    {
        var water = Face("20", 300, AuthoredSurfaceKind.Water);
        var mud = Face("21", 300, AuthoredSurfaceKind.Water) with { Vertices = [new(512, 0, 300), new(768, 0, 300), new(768, 256, 300), new(512, 256, 300)] };
        var lava = Face("22", 300, AuthoredSurfaceKind.Lava);
        var scene = Scene(null, water, mud, lava);
        // The game's water collision covers the first face (before the import's lift of 40), not the second (its sinking mud).
        (Vector3f, Vector3f, Vector3f)[] bits = [(new(0, 0, 260), new(256, 0, 260), new(256, 256, 260)), (new(0, 0, 260), new(256, 256, 260), new(0, 256, 260))];
        var marked = NativeSwimming.MarkSwimWater(scene, bits, 40, NativeSwimming.YearOfTheDragon);
        Check(marked.SourceGame == "Year of the Dragon", "the level records the game it was made for");
        Check(marked.Surfaces[0].Kind == AuthoredSurfaceKind.SwimWater, "water on the game's swimmable collision is swim water (after the lift)");
        Check(marked.Surfaces[1].Kind == AuthoredSurfaceKind.Water, "water that is not (sinking ground) still costs a life");
        Check(marked.Surfaces[2].Kind == AuthoredSurfaceKind.Lava, "other ground is left alone");
        Check(NativeSwimming.MarkSwimWater(scene, bits, 0, NativeSwimming.YearOfTheDragon).Surfaces[0].Kind == AuthoredSurfaceKind.Water,
            "the lift is taken into account (a face 40 units off the collision is not on it)");
    }

    static void Compile()
    {
        var mats = new List<AuthoredMaterial> { new(10, 1) };
        var ground = Face("30", 0, null);
        var swim = Face("31", 300, AuthoredSurfaceKind.SwimWater);
        var asWater = Face("31", 300, AuthoredSurfaceKind.Water);
        byte[] today = NativeAuthoredMesh.Compile(Scene(null, ground, asWater), mats);
        byte[] offNow = NativeAuthoredMesh.Compile(NativeSwimming.Prepare(Scene(null, ground, swim)), mats);
        Check(today.AsSpan().SequenceEqual(offNow), "swimming off compiles byte for byte as the water that costs a life");
        byte[] on = NativeAuthoredMesh.Compile(NativeSwimming.Prepare(Scene("Spyro 2", ground, swim)), mats);
        Check(!on.AsSpan().SequenceEqual(today), "swimming on compiles its swim floor");
        // The swim floor's record: a 4-byte type-3 record among the level's special records.
        Check(Contains(on, [3, 0, 0, 0]) && on.Length > 0, "the compiled level has the swim-water record");
    }

    static bool Contains(byte[] hay, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= hay.Length; i += 4) if (hay.AsSpan(i, needle.Length).SequenceEqual(needle)) return true;
        return false;
    }

    static void Controller()
    {
        const uint at = 0x80089000, update = 0x8007B000;
        var (code, entry, data) = NativeSwimming.ControllerCode(at, update);
        uint W(uint a) => BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan((int)(a - at)));
        Check(entry == at && code.Length % 4 == 0 && code.Length < 1600, "the controller is small and starts with its entry");
        Check(data == at + code.Length - NativeSwimming.DataBytes && code.AsSpan(code.Length - NativeSwimming.DataBytes).ToArray().All(b => b == 0),
            "its data (mode, swim floor height, filled slots) is at the end, zero when the level loads");
        var words = Enumerable.Range(0, (code.Length - NativeSwimming.DataBytes) / 4).Select(i => (A: at + 4 * (uint)i, W: W(at + 4 * (uint)i))).ToList();
        // The entry goes on to the level's own update.
        var jump = words.First(w => UniversalMips.Op(w.W) == 2 && ((w.W & 0x3FFFFFF) << 2 | 0x80000000) == update);
        Check(jump.A < at + 0x60, "the entry runs the controller, then jumps on to the level's own update");
        // Every branch and jump lands inside the controller.
        foreach (var (a, w) in words)
        {
            if (UniversalMips.IsPcRelative(w)) Check(UniversalMips.BranchTarget(w, a) is var t && t >= at && t < data, $"branch at 0x{a:X8} stays inside");
            if (UniversalMips.Op(w) == 3)
            {
                uint t = (w & 0x3FFFFFF) << 2 | 0x80000000;
                Check(t is >= at and < 0x80089000 + 0x1000 || t == NativeSwimming.SetState || t == NativeSwimming.FloorSearch, $"call at 0x{a:X8} goes to the controller, the state setter or the floor search");
            }
        }
        Check(words.Count(w => w.W == UniversalMips.EncodeJ(3, NativeSwimming.SetState)) >= 3, "it sets Spyro's state with the game's own setter (fall, flight)");
        Check(words.Any(w => w.W == UniversalMips.EncodeJ(3, NativeSwimming.FloorSearch)), "a dive asks the game's floor search how deep the water is");
        bool Reads(uint address) => words.Any(w => UniversalMips.Op(w.W) == 15 && (uint)(UniversalMips.Imm(w.W) << 16) + 0 == ((address + 0x8000) & 0xFFFF0000)) &&
            words.Any(w => UniversalMips.Imm(w.W) == (address & 0xFFFF) && UniversalMips.IsLoad(w.W));
        Check(Reads(NativeSwimming.FloorFlag) && Reads(NativeSwimming.SpecialTable) && Reads(NativeSwimming.FloorZ), "it reads the floor under Spyro and its ground record");
        Check(Reads(NativeSwimming.GameState), "it acts only in play");
        Check(words.Any(w => w.W == UniversalMips.EncodeI(9, 0, 10, NativeSwimming.SwimRecordType)), "it looks for the swim-water record type");
        Check(NativeSwimming.SwimSpeed is > 1000 and < 2394 && NativeSwimming.DiveSpeed < NativeSwimming.DashSpeed, "surface swimming is slower than the dive, the dash fastest");
        Check(NativeSwimming.DiveStart + 256 < NativeSwimming.DiveMinDepth && NativeSwimming.SurfaceReach < NativeSwimming.DiveStart,
            "a dive starts under the surface reach and above the bottom");
        Check(NativeSwimming.FlightFall - NativeSwimming.DiveVertical > -0x1000 && NativeSwimming.FlightFall + NativeSwimming.DiveVertical <= 0x800,
            "the vertical speeds stay inside the flight's own (no flap up, no dive state)");
        // Placed elsewhere it is the same code moved (only its own addresses change).
        var (moved, _, _) = NativeSwimming.ControllerCode(at + 0x400, update);
        Check(moved.Length == code.Length, "the code has one size wherever it goes");
    }
}
