using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>New objectives in the levels of Year of the Dragon made anew, as in Spyro 2's (<see cref="Spyro2Tasks"/>): somebody of the
/// level asks for something this ground has and gives one of the level's dragon eggs for it (<see cref="YearOfTheDragonTaskProgram"/>).
/// Kept in <see cref="YotdNewGround.Tasks"/>. Whoever gives that egg in the game itself leaves the level (their task belongs to the old
/// ground; <see cref="WithoutGivers"/>), and mostly it is they who ask now.</summary>
public static class YearOfTheDragonTasks
{
    /// <summary>How each class of the levels' own people listens and talks (animations of their models, read from where their own code
    /// begins a talk). Only these can ask for something.</summary>
    internal static readonly IReadOnlyDictionary<int, (int Idle, int Talk)> People = new Dictionary<int, (int, int)>
    {
        [0x0F9] = (0, 3), [0x0DE] = (0, 2), [0x0E5] = (0, 2), [0x10F] = (0, 1), [0x13D] = (0, 1), [0x131] = (0, 1), [0x23D] = (0, 1), [0x059] = (0, 10),
        [0x014] = (0, 1), [0x00B] = (0, 6), [0x077] = (0, 1), [0x02C] = (0, 1), [0x21A] = (0, 1), [0x184] = (0, 2), [0x183] = (0, 1), [0x21C] = (0, 1),
        [0x211] = (0, 1), [0x1D4] = (0, 1), [0x1E7] = (0, 1), [0x252] = (0, 3), [0x07E] = (0, 2), [0x0A7] = (0, 3), [0x087] = (0, 2),
    };

    /// <summary>People who are somebody in particular (Sgt. Byrd, Crazy Ed, Princess Ami, Tara): nobody else looks like them.</summary>
    private const int CrazyEd = 0x02C;
    private static readonly IReadOnlySet<int> OneOfAKind = new HashSet<int> { 0x059, CrazyEd, 0x183, 0x1D4 };

    /// <summary>What Sheila (kicks), Sgt. Byrd (rockets, bombs) and Bentley (his club) beat of their own levels' creatures: each defeated so
    /// in the running game (2026-12-28). In their levels only these count, and only the levels' own baskets and vases.</summary>
    private static readonly IReadOnlyDictionary<int, IReadOnlySet<int>> FriendsBeat = new Dictionary<int, IReadOnlySet<int>>
    {
        [6] = new HashSet<int> { 0x085, 0x08A }, [15] = new HashSet<int> { 0x094, 0x099, 0x0A1, 0x0A8 }, [24] = new HashSet<int> { 0x088 },
    };
    private static bool AsFriend(YearOfTheDragonLevel level) => YearOfTheDragonTerrainCompiler.FriendClass(level) is not null;

    /// <summary>The animals that can be lost, with the word for several of them.</summary>
    internal static readonly IReadOnlyDictionary<int, string> Animals = new Dictionary<int, string>
    {
        [0x108] = "lizards", [0x07A] = "bunnies", [0x0E7] = "sheep", [0x10D] = "sheep", [0x1AF] = "sheep", [0x0F1] = "frogs", [0x2CF] = "frogs", [0x187] = "frogs",
        [0x018] = "crayfish", [0x02E] = "crabs", [0x257] = "crabs", [0x03C] = "kiwis", [0x071] = "geese", [0x0C4] = "slugs", [0x0E4] = "birds", [0x12E] = "ducks",
        [0x1EF] = "beetles", [0x232] = "turtles",
    };

    /// <summary>The creatures Spyro defeats by himself, with a flame or a charge: each defeated so in the running game
    /// (2026-12-28), and gone for good. The others need something the new ground may not have, or come back.</summary>
    internal static readonly IReadOnlySet<int> Beatable = new HashSet<int> { 0x005, 0x011, 0x012, 0x013, 0x02B, 0x03E, 0x049, 0x08B, 0x09B, 0x0B7, 0x0BC, 0x0BD, 0x0E1, 0x0EE, 0x0FD, 0x101, 0x106, 0x127, 0x16D, 0x16E, 0x19A, 0x1A2, 0x1B6, 0x1EA, 0x1F0, 0x20D, 0x222, 0x225, 0x22B, 0x233, 0x240, 0x24D, 0x25D, 0x26C };

    /// <summary>What the level's own gem holders are called.</summary>
    private static readonly IReadOnlyDictionary<int, string> Holders = new Dictionary<int, string> { [0xC8] = "baskets", [0xC9] = "vases", [0xD1] = "bottles" };
    /// <summary>The other games' that a flame or a charge opens, by their kind (<see cref="YotdForeignKind.Key"/>).</summary>
    private static readonly IReadOnlyDictionary<string, string> ForeignHolders = new Dictionary<string, string>
    {
        [YearOfTheDragonForeign.Spyro1Prefix + "chest"] = "chests", [YearOfTheDragonForeign.Spyro2Prefix + "pot"] = "pots", [YearOfTheDragonForeign.Spyro2Prefix + "vase"] = "vases",
        [YearOfTheDragonForeign.Spyro2Prefix + "jar"] = "jars", [YearOfTheDragonForeign.Spyro2Prefix + "chest"] = "chests",
    };

    private static ushort U16(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b[at..]);
    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static void W32(Span<byte> b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b[at..], v);

