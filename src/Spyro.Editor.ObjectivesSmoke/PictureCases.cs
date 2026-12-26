using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Universal;

/// <summary>The other games' own pictures in Spyro the Dragon (PickupPictures) without a disc: the sheet's making, where the
/// pictures lie, and the code that shows and loads them run on a test CPU: Spyro 2's counter for every number and moment,
/// the inventory's icons, the step in the level load.</summary>
static class PictureCases
{
    static int _checks;
    static void Check(bool ok, string what) { _checks++; if (!ok) throw new InvalidOperationException("FAILED: " + what); }
    static bool Refuses(Action a) { try { a(); return false; } catch (InvalidDataException) { return true; } }

    public static int Run()
    {
        Sheet();
        Places();
        Counter();
        Icons();
        Load();
        return _checks;
    }

    static int Word(byte[] sheet, int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(sheet.AsSpan((y * HudPictureSheet.WordsPerRow + x) * 2));
    static int Texel(byte[] sheet, int page, int u, int row, int paletteX, int paletteRow)
    {
        int at = page * HudPictureSheet.PageWidth + u, index = sheet[row * HudPictureSheet.WordsPerRow * 2 + at / 2] >> 4 * (at & 1) & 15;
        return Word(sheet, paletteX + index, paletteRow);
    }

    static void Sheet()
    {
        // Fifteen colours and the background come back as they were; black stays black (a word of 0 would be see-through).
        int[] pixels = [.. Enumerable.Range(0, 8 * 4).Select(i => i % 16 == 15 ? -1 : i % 16 * 1057)];
        var small = new HudPicture(8, 4, pixels);
        var sheet = new HudPictureSheet();
        sheet.Put(496, 31, (small, 2, 40, 3));
        byte[] bytes = sheet.ToArray();
        Check(bytes.Length == 0x8000 && HudPictureSheet.WordsPerRow == 512, "the strip is 512 words by 32 rows");
        Check(Enumerable.Range(0, 32).All(i => Texel(bytes, 2, 40 + i % 8, 3 + i / 8, 496, 31) == (pixels[i] < 0 ? 0 : pixels[i] == 0 ? 0x8000 : pixels[i])),
            "a picture of fifteen colours comes back pixel for pixel, black as solid black, the background see-through");
        Check(Refuses(() => sheet.Put(480, 31, (small, 7, 200, 28), (small, 7, 250, 2))), "a picture past the edge is refused");
        Check(Refuses(() => sheet.Put(128, 3, (small, 0, 0, 0))), "a colour row over a picture is refused");
        // More colours: never more than asked, each a stand-in close to what it stands for, always the same ones.
        int[] many = [.. Enumerable.Range(0, 900).Select(i => i % 30 | (i / 30 % 30) << 5 | (i % 7) << 10)];
        int[] few = HudPictureSheet.Palette(many, 15);
        Check(few.Length == 15 && few.Distinct().Count() == 15 && few.SequenceEqual(HudPictureSheet.Palette(many, 15)), "many colours become fifteen, the same each time");
        int Far(int a, int b) => new[] { 0, 5, 10 }.Max(s => Math.Abs((a >> s & 31) - (b >> s & 31)));
        Check(many.All(c => few.Min(f => Far(c, f)) <= 9), "every colour has one near it");
        // Smaller pictures: a mean of what each new pixel covers.
        var half = new HudPicture(4, 2, [31, 31, -1, -1, 31, 1, -1, 7]).Shrunk(2, 1);
        Check(half[0, 0] == 24 && half[1, 0] == -1, "a picture made smaller takes the mean, and stays open where it is mostly background");
    }

    static void Places()
    {
        // Every picture's words and every colour row: inside the strip, none over another (an orb's empty corner aside, none).
        var used = new HashSet<(int, int)>();
        int clashes = 0, outside = 0, count = 0;
        void Picture(PickupPictures.Place p, int width, int height)
        {
            count++;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int column = (p.Page & 15) * HudPictureSheet.PageWidth + p.U + x, row = (p.Page >> 4 & 1) * 256 + p.V + y;
                    if (p.U + x >= HudPictureSheet.PageWidth || column >= 2048 || row is < PickupPictures.StripY or >= 512) outside++;
                    if (!used.Add((column, row))) clashes++;
                }
        }
        var places = new List<PickupPictures.Place>();
        void Kind(IEnumerable<PickupPictures.Place> all, int width, int height) { foreach (var p in all) { places.Add(p); Picture(p, width, height); } }
        Kind(Enumerable.Range(0, PickupPictures.OrbTurns).Select(PickupPictures.Orb), Spyro2OrbPictures.OrbWidth, Spyro2OrbPictures.OrbHeight);
        Kind(Enumerable.Range(0, 10).Select(PickupPictures.Digit), Spyro2OrbPictures.DigitWidth, Spyro2OrbPictures.DigitHeight);
        Kind([PickupPictures.Word], PickupPictures.WordWidth, Spyro2OrbPictures.LetterHeight);
        Kind(Enumerable.Range(0, PickupPictures.SmallOrbTurns).Select(PickupPictures.SmallOrb), PickupPictures.SmallOrbWidth, PickupPictures.SmallOrbHeight);
        Kind(Enumerable.Range(0, PickupPictures.EggSteps).Select(PickupPictures.Egg), PickupPictures.EggWidth, PickupPictures.EggHeight);
        Kind(Enumerable.Range(0, PickupPictures.SmallEggSteps).Select(PickupPictures.SmallEgg), PickupPictures.SmallEggWidth, PickupPictures.SmallEggHeight);
        Check(outside == 0 && clashes == 0 && count == 57, $"the {count} pictures lie in the strip, none over another");
        Check(places.All(p => (p.Page & ~0x1F) == 0 && p.Page >> 4 == 1), "sixteen colours, on the pages of the lower half, drawn solid");
        foreach (int clut in places.Select(p => p.Clut).Distinct())
        {
            int x = (clut & 63) * 16, y = clut >> 6;
            for (int i = 0; i < 16 * 4; i++) if (!used.Add((x * 4 + i, y))) clashes++;
            if (y is < PickupPictures.StripY or >= 512 || x + 16 > 512) outside++;
        }
        Check(clashes == 0 && outside == 0 && places.Select(p => p.Clut).Distinct().Count() == PickupPictures.OrbTurns + 4, "each orb picture and each other kind has a colour row of its own, over no picture");
        // The entry they end: as long as the disc's own, then the strip; a strip from an earlier image is replaced.
        byte[] own = [.. Enumerable.Range(0, 0x1801).Select(i => (byte)i)], strip = [.. Enumerable.Repeat((byte)0x5A, PickupPictures.Bytes)];
        byte[] once = PickupPictures.Append(_ => own, _ => own, strip), twice = PickupPictures.Append(_ => once, _ => own, strip);
        Check(once.Length == 0x2000 + PickupPictures.Bytes && once.AsSpan(0, own.Length).SequenceEqual(own) && once.AsSpan(0x2000).SequenceEqual(strip) && twice.SequenceEqual(once),
            "the strip follows the entry on whole sectors, once");
    }

