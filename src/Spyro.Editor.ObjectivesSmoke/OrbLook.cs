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
        PickupComets();
        JoinedFaces();
        return _checks;
    }

    /// <summary>Two triangles stored as one four-corner face show from the same side as before: the renderer takes the first three
    /// corners of a four-corner face the other way round than a triangle's (the orb was drawn inside out, 2026-12-26).</summary>
    static void JoinedFaces()
    {
        (int X, int Y, int Z)[] at = [(0, 0, 0), (100, 0, 0), (0, 100, 0), (100, 100, 0)];
        foreach (bool textured in new[] { false, true })
        {
            byte[] Triangle(int a, int b, int c)
            {
                byte[] face = new byte[textured ? 20 : 8];
                BitConverter.GetBytes((uint)(a << 22 | b << 13 | c << 4 | (textured ? 2 : 0))).CopyTo(face, 0);
                BitConverter.GetBytes((uint)(a + 1) << 19 | (uint)(b + 1) << 10 | (uint)(c + 1) << 1).CopyTo(face, 4);
                if (textured)
                    foreach (var (corner, k) in new[] { a, b, c }.Select((v, k) => (v, k)))
                        BitConverter.GetBytes((ushort)(corner % 2 * 15 | corner / 2 * 15 << 8)).CopyTo(face, 8 + 4 * k);
                return face;
            }
            byte[] quad = Spyro.Editor.Core.Crash.Spyro1StaticQuads.Pack([.. Triangle(0, 1, 2), .. Triangle(1, 3, 2)], at);
            Check(quad.Length == (textured ? 24 : 12), "two triangles in one plane become one four-corner face");
            uint corners = BitConverter.ToUInt32(quad, 0), colours = BitConverter.ToUInt32(quad, 4), last = BitConverter.ToUInt32(quad, 8);
            int[] v = [(int)(corners >> 22 & 511), (int)(corners >> 13 & 511), (int)(corners >> 4 & 511), (int)(last >> 2 & 511)];
            int Turn(int a, int b, int c) => Math.Sign((at[b].X - at[a].X) * (at[c].Y - at[a].Y) - (at[b].Y - at[a].Y) * (at[c].X - at[a].X));
            Check(v.Order().SequenceEqual([0, 1, 2, 3]) && Turn(v[0], v[1], v[2]) == -Turn(0, 1, 2) && Turn(v[1], v[2], v[3]) == Turn(0, 1, 2),
                "its first three corners run the other way round than the triangles' did");
            Check((colours >> 19 & 511) == v[0] + 1 && (colours >> 10 & 511) == v[1] + 1 && (colours >> 1 & 511) == v[2] + 1 && (last >> 11 & 511) == v[3] + 1,
                "each corner keeps its shade");
            Check(!textured || new[] { 12, 16, 20, 22 }.Select((o, k) => BitConverter.ToUInt16(quad, o) == (v[k] % 2 * 15 | v[k] / 2 * 15 << 8)).All(same => same),
                "and its place in the picture");
        }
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

    /// <summary>The burst when an orb is picked up: Spyro 2's comets, as its own packets were in the middle of one.</summary>
    static void PickupComets()
    {
        const uint Packets = 0x80130000, Depths = 0x80140000, State = 0x80075000;
        var (code, labels) = UniversalBehaviorBundleBuilder.Assemble([
            UniversalSpecialBehaviors.ObjectiveUpdate([ObjectiveCollectibles.OrbClass], "orb", orbGlints: true,
                goldOrbLandings: true, orbComets: true)
        ], At);
        Check(code.Length <= ObjectiveCollectibles.CatalogEntries(true, false)[0].Default.BehaviorBytes,
            $"the converted orb fits its editor code estimate ({code.Length})");
        uint draw = labels[UniversalSpecialBehaviors.OrbCometsDraw("orb")], age = UniversalSpecialBehaviors.OrbPickupHud.State;
        Check(age != State, "the comets' age is the counter's");

        int[] orb = [50503, 60002, 10001], eye = [50503 - 1900, 60002 + 130, 10001 + 420];
        byte[] directions = Spyro2OrbLook.PickupVelocities();
        const int turn = 4096, upright = 2560, across = 256, down = 120, lens = 341;
        ObjectivesCpu Level(int updates, int room = 0x20000)
        {
            var cpu = new ObjectivesCpu();
            cpu.Put(At, code);
            cpu.Put(labels["orb_comet_origin"], orb.Select((v, k) => (uint)(k == 2 ? v + Spyro2OrbLook.Centre : v)));
            // A camera that looks along the first axis; the game keeps heights at five eighths, for its wide pixels.
            cpu.Put(0x80076DD0, [turn, 0, upright, 0, turn]);
            cpu.Put(0x80076DF8, eye.Select(v => (uint)v));
            cpu.SetWord(0x800757B0, Packets); cpu.SetWord(0x80075780, Packets + (uint)room); cpu.SetWord(0x80075820, Depths);
            cpu.SetWord(age, (uint)updates);
            cpu.GeometryControl[24] = across << 16; cpu.GeometryControl[25] = down << 16; cpu.GeometryControl[26] = lens;
            for (int k = 16; k < 24; k++) cpu.Regs[k] = 0xA0u + (uint)k;
            return cpu;
        }
        static short Half(uint v, int high) => (short)(v >> 16 * high);
        (double X, double Y, int Far) Seen(int comet, int steps)
        {
            int[] at = [.. orb.Select((v, k) => v + (k == 2 ? Spyro2OrbLook.Centre : 0) + (sbyte)directions[4 * comet + k] * steps - eye[k])];
            return (across - (double)lens * at[1] / at[0], down - lens * 5.0 * at[2] / (8 * at[0]), at[0]);
        }

        bool counts = true, places = true, lights = true, lists = true, kept = true;
        for (int update = 0; update <= Spyro2OrbLook.CometUpdates + 2; update++)
        {
            var cpu = Level(update + 2);
            cpu.Call(draw);
            kept &= Enumerable.Range(16, 8).All(k => cpu.Regs[k] == 0xA0u + (uint)k) && cpu.Regs[29] == ObjectivesCpu.Stack;
            uint at = Packets, end = cpu.Word(0x800757B0);
            HashSet<uint> packets = [];
            for (int comet = Spyro2OrbLook.CometCount - 1; comet >= 0; comet--)
            {
                int steps = update - comet / 4;
                if (steps is < 0 or > Spyro2OrbLook.CometLife) continue;
                var head = Seen(comet, steps);
                bool Near(uint word, double x, double y) => Math.Abs(Half(word, 0) - x) < 3 && Math.Abs(Half(word, 1) - y) < 3;
                // The star: four quarters that meet in the comet's place, each with the picture's bright corner there.
                double wide = 72.0 * lens / head.Far, high = wide * 5 / 8;
                for (int quarter = 0; quarter < 4; quarter++, at += 40)
                {
                    packets.Add(at);
                    int x = (quarter & 1) == 0 ? 1 : -1, y = quarter < 2 ? 1 : -1;
                    lights &= cpu.Word(at + 4) == (0x2E000000 | Spyro2OrbLook.CometStar) && cpu.Word(at + 12) == PickupPictures.Star.Corner &&
                        cpu.Word(at + 20) >> 16 == (PickupPictures.Star.Page | 0x20) && Half(cpu.Word(at + 36), 0) - Half(cpu.Word(at + 12), 0) == (13 << 8 | 31);
                    places &= Near(cpu.Word(at + 32), head.X, head.Y) && Near(cpu.Word(at + 8), head.X + x * wide, head.Y + y * high) &&
                        Near(cpu.Word(at + 16), head.X, head.Y + y * high) && Near(cpu.Word(at + 24), head.X + x * wide, head.Y);
                }
                // The tail: up to five pieces back through where it was, each a sixth of the height lower and a step darker.
                int pieces = Math.Min(steps, Spyro2OrbLook.CometSamples - 1);
                double half = 1792.0 * 6 / head.Far;
                for (int piece = 0; piece < pieces; piece++, at += 52)
                {
                    packets.Add(at);
                    var (near, far) = (Seen(comet, steps - piece), Seen(comet, steps - piece - 1));
                    double thick = half * (6 - piece) / 6, thin = half * (5 - piece) / 6;
                    places &= Near(cpu.Word(at + 8), near.X, near.Y - thick) && Near(cpu.Word(at + 32), near.X, near.Y + thick) &&
                        Near(cpu.Word(at + 20), far.X, far.Y - thin) && Near(cpu.Word(at + 44), far.X, far.Y + thin);
                    uint bright = (uint)(0x3E000000 | Spyro2OrbLook.CometTail / 5 * (5 - piece)), dim = (uint)(0x3E000000 | Spyro2OrbLook.CometTail / 5 * (4 - piece));
                    lights &= cpu.Word(at + 4) == bright && cpu.Word(at + 28) == bright && cpu.Word(at + 16) == dim && cpu.Word(at + 40) == dim &&
                        cpu.Word(at + 12) == PickupPictures.Glow.Corner && cpu.Word(at + 24) >> 16 == (PickupPictures.Glow.Page | 0x20) &&
                        (cpu.Word(at + 36) & 0xFFFF) == (PickupPictures.Glow.Corner & 0xFFFF) + (15 << 8);
                }
            }
            counts &= at == end;
            // Every packet hangs in one of the distance lists, once, and each list ends at its last packet.
            for (uint list = Depths; list < Depths + 8 * 256; list += 8)
            {
                uint last = cpu.Word(list), next = cpu.Word(list + 4);
                while (last != 0)
                {
                    lists &= packets.Remove(next) && cpu.Word(next) >> 24 == (cpu.Word(next + 4) >> 24 == 0x2E ? 9u : 12u);
                    if (next == last || !lists) break;
                    next = 0x80000000 | cpu.Word(next) & 0xFFFFFF;
                }
            }
            lists &= packets.Count == 0;
        }
        Check(counts, "four more comets every update until there are 32, each for sixteen updates, and nothing before or after");
        Check(places, "a comet's star and tail follow its way out from the orb, as large as Spyro 2's");
        Check(lights, "the star and the fading tail are Spyro 2's lights from the strip, added to the picture");
        Check(lists, "every piece hangs once in the list for its distance");
        Check(kept, "the drawing gives the game its registers back");

        var tight = Level(16, UniversalSpecialBehaviors.CometSpare + 3 * UniversalSpecialBehaviors.CometBytes + 8);
        tight.Call(draw);
        uint used = tight.Word(0x800757B0) - Packets;
        Check(used > 0 && used <= 4 * UniversalSpecialBehaviors.CometBytes, $"a crowded picture gets the comets that leave it its own room ({used})");
        var full = Level(16, UniversalSpecialBehaviors.CometSpare);
        full.Call(draw);
        Check(full.Word(0x800757B0) == Packets, "a full picture gets none");
        var idle = Level(0);
        idle.Call(draw);
        Check(idle.Word(0x800757B0) == Packets, "no pickup, no comets");
    }
}
