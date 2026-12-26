using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Gem containers on a made ground (<see cref="Spyro2Containers"/>): strong chests and hopping vases become containers
/// that open anywhere, their gems land beside them, and the checker counts what is locked away.</summary>
internal static class ContainerChecks
{
    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static byte[] Record(int cls, int own, int gems, int state = 0)
    {
        byte[] r = new byte[Spyro2Object.RecordBytes];
        BinaryPrimitives.WriteInt32LittleEndian(r, own); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), 16 * cls); BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)cls);
        r[0x46] = (byte)(cls & 0x7F); r[0x48] = (byte)state; r[0x50] = (byte)gems; r[0x54] = (byte)(cls & 0x3F);
        return r;
    }

    public static void Free(Action<bool, string> check)
    {
        check(new[] { 200, 201, 202, 207, 208, 209 }.All(c => !Spyro2Containers.NeedsOwnGround(c)) && Spyro2Containers.NeedsOwnGround(203) && Spyro2Containers.NeedsOwnGround(206), "containers: the strong chest and the hopping vase need the level's own ground");
        List<byte[]> level = [Record(203, 100, 0xFF), Record(201, 200, 5), Record(206, 300, 0xFF), Record(200, 400, 1), Record(204, 500, 0), Record(203, 600, 0xFF, 0xFD)];
        var table = new HashSet<int> { 200 + 0x18, 300 };
        var swaps = Spyro2Containers.Swaps(level, level, table);
        check(swaps.Select(s => (s.Index, s.Like, s.Into)).SequenceEqual([(0, 1, 201), (2, 1, 201)]), "containers: both become the level's striped vase; one that is put away stays");
        check(Spyro2Containers.Rockets(level).SequenceEqual([4]), "containers: the rocket goes with its chest");
        check(Spyro2Containers.Swaps([level[0], level[3]], [level[0], level[3]], table) is [{ Like: 1, Into: 200 }] && Spyro2Containers.Swaps([level[0], Record(209, 400, 1)], [level[0], Record(209, 400, 1)], table) is [{ Into: 209 }]
            && Spyro2Containers.Swaps([level[0]], [level[0]], table).Count == 0, "containers: without a striped vase the level's basket, then its clam; without any nothing changes");
        byte[] made = Spyro2Containers.Record(level[0], level[1]);
        check(I32(made, 0) == 100 && I32(made, 0x0C) == 16 * 203 && made[0x36] == 201 && made[0x46] == level[0][0x46] && made[0x50] == 0xFF && made[0x54] == level[1][0x54], "containers: the new one keeps place, heading, own data and the mark for hidden gems");
        byte[] block = [.. Enumerable.Repeat((byte)7, 64)];
        var (gone, pointer) = Spyro2Containers.OwnData(swaps[1], block, 290, 300, 354, 1234, table);
        check(gone.SequenceEqual([300]) && pointer == (300 + 0x18, 1234) && block.AsSpan(10, 28).ToArray().All(b => b == 0) && block[9] == 7 && block[38] == 7, "containers: 28 bytes of a vase's own, the places' pointer gone, the pointer to the swings new");
        bool refused = false;
        try { Spyro2Containers.OwnData(swaps[1], block, 290, 300, 320, 1234, table); } catch (InvalidDataException) { refused = true; }
        check(refused, "containers: own data shorter than a vase's is not written over");
    }

    /// <summary>Every level that has containers of its own ground, written as a made level is (its own ground kept, so its floor is known).</summary>
    public static void Disc(Spyro2Disc disc, Action<bool, string> check, Func<byte[], string, int> load)
    {
        int levels = 0, freed = 0, filled = 0;
        foreach (var level in Spyro2Levels.Read(disc))
        {
            byte[] entry = Spyro2Levels.ReadEntry(disc, level);
            var before = Spyro2LevelData.Parse(level, entry);
            var locked = Spyro2Containers.Locked(before, entry, ownGround: false);
            check(Spyro2Containers.Locked(before, entry, ownGround: true).Count == 0, $"{level.Name}: on its own ground every container opens");
            if (!before.Objects.Any(o => Spyro2Containers.NeedsOwnGround(o.Class) || o.Class is Spyro2Containers.Rocket or Spyro2Containers.Balloon)) continue;
            var edits = new Spyro2LevelEdits { Level = level.Index };
            var written = Spyro2LevelWriter.Apply(level, entry, edits, null, openAnywhere: true);
            byte[] settled = Spyro2Containers.Settle(level, written.Entry);
            var after = Spyro2LevelData.Parse(level, settled);
            var subs = Spyro2LevelData.Subfile(settled, level.Name)[3];
            check(load(settled.AsSpan(subs.Offset, subs.Size).ToArray(), level.Name) == before.Objects.Count, $"{level.Name}: the changed containers load as the game loads them");
            check(after.Objects.All(o => o.Removed || !Spyro2Containers.NeedsOwnGround(o.Class) && o.Class != Spyro2Containers.Rocket) && after.PlacedGems == before.PlacedGems, $"{level.Name}: no strong chest, hopping vase or rocket left, the gems as many ({after.PlacedGems})");
            // (Magma Cone's own start is a small ledge before the lift: no room to walk to for its balloons there, unlike on a made ground.)
            var ground = Spyro2ScatterFloor.From(after);
            bool room = ground.Survey(after.Start, requireReturn: true).Walk.Count >= 500;
            check(Spyro2Containers.Locked(after, settled, ownGround: false).All(l => l.Class == Spyro2Containers.Balloon && !room), $"{level.Name}: nothing is locked away any more (before: {locked.Sum(l => l.Gems)} gems)");
            // The metal box a power-up is for takes some of the fullest container's gems: here an object without gems stands in for it.
            if (Spyro2Containers.Spare(after, settled) is { Count: > 0 } spare)
            {
                int From(byte[] e, int gem) => I32(e, Spyro2LevelData.Subfile(e, level.Name)[3].Offset + (int)after.Objects[gem].PropertiesOffset);
                var gems = after.Objects.Where(o => o.Class == Spyro2Containers.HiddenGem && o.Gems > 0 && !o.Removed).Select(o => o.Index).ToList();
                int box = after.Objects.First(o => !o.Removed && o.Gems == 0 && o.Class != Spyro2Containers.HiddenGem && !gems.Any(g => From(settled, g) == o.Index)).Index, source = From(settled, spare[0]);
                byte[] into = Spyro2Containers.Fill(level, settled, box);
                check(spare.Count <= 3 && gems.All(g => From(into, g) == (spare.Contains(g) ? box : From(settled, g))) && gems.Any(g => From(into, g) == source) && Spyro2LevelData.Parse(level, into).PlacedGems == after.PlacedGems, $"{level.Name}: its metal box holds {spare.Count} gems of container {source}, which keeps some");
                filled++;
            }
            check(!room || after.Objects.Where(o => o.Class == Spyro2Containers.Balloon && !o.Removed).All(o => ground.Under(o.Position, 24, 24) is not null), $"{level.Name}: every balloon hangs where a jump meets it");
            foreach (var gem in after.Objects.Where(o => o.Class == Spyro2Containers.HiddenGem && o.Gems > 0))
            {
                int own = subs.Offset + (int)gem.PropertiesOffset;
                var holder = after.Objects[I32(settled, own)];
                check(MathF.Sqrt(MathF.Pow(gem.Position.X - holder.Position.X, 2) + MathF.Pow(gem.Position.Y - holder.Position.Y, 2)) <= 182
                    && settled.AsSpan(own + 4, 12).SequenceEqual(gem.Record.AsSpan(0x0C, 12)), $"{level.Name}: hidden gem #{gem.Index} lands beside its container #{holder.Index}");
            }
            check(before.Objects.Where(o => o.Class is not (Spyro2Containers.HiddenGem or Spyro2Containers.StrongChest or Spyro2Containers.HoppingVase or Spyro2Containers.Rocket or Spyro2Containers.Balloon) && !before.Objects.Any(h => h.Class == Spyro2Containers.HiddenGem && h.Gems > 0 && Holder(h) == o.Index))
                .All(o => o.Record.AsSpan(4).SequenceEqual(after.Objects[o.Index].Record.AsSpan(4))), $"{level.Name}: everything else stays as it was");
            int Holder(Spyro2Object gem) => I32(entry, Spyro2LevelData.Subfile(entry, level.Name)[3].Offset + (int)gem.PropertiesOffset);
            levels++; freed += locked.Sum(l => l.Gems);
        }
        check(levels == 16 && freed > 400, $"containers: {levels} levels, {freed} gems that no longer need the old ground");
        check(filled >= 12, $"containers: {filled} levels have gems for a power-up's metal box");
        Console.WriteLine($"  containers: {levels} levels, {freed} gems no longer need the level's own ground; {filled} can fill a metal box");
    }
}