    // ---- The code on a test CPU ----

    const uint Packets = 0x80180000, PacketPointer = 0x800757B0, LevelIndex = 0x80075964;
    sealed record Sprite(int X, int Y, int Width, int Height, int Page, int U, int V, int Clut);

    static (ColumnCpu Cpu, Func<uint, IReadOnlyList<Sprite>> Draw) Machine(IReadOnlyList<(int, int, int)> entries)
    {
        var cpu = new ColumnCpu();
        foreach (var (address, words) in UniversalSpecialBehaviors.ObjectiveColumnArea(entries)) cpu.Put(address, words);
        cpu.Put(UniversalSpecialBehaviors.EggInventoryData, UniversalSpecialBehaviors.DragonflyEggInventoryRoutine(entries).Data);
        List<uint> added = [];
        cpu.Handlers[0x800168DC] = c => added.Add(c.Regs[4]);           // the game's own: a packet joins the drawing list
        return (cpu, routine =>
        {
            added.Clear(); cpu.Put(PacketPointer, Packets);
            uint sp = cpu.Regs[29] = 0x801FFF00;
            for (int r = 16; r < 24; r++) cpu.Regs[r] = 0xBEE00000u + (uint)r;
            cpu.Call(routine);
            if (cpu.Regs[29] != sp || Enumerable.Range(16, 8).Any(r => cpu.Regs[r] != 0xBEE00000u + (uint)r)) throw new InvalidOperationException("FAILED: the caller's registers are kept");
            if (!added.SequenceEqual(Enumerable.Range(0, added.Count).Select(k => Packets + 24u * (uint)k)) || cpu.Get(PacketPointer) != Packets + 24u * (uint)added.Count)
                throw new InvalidOperationException("FAILED: the packets follow one another from the packet pointer");
            return added.Select(p =>
            {
                uint tag = cpu.Get(p), page = cpu.Get(p + 4), code = cpu.Get(p + 8), at = cpu.Get(p + 12), look = cpu.Get(p + 16), size = cpu.Get(p + 20);
                if (tag >> 24 != 5 || page >> 24 != 0xE1 || code != 0x65000000) throw new InvalidOperationException("FAILED: a page word and a plain sprite");
                return new Sprite((short)at, (short)(at >> 16), (int)(size & 0xFFFF), (int)(size >> 16), (int)(page & 0x1FF), (int)(look & 255), (int)(look >> 8 & 255), (int)(look >> 16));
            }).ToList();
        });
    }