    /// <summary>Whether a level's eggs can be won by new objectives: an ordinary level's.</summary>
    public static bool Offered(YearOfTheDragonLevel level) => YearOfTheDragonAreas.Play(level) == YearOfTheDragonPlay.Level || FriendsBeat.ContainsKey(level.Index);

    /// <summary>Whether an egg of a new ground is given for a new objective (it lies nowhere then).</summary>
    public static bool Gives(YotdNewGround? ground, int egg) => ground?.Tasks?.Any(t => t.Orb == egg) == true;

    // ---- The words ----

    /// <summary>Spyro 2's words with this game's reward.</summary>
    internal static string Egg(string words) => Regex.Replace(words.Replace("something shiny", "something special").Replace("than any orb", "than any treasure"), @"\b([Aa])n orb\b", "$1 dragon egg")
        .Replace(" orb", " egg");

    internal static IReadOnlyList<string> Lines(Spyro2TaskKind kind, int need, int wording, string thing, string friend) => [.. Spyro2TaskWords.Lines(kind, need, wording, thing, friend).Select(Egg)];
    /// <summary>The same words where Spyro's friend plays: nobody is called Spyro or a dragon there.</summary>
    internal static IReadOnlyList<string> ToFriend(IReadOnlyList<string> lines) => [.. lines.Select(l => l.Replace(", Spyro", "").Replace("the dragon who", "the one who"))];
    internal static IReadOnlyList<string> FriendLines(int wording, string giver) => [.. Spyro2TaskWords.FriendLines(wording, giver).Select(Egg)];

    // ---- Who is in the level, as the player's disc has them ----

    private static byte[] MainLogic(YearOfTheDragonLevel level, byte[] entry)
    {
        var (offset, size) = YearOfTheDragonAreaData.Subfiles(entry, level.Name)[new YearOfTheDragonArea(level, 0).LogicSubfile];
        return entry.AsSpan(offset, size).ToArray();
    }

    /// <summary>The look of a level's own object (null: nobody who can ask for something).</summary>
    internal static Spyro2Tasks.Look? LookOf(byte[] releaseLogic, string level, int index)
    {
        var file = YearOfTheDragonLogicFile.Parse(releaseLogic, level);
        if (index < 0 || index >= file.ObjectCount) return null;
        byte[] record = releaseLogic.AsSpan(file.Block(YearOfTheDragonLogicFile.ObjectBlock).At + 8 + index * YotdAreaObject.RecordBytes, YotdAreaObject.RecordBytes).ToArray();
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int own = I32(record, 0), cls = U16(record, 0x36);
        if (!People.ContainsKey(cls) || own <= ownAt || own + 0x14 > ownAt + ownLength) return null;
        int name = I32(releaseLogic, own + YearOfTheDragonTaskProgram.NameAt);
        if (name <= ownAt || name >= ownAt + ownLength) return null;
        int end = Array.IndexOf(releaseLogic, (byte)0, name);
        if (end - name is < 2 or > 24 || releaseLogic.AsSpan(name, end - name).ContainsAnyExceptInRange((byte)' ', (byte)'z')) return null;
        return new(cls, record, releaseLogic.AsSpan(own, 0x10).ToArray(), releaseLogic.AsSpan(name, end - name).ToArray());
    }

    /// <summary>Who hands over which egg in the game itself: by object, the eggs' numbers. A line whose head holds [number + 2, 0x84] (egg
    /// 0: [1 or 2, 0x84]) gives the egg.</summary>
    internal static Dictionary<int, HashSet<int>> Givers(byte[] logic, string level)
    {
        var file = YearOfTheDragonLogicFile.Parse(logic, level);
        int records = file.Block(YearOfTheDragonLogicFile.ObjectBlock).At + 8;
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int ownEnd = ownAt + ownLength;
        Dictionary<int, HashSet<int>> result = [];
        for (int i = 0; i < file.ObjectCount; i++)
        {
            int own = I32(logic, records + i * YotdAreaObject.RecordBytes);
            // (Crazy Ed says no such line: his egg lies at the end of the way he has Spyro blast free, which stays behind with the old ground.)
            if (U16(logic, records + i * YotdAreaObject.RecordBytes + 0x36) == CrazyEd) result[i] = [0];
            if (YearOfTheDragonTalkGround.Front(logic, records + i * YotdAreaObject.RecordBytes, ownAt, ownEnd) is null) continue;
            for (int k = 0; k <= Math.Min(logic[own + 3], (byte)11) && own + YearOfTheDragonTaskProgram.LinesAt + 4 * k + 4 <= ownEnd; k++)
            {
                int line = I32(logic, own + YearOfTheDragonTaskProgram.LinesAt + 4 * k);
                if (line <= ownAt || line + 1 >= ownEnd || line + logic[line] >= ownEnd) break;
                for (int at = line + 1; at + 1 < line + logic[line]; at++)
                    if (logic[at] is >= 1 and <= 9 && logic[at + 1] == YearOfTheDragonEverythingNew.EggClass)
                        (result.TryGetValue(i, out var eggs) ? eggs : result[i] = []).Add(Math.Max(0, logic[at] - 2));
            }
        }
        return result;
    }

