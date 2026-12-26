using System.Buffers.Binary;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Spyro2;

/// <summary>Whom and what the people of a level wait for, read from the player's disc: a word of a person's own data that
/// their code uses as an object's number, and what a new ground does with that object. The table the editor goes by
/// (Spyro2OldThings.WaitsFor) was made from this; the lab fails when somebody who still hands over a reward waits for a
/// thing that is put away. Only numbers are printed.</summary>
static class Waits
{
    private readonly record struct Op(int Code, int Rs, int Rt, int Rd, int Shift, int Function, short Low)
    {
        public Op(uint w) : this((int)(w >> 26), (int)(w >> 21) & 31, (int)(w >> 16) & 31, (int)(w >> 11) & 31, (int)(w >> 6) & 31, (int)w & 63, (short)(w & 0xFFFF)) { }
        /// <summary>The register it writes, or -1.</summary>
        public int Writes => Code == 0 ? (Function is 8 or 0x18 or 0x19 or 0x1A or 0x1B ? -1 : Rd) : Code is >= 8 and <= 15 or >= 32 and <= 38 ? Rt : -1;
    }

    /// <summary>An object's record is 88 bytes: its number is shifted by one, added, shifted by two, taken off and shifted by
    /// three. The register that held the number, or -1 when no such chain starts at <paramref name="at"/>.</summary>
    private static int NumberAt(Func<uint, uint> word, uint at)
    {
        var first = new Op(word(at));
        if (word(at) == 0 || first is not { Code: 0, Function: 0, Shift: 1 }) return -1;
        int now = first.Rd, number = first.Rt, step = 0;
        for (uint k = 1; k < 18 && step < 4; k++)
        {
            uint w = word(at + 4 * k);
            if (w == 0) continue;
            var o = new Op(w);
            if (o.Code != 0) continue;
            if (step == 0 && o.Function == 0x21 && (o.Rs == now && o.Rt == number || o.Rs == number && o.Rt == now)) { now = o.Rd; step = 1; }
            else if (step == 1 && o.Function == 0 && o.Rt == now && o.Shift == 2) { now = o.Rd; step = 2; }
            else if (step == 2 && o.Function == 0x23 && o.Rs == now && o.Rt == number) { now = o.Rd; step = 3; }
            else if (step == 3 && o.Function == 0 && o.Rt == now && o.Shift == 3) step = 4;
        }
        return step == 4 ? number : -1;
    }

    /// <summary>Where a register's value was loaded from: the offset and size of the load (offset -1: the routine's own
    /// argument in register <c>From</c>; -2: anything else).</summary>
    private static (int Offset, int From, int Size) Source(Func<uint, uint> word, uint at, int register, uint low)
    {
        for (uint p = at - 4, n = 0; n < 60 && p >= low; p -= 4, n++)
        {
            var o = new Op(word(p));
            if (word(p) == 0 || o.Writes != register) continue;
            if (o.Code is 35 or 33 or 37 or 32 or 36) return (o.Low, o.Rs, o.Code == 35 ? 4 : o.Code is 33 or 37 ? 2 : 1);
            if (o is { Code: 0, Function: 0x21 } && (o.Rs == 0 || o.Rt == 0)) { register = o.Rs == 0 ? o.Rt : o.Rs; continue; }
            if (o is { Code: 0, Function: 0 or 3, Shift: 16 }) { register = o.Rt; continue; }
            return (-2, register, 0);
        }
        return (register is >= 4 and <= 7 ? -1 : -2, register, 0);
    }