    static bool Is(Sprite s, PickupPictures.Place p, int width, int height) => s.Width == width && s.Height == height && s.Page == p.Page && s.U == p.U && s.V == p.V && s.Clut == p.Clut;

    static void Counter()
    {
        const int Orb = ObjectiveCollectibles.OrbColumnColour;
        // More orbs than Spyro 2 has, each found in turn: the number at the very end of the slide, the word, the orb.
        const int most = 104;
        var entries = Enumerable.Range(0, most).Select(i => (1 + i % 4, i / 4, Orb)).ToList();
        var (cpu, draw) = Machine(entries);
        uint state = UniversalSpecialBehaviors.OrbPickupHud.State;
        cpu.Put(LevelIndex, 3);
        for (int found = 1; found <= most; found++)
        {
            var (level, row, _) = entries[found - 1];
            uint at = 0x80077908 + 32 * (uint)level + 4 * (uint)(row >> 5);
            cpu.Put(at, cpu.Get(at) | 1u << (row & 31));
            foreach (bool turned in new[] { false, true })
            {
                int shown = turned ? found : found - 1;
                cpu.Put(state, turned ? (uint)Spyro2OrbLook.HudIncrementAt : (uint)Spyro2OrbLook.HudIncrementAt - 1); cpu.Put(state + 4, 3);
                var drawn = draw(UniversalSpecialBehaviors.OrbPickupHud.Frame);
                string digits = string.Concat(drawn.Skip(1).Take(drawn.Count - 2).Reverse().Select(s => Enumerable.Range(0, 10).First(d => Is(s, PickupPictures.Digit(d), 24, 16))));
                Check(digits == shown.ToString() && Is(drawn[0], PickupPictures.Word, shown == 1 ? PickupPictures.OrbWordWidth : PickupPictures.WordWidth, 9) &&
                    drawn[0] is { X: 272, Y: 195 } && drawn.Skip(1).Take(digits.Length).Select((s, k) => (s.X, s.Y) == (182 - 24 * k, 192)).All(b => b) &&
                    drawn[^1] is { X: 214, Y: 182, Width: 50, Height: 31 }, $"{shown}: where Spyro 2 puts the count, the orb and {(shown == 1 ? "ORB" : "ORBS")}");
            }
        }
        // Its life: in, there, out, as Spyro 2's slide goes; the orb turns 4 of 256 an update; then nothing.
        byte yaw = Spyro2OrbLook.HudOpeningYaw;
        cpu.Put(state, 1); cpu.Put(state + 4, 3u | (uint)yaw << 8);
        for (int age = 1; age < Spyro2OrbLook.HudDuration; age++)
        {
            var orb = draw(UniversalSpecialBehaviors.OrbPickupHud.Frame)[^1];
            yaw += Spyro2OrbLook.HudYawPerUpdate;
            int middle = age < Spyro2OrbLook.HudSlideIn.Length ? 238 - Spyro2OrbLook.HudSlideIn[age] :
                age >= Spyro2OrbLook.HudSlideOutAt ? 238 - Spyro2OrbLook.HudSlideOut[age - Spyro2OrbLook.HudSlideOutAt] : 198;
            Check(orb.Y == middle - 16 && Is(orb, PickupPictures.Orb(yaw >> 3), 50, 31) && cpu.Get(state) == (uint)age + 1, $"update {age}: the orb's middle at row {middle}, turned {yaw}");
        }
        Check(draw(UniversalSpecialBehaviors.OrbPickupHud.Frame).Count == 0 && cpu.Get(state) == 0 && draw(UniversalSpecialBehaviors.OrbPickupHud.Frame).Count == 0, "after that it is gone");
        cpu.Put(state, 20); cpu.Put(LevelIndex, 4);
        Check(draw(UniversalSpecialBehaviors.OrbPickupHud.Frame).Count == 0 && cpu.Get(state) == 0, "another level: gone at once");
    }

