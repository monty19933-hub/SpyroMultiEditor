using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

/// <summary>Superfly in every level (<see cref="Spyro2Superfly"/>): on the game's own disc which levels have Spyro's flying (his
/// states in the level's code and his poses in its data, always both or neither), that every other level takes both, and what a
/// level without the memory gets; and (<c>--superfly GAME.bin</c>) the same question asked of a game Create BIN made.</summary>
internal static class SuperflyChecks
{
    public static void Disc(Spyro2Disc disc, Action<bool, string> check)
    {
        byte[] donorCode = Spyro2Levels.ReadOverlay(disc, Spyro2Levels.All[Spyro2Superfly.DonorLevel]), donorData = Spyro2Levels.ReadEntry(disc, Spyro2Levels.All[Spyro2Superfly.DonorLevel]);
        foreach (var level in Spyro2Levels.All)
        {
            bool own = Spyro2Superfly.Native.Contains(level.Index);
            byte[] code = Spyro2Levels.ReadOverlay(disc, level), entry = Spyro2Levels.ReadEntry(disc, level);
            uint? Word(uint a) => a >= Spyro2Overlay.Base && a + 4 <= Spyro2Overlay.Base + (uint)code.Length ? BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan((int)(a - Spyro2Overlay.Base))) : null;
            int cases = 0;
            foreach (uint hook in Spyro2SinkDeath.Hooks[level.Index])
                if (StateCopy.Find(Word, hook) is { } sw) cases += Spyro2Superfly.States.Count(s => StateCopy.Has(sw, s));
            check(own ? cases == 12 : cases == 0, $"{level.Name}: superfly's three states in {(own ? "all four hooks" : "none of its hooks")} ({cases} cases)");
            check(Spyro2Superfly.HasPieces(entry, level.Name) == own, $"{level.Name}: Spyro's flying poses {(own ? "are" : "are not")} in its data");
            if (own) { check(ReferenceEquals(Spyro2Superfly.AddToOverlay(code, level, donorCode), code), $"{level.Name}: left as it is"); continue; }
            byte[] added = Spyro2Superfly.AddToOverlay(code, level, donorCode);
            check(Spyro2Superfly.CanFly(level, added) && !Spyro2Superfly.CanFly(level, code) && added.Length % 2048 == 0, $"{level.Name}: takes the flying's code");
            check(Spyro2SinkDeath.Hooks[level.Index].All(h => BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan((int)(h - Spyro2Overlay.Base))) >> 26 == 2), $"{level.Name}: its four hooks go through it");
            check(Spyro2Superfly.WithPieces(entry, donorData, level.Name) is { } with && Spyro2Superfly.HasPieces(with, level.Name), $"{level.Name}: takes the poses");
        }

        // A level with a superfly gate (Robotica Farms, its own supercharge gate set to superfly): the flying comes with it; with
        // no memory left the gate gives nothing and Create BIN says so. A shrine asks every level.
        var farms = Spyro2Levels.All[25];
        byte[] gated = Spyro2Levels.ReadEntry(disc, farms);
        var logic = Spyro2LevelData.Subfile(gated, farms.Name)[3];
        var gate = Spyro2LevelData.Parse(farms, gated).Objects.First(o => o.Class is >= 460 and <= 467);
        BinaryPrimitives.WriteInt32LittleEndian(gated.AsSpan(logic.Offset + (int)gate.PropertiesOffset + 0x60), 2);
        check(Spyro2Superfly.Gates(gated, farms).Count == 1, "a superfly gate is seen");
        var replaced = new Dictionary<int, byte[]> { [farms.DataEntry] = gated };
        const int NoMemory = 0x400000, AnyDisc = int.MaxValue;
        var given = Spyro2Superfly.Give(disc, replaced, false, 0, AnyDisc);
        check(given.Flying.Select(l => l.Index).SequenceEqual([25]) && given.Without.Count == 0 && given.Notes.Count == 0
            && Spyro2Superfly.CanFly(farms, given.Entries[farms.OverlayEntry]) && Spyro2Superfly.HasPieces(given.Entries[farms.DataEntry], farms.Name)
            && Spyro2Superfly.Gates(given.Entries[farms.DataEntry], farms).Count == 1, "a gate brings the flying to its own level only");
        foreach (var (later, room) in new[] { (NoMemory, AnyDisc), (0, 2048) })
        {
            var none = Spyro2Superfly.Give(disc, replaced, false, later, room);
            check(none.Flying.Count == 0 && none.Without is [{ Gate: true }] && !none.Entries.ContainsKey(farms.OverlayEntry)
                && Spyro2Superfly.Gates(none.Entries[farms.DataEntry], farms).Count == 0, $"no {(later > 0 ? "memory" : "room on the disc")}: the gate gives nothing");
            check(none.Notes is [var line] && line.Contains(farms.Name, StringComparison.Ordinal) && line.Contains("glides as usual", StringComparison.Ordinal), "and Create BIN says where, in one line");
        }
        var everywhere = Spyro2Superfly.Give(disc, new Dictionary<int, byte[]>(), true, 0, AnyDisc);
        check(everywhere.Flying.Count + everywhere.Without.Count == Spyro2Levels.All.Count - Spyro2Superfly.Native.Count
            && everywhere.Flying.All(l => everywhere.Entries.ContainsKey(l.OverlayEntry) && everywhere.Entries.ContainsKey(l.DataEntry)), "a shrine asks every level that has none");
        var full = Spyro2Superfly.Give(disc, new Dictionary<int, byte[]>(), true, NoMemory, AnyDisc);
        check(full.Entries.Count == 0 && full.Without.Count == 19 && full.Notes.Count == 1, "no memory anywhere: nothing written, one line");
        Console.WriteLine($"  superfly: 10 levels have it, {everywhere.Flying.Count} take it on the game's own disc{(everywhere.Without.Count == 0 ? "" : ", no memory in " + string.Join(", ", everywhere.Without.Select(w => w.Level.Name)))}");
    }

    /// <summary>A finished game: in no level may a superfly gate or the shrines' code start what the level can't do.</summary>
    public static int Built(string bin)
    {
        var disc = new Spyro2Disc(bin, verifyRelease: false);
        int wrong = 0, flying = 0;
        List<string> without = [];
        foreach (var level in Spyro2Levels.All)
        {
            byte[] code = disc.WadEntry(level.OverlayEntry), entry = disc.WadEntry(level.DataEntry);
            bool can = Spyro2Superfly.CanFly(level, code), poses = Spyro2Superfly.HasPieces(entry, level.Name);
            int gates = Spyro2Superfly.Gates(entry, level).Count;
            if (can) flying++; else without.Add(level.Name);
            if (can == poses && (can || gates == 0)) continue;
            wrong++;
            Console.WriteLine($"FAILED: {level.Name}: code {can}, poses {poses}, superfly gates {gates}");
        }
        Console.WriteLine($"{(wrong == 0 ? "SPYRO2_SUPERFLY_OK" : "SPYRO2_SUPERFLY_FAILED")} levels={Spyro2Levels.All.Count} flying={flying} without={(without.Count == 0 ? "none" : string.Join(", ", without))}");
        return wrong == 0 ? 0 : 1;
    }
}