    /// <summary>A level's edits as they are written: whoever gives an egg in the game itself that is won another way here is taken out (the
    /// given edits are not changed).</summary>
    internal static List<YotdAreaEdits> WithoutGivers(YearOfTheDragonLevel level, byte[] release, List<YotdAreaEdits> list)
    {
        if (list.FirstOrDefault(e => e.Area == 0) is not { NewGround.Tasks: { Count: > 0 } tasks } main) return list;
        var eggs = tasks.Select(t => t.Orb).ToHashSet();
        var leaving = Givers(MainLogic(level, release), level.Name).Where(g => g.Value.Overlaps(eggs)).Select(g => g.Key).Where(i => main.Find(i)?.Removed != true).ToList();
        if (leaving.Count == 0) return list;
        var copy = new YotdAreaEdits
        {
            Level = main.Level, Area = main.Area, AreaName = main.AreaName, Objects = [.. main.Objects.Where(o => !leaving.Contains(o.Index))], Added = main.Added, Start = main.Start,
            Foreign = main.Foreign, NewGround = main.NewGround, FlyIn = main.FlyIn,
        };
        foreach (int i in leaving) copy.Remove(i);
        return [.. list.Select(e => ReferenceEquals(e, main) ? copy : e)];
    }

    // ---- What can be counted ----

    private static IReadOnlyDictionary<int, YotdForeignPlaced> Brought(YotdForeignReport? foreign) => (foreign?.Kinds ?? []).ToDictionary(k => k.Class);

    /// <summary>The objects of a written level that are there: not put away.</summary>
    internal static List<YotdAreaObject> Standing(YearOfTheDragonAreaData data, byte[] entry)
    {
        int records = YearOfTheDragonTalkGround.RecordsAt(entry, data.Area);
        return [.. data.Objects.Where(o => o.Position.Z > -4096 && entry[records + o.Index * YotdAreaObject.RecordBytes + 0x48] != YearOfTheDragonLevelWriter.RemovedState)];
    }

    /// <summary>The creatures a level's tasks can count (as the level is written): of the other games', those that do the work of one Spyro
    /// defeats.</summary>
    internal static List<YotdAreaObject> Creatures(YearOfTheDragonLevel level, IReadOnlyList<YotdAreaObject> standing, YotdForeignReport? foreign)
    {
        if (AsFriend(level)) return [.. standing.Where(o => FriendsBeat.TryGetValue(level.Index, out var beaten) && beaten.Contains(o.Class))];
        var brought = Brought(foreign);
        return [.. standing.Where(o => brought.TryGetValue(o.Class, out var kind)
            ? YearOfTheDragonForeign.Find(kind.Kind)?.Role == YotdForeignRole.Enemy && Beatable.Contains(kind.DonorClass) : Beatable.Contains(o.Class))];
    }

