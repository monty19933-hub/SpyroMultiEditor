using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Universal;

/// <summary>Spyro 2's orb in Spyro the Dragon looks and moves as Spyro 2's own (Spyro2OrbLook; owner 2026-11-29: "the orb
/// doesnt bounce and isnt the green and gold color is should be"): its size, its green ball, and the objective update
/// run on a test CPU: a fresh orb starts at the bottom of its bounce where it was put, then turns and bounces exactly as
/// Spyro2OrbLook.Step says (back where it was put every 29 updates), its sparkles falling due where it lands; the egg
/// still turns slowly and stays put. The old code (a turn only, a pale blue ball, 2.2 x Spyro 2's size) fails these.</summary>
static class OrbLook
{
    static int _checks;
    static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("FAILED: " + what);
    }

    public static int Run()
    {
        Look();
        Update();
        PickupTrails();
        return _checks;
    }

    static void Look()
    {
        Check(Spyro2OrbLook.Lift(0) == 0 && Spyro2OrbLook.Height == 287 && Spyro2OrbLook.Lift(1) == 40 && Spyro2OrbLook.Lift(27) == 27, "the release orb reaches 287 units above its landing");
        Check(Enumerable.Range(0, 27).All(p => Spyro2OrbLook.Lift(p + 1) - Spyro2OrbLook.Lift(p) == 40 - 3 * p), "the donor starts each throw at 40 and loses 3 per update");
        Check(Spyro2OrbLook.Step(27, 0x40, 1027) == (Spyro2OrbLook.Resting, 0x48, 1000) && Spyro2OrbLook.Step(Spyro2OrbLook.Resting, 0x48, 1000) == (0, 0x50, 1000),
            "the orb lands and pauses for an update before another throw");
        int phase = 0, yaw = 91, z = 1000, top = z;
        bool turn = true;
        for (int k = 0; k < 29; k++)
        {
            (phase, yaw, z) = Spyro2OrbLook.Step(phase, yaw, z);
            top = Math.Max(top, z);
            turn &= yaw == ((91 + 8 * (k + 1)) & 255);
        }
        Check(phase == 0 && turn && z == 1000 && top == 1287, "a throw returns to its original height while the orb's turn continues");
        var (r, g, b) = Spyro2OrbLook.Ball;
        Check(g > 2 * r && g > 2 * b, "the ball is green");
        var lit = Spyro2OrbLook.Shade(0, 0, -1); var dark = Spyro2OrbLook.Shade(0, 0, 1);
        Check(lit.G > dark.G && lit.G > lit.R && dark.G > dark.R, "shaded by its slope, green on both sides");
        Check(Spyro2OrbLook.Shade(3, 4, -5) == Spyro2OrbLook.Shade(-4, 3, -5),
            "equal slopes keep the same light as the orb spins");
        Check(ObjectiveCollectibles.OrbSize == 2 && ObjectiveCollectibles.OrbCentre == Spyro2OrbLook.Centre && ObjectiveCollectibles.OrbGlow == Spyro2OrbLook.Ball,
            "Spyro the Dragon's orb: Spyro 2's size (still models drawn at twice), its middle 144 up, the green ball");
        Check(UniversalSpecialBehaviors.OrbSpin == Spyro2OrbLook.Turn, "it turns as Spyro 2's");
    }

    const uint Array = 0x80100000, Props = 0x80110000, At = 0x80090000;

    static void Update()
    {
        foreach (bool both in new[] { false, true })
        {
            int[] classes = both ? [ObjectiveCollectibles.OrbClass, ObjectiveCollectibles.EggClass] : [ObjectiveCollectibles.OrbClass];
            byte[] code = UniversalSpecialBehaviors.ObjectiveUpdateCode(classes, At);
            Check(code.Length <= ObjectiveCollectibles.OrbCodeBytes, $"the update fits its estimate ({code.Length})");
            var cpu = new ObjectivesCpu();
            cpu.Put(At, code);
            const uint PlayModelSound = 0x8003851C, Model = 0x80111000;
            cpu.Stubs[PlayModelSound] = null;
            cpu.Stubs[NativeSwimming.FloorSearch] = 0;
            cpu.SetWord(0x80076378 + 4 * ObjectiveCollectibles.OrbClass, Model);
            cpu.SetByte(Model + Spyro2OrbLook.LandingSoundByte, 79);
            cpu.SetWord(0x80075828, Array); cpu.SetWord(0x80075890, Array + 0x58u * (uint)classes.Length);
            for (int i = 0; i < classes.Length; i++)
            {
                uint rec = Array + 0x58u * (uint)i;
                cpu.SetWord(rec, Props + 0x100u * (uint)i);
                cpu.SetByte(rec + 0x36, (byte)classes[i]); cpu.SetByte(rec + 0x37, (byte)(classes[i] >> 8));
                cpu.SetWord(rec + 0x0C, 50000); cpu.SetWord(rec + 0x10, 60000); cpu.SetWord(rec + 0x14, 10000);
                cpu.SetByte(rec + 0x46, classes[i] == ObjectiveCollectibles.OrbClass ? (byte)0x5B : (byte)0x20); cpu.SetByte(rec + UniversalSpecialBehaviors.HideByte, 0xFF);
            }
            int phase = 0, yaw = cpu.Byte(Array + 0x46), z = 10000, landed = 0, top = 0;
            bool ok = true, due = true, landingCue = true;
            for (int k = 0; k < 95; k++)
            {
                cpu.Calls.Clear();
                cpu.Call(At);
                (phase, yaw, z) = Spyro2OrbLook.Step(phase, yaw, z);
                ok &= cpu.Byte(Array + 0x46) == yaw && (int)cpu.Word(Array + 0x14) == z && cpu.Byte(Array + 0x48) == phase;
                uint countdown = cpu.Word(Props + 4);
                var effects = cpu.Calls.Where(c => c.At != NativeSwimming.FloorSearch).ToArray();
                due &= phase == Spyro2OrbLook.Resting ? countdown == 1 : countdown > 29;
                if (phase == Spyro2OrbLook.Resting)
                {
                    landed++;
                    landingCue &= effects.Length == 1 && effects[0].At == PlayModelSound &&
                        effects[0].A0 == Array && effects[0].A1 == Spyro2OrbLook.LandingSoundSlot && effects[0].A2 == 0;
                }
                else landingCue &= effects.Length == 0;
                top = Math.Max(top, z);
            }
            Check(ok, $"the orb turns and bounces as Spyro2OrbLook.Step says ({(both ? "with the egg" : "alone")})");
            Check(landed == 3 && top == 10000 + Spyro2OrbLook.Height, $"it lands every 29 updates and rises 287 ({landed}, {top})");
            Check(due, "its sparkles fall due where it lands, not between");
            Check(landingCue, "the dedicated landing slot plays once on the ground-contact update");
            if (!both)
            {
                const uint floor = 10000, lastNormal = 0x80077368;
                cpu.SetByte(Array + 0x48, 0);
                cpu.SetWord(Array + 0x14, floor + 1024);
                cpu.SetWord(lastNormal, 352);
                cpu.Handlers[NativeSwimming.FloorSearch] = c => { c.SetWord(lastNormal, 999); return floor; };
                int firstContact = 0;
                cpu.Calls.Clear();
                for (int i = 1; i <= 80; i++)
                {
                    cpu.Call(At);
                    if (cpu.Byte(Array + 0x48) == Spyro2OrbLook.Resting) { firstContact = i; break; }
                }
                Check(firstContact > 28 && cpu.Word(Array + 0x14) == floor &&
                    cpu.Calls.Count(c => c.At == PlayModelSound) == 1 && cpu.Word(lastNormal) == 352,
                    "an elevated orb continues falling to the real floor and leaves the player's collision result intact");
                cpu.Handlers.Remove(NativeSwimming.FloorSearch);
            }
            if (!both)
            {
                // Spyro 2's own collect: touched, its bit (the game's routine), its own sound, then out of sight and a glow of
                // sparkles from where it was for a few frames, then it goes.
                cpu.SetByte(Model + Spyro2OrbLook.LandingSoundByte, 0xFF);
                cpu.SetByte(Array + 0x48, 27);
                cpu.SetWord(Array + 0x14, 10027);
                cpu.Calls.Clear();
                cpu.Call(At);
                Check(cpu.Byte(Array + 0x48) == Spyro2OrbLook.Resting && cpu.Word(Array + 0x14) == 10000 &&
                    cpu.Calls.All(c => c.At == NativeSwimming.FloorSearch),
                    "an old model or a full bank can omit the landing cue without stopping its other sounds");
                const uint Particles = 0x80120000;
                cpu.SetWord(0x800758E4, Particles);
                List<uint> glowZ = [];
                cpu.Handlers[Particles] = c => { glowZ.Add(c.Word(c.Regs[6] + 8)); return 0; };
                cpu.Handlers[0x8003B854] = c =>
                {
                    uint row = (c.Regs[5] - c.Word(0x80075828)) / 0x58, level = c.Word(0x80075964);
                    uint at = 0x80077908 + 32 * level + 4 * (row >> 5);
                    c.SetWord(at, c.Word(at) | 1u << (int)(row & 31));
                    return 0;
                };
                foreach (uint f in new uint[] { 0x8003851C, 0x80052568 }) cpu.Stubs[f] = null;
                cpu.SetByte(Model + 4, 53);
                cpu.SetWord(NativeSwimming.SoundOverride, 0x80);
                cpu.SetWord(NativeSwimming.SoundVolume, 0x23001800);
                cpu.Handlers[NativeSwimming.PlaySound] = c =>
                {
                    Check(c.Word(NativeSwimming.SoundOverride) == 0x81 && c.Word(NativeSwimming.SoundVolume) == 0x3CCC3CCC,
                        "the pickup starts with equal left and right volume and preserves unrelated sound flags");
                    c.SetWord(NativeSwimming.SoundOverride, 0x80);
                    return 0;
                };
                bool missed = true;
                foreach (var (dx, dy, dz) in new[] { (512, 0, 0), (-500, 32, 0), (32, -500, 0), (0, 0, 512), (0, 0, -512) })
                {
                    int centre = (int)cpu.Word(Array + 0x14) + Spyro2OrbLook.Centre;
                    cpu.SetWord(0x80078A58, (uint)(50000 + dx)); cpu.SetWord(0x80078A5C, (uint)(60000 + dy)); cpu.SetWord(0x80078A60, (uint)(centre + dz));
                    cpu.Calls.Clear();
                    cpu.Call(At);
                    missed &= cpu.Calls.All(c => c.At != 0x8003B854);
                }
                Check(missed, "the native orb range excludes 512 vertically and 512 on the horizontal distance, even across a diagonal");
                int at0 = 10000;
                cpu.SetWord(Array + 0x14, (uint)at0);
                cpu.SetByte(Array + 0x48, 0); // the next bounce step would move out of range before awarding the pickup
                cpu.SetWord(0x80078A58, 50500); cpu.SetWord(0x80078A5C, 60031);
                cpu.SetWord(0x80078A60, (uint)(at0 + Spyro2OrbLook.Centre - 511));
                cpu.Calls.Clear();
                cpu.Call(At);
                Check(cpu.Calls.Count >= 3 && cpu.Calls[0].At == 0x8003B854 && cpu.Calls[1].At == NativeSwimming.PlaySound &&
                    cpu.Calls[1].A0 == 53 && cpu.Calls[1].A1 == 0 && cpu.Calls[1].A2 == 16,
                    "touched: its bit, then the native reward voice plays the imported pickup sound in the first slot");
                Check(cpu.Word(NativeSwimming.SoundOverride) == 0x80 && cpu.Word(NativeSwimming.SoundVolume) == 0x23001800,
                    "the pickup restores the voice overrides after the call");
                var hud = UniversalSpecialBehaviors.OrbPickupHud.State;
                var hudYaw = UniversalSpecialBehaviors.OrbPickupHud.Yaw;
                Check(cpu.Word(hud) == 1 && cpu.Byte(hudYaw) == Spyro2OrbLook.HudOpeningYaw,
                    "the first pickup starts the counter at the donor's opening angle");
                Check(glowZ.Count == 1 && glowZ[0] == at0 + Spyro2OrbLook.Centre && (int)cpu.Word(Array + 0x14) == at0 && cpu.Byte(Array + UniversalSpecialBehaviors.HideByte) == 0
                    && cpu.Calls.All(c => c.At != 0x80052568), "then hidden, glowing where it is");
                int frames = 1;
                for (int k = 0; k < 20 && cpu.Calls.All(c => c.At != 0x80052568); k++)
                {
                    cpu.Calls.Clear(); glowZ.Clear();
                    cpu.Call(At);
                    if (glowZ.Count > 0)
                    {
                        frames++;
                        Check(glowZ.All(z => z == at0 + Spyro2OrbLook.Centre) &&
                            cpu.Calls.All(c => c.At != NativeSwimming.PlaySound) &&
                            cpu.Calls.Single(c => c.At == Particles).A0 == Spyro2OrbLook.PickupFlashSparks, "four sparks from its centre each update, with one sound");
                    }
                }
                Check(frames == UniversalSpecialBehaviors.OrbGlowFrames + 1 && cpu.Calls.Count(c => c.At == 0x80052568) == 1, $"it glows {frames} frames, then goes (Spyro 2's orb: a dozen of its updates)");
                const uint second = Array + 0x58;
                cpu.SetWord(0x80075890, second + 0x58);
                cpu.SetWord(second, Props + 0x100);
                cpu.SetByte(second + 0x36, (byte)ObjectiveCollectibles.OrbClass);
                cpu.SetByte(second + 0x37, (byte)(ObjectiveCollectibles.OrbClass >> 8));
                cpu.SetWord(second + 0x0C, 50500);
                cpu.SetWord(second + 0x10, 60031);
                cpu.SetWord(second + 0x14, 10000);
                cpu.SetWord(hud, 13);
                cpu.SetByte(hudYaw, 80);
                cpu.Call(At);
                Check(cpu.Word(hud) == 1 && cpu.Byte(hudYaw) == 80 && (cpu.Word(0x80077908) & 3) == 3,
                    "a second credited orb restarts the counter and leaves the current rotation intact");
            }
            if (both)
            {
                uint egg = Array + 0x58;
                Check(cpu.Byte(egg + 0x46) == 0x20 && cpu.Word(egg + 0x14) == 10000, "the egg keeps its placed angle and height");
            }
        }
    }

    static void PickupTrails()
    {
        const uint CameraEye = 0x80076DF8, RotateView = 0x80017110;
        const uint Arena = 0x80120000, ArenaPtr = 0x80075824, FirstFree = 0x80075738;
        const uint Allocate = 0x80053570, Release = 0x80053608;
        const int RowBytes = 32;
        var (code, _) = UniversalBehaviorBundleBuilder.Assemble([
            UniversalSpecialBehaviors.ObjectiveUpdate([ObjectiveCollectibles.OrbClass], "orb", orbGlints: true,
                goldOrbLandings: true, orbStreaks: true)
        ], At);
        Check(code.Length <= ObjectiveCollectibles.CatalogEntries(true, false)[0].Default.BehaviorBytes,
            $"the converted orb fits its editor code estimate ({code.Length})");

        var cpu = new ObjectivesCpu();
        cpu.Put(At, code);
        cpu.SetWord(0x80075828, Array);
        cpu.SetWord(0x80075890, Array + 0x58);
        cpu.SetWord(0x80077908, 1); // The pickup just set its saved bit.
        cpu.SetWord(Array, Props);
        cpu.SetByte(Array + 0x36, (byte)ObjectiveCollectibles.OrbClass);
        cpu.SetByte(Array + 0x48, Spyro2OrbLook.FlashState + UniversalSpecialBehaviors.OrbGlowFrames);
        uint[] position = [50503, 60002, 10001];
        cpu.Put(Array + 0x0C, position);

        cpu.SetWord(ArenaPtr, Arena);
        cpu.SetWord(FirstFree, Arena + RowBytes);
        cpu.SetWord(Arena, 0x01054401); // A native active row ahead of the trails.
        cpu.SetByte(Arena + RowBytes + 1, 0xFF);
        cpu.Stubs[0x80052568] = 0;
        List<(uint Row, int Birth)> rows = [];
        List<(uint Row, int Tick)> released = [];
        int tick = 0;
        cpu.Handlers[Allocate] = m =>
        {
            uint row = m.Word(FirstFree);
            rows.Add((row, tick));
            m.SetWord(FirstFree, row + RowBytes);
            m.SetByte(row + RowBytes + 1, 0xFF);
            return row;
        };
        cpu.Handlers[Release] = m =>
        {
            uint row = m.Regs[4];
            released.Add((row, tick));
            uint end = m.Word(FirstFree);
            if (row + RowBytes != end)
                m.SetByte(row + 1, 0xFE);
            else
            {
                // The stock release can move its sentinel backwards across inactive rows.
                uint sentinel = row;
                while (sentinel > Arena && m.Byte(sentinel - RowBytes + 1) == 0xFE) sentinel -= RowBytes;
                m.SetByte(sentinel + 1, 0xFF);
                m.SetWord(FirstFree, sentinel);
            }
            return 0;
        };
        uint stale = Arena + 34 * RowBytes;
        cpu.SetWord(stale, 0x000004FE);
        cpu.SetByte(stale + 31, 0xB0);
        // The native routine rotates a relative world point into the camera's across, down, depth axes.
        cpu.Handlers[RotateView] = m =>
        {
            uint point = m.Regs[4];
            uint[] axes = [0 - m.Word(point + 4), 0 - m.Word(point + 8), m.Word(point)];
            m.Put(m.Regs[5], axes);
            return 0;
        };

        int[] centre = [(int)position[0], (int)position[1], (int)position[2] + Spyro2OrbLook.Centre];
        byte[] directions = Spyro2OrbLook.PickupVelocities();
        bool nativeGradients = true, directedMotion = true;
        for (; tick <= 30; tick++)
        {
            int[] eye = [centre[0] - 2800 + tick * 18, centre[1] - 150 + tick * 6, centre[2] + 100 - tick * 11];
            cpu.Put(CameraEye, eye.Select(i => (uint)i));
            cpu.Call(At);
            foreach (var (row, birth) in rows.Where(r => tick - r.Birth <= Spyro2OrbLook.PickupTrailLife))
            {
                int age = tick - birth;
                nativeGradients &= (cpu.Word(row) & 0xFFFF) == 0x04FE &&
                    cpu.Word(row + 16) == (0x50000000 | Spyro2OrbLook.PickupGold) &&
                    cpu.Byte(row + 31) == (0xA0 | age);
                int[] velocity = new int[3];
                for (uint axis = 0; axis < 3; axis++)
                {
                    velocity[axis] = (sbyte)directions[4 * cpu.Byte(row + 30) + axis];
                    int origin = (Half(row + 24 + 2 * axis) << 2) | ((cpu.Byte(row + 2) >> (int)(2 * axis)) & 3);
                    directedMotion &= origin == centre[axis];
                }
                int tail = Math.Max(0, Math.Max(age + 1 - Spyro2OrbLook.PickupTrailSamples,
                    2 * age - Spyro2OrbLook.PickupTrailLife));
                directedMotion &= Vertex(row + 4, age) && Vertex(row + 10, tail);

                bool Vertex(uint address, int sampleAge)
                {
                    if (age == 0) return Half(address) == 0 && Half(address + 2) == 0 && Half(address + 4) == 0;
                    int[] delta = [.. centre.Select((v, axis) => v + velocity[axis] * sampleAge - eye[axis])];
                    return Half(address) == -delta[1] >> 2 &&
                        Half(address + 2) == -delta[2] >> 2 && Half(address + 4) == delta[0] >> 2;
                }
            }
        }
        Check(nativeGradients && directedMotion,
            "gold lines begin at the orb's centre and follow the head and tail in the moving camera's view");
        Check(rows.Count == Spyro2OrbLook.PickupTrailSlots && rows.GroupBy(r => r.Birth).All(g => g.Count() == 4) &&
            cpu.Calls.Where(c => c.At == Allocate).All(c => c.A0 == 4), "the pickup requests four native lines at a time within the donor's pool limit");
        Check(released.SequenceEqual(rows.Select(r => (r.Row, r.Birth + Spyro2OrbLook.PickupTrailLife + 1))) &&
            cpu.Word(Arena) == 0x01054401 && cpu.Byte(stale + 31) == 0xB0,
            "all pickup lines show their final movement before they retire and leave native and stale records alone");

        cpu.SetByte(Array + 0x48, Spyro2OrbLook.FlashState + 2);
        cpu.SetWord(FirstFree, Arena + 0x2000);
        cpu.Call(At);
        Check(rows.Count == Spyro2OrbLook.PickupTrailSlots && cpu.Word(Arena) == 0x01054401,
            "the pickup leaves a full native particle arena alone");

        // Placing orbs on top of one another still produces a burst with separate trails for each.
        rows.Clear();
        cpu.SetWord(FirstFree, Arena + RowBytes);
        cpu.SetByte(Arena + RowBytes + 1, 0xFF);
        cpu.SetWord(0x80075890, Array + 3 * 0x58);
        cpu.SetWord(0x80077908, 7);
        for (uint i = 0; i < 3; i++)
        {
            uint orb = Array + i * 0x58;
            cpu.SetWord(orb, Props);
            cpu.SetByte(orb + 0x36, (byte)ObjectiveCollectibles.OrbClass);
            cpu.SetByte(orb + 0x48, Spyro2OrbLook.FlashState + UniversalSpecialBehaviors.OrbGlowFrames);
            cpu.Put(orb + 0x0C, position);
        }
        cpu.Call(At);
        Check(rows.Count == 12 && rows.Select(r => cpu.Byte(r.Row + 30)).Distinct().Count() == 12,
            "three same-frame orbs at one position each produce four different directions");

        short Half(uint address) => (short)(cpu.Byte(address) | cpu.Byte(address + 1) << 8);
    }
}