    public static void Lab(string discPath)
    {
        var disc = new Spyro2Disc(discPath);
        int pairs = 0, wrong = 0;
        HashSet<string> seen = [];
        foreach (var level in Spyro2Levels.Read(disc).Where(l => l.Kind is Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld))
        {
            byte[] entry = Spyro2Levels.ReadEntry(disc, level);
            var data = Spyro2LevelData.Parse(level, entry);
            var (at, size) = Spyro2LevelData.Subfile(entry, level.Name)[3];
            byte[] logic = entry.AsSpan(at, size).ToArray();
            var givers = Spyro2Talk.Givers(level, logic);
            var lost = Spyro2GameLogic.Lost(level).Select(l => l.Id).ToHashSet();
            var speakers = Spyro2OldThings.Speakers(data, entry);
            var games = Spyro2OldThings.OldGames(data, entry);
            var over = Spyro2Overlay.Read(disc, level);
            uint Word(uint a) => over.Contains(a) && a + 4 <= over.End ? over.Word(a) : 0;
            // Routines that take an object's number as their argument.
            Dictionary<uint, HashSet<int>> takes = [];
            foreach (uint f in over.Functions)
                for (uint a = f; a < f + 0x600 && a < over.End && (a == f || !over.Functions.Contains(a)); a += 4)
                    if (NumberAt(Word, a) is >= 0 and var r && Source(Word, a, r, f) is { Offset: -1 } s)
                        (takes.TryGetValue(f, out var t) ? t : takes[f] = []).Add(s.From);
            foreach (var kind in data.Objects.Where(o => !o.Removed && Spyro2OldThings.IsPerson(o, speakers)).GroupBy(o => o.Class))
            {
                if (!over.Update.Handles(kind.Key)) continue;
                HashSet<(int Offset, int Size)> words = [];
                foreach (uint a in Spyro2CodeReach.Analyse(over, kind.Key, withSpawn: false).Code)
                {
                    void Take(uint from, int register)
                    {
                        if (Source(Word, from, register, Spyro2Overlay.Base) is { Offset: >= 0 and < 0x400 } s && s.From is not 29 and not 0) words.Add((s.Offset, s.Size));
                    }
                    if (NumberAt(Word, a) is >= 0 and var number) Take(a, number);
                    if (Word(a) >> 26 == 3 && takes.TryGetValue((Word(a) & 0x3FFFFFF) << 2 | 0x80000000, out var arguments)) foreach (int argument in arguments) Take(a + 8, argument);
                }
                foreach (var person in kind.Where(o => o.PropertiesOffset > 0))
                    foreach (var (offset, bytes) in words.Order())
                    {
                        int p = (int)person.PropertiesOffset + offset;
                        if (p + bytes > logic.Length) continue;
                        int named = bytes == 4 ? BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(p)) : bytes == 2 ? BinaryPrimitives.ReadInt16LittleEndian(logic.AsSpan(p)) : logic[p];
                        if (named <= 0 || named >= data.Objects.Count || named == person.Index) continue;
                        var thing = data.Objects[named];
                        if (Spyro2OldThings.Of(level, thing, speakers, games) != Spyro2OldThings.Fate.Gone) continue;
                        pairs++;
                        var given = givers.TryGetValue(person.Index, out var ids) ? ids : new HashSet<string>();
                        var works = given.Where(id => !lost.Contains(id)).ToList();
                        foreach (string id in given) if (Spyro2OldThings.WaitsFor.Any(w => w.Task == id && w.Giver == person.Index && w.Index == named && w.Class == thing.Class)) seen.Add(id);
                        if (works.Count > 0) wrong++;
                        Console.WriteLine($"{(works.Count > 0 ? "WAITS " : "")}{level.Name}: object {person.Index} (class {person.Class}{(given.Count > 0 ? ", " + string.Join(", ", given.Select(id => id + (lost.Contains(id) ? " laid out" : ""))) : "")}) names object {named} (class {thing.Class}) at +{offset:X}, which is put away");
                    }
            }
        }
        var unseen = Spyro2OldThings.WaitsFor.Where(w => w.Index >= 0 && !seen.Contains(w.Task)).Select(w => w.Task).ToList();
        if (unseen.Count > 0) Console.WriteLine("NOT ON THE DISC: " + string.Join(", ", unseen));
        Console.WriteLine($"SPYRO2_WAITS pairs={pairs} table={seen.Count} wrong={wrong + unseen.Count}");
    }
}
