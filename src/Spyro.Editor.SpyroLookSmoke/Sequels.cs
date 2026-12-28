using System.Buffers.Binary;
using System.Text.Json;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Playing as Hunter in Spyro 2 and Year of the Dragon: the choice, the bow's program, his arrow and its sound (source-free),
/// and with both discs (read only) every level as Create BIN would write it.</summary>
static class Sequels
{
    private static uint U(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    public static void Free(Action<bool, string> check)
    {
        // The choice is kept with the project, and only when it was made.
        var second = new Spyro2Edits(); second.EnsureWholeGame().PlayAsHunter = true;
        var again = JsonSerializer.Deserialize<Spyro2GameEdits>(JsonSerializer.Serialize(second.WholeGame))!;
        check(again.PlayAsHunter && !again.IsEmpty && Spyro2Hunter.Chosen(second), "Spyro 2: the choice of Hunter comes back with the project, and counts as a change");
        check(new Spyro2GameEdits().IsEmpty && !JsonSerializer.Serialize(new Spyro2GameEdits()).Contains("PlayAsHunter"), "Spyro 2: nothing is written about him while Spyro is played");
        var third = new YotdEdits { PlayAsHunter = true };
        var thirdAgain = JsonSerializer.Deserialize<YotdEdits>(JsonSerializer.Serialize(third))!;
        check(thirdAgain.PlayAsHunter && !thirdAgain.IsEmpty && YearOfTheDragonHunter.Chosen(third), "Year of the Dragon: the choice of Hunter comes back with the project, and counts as a change");
        check(new YotdEdits().IsEmpty && !JsonSerializer.Serialize(new YotdEdits()).Contains("PlayAsHunter"), "Year of the Dragon: nothing is written about him while Spyro is played");
        second.WholeGame!.PlayAs = PlayAs.Ripto; third.PlayAs = PlayAs.Ripto;
        check(JsonSerializer.Deserialize<Spyro2GameEdits>(JsonSerializer.Serialize(second.WholeGame))! is { PlayAs: PlayAs.Ripto, PlayAsHunter: false, IsEmpty: false }
            && JsonSerializer.Deserialize<YotdEdits>(JsonSerializer.Serialize(third))! is { PlayAs: PlayAs.Ripto, PlayAsHunter: false, IsEmpty: false }, "the sequels: the choice of Ripto comes back with the project, in Hunter's place");
        check(Spyro2Hunter.Refusal(second, null) == null && YearOfTheDragonHunter.Refusal(third) == YearOfTheDragonHunter.NeedsDisc, "Ripto is on the Spyro 2 disc: Year of the Dragon needs it, Spyro 2 nothing more");
        third.Discs = new(null, "x.bin"); check(YearOfTheDragonHunter.Refusal(third) == null, "Year of the Dragon: with the Spyro 2 disc Ripto can be built");
        second.WholeGame.PlayAs = PlayAs.Spyro; third.PlayAs = PlayAs.Spyro;
        check(second.WholeGame.IsEmpty && third.IsEmpty, "the sequels: Spyro again is no change");
        bool refused = false;
        try { Spyro2Hunter.Player(null!, (string?)null); } catch (InvalidDataException e) { refused = e.Message == Spyro2Hunter.NeedsDisc; }
        check(refused, "Spyro 2: without the Year of the Dragon disc he is refused in plain words");

        // He aims at nothing that no fire opens, and strikes at all of it; brought chests of that kind have class numbers of their own.
        check(!Spyro2Hunter.Aims.Intersect([201, 202, 203, 209, 186]).Any() && Spyro2Hunter.Aims.Contains(200) && Spyro2Hunter.Aims.Contains(206) && Spyro2Hunter.Strikes.Intersect([200, 201, 203, 206, 209, 186]).Count() == 6, "Spyro 2: he aims at baskets, not at vases, clams and metal, and strikes at them all");
        check(!YearOfTheDragonHunter.Aims.Intersect([0x0C9, 0x0CA, 0x09A, 0x0CB, 0x0CD]).Any() && YearOfTheDragonHunter.Aims.Intersect([0x0C8, 0x0CE, 0x0CF, 0x0D0]).Count() == 4 && YearOfTheDragonHunter.Strikes.Contains(0x0C9), "Year of the Dragon: he aims at baskets, not at charge vases and strong chests, and strikes at them all");
        check(new[] { 0x0C3, 0x191, 0x0AE, 0x0AD }.All(ChestGuard.Shut) && !new[] { 0x0C2, 0x138, 0x149, 0x186 }.Any(ChestGuard.Shut), "Spyro the Dragon's charge, metal and locked chests are the ones no fire opens");
        check(Spyro2Spyro1Import.ShutClasses.All(c => c is >= Spyro2Spyro1Import.FirstClass and <= Spyro2Spyro1Import.LastClass) && !Spyro2Hunter.Aims.Intersect(Spyro2Spyro1Import.ShutClasses).Any() && Spyro2Hunter.Aims.Contains(Spyro2Spyro1Import.FirstClass)
            && YearOfTheDragonForeign.ShutClasses.All(YearOfTheDragonForeign.FreeClasses.Contains) && !YearOfTheDragonHunter.Aims.Intersect(YearOfTheDragonForeign.ShutClasses).Any() && YearOfTheDragonHunter.Aims.Contains(YearOfTheDragonForeign.FreeClasses[0]), "brought chests that no fire opens have class numbers of their own, which he does not aim at");
        // The clink: short, bright, soon gone; and it lies behind the shot's own sound without touching it.
        foreach (bool lightning in new[] { false, true })
        {
            short[] clink = HunterSound.Clink(11025, 28 * 200, lightning);
            check(clink.Length % 28 == 0 && clink.Length < 11025 * 0.24 && clink.Take(400).Max(v => Math.Abs((int)v)) > 20000 && clink.Skip(clink.Length - 300).Max(v => Math.Abs((int)v)) < 4000, $"the clink of {(lightning ? "lightning" : "an arrow")} is short and soon gone");
        }

        // The arrow: seen from every side, its head ahead and its streak behind.
        var (shape, sides) = HunterGear.FlyingArrow();
        check(sides.All(f => f.TwoSided && f.Vertices.All(v => v < shape.Length)) && shape.Max(p => p.X) > 700 && shape.Min(p => p.X) < -600 && shape.Max(p => Math.Abs(p.Y)) > 100, "the flying arrow is seen from every side, with a head, feathers and a streak");

        // Ripto's: a jagged red bolt seen from every side; and an eye that glows: all of it bright, its rim warmer, nothing where nothing was.
        var (bolt, edges) = Spyro.Editor.Core.Ripto.RiptoLightning.Bolt;
        check(edges.All(f => f.TwoSided && f.Vertices.All(v => v < bolt.Length)) && edges.SelectMany(f => f.Colours).All(c => c.R >= c.B) && bolt.Max(p => p.X) - bolt.Min(p => p.X) > 900, "the lightning is red, long and seen from every side");
        var eyes = Stand.Eyes_; static (int R, int G, int B) Colour(byte[] of, int i) { int c = BitConverter.ToUInt16(of, 2 * i); return (c & 31, c >> 5 & 31, c >> 10 & 31); }
        check(eyes.Steps.Count == GlowingEyes.StepCount && eyes.Steps.All(s => s.Length == 32 && s[0] == 0 && s[1] == 0 && Enumerable.Range(1, 15).All(i => Colour(s, i).R == 31 && Colour(s, i).G >= 16))
            && Colour(eyes.Steps[0], 3).B > 20 && Colour(eyes.Steps[0], 4).B < 14 && Colour(eyes.Steps[^1], 3).B < Colour(eyes.Steps[0], 3).B, "his eyes glow white, pupils and all, with a warmer rim, and fade towards yellow");
        short[] crack = Spyro.Editor.Core.Ripto.RiptoLightning.Crack(11025, 28 * 400);
        check(crack.Take(11025 / 8).All(v => v == 0) && crack.Skip(11025 / 6).Take(300).Any(v => Math.Abs((int)v) > 6000) && crack.Length % 28 == 0, "the lightning cracks as it leaves his scepter");

        // The bow's program for each game.
        uint[] steps = new uint[128];
        var blow = new HunterPlayer.Blow(9, 13, 0x801E4000, 0x801E4004, 0x801E5000, [0x801E6000], [9, 21], [9]);
        foreach (var host in new[] { HunterBow.Spyro2, HunterBow.YearOfTheDragon })
        {
            bool dragon = host == HunterBow.YearOfTheDragon;
            (uint, uint, uint)[]? levels = dragon ? [(0x80090000, 0x80080000, 0x80081000), (0x80091000, 0x80082000, 0)] : null;
            byte[] glows = HunterBow.Build(host, new Stand(true), 0x1000, steps, [5, 9], [20], [5, 9, 40], 0x801E0000, [0x801E1000, 0x801E2000], blow, levels: levels, eyes: (976, 498));
            byte[] program = HunterBow.Build(host, new Stand(false), 0x1000, steps, [5, 9], [20], [5, 9, 40], 0x801E0000, [0x801E1000, 0x801E2000], blow, levels: levels);
            check(glows.Length > program.Length && glows.Length < 16000 && host.Powers.All(p => Enumerable.Range(0, glows.Length / 4 - 1).Any(i => U(glows, 4 * i) >> 16 == 0x3C08 && (U(glows, 4 * i) << 16) + (uint)(short)U(glows, 4 * i + 4) == p)),
                $"{host.Name}: with glowing eyes the program is {glows.Length:N0} bytes and asks whether a power is on him");
            var bright = Enumerable.Range(0, glows.Length / 4).Select(i => U(glows, 4 * i)).ToList(); byte[] table = eyes.Bytes(976, 498);
            check(bright.Contains(0x0C000000 | host.Picture >> 2 & 0x03FFFFFF) && glows.AsSpan().IndexOf(table) is > 0 and var spot && spot % 4 == 0 && U(table, 0) == (498u << 16 | 976) && U(table, 4) == (1u << 16 | 16), $"{host.Name}: the glowing colours and where they go are in the program, and the game copies them");
            var words = Enumerable.Range(0, program.Length / 4).Select(i => U(program, 4 * i)).ToList();
            check(!words.Contains(0x0C000000 | host.Picture >> 2 & 0x03FFFFFF), $"{host.Name}: Hunter's eyes stay as they are");
            bool Calls(uint routine) => words.Contains(0x0C000000 | routine >> 2 & 0x03FFFFFF);
            check(words[0] == HunterBow.Magic && program.Length % 4 == 0 && program.Length < 12000, $"{host.Name}: the bow's program is {program.Length:N0} bytes");
            check(Calls(host.Mouth) && Calls(host.Hit) && Calls(host.Line) && Calls(host.Take) && Calls(host.Free), $"{host.Name}: the arrow starts at his bow, looks for what it meets and is taken from and given back to the game's objects");
            check(Enumerable.Range(0, words.Count - 2).Any(i => words[i] == 0x801E0000 && words[i + 1] == 0x801E1000 && words[i + 2] == 0x801E2000), $"{host.Name}: while somebody talks to him he sits down step by step");
            check(host.Shown != 0 && words.Contains(0x801E5000) && words.Contains(0x801E6000) && Calls(host.Sound) && words.Any(w => w >> 16 == 0x3C08 && (host.Sounds + 0x8000) >> 16 == (w & 0xFFFF)), $"{host.Name}: his blow is shown in place of the charge, and a shot that comes to nothing clinks");
            if (!dragon) { check(HunterBow.Entry(program) is > 0 and int e && e % 4 == 0 && e < program.Length, $"{host.Name}: the program is entered"); continue; }
            var (frame, particles) = HunterBow.Entries(program);
            check(frame > 0 && particles > frame && particles < program.Length && frame % 4 == 0 && particles % 4 == 0, $"{host.Name}: the two places the levels call");
            foreach (var (end, work, dust) in levels!) check(Enumerable.Range(0, words.Count - 3).Any(i => words[i] == end && words[i + 1] == work && words[i + 2] == dust), $"{host.Name}: a level's own work is called on");
            // A level's code: its two header words, nothing else; none where the level had none.
            byte[] overlay = new byte[64]; for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(4 * i), (uint)(0x80070000 + i));
            byte[] written = YearOfTheDragonHunter.Code(overlay, 0x801F0000, 0x801F0100);
            check(U(written, 0x18) == 0x801F0000 && U(written, 0x14) == 0x801F0100 && Enumerable.Range(0, 16).Where(i => i is not (5 or 6)).All(i => U(written, 4 * i) == U(overlay, 4 * i)), $"{host.Name}: of a level's code only the two words the game does not guard change");
            overlay.AsSpan(0x14, 4).Clear();
            check(U(YearOfTheDragonHunter.Code(overlay, 1, 2), 0x14) == 0, $"{host.Name}: a level without particles stays without");
        }
        check(!YearOfTheDragonForeign.FreeClasses.Contains(YearOfTheDragonForeign.ArrowClass) && !YearOfTheDragonHunter.Passes.Intersect(YearOfTheDragonHunter.Aims).Any() && YearOfTheDragonHunter.Aims.Any(), "Year of the Dragon: no brought object takes the arrow's class, and what he aims at the arrow does not fly through");
        check(!Spyro2Hunter.Passes.Intersect(Spyro2Hunter.Aims).Any() && Spyro2Hunter.Aims.Any(), "Spyro 2: what he aims at the arrow does not fly through");

        LifeCounter(check);

        // His sound takes the flame's place, and only where no other sound uses the same sample.
        foreach (bool sequel in new[] { true, false })
        {
            const int count = 9; int sample = 16 * (sequel ? 800 : 1200), own = sequel ? 2 : HunterSound.FirstGameFlame;
            byte[] table = new byte[0x108 + 20 * count], bank = new byte[sample * count];
            table[4 + HunterSound.FlameCue] = 2;
            BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(0x104), count);
            for (int i = 0; i < count; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(0x108 + 20 * i), sample * i);
                foreach (int at in sequel ? new[] { 12, 14 } : [10]) BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(0x108 + 20 * i + at), 0x400);
                bank.AsSpan(sample * i, sample).Fill((byte)(0x20 + i)); for (int f = 0; f < sample; f += 16) bank[sample * i + f + 1] = (byte)(f + 16 == sample ? 1 : 0);
            }
            byte[] before = (byte[])bank.Clone(); string game = sequel ? "the sequels" : "Spyro the Dragon";
            check(HunterSound.Put(new Stand(!sequel), table, bank, sequel), $"{game}: the bow sounds instead of the flame");
            check(!bank.AsSpan(sample * own, sample).SequenceEqual(before.AsSpan(sample * own, sample)) && bank.AsSpan(0, sample * own).SequenceEqual(before.AsSpan(0, sample * own)) && bank.AsSpan(sample * (own + 1)).SequenceEqual(before.AsSpan(sample * (own + 1))), $"{game}: every other sound stays");
            BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(0x108), sample * own);
            byte[] kept = (byte[])before.Clone();
            check(!HunterSound.Put(new Stand(!sequel), table, kept, sequel) && kept.AsSpan().SequenceEqual(before), $"{game}: a sample another sound uses too is left alone");
        }
        short[] twang = HunterSound.Twang(11025, 28 * 400);
        check(twang.Take(11025 / 8).All(v => v == 0) && twang.Skip(11025 / 6).Take(300).Any(v => Math.Abs((int)v) > 6000), "the string sounds as the arrow leaves, not as it is drawn");
    }

    /// <summary>His face over Spyro's on the life counter, on made-up pictures: found wherever they lie, what else is there stays.</summary>
    private static void LifeCounter(Action<bool, string> check)
    {
        const int side = 512; var random = new Random(26);
        var places = HunterFace.InSpyro2;
        byte[] disc = new byte[2 * side * side];
        void Fill(byte[] vram, (int X, int Y) at, int w, int h, bool blanks) { for (int i = 0; i < w * h; i++) BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan(2 * ((at.Y + i / w) * side + at.X + i % w)), (ushort)(blanks && i % 5 == 0 ? 0 : random.Next(1, 65536))); }
        void Copy(byte[] to, (int X, int Y) from, (int X, int Y) at, int w, int h) { for (int row = 0; row < h; row++) disc.AsSpan(2 * ((from.Y + row) * side + from.X), 2 * w).CopyTo(to.AsSpan(2 * ((at.Y + row) * side + at.X))); }
        Fill(disc, places.Head, 12, 30, true);
        foreach (var (x, y, _) in places.Eyes) Fill(disc, (x, y), 6, 12, true);
        foreach (var at in places.Colours) Fill(disc, at, 16, 1, false);
        var spyro = HunterFace.Spyros.Read(disc, places);
        var face = new HunterFace.Counter([.. Enumerable.Range(0, 48 * 30).Select(i => (byte)(i % 15 + 1))], [.. Enumerable.Range(0, 4).Select(k => Enumerable.Repeat((byte)(k + 1), 24 * 12).ToArray())], [.. Enumerable.Range(0, 16).Select(i => (ushort)(i * 1000))]);
        // The same pictures somewhere else, and something brought into one blank cell of the head.
        byte[] level = new byte[disc.Length]; (int X, int Y) head = (100, 40), colours = (64, 9);
        Copy(level, places.Head, head, 12, 30);
        for (int k = 0; k < 4; k++) Copy(level, (places.Eyes[k].X, places.Eyes[k].Y), (300 + 6 * k, 200), 6, 12);
        for (int k = 0; k < 3; k++) Copy(level, places.Colours[k], (colours.X, colours.Y + k), 16, 1);
        int taken = 2 * (head.Y * side + head.X + 5); level[taken] = 0x34; level[taken + 1] = 0x12;
        byte[] before = (byte[])level.Clone();
        check(HunterFace.Put(level, spyro, face), "the life counter: Spyro's pictures are found wherever a level has them");
        ushort At(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(level.AsSpan(2 * (y * side + x)));
        check(At(head.X + 1, head.Y) == (5 | 6 << 4 | 7 << 8 | 8 << 12) && Enumerable.Range(0, 4).All(k => At(300 + 6 * k, 205) == (k + 1) * 0x1111) && Enumerable.Range(0, 3).All(k => At(colours.X + 7, colours.Y + k) == 7000), "the life counter: his head, his eyes and his colours are written");
        check(At(head.X + 5, head.Y) == 0x1234, "the life counter: what else uses a blank corner of the picture stays");
        bool Inside(int i) { int x = i / 2 % side, y = i / 2 / side; return x >= head.X && x < head.X + 12 && y >= head.Y && y < head.Y + 30 || x is >= 300 and < 324 && y is >= 200 and < 212 || x >= colours.X && x < colours.X + 16 && y >= colours.Y && y < colours.Y + 3; }
        check(Enumerable.Range(0, level.Length).All(i => level[i] == before[i] || Inside(i)), "the life counter: nothing else in the level changes");
        byte[] again = (byte[])level.Clone(), without = new byte[disc.Length];
        check(!HunterFace.Put(again, spyro, face) && again.AsSpan().SequenceEqual(level) && !HunterFace.Put(without, spyro, face) && without.All(b => b == 0), "the life counter: a level without Spyro's is left alone");
        bool refused = false;
        try { HunterHead.Put(new byte[0x4000], null!); } catch (InvalidDataException e) { refused = e.Message.Contains("life counter"); }
        check(refused, "the life counter: Spyro the Dragon's shared models laid out in another way are refused in plain words");
    }

    /// <summary>Both discs, read only: every level of both games as Create BIN writes it with Hunter or Ripto.</summary>
    public static int Discs(string yotd, string spyro2, PlayAs who, Action<bool, string> check, Func<int> done)
    {
        var dragon = new YearOfTheDragonDisc(yotd);
        var levels = YearOfTheDragonLevels.Read(dragon);
        Dictionary<int, byte[]> written = [];
        var third = new YotdEdits { PlayAs = who, Discs = new(null, spyro2) };
        YearOfTheDragonHunter.Apply(dragon, third, levels, written);
        check(written.Count == 2 * levels.Count + 1, $"Year of the Dragon: the player's file and {levels.Count} levels, each its data and its code");
        PlayerFigure model = who == PlayAs.Ripto ? Spyro.Editor.Core.Ripto.RiptoModel.Read(new Spyro2Disc(spyro2)) : HunterModel.Read(dragon);
        Seats("Year of the Dragon", YearOfTheDragonHunter.Player(dragon, model, dragon.WadEntry(0), [.. levels.Select(_ => (0x80090000u, 0u, 0u))]).Player, HunterBow.YearOfTheDragon.Package, check);
        var dragons = YearOfTheDragonHunter.Counter(dragon, model);
        int bows = 0, counted = levels.Count(l => dragons.Put(Pictures(dragon.WadEntry(l.WadEntry), YearOfTheDragonAreaData.Subfiles(dragon.WadEntry(l.WadEntry), l.Name)[0].Offset, YearOfTheDragonAreaData.VramBytes)));
        check(counted == levels.Count, $"Year of the Dragon: his face is on the life counter of {counted} of {levels.Count} levels");
        foreach (var level in levels)
        {
            byte[] was = dragon.WadEntry(level.WadEntry), now = written[level.WadEntry], code = dragon.WadEntry(level.WadEntry + 1), nowCode = written[level.WadEntry + 1];
            check(now.Length == was.Length && nowCode.Length == code.Length, $"{level.Name}: nothing grows");
            check(Enumerable.Range(0, code.Length).Where(i => code[i] != nowCode[i]).All(i => i is >= 0x14 and < 0x1C), $"{level.Name}: only two words of its code change, outside what the game guards");
            var subs = YearOfTheDragonAreaData.Subfiles(was, level.Name); int bank = subs[0].Offset + YearOfTheDragonAreaData.VramBytes, end = subs[0].Offset + subs[0].Size;
            if (!was.AsSpan(bank, end - bank).SequenceEqual(now.AsSpan(bank, end - bank))) bows++;
        }
        check(bows >= levels.Count - 2, $"Year of the Dragon: {bows} of {levels.Count} levels sound the bow");
        var disc = new Spyro2Disc(spyro2); Dictionary<int, byte[]> second = [];
        var exe = Spyro2Hunter.Apply(disc, who, yotd, second, null);
        byte[] program = disc.Executable(), patched = exe(program);
        check(Enumerable.Range(0, program.Length / 4).Count(i => U(program, 4 * i) != U(patched, 4 * i)) == 3 + HunterBow.Glows.Count, "Spyro 2: three words of the program change (the bow's call, the fire's branch, the smoke after it), and how strongly each power tints him");
        check(exe(patched).AsSpan().SequenceEqual(patched), "Spyro 2: writing him twice changes nothing more");
        int At(uint a) => (int)(a - BitConverter.ToUInt32(program, 0x18)) + 0x800;
        check(HunterBow.Glows.All(g => BitConverter.ToUInt16(program, At(g)) >= 0x80 && BitConverter.ToUInt16(patched, At(g)) == HunterBow.Tint(model)) && HunterBow.Tint(new Stand(true)) < HunterBow.Tint(new Stand(false)), "Spyro 2: a fairy's power tints him lightly, and hardly at all where his eyes show it");
        Seats("Spyro 2", Spyro2Hunter.Player(disc, model).Player, HunterBow.Spyro2.Package, check);
        var counter = Spyro2Hunter.Counter(disc, model);
        int heard = 0, seen = Spyro2Levels.All.Count(l => counter.Put(Pictures(disc.WadEntry(l.DataEntry), Spyro2LevelData.Subfile(disc.WadEntry(l.DataEntry), l.Name)[0].Offset, Spyro2LevelData.VramBytes)));
        check(seen == Spyro2Levels.All.Count, $"Spyro 2: his face is on the life counter of {seen} of {Spyro2Levels.All.Count} levels");
        foreach (var level in Spyro2Levels.All)
        {
            byte[] was = disc.WadEntry(level.DataEntry), now = second[level.DataEntry];
            check(now.Length == was.Length, $"{level.Name}: nothing grows");
            var subs = Spyro2LevelData.Subfile(was, level.Name); int bank = subs[0].Offset + Spyro2SoundTable.BankOffset, end = subs[0].Offset + subs[0].Size;
            if (!was.AsSpan(bank, end - bank).SequenceEqual(now.AsSpan(bank, end - bank))) heard++;
        }
        check(heard == Spyro2Levels.All.Count, $"Spyro 2: {heard} of {Spyro2Levels.All.Count} levels sound the bow");
        return done();
    }

    private static Span<byte> Pictures(byte[] entry, int at, int length) => entry.AsSpan(at, length);

    /// <summary>What stands in for his idle movement while somebody talks: as long as it, with everything it points to inside the file.</summary>
    private static void Seats(string game, HunterPlayer player, uint package, Action<bool, string> check)
    {
        byte[] file = player.Package; int stand = (int)(player.Standing(package) - package);
        var table = Enumerable.Range(0, file.Length / 4 - HunterPlayer.Listening).First(i => U(file, 4 * i) == package + stand && U(file, 4 * i + 4) > package + stand && U(file, 4 * i + 4) < package + file.Length);
        var seats = Enumerable.Range(1, HunterPlayer.Listening).Select(k => (int)(U(file, 4 * (table + k)) - package)).ToArray();
        check(seats.All(at => at % 4 == 0 && at > 0 && at < player.Used && file[at] == file[stand] && file[at + 3] == file[stand + 3]
            && new[] { 4, 8, 12, 16 }.All(k => U(file, at + k) >= package && U(file, at + k) < package + player.Used)
            && Enumerable.Range(0, file[at]).All(f => (U(file, at + 20 + 20 * f) >> 18 & 15) == (U(file, stand + 20 + 20 * f) >> 18 & 15))), $"{game}: he sits down in {seats.Length} steps, each as long as his idle movement ({player.Package.Length - player.Used:N0} bytes of the file still free)");
    }
}