    static void Icons()
    {
        var (cpu, draw) = Machine([(2, 7, ObjectiveCollectibles.OrbColumnColour), (2, 8, ObjectiveCollectibles.EggColumnColour)]);
        const uint spin = 0x80077FE4, left = 0x800757CC;
        List<int> steps = [];
        for (int t = 0; t < 512; t += 3)
        {
            int page = t % 5 * 7 - 14;
            cpu.Put(spin, (uint)t); cpu.Put(left, (uint)page);
            var drawn = draw(UniversalSpecialBehaviors.OrbPickupHud.Icons);
            int middle = page + UniversalSpecialBehaviors.EggColumnSlash + 2;
            bool orb = t % 256 < 128;
            bool good = drawn.Count == 2 && drawn[0].X + drawn[0].Width / 2 == middle && drawn[0].Y + drawn[0].Height is >= 111 and <= 113 && drawn[1].X + drawn[1].Width / 2 == 374 && drawn[1].Y is >= 70 and <= 71;
            if (orb) good &= Is(drawn[0], PickupPictures.Orb(t % 256 / 8), 50, 31) && Is(drawn[1], PickupPictures.SmallOrb(t % 256 / 32), 22, 14);
            else
            {
                int step = Enumerable.Range(0, PickupPictures.EggSteps).FirstOrDefault(s => Is(drawn[0], PickupPictures.Egg(s), 34, 28), -1);
                good &= step >= 0 && Is(drawn[1], PickupPictures.SmallEgg(step / 2), 17, 14);
                steps.Add(step);
            }
            Check(good, $"the inventory at {t}: the {(orb ? "orb" : "egg")} over the column and before the whole game's count");
        }
        Check(steps.Distinct().Count() == 4 && steps.Zip(steps.Skip(1)).All(p => Math.Abs(p.First - p.Second) <= 1 || (p.First, p.Second) is (0, _) or (_, 0)), "the egg rocks there and back");
    }

    static void Load()
    {
        var (cpu, _) = Machine([(2, 8, ObjectiveCollectibles.EggColumnColour)]);
        cpu.Put(0x8007A6D0 + 8 * 101, [0x05F88000, 0x000A8000]); cpu.Put(0x80076B90, 0x5DC); cpu.Put(0x800785DC, 0x80101010);
        uint sounds = 0; List<string> log = [];
        cpu.Handlers[0x8005CBB0] = c => { Check(c.Regs[4] == 0, "the game's own question, as it asks it"); c.Regs[2] = sounds; };
        cpu.Handlers[0x80016698] = c => log.Add($"read {c.Regs[4]:X} {c.Regs[5]:X} {c.Regs[6]:X} {c.Regs[7]:X} {c.Get(c.Regs[29] + 16)}");
        cpu.Handlers[0x8005FA28] = c => log.Add($"image {c.Get(c.Regs[4]):X} {c.Get(c.Regs[4] + 4):X} {c.Regs[5]:X}");
        cpu.Handlers[0x8005F764] = c => log.Add($"wait {c.Regs[4]}");
        uint Step() { cpu.Regs[29] = 0x801FFF00; cpu.Regs[4] = 0; cpu.Call(UniversalSpecialBehaviors.OrbPickupHud.Load); return cpu.Regs[2]; }
        for (int level = 0; level < 2; level++)
        {
            log.Clear(); sounds = 0;
            Check(Step() == 0 && log.Count == 0, "while the sounds come in, the load waits");
            sounds = 1;
            Check(Step() == 0 && log.SequenceEqual(["read 5DC 80101010 8000 6028000 600"]), "then the last 32 KB of the last level file are read into the free buffer");
            Check(Step() == 1 && log.Skip(1).SequenceEqual(["image 1E00000 200200 80101010", "wait 0"]), "then put under the two screens, and the load goes on");
        }
    }
}