    /// <summary>The gem holders a level's tasks can count, with the word for them: of a level with more than two kinds, the two it has
    /// most of.</summary>
    internal static (List<YotdAreaObject> Objects, string Word) Containers(YearOfTheDragonLevel level, IReadOnlyList<YotdAreaObject> standing, YotdForeignReport? foreign)
    {
        var brought = Brought(AsFriend(level) ? null : foreign);
        var named = standing.Select(o => (Object: o, Word: brought.TryGetValue(o.Class, out var kind) ? ForeignHolders.GetValueOrDefault(kind.Kind) : Holders.GetValueOrDefault(o.Class)))
            .Where(x => x.Word != null).ToList();
        var words = named.GroupBy(x => x.Word!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(2).Select(g => g.Key).Order(StringComparer.Ordinal).ToList();
        return ([.. named.Where(x => words.Contains(x.Word!)).Select(x => x.Object)], string.Join(" and ", words));
    }

    /// <summary>The seals of Bentley's Outpost throw their balls at whoever comes near, though they are nobody's enemy by name.</summary>
    private const int BallSeal = 0x076;

    /// <summary>Bentley's right arm of ice hides an egg that hatches in front of him: there the camera watches from his left.</summary>
    private const int BentleysOutpost = 24;
    internal static int? HatchSide(YearOfTheDragonLevel level) => level.Index == BentleysOutpost ? 1 : null;

    // ---- Writing them ----

    /// <summary>The level written with its new objectives: their people and animals after the main area's objects, their program after the
    /// level's code. Refused (<see cref="InvalidDataException"/>) when somebody's model is not in the level.</summary>
    internal static YotdLevelWriteResult Write(YearOfTheDragonLevel level, byte[] releaseEntry, byte[] releaseOverlay, YotdLevelWriteResult result, IReadOnlyList<Spyro2LevelTask> tasks)
    {
        if (tasks.Count == 0) return result;
        string name = level.Name;
        var area = new YearOfTheDragonArea(level, 0);
        byte[] entry = result.Entry, overlay = result.Overlay ?? releaseOverlay, releaseLogic = MainLogic(level, releaseEntry);
        var data = YearOfTheDragonAreaData.Parse(area, entry);
        var standing = Standing(data, entry);
        var models = data.Models.Where(m => m.Slot > 0).Select(m => m.Class).ToHashSet();
        HashSet<int> used = [.. data.Objects.Select(o => o.Class), .. data.Models.Select(m => m.Class), .. result.Foreign?.Kinds.Select(k => k.Class) ?? []];
        var free = new Queue<int>(YearOfTheDragonForeign.FreeClasses.Where(c => !used.Contains(c)));
        Dictionary<int, int> aliases = [];
        int Alias(int source)
        {
            if (aliases.TryGetValue(source, out int had)) return had;
            if (!models.Contains(source)) throw new InvalidDataException($"{name}'s new objective needs {YearOfTheDragonClasses.Find(source).Name}, whose model the level does not have. Make this level again.");
            if (free.Count == 0) throw new InvalidDataException($"{name} has no free kind of object left for its new objectives: bring fewer kinds of other games' objects into it.");
            return aliases[source] = free.Dequeue();
        }
        List<(byte[] Record, byte[] Data, List<(int Word, int Target)> Inner)> rows = [];
        List<Spyro2TaskProgram.Person> people = [];
        int first = data.Objects.Count;
        int Add(byte[] template, int source, Vector3f at, int heading, byte[] own, List<(int, int)> inner)
        {
            if (first + rows.Count > YearOfTheDragonLevelWriter.MaxRememberedIndex)
                throw new InvalidDataException($"{name} has no room left for its new objectives: it already numbers its objects up to {first + rows.Count - 1}. Take something out of it.");
            _ = Alias(source); // (refused here when its model is not in the level)
            rows.Add((Placed(template, at, heading), own, inner));
            return first + rows.Count - 1;
        }
        Spyro2Tasks.Look Find(int index) => LookOf(releaseLogic, name, index) ?? throw new InvalidDataException($"{name}'s object {index} cannot give a new objective.");
        foreach (var task in tasks.OrderBy(t => t.Orb))
        {
            var look = Find(task.Giver);
            byte[] called = task.Name is { } other ? Encoding.Latin1.GetBytes(other) : look.Name;
            IReadOnlyList<string> Said(IReadOnlyList<string> lines) => AsFriend(level) ? ToFriend(lines) : lines;
            string giver = Spyro2TaskWords.Short(Encoding.Latin1.GetString(called)), friend = "";
            Spyro2Tasks.Look? friendLook = null; byte[] friendCalled = [];
            if (task is { Kind: Spyro2TaskKind.Friend, Friend: int f, FriendAt: not null })
            {
                friendLook = Find(f);
                friendCalled = task.FriendName is { } n ? Encoding.Latin1.GetBytes(n) : friendLook.Name;
                friend = Spyro2TaskWords.Short(Encoding.Latin1.GetString(friendCalled));
            }
            else if (task.Kind == Spyro2TaskKind.Friend) throw new InvalidDataException($"{name}'s new objective has nobody to look up.");
            var (idle, talk) = People[look.Class];
            // What is there to count now: with objects taken out since the objective was made, they ask for as many as are left. (Some
            // creatures are only there on a harder difficulty: beaten, they count too, but nobody asks for so many that it takes them.)
            var (counted, thing) = task.Kind switch
            {
                Spyro2TaskKind.Creatures => (Creatures(level, standing, result.Foreign), ""),
                Spyro2TaskKind.Containers => Containers(level, standing, result.Foreign),
                _ => ([], task.Stray is int s ? Animals.GetValueOrDefault(s, "") : ""),
            };
            var list = counted.Select(o => o.Index).ToList();
            int need = task.Kind switch { Spyro2TaskKind.Friend => 1, Spyro2TaskKind.Strays => Math.Min(task.Need, task.Places?.Count ?? 0), _ => Math.Min(task.Need, counted.Count(o => o.AlwaysThere)) };
            if (need < 1) throw new InvalidDataException($"{name}'s new objective has nothing left to count: {giver} {Words(task, [])}. Add some, or take {giver} out (the egg then lies there to be picked up).");
            var (own, inner) = YearOfTheDragonTaskProgram.Settings(look.Own, task.Orb, called, Said(Lines(task.Kind, need, task.Words, thing, friend)), HatchSide(level));
            int person = Add(look.Record, look.Class, task.Position, task.Heading, own, inner), entryOf = people.Count;
            int strayAlias = 0, straySource = 0;
            if (task.Kind == Spyro2TaskKind.Strays)
            {
                straySource = task.Stray ?? 0; strayAlias = Alias(straySource);
                byte[] animal = RecordOf(releaseLogic, name, straySource) ?? throw new InvalidDataException($"{name} has no animal for its new objective.");
                int turn = 0;
                foreach (var at in task.Places ?? []) list.Add(Add(animal, straySource, at, 37 * turn++ & 0xFF, new byte[16], []));
            }
            var (progress, digit) = Spyro2TaskWords.Progress(task.Kind, need, friend, thing);
            people.Add(new(person, Alias(look.Class), look.Class, idle, talk, task.Orb, task.Kind switch { Spyro2TaskKind.Strays => Spyro2TaskProgram.Count.Touched, Spyro2TaskKind.Friend => Spyro2TaskProgram.Count.Spoken, _ => Spyro2TaskProgram.Count.Gone },
                need, 0, list, strayAlias, straySource, progress, digit, Spyro2TaskWords.Finished(giver)));
            if (friendLook is null) continue;
            var (friendIdle, friendTalk) = People[friendLook.Class];
            var (friendOwn, friendInner) = YearOfTheDragonTaskProgram.Settings(friendLook.Own, null, friendCalled, Said(FriendLines(task.Words, giver)));
            people.Add(new(Add(friendLook.Record, friendLook.Class, task.FriendAt!.Value, task.FriendHeading, friendOwn, friendInner), Alias(friendLook.Class), friendLook.Class, friendIdle, friendTalk, null,
                Spyro2TaskProgram.Count.Spoken, 1, entryOf, [], 0, 0, "", -1, ""));
        }
        byte[] grown = Append(MainLogic(level, entry), rows, name);
        byte[] written = YearOfTheDragonLevelWriter.Relayout(entry, YearOfTheDragonAreaData.Subfiles(entry, name), new Dictionary<int, byte[]> { [area.LogicSubfile] = grown }, name);
        return result with { Entry = written, Overlay = YearOfTheDragonTaskProgram.AddToOverlay(overlay, name, level.Index, people), TaskClasses = [.. aliases.Values] };
    }

    /// <summary>A record the game leaves alone until the program shows it and gives it its class: put away, of a class without code or
    /// model, not remembered.</summary>
    internal static byte[] Placed(byte[] template, Vector3f at, int heading)
    {
        byte[] r = (byte[])template.Clone();
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), YearOfTheDragonForeign.InertClass);
        W32(r, 0x0C, (int)MathF.Round(at.X * 16)); W32(r, 0x10, (int)MathF.Round(at.Y * 16)); W32(r, 0x14, (int)MathF.Round(at.Z * 16));
        r[0x3B] = 127; r[0x3C] = r[0x3D] = r[0x3E] = r[0x3F] = 0; r[0x46] = (byte)heading; r[0x49] = 0;
        r[0x48] = YearOfTheDragonTaskProgram.Gone;
        r[0x53] |= 7; // (there on every difficulty)
        return r;
    }

    /// <summary>The first record of a class in a level's object file (null: none).</summary>
    private static byte[]? RecordOf(byte[] logic, string name, int cls)
    {
        var file = YearOfTheDragonLogicFile.Parse(logic, name);
        int records = file.Block(YearOfTheDragonLogicFile.ObjectBlock).At + 8;
        for (int i = 0; i < file.ObjectCount; i++)
            if (U16(logic, records + i * YotdAreaObject.RecordBytes + 0x36) == cls) return logic.AsSpan(records + i * YotdAreaObject.RecordBytes, YotdAreaObject.RecordBytes).ToArray();
        return null;
    }

    /// <summary>An object file with objects after its own, each with settings of its own (<c>Inner</c>: the words that point into them), as
    /// <see cref="YearOfTheDragonLevelWriter"/> adds them: the spare room behind the records keeps its size.</summary>
    internal static byte[] Append(byte[] logic, IReadOnlyList<(byte[] Record, byte[] Data, List<(int Word, int Target)> Inner)> rows, string name)
    {
        var file = YearOfTheDragonLogicFile.Parse(logic, name);
        var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int count = file.ObjectCount, ownEnd = ownAt + ownLength, delta12 = rows.Count * YotdAreaObject.RecordBytes, recordsEnd = objectsAt + 8 + count * YotdAreaObject.RecordBytes, grow13 = 0;
        int[] copyAt = new int[rows.Count];
        for (int k = 0; k < rows.Count; k++) { copyAt[k] = ownEnd + delta12 + grow13; grow13 += (rows[k].Data.Length + 3) & ~3; }
        int Relocate(int offset) => offset >= ownEnd ? offset + delta12 + grow13 : offset >= ownAt ? offset + delta12 : offset;
        var blocks = file.Blocks.Select(b => (byte[])b.Clone()).ToList();
        byte[] objects = blocks[YearOfTheDragonLogicFile.ObjectBlock];
        int used = 8 + count * YotdAreaObject.RecordBytes;
        objects = [.. objects.AsSpan(0, used), .. rows.SelectMany(r => r.Record), .. objects.AsSpan(used)];
        W32(objects, 0, objects.Length); W32(objects, 4, count + rows.Count);
        byte[] own = [.. blocks[YearOfTheDragonLogicFile.OwnDataBlock], .. rows.SelectMany(r => r.Data.Concat(new byte[-r.Data.Length & 3]))];
        W32(own, 0, own.Length);
        blocks[YearOfTheDragonLogicFile.ObjectBlock] = objects; blocks[YearOfTheDragonLogicFile.OwnDataBlock] = own;
        int[] blockAt = new int[blocks.Count];
        for (int k = 0, at = YearOfTheDragonLogicFile.HeaderBytes; k < blocks.Count; at += blocks[k].Length, k++) blockAt[k] = at;
        void Put(int offset, int value) { int k = Array.FindLastIndex(blockAt, a => a <= offset); W32(blocks[k], offset - blockAt[k], value); }
        List<int> fixups = [];
        foreach (int f in file.Fixups) { Put(Relocate(f), Relocate(I32(logic, f))); fixups.Add(Relocate(f)); }
        for (int k = 0; k < rows.Count; k++)
        {
            Put(recordsEnd + k * YotdAreaObject.RecordBytes, copyAt[k]); fixups.Add(recordsEnd + k * YotdAreaObject.RecordBytes);
            foreach (var (word, target) in rows[k].Inner) { Put(copyAt[k] + word, copyAt[k] + target); fixups.Add(copyAt[k] + word); }
        }
        return file.With(file.Header, blocks, fixups).Build();
    }

    /// <summary>Whether every new objective of a written level can be finished: whoever asks, their friend and the lost animals stand where
    /// Spyro comes, there is enough to beat or to break in his reach, and each egg is handed over by one person.</summary>
    internal static void Check(YotdLevelWriteResult result, YotdNewGround ground, YearOfTheDragonAreaData data, Func<Vector3f, bool> reached, Action<Vector3f, string> require)
    {
        if (ground.Tasks is not { Count: > 0 } tasks) return;
        string name = result.Level.Name;
        var handed = Givers(MainLogic(result.Level, result.Entry), name).Where(g => data.Objects[g.Key].Class == YearOfTheDragonForeign.InertClass
            || data.Objects[g.Key].Position.Z > -4096).SelectMany(g => g.Value).ToList();
        var standing = Standing(data, result.Entry);
        var creatures = Creatures(result.Level, standing, result.Foreign);
        var containers = Containers(result.Level, standing, result.Foreign).Objects;
        foreach (var task in tasks)
        {
            string egg = YearOfTheDragonEverythingNew.EggName(result.Level, task.Orb);
            if (handed.Count(e => e == task.Orb) != 1) throw new InvalidDataException($"{name} is missing whoever gives '{egg}' in the written level.");
            require(task.Position, $"whoever gives '{egg}'");
            if (task.FriendAt is { } friend) require(friend, $"the friend asked for '{egg}'");
            foreach (var place in task.Places ?? []) require(place, $"an animal lost for '{egg}'");
            // (They ask for as many as are left: Write.)
            if ((task.Kind switch { Spyro2TaskKind.Creatures => creatures, Spyro2TaskKind.Containers => containers, _ => null }) is not { } counted) continue;
            int need = Math.Min(task.Need, counted.Count(o => o.AlwaysThere)), there = counted.Count(o => o.AlwaysThere && reached(o.Position));
            if (there < need) throw new InvalidDataException($"{name}'s new objective for '{egg}' asks for {need} and Spyro reaches {there}: make the level again, or take whoever asks for it out.");
        }
    }

    // ---- Choosing them for a level made anew ----

    /// <summary>The eggs new objectives can give in a level made anew: those whose own task stayed behind with the old ground (they lie on
    /// the ground to be picked up), then those the level itself lets lie.</summary>
    internal static (List<int> Tasks, List<int> Lying) Eggs(YearOfTheDragonLevel level, YotdAreaEdits main, byte[] entry)
    {
        if (!Offered(level) || main.NewGround is not { Eggs: not null, IsEmpty: false } ground) return ([], []);
        var tasks = (ground.TaskEggs ?? []).Where(r => r.Length >= 5).Select(r => r[0]).ToList();
        var words = YearOfTheDragonEverythingNew.OwnWords(MainLogic(level, entry), level.Name, 1);
        var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
        var lying = Standing(data, entry).Where(o => o.Class == YearOfTheDragonEverythingNew.EggClass && !ground.OnThiefChase(o.Index) && ground.LinkedObjects?.Contains(o.Index) != true && words.ContainsKey(o.Index))
            .Select(o => words[o.Index][0]).Where(e => e is >= 0 and <= 7 && !tasks.Contains(e)).Distinct().Order().ToList();
        return (tasks, lying);
    }

    /// <summary>New objectives for a level made anew, chosen from <paramref name="seed"/>: somebody of the level near the way asks for
    /// something this ground has, each egg in another way; one egg at least still lies in the level to be found. Returns them with their
    /// eggs' map ids; <see cref="Give"/> puts one into the level. <paramref name="written"/>: the level as it is now;
    /// <paramref name="fallHeight"/>: below it Spyro falls to his end.</summary>
    public static List<(Spyro2LevelTask Task, string Id)> Choose(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdAreaEdits main, YotdLevelWriteResult written, long seed, float fallHeight)
    {
        byte[] entry = written.Entry, release = YearOfTheDragonLevels.ReadEntry(disc, level);
        var (tasks, lying) = Eggs(level, main, entry);
        int all = tasks.Count + lying.Count;
        if (all == 0) return [];
        var rng = new Random((int)(seed % int.MaxValue) ^ 0x7A5C);
        string key = YearOfTheDragonSubDoorways.Key(level);
        int most = Math.Min(MostTasks, Math.Max(all - 1, 1));

        var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
        var standing = Standing(data, entry);
        var there = standing.ToDictionary(o => o.Index);
        byte[] logic = MainLogic(level, release);
        var givers = Givers(logic, level.Name);
        // (Of the eggs that lie there, first those somebody of the level speaks of: they ask for something new instead of the old ground's.)
        var spokenOf = givers.SelectMany(g => g.Value).ToHashSet();
        var eggs = tasks.OrderBy(_ => rng.Next()).Concat(lying.OrderBy(_ => rng.Next()).OrderBy(e => spokenOf.Contains(e) ? 0 : 1)).ToList();
        var models = data.Models.Where(m => m.Slot > 0).Select(m => m.Class).ToHashSet();
        var start = main.Start?.Position ?? data.Start;
        var ground = main.NewGround;
        var lanes = YearOfTheDragonThiefChase.Lanes(ground?.ThiefChases);
        var floor = YearOfTheDragonRandomObjects.FloorOf(data, fallHeight > 0 ? fallHeight + YearOfTheDragonRandomObjects.FallClearance : float.MinValue);
        var reward = Spyro2RewardGround.WithExits(floor, start, standing.Where(o => o.Class == YearOfTheDragonTerrainCompiler.HomeArch).Select(o => o.Position), requireReturn: true);
        var brought = Brought(written.Foreign);
        bool Enemy(YotdAreaObject o) => o.Class == BallSeal || (brought.TryGetValue(o.Class, out var kind) ? YearOfTheDragonForeign.Find(kind.Kind)?.Role == YotdForeignRole.Enemy : YearOfTheDragonNewGroundObjects.Role(o) == "enemy");
        bool Reached(YotdAreaObject o) => o.AlwaysThere && floor.Under(o.Position, 24, 128) is { } at && reward.Survey.Reached(at);
        var talkers = YearOfTheDragonTalkGround.People(data, entry).Select(p => p.Person).Concat(standing.Where(o => YearOfTheDragonNewGroundObjects.Role(o) == "character")).DistinctBy(o => o.Index).ToList();
        // (Who leaves with their egg is in nobody's way, but only once it is known whose egg that is.)
        var leaving = givers.Where(g => g.Value.Any(e => tasks.Contains(e) || lying.Contains(e))).Select(g => g.Key).ToHashSet();
        var eggsAt = standing.Where(o => o.Class == YearOfTheDragonEverythingNew.EggClass).Select(o => o.Position).ToList();
        var things = standing.Select(o => (o.Position, Enemy(o) ? Spyro2RewardGround.Thing.Enemy : o.Class == YearOfTheDragonTerrainCompiler.HomeArch ? Spyro2RewardGround.Thing.Exit
            : o.Class == YearOfTheDragonEverythingNew.EggClass ? Spyro2RewardGround.Thing.Reward : Spyro2RewardGround.Thing.Other)).ToList();
        var chooser = new TaskChooser
        {
            Ground = reward, Start = start, Walls = [.. data.Collision.Select(t => (t.A, t.B, t.C))], Drawn = Drawn(data),
            Live = [.. standing.Select(o => o.Position)], Enemies = [.. standing.Where(Enemy).Select(o => o.Position)],
            Talkers = [.. talkers.Where(o => !leaving.Contains(o.Index)).Select(o => o.Position)],
            Looks = [.. Enumerable.Range(0, YearOfTheDragonLogicFile.Parse(logic, level.Name).ObjectCount).Select(i => (Index: i, Look: LookOf(logic, level.Name, i)))
                .Where(x => x.Look != null && models.Contains(x.Look.Class) && x.Look.Class != YearOfTheDragonTerrainCompiler.FriendClass(level)).Select(x => new TaskChooser.Look(x.Index, x.Look!.Class, x.Look.Called, there.TryGetValue(x.Index, out var o) && o.Class == x.Look.Class))],
            Gives = (index, id) => givers.TryGetValue(index, out var eggsOf) && eggsOf.Any(e => id == $"{key}.egg{e}"), GiversLeave = true, OneOfAKind = OneOfAKind, Known = Known(disc),
            Animals = [.. Animals.Keys.Where(c => models.Contains(c) && RecordOf(logic, level.Name, c) != null)],
            Creatures = Creatures(level, standing, written.Foreign).Count(Reached), Containers = Containers(level, standing, written.Foreign).Objects.Count(Reached),
            Over = (cls, at) => at with { Z = at.Z + Grounding.ObjectRest.OverFloor(Grounding.RestGame.Yotd, cls, level.Name) },
            // Whoever hands over an egg keeps Spyro farther off, so that both see it hatch.
            Front = YearOfTheDragonTalkGround.FarFront,
            May = at => lanes.Clear(at, 200) && !YearOfTheDragonSubDoorways.InApproach(ground?.SubDoors, at, 128) && YearOfTheDragonNewGroundObjects.SafeForHatch(at, 0x233, ground?.ThiefChases),
            Spots = (count, own, taken) => [.. reward.Spots(count, own, things, taken, ground?.RewardSites, false, (at, room) => lanes.Clear(at, room) && !YearOfTheDragonSubDoorways.InApproach(ground?.SubDoors, at, 96)).Select(s => s.At)],
        };
        return chooser.Choose([.. eggs.Select(e => (e, $"{key}.egg{e}"))], most, eggsAt, rng, seed);
    }

    /// <summary>Every word of the names of this game's own people, as the player's disc has them.</summary>
    private static IReadOnlySet<string> Known(YearOfTheDragonDisc disc) => _known.GetOrAdd(disc.ImagePath, _ =>
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (var level in YearOfTheDragonLevels.All.Where(Offered))
        {
            byte[] logic = MainLogic(level, YearOfTheDragonLevels.ReadEntry(disc, level));
            int count = YearOfTheDragonLogicFile.Parse(logic, level.Name).ObjectCount;
            for (int i = 0; i < count; i++) if (LookOf(logic, level.Name, i) is { } look) names.UnionWith(look.Called.Split(' '));
        }
        return names;
    });
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlySet<string>> _known = new(StringComparer.Ordinal);

    /// <summary>Objects kept free in a level made anew for the people and animals of its objectives (<see cref="MostTasks"/> of them, one
    /// with a friend, one with five animals; the area's numbers end at <see cref="YearOfTheDragonLevelWriter.MaxRememberedIndex"/>).</summary>
    internal static int RowsKeptFree(YotdAreaEdits main) =>
        main is { Area: 0, NewGround: { Eggs: not null, IsEmpty: false } } && Offered(YearOfTheDragonLevels.All[main.Level]) ? 8 : 0;

    /// <summary>The most new objectives in a level (its own people and their tasks are there too).</summary>
    public const int MostTasks = 2;

    /// <summary>What a level draws near Spyro, and what stops him, as triangles.</summary>
    private static List<(Vector3f A, Vector3f B, Vector3f C)> Drawn(YearOfTheDragonAreaData data)
    {
        List<(Vector3f, Vector3f, Vector3f)> list = [.. data.Collision.Select(t => (t.A, t.B, t.C))];
        foreach (var face in data.Sectors.SelectMany(s => s.NearFaces))
        {
            var k = face.DrawnCorners();
            for (int i = 2; i < k.Length; i++) list.Add((face.Corners[k[0]], face.Corners[k[i - 1]], face.Corners[k[i]]));
        }
        return list;
    }

    /// <summary>Puts an objective into a level's new ground: its egg no longer lies there.</summary>
    public static void Give(YotdAreaEdits main, Spyro2LevelTask task) => ((main.NewGround ?? throw new ArgumentException("Only a new ground takes new objectives.", nameof(main))).Tasks ??= []).Add(task);

    /// <summary>Takes an objective out again: its egg lies where it lay, and whoever gave it in the game itself stands there again.</summary>
    public static void TakeBack(YotdAreaEdits main, Spyro2LevelTask task)
    {
        if (main.NewGround?.Tasks is not { } tasks) return;
        tasks.Remove(task);
        if (tasks.Count == 0) main.NewGround.Tasks = null;
    }

    /// <summary>Everybody the objectives of a level put into it.</summary>
    public static List<Spyro2Tasks.Shown> Cast(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, IReadOnlyList<Spyro2LevelTask>? tasks)
    {
        List<Spyro2Tasks.Shown> cast = [];
        if (tasks is not { Count: > 0 }) return cast;
        byte[] logic = MainLogic(level, YearOfTheDragonLevels.ReadEntry(disc, level));
        foreach (var task in tasks)
        {
            if (LookOf(logic, level.Name, task.Giver) is not { } giver) continue;
            cast.Add(new(task, 0, giver.Class, task.Giver, task.Name ?? giver.Called, task.Position, task.Heading));
            if (task.Friend is int f && task.FriendAt is { } there && LookOf(logic, level.Name, f) is { } friend)
                cast.Add(new(task, 1, friend.Class, f, task.FriendName ?? friend.Called, there, task.FriendHeading));
            if (task.Stray is int stray)
                foreach (var (place, i) in (task.Places ?? []).Select((p, i) => (p, i)))
                    cast.Add(new(task, 2 + i, stray, -1, "Lost " + YearOfTheDragonClasses.Find(stray).Name.Split(" (")[0].ToLowerInvariant(), place, 37 * i & 0xFF));
        }
        return cast;
    }

    /// <summary>Where a new ground's objectives have somebody standing: other things keep clear of them.</summary>
    public static IEnumerable<Vector3f> Places(YotdNewGround? ground) =>
        (ground?.Tasks ?? []).SelectMany(t => (t.FriendAt is { } friend ? new[] { t.Position, friend } : [t.Position]).Concat(t.Places ?? []));

    /// <summary>The level's own objects that are not in the game while a new objective gives their egg: the egg itself, and whoever gives
    /// it in the game as released.</summary>
    public static HashSet<int> LeftOut(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdNewGround? ground)
    {
        if (ground?.Tasks is not { Count: > 0 } tasks) return [];
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level), logic = MainLogic(level, entry);
        var eggs = tasks.Select(t => t.Orb).ToHashSet();
        var objects = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry).Objects;
        return [.. Givers(logic, level.Name).Where(g => g.Value.Overlaps(eggs)).Select(g => g.Key),
            .. YearOfTheDragonEverythingNew.OwnWords(logic, level.Name, 1).Where(w => w.Key < objects.Count && objects[w.Key].Class == YearOfTheDragonEverythingNew.EggClass && eggs.Contains(w.Value[0])).Select(w => w.Key)];
    }

    /// <summary>Takes somebody of an objective away: one lost animal of several (false), or the whole objective (true), whose egg then lies
    /// in the level again.</summary>
    public static bool TakeAway(YotdAreaEdits main, Spyro2LevelTask task, int part)
    {
        if (part >= 2 && task.Places is { Count: > 1 } places && part - 2 < places.Count)
        {
            places.RemoveAt(part - 2);
            task.Need = Math.Min(task.Need, places.Count);
            return false;
        }
        TakeBack(main, task);
        return true;
    }

    /// <summary>What became of a level's tasks (<see cref="YotdNewGround.TaskWords"/>), with who asks for what now in place of the eggs they
    /// give.</summary>
    public static List<string> Told(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdNewGround? ground)
    {
        List<string> said = [.. ground?.TaskWords ?? []];
        if (ground?.Tasks is not { Count: > 0 } tasks) return said;
        var cast = Cast(disc, level, tasks);
        foreach (var task in tasks)
        {
            string egg = $"'{YearOfTheDragonEverythingNew.EggName(level, task.Orb)}'", who = cast.FirstOrDefault(c => c.Task == task && c.Part == 0)?.Name ?? "Somebody";
            string now = $"{egg} is a new objective: {who} {Words(task, cast)}.";
            int at = said.FindIndex(s => s.StartsWith(egg + " is an egg to pick up", StringComparison.Ordinal));
            if (at >= 0) said[at] = now; else said.Add(now);
        }
        return said;
    }

    /// <summary>What an objective asks for, in a few words for the editor's windows: "asks to beat 5 creatures".</summary>
    public static string Words(Spyro2LevelTask task, IReadOnlyList<Spyro2Tasks.Shown> cast) => Spyro2Tasks.Words(task, cast, Animals);

    /// <summary>What the memory of a level must keep free for its new objectives.</summary>
    internal static int Reserve(IReadOnlyList<Spyro2LevelTask>? tasks) => tasks is not { Count: > 0 } ? 0 :
        2 * 2048 + 2048 + tasks.Sum(t => (t.Kind == Spyro2TaskKind.Friend ? 2 : 1) * (YotdAreaObject.RecordBytes + 520) + (t.Places?.Count ?? 0) * (YotdAreaObject.RecordBytes + 24));
}
