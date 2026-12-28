using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What a new objective asks for: creatures beaten, containers opened, lost animals found, or a friend looked up.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Spyro2TaskKind>))]
public enum Spyro2TaskKind { Creatures, Containers, Strays, Friend }

/// <summary>One new objective of a level made anew: somebody of the level asks for something this ground has, and gives one of
/// the level's orbs for it (<see cref="Spyro2TaskProgram"/>).</summary>
public sealed class Spyro2LevelTask
{
    /// <summary>The orb's number in the level (<see cref="Spyro2Rewards.OrbBits"/>).</summary>
    public int Orb { get; set; }
    public Spyro2TaskKind Kind { get; set; }
    /// <summary>The level's own object (release numbering) whose look and name whoever asks has.</summary>
    public int Giver { get; set; }
    /// <summary>Another name (null: their own), for the double of somebody who still stands in the level as themself.</summary>
    public string? Name { get; set; }
    public Vector3f Position { get; set; }
    public int Heading { get; set; }
    /// <summary>How many it takes (1 to <see cref="Spyro2TaskProgram.MaxNeed"/>).</summary>
    public int Need { get; set; } = 1;
    /// <summary>The lost animals' class, and where each is (<see cref="Spyro2TaskKind.Strays"/>).</summary>
    public int? Stray { get; set; }
    public List<Vector3f>? Places { get; set; }
    /// <summary>The friend (<see cref="Spyro2TaskKind.Friend"/>): whose look and name, another name, and where they stand.</summary>
    public int? Friend { get; set; }
    public string? FriendName { get; set; }
    public Vector3f? FriendAt { get; set; }
    public int FriendHeading { get; set; }
    /// <summary>Which of the wordings (<see cref="Spyro2TaskWords"/>).</summary>
    public int Words { get; set; }
}

/// <summary>The words of the new objectives (our own; a talk's box holds four rows of about 38 letters).</summary>
public static class Spyro2TaskWords
{
    public const int MostLetters = 132, Wordings = 3;

    /// <summary>What whoever asks says: asking, reminding, thanking (that line hands over the orb), and afterwards.</summary>
    public static IReadOnlyList<string> Lines(Spyro2TaskKind kind, int need, int wording, string thing, string friend)
    {
        int w = (wording % Wordings + Wordings) % Wordings;
        string many = need == 1 ? "one" : need.ToString();
        return kind switch
        {
            Spyro2TaskKind.Creatures => w switch
            {
                0 => [$"Those creatures won't leave us alone! Beat {many} of them, and I'll give you something shiny.", $"Beat {many} of those creatures, then come back to me.", "It's so quiet now! You've earned this orb.", "Listen... Nothing! I could get used to this."],
                1 => [$"I haven't had a walk in days. Could you chase off {many} of those creatures for me, Spyro?", $"It's still not safe out there. {need} have to go!", "My walk is saved! Please take this orb.", "I walked all the way round. Twice!"],
                _ => [$"I bet you can't beat {many} of those creatures. If I'm wrong, you get my orb!", $"Our bet is on! {Capital(many)} of them, remember?", "All right, you win. A bet is a bet: here's the orb.", "Next time I'll bet on you."],
            },
            Spyro2TaskKind.Containers => w switch
            {
                0 => [$"I hid an orb and forgot where I put the note about it! Open {many} of the {thing} round here, please.", $"No note yet. Try to open {many} of the {thing}.", "There's my note! The orb was in my pocket all along. It's yours.", "From now on I write everything down. Now where did I put my pen?"],
                1 => [$"What a mess, and guests are coming! Smash {many} of those old {thing} for me, Spyro.", $"There's still too much clutter. {need} of them have to go!", "Neat and tidy! Take this orb for your trouble.", "I dusted, too. Do you like it?"],
                _ => [$"I love the sound of things breaking. Break {many} of the {thing} here, and I'll give you an orb!", $"More, more! Break {many} of the {thing}.", "Music to my ears! Here's your orb.", "Crash! Clatter! What a beautiful day."],
            },
            Spyro2TaskKind.Strays => w switch
            {
                0 => [$"My {thing} ran off, all {need} of them! Could you find them and send them home?", $"There were {need} {thing}. Just walk up to them, they know the way.", "They're all home! This orb is for you.", "They won't stop talking about the dragon who found them."],
                1 => [$"We were playing hide and seek, and now I can't find my {need} {thing}! Would you look for them?", $"I counted to ten, but {need} {thing} are still hiding.", "Found them all! You play this game better than me. Here's an orb.", "Now it's my turn to hide. Don't look!"],
                _ => [$"Somebody left the gate open. All {need} of my {thing} are gone! Please find them.", $"Look everywhere! There are {need} {thing} out there.", "Every one of them is back! You deserve this orb.", "The gate is shut. I checked it five times."],
            },
            _ => w switch
            {
                0 => [$"I'm supposed to meet {friend}, but I can't leave. Would you tell {friend} that I'm here?", $"Have you met {friend} yet? They must be somewhere around here.", $"So {friend} is on the way? Wonderful! Take this orb.", $"{friend} and I have so much to talk about."],
                1 => [$"I want to say sorry to {friend}, but I don't dare. Could you do it for me, Spyro?", $"Did you find {friend}? Please tell them I'm sorry.", "They're not angry any more? What a relief! This orb is yours.", $"Tonight I'm cooking dinner for {friend}."],
                _ => [$"{friend} knows a secret about this place. Ask, and tell me what it is! I'll give you an orb.", $"What did {friend} say? Oh, you haven't asked yet.", "So that's the secret? I would never have guessed! Here's your orb.", "Don't worry, I won't tell anyone. Well, maybe one person."],
            },
        };
    }

    /// <summary>What the friend says to Spyro, and when he comes again.</summary>
    public static IReadOnlyList<string> FriendLines(int wording, string giver) => ((wording % Wordings + Wordings) % Wordings) switch
    {
        0 => [$"{giver} is here? And I was waiting on the wrong side! Tell {giver} I'm coming.", "I'll be there as soon as I've tied my shoes."],
        1 => [$"{giver} says sorry? I forgot about that long ago! Tell {giver} we're still friends.", "Friends are worth more than any orb."],
        _ => [$"{giver} wants to know the secret? Come closer... The best view is from the very top!", "Remember, it's a secret!"],
    };

    /// <summary>The short message while Spyro plays: how far he is, with the place of the counted digit.</summary>
    public static (string Text, int Digit) Progress(Spyro2TaskKind kind, int need, string friend, string thing = "") => kind switch
    {
        Spyro2TaskKind.Creatures => ($"0 of {need} creatures", 0),
        Spyro2TaskKind.Containers => ($"0 of {need} {thing}", 0),
        Spyro2TaskKind.Strays => ($"0 of {need} found", 0),
        _ => ($"Find {friend}", -1),
    };

    /// <summary>What a level's containers are called: baskets, vases, or both.</summary>
    public static string Containers(bool baskets, bool vases) => baskets && vases ? "baskets and vases" : baskets ? "baskets" : "vases";

    public static string Finished(string giver) => $"Go back to {giver}";

    /// <summary>How somebody is called in a sentence: "Bounsa the Gemcutter" is Bounsa.</summary>
    public static string Short(string name) => name.IndexOf(" the ", StringComparison.Ordinal) is > 0 and var at ? name[..at] : name;

    private static string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];
}

/// <summary>The new objectives written into a level.</summary>
public static class Spyro2Tasks
{
    /// <summary>How each class of the levels' own people listens (0 unless given) and talks (animations of their models, read from
    /// where their own code begins a talk). Only these can ask for something.</summary>
    internal static readonly IReadOnlyDictionary<int, (int Idle, int Talk)> People = new Dictionary<int, (int, int)>
    {
        [554] = (0, 3), [578] = (0, 3), [562] = (0, 1), [292] = (0, 2), [271] = (0, 1), [403] = (0, 1), [49] = (0, 3), [164] = (0, 1), [334] = (0, 1),
        [187] = (0, 1), [182] = (0, 1), [98] = (0, 1), [198] = (0, 1), [384] = (0, 2), [195] = (0, 2), [312] = (0, 3), [197] = (3, 5), [441] = (0, 1), [431] = (0, 1),
        [392] = (0, 2), [330] = (0, 3), [315] = (0, 1), [137] = (0, 5), [133] = (0, 2), [507] = (0, 1), [510] = (0, 1), [604] = (0, 3), [487] = (0, 1), [455] = (0, 1), [269] = (0, 2),
    };

    /// <summary>The animals that can be lost, with the word for several of them.</summary>
    internal static readonly IReadOnlyDictionary<int, string> Animals = new Dictionary<int, string>
    {
        [189] = "ladybirds", [273] = "goats", [281] = "penguins", [166] = "rats", [155] = "crabs", [168] = "sheep", [545] = "sheep", [300] = "sheep", [543] = "sheep",
        [183] = "starfish", [122] = "lizards", [191] = "birds", [259] = "caterpillars", [404] = "peacocks", [748] = "penguins", [454] = "frogs",
    };

    private static ushort U16(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b[at..]);
    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    /// <summary>Somebody's record, the start of their settings and their name, as the disc has them.</summary>
    internal sealed record Look(int Class, byte[] Record, byte[] Own, byte[] Name)
    {
        public string Called => Encoding.Latin1.GetString(Name);
    }

    /// <summary>The look of a level's own object (null: nobody who can ask for something).</summary>
    internal static Look? LookOf(byte[] releaseLogic, string level, int index)
    {
        var file = Spyro2LogicFile.Parse(releaseLogic, level);
        if (index < 0 || index >= file.ObjectCount) return null;
        byte[] record = releaseLogic.AsSpan(file.Block(Spyro2LogicFile.ObjectBlock).At + 8 + index * Spyro2Object.RecordBytes, Spyro2Object.RecordBytes).ToArray();
        var (ownAt, ownLength) = file.Block(Spyro2LogicFile.OwnDataBlock);
        int own = I32(record, 0), cls = U16(record, 0x36);
        if (!People.ContainsKey(cls) || own <= ownAt || own + 0x10 > ownAt + ownLength) return null;
        int name = I32(releaseLogic, own + Spyro2TaskProgram.NameAt);
        if (name <= ownAt || name >= ownAt + ownLength) return null;
        int end = Array.IndexOf(releaseLogic, (byte)0, name);
        return end - name is < 2 or > 24 ? null : new(cls, record, releaseLogic.AsSpan(own, 0x10).ToArray(), releaseLogic.AsSpan(name, end - name).ToArray());
    }

    /// <summary>The models a level's file brings, by class.</summary>
    internal static IReadOnlySet<int> Models(Spyro2Level level, byte[] entry, byte[] overlay) =>
        Spyro2SourceLevel.From(level, entry, overlay).Registrations.Where(r => r.Slot > 0).Select(r => r.Class).ToHashSet();

    /// <summary>The level written with its new objectives: their people and animals added, their program at the end of the level's
    /// code. Refused (<see cref="InvalidDataException"/>) when somebody's model is not in the level or no memory is left.</summary>
    internal static Spyro2LevelWriteResult Write(Spyro2Disc disc, Spyro2Level level, Spyro2LevelWriteResult result, IReadOnlyList<Spyro2LevelTask> tasks)
    {
        if (tasks.Count == 0) return result;
        string name = level.Name;
        byte[] entry = result.Entry, releaseOverlay = Spyro2Levels.ReadOverlay(disc, level), overlay = result.Overlay ?? releaseOverlay, releaseEntry = Spyro2Levels.ReadEntry(disc, level);
        var subs = Spyro2LevelData.Subfile(entry, name);
        if (subs[3].Offset + subs[3].Size != entry.Length) throw new InvalidDataException($"{name}'s object file is not the last part of its level file.");
        byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var releaseSubs = Spyro2LevelData.Subfile(releaseEntry, name);
        byte[] releaseLogic = releaseEntry.AsSpan(releaseSubs[3].Offset, releaseSubs[3].Size).ToArray();
        var data = Spyro2LevelData.Parse(level, entry);
        var models = Models(level, entry, releaseOverlay);
        var code = Spyro2Overlay.Parse(level, releaseOverlay);
        HashSet<int> withCode = [.. code.Update.Cases.Keys, .. code.Spawn.Cases.Keys, .. result.Imported?.CodeClasses ?? [], .. result.Imported?.SpawnClasses ?? []];
        var free = Spyro2FlyIn.FreeClasses([.. data.Objects.Select(o => o.Class), .. models], withCode);
        Dictionary<int, int> aliases = [];
        int Alias(int source)
        {
            if (aliases.TryGetValue(source, out int had)) return had;
            if (!models.Contains(source)) throw new InvalidDataException($"{name}'s new objective needs {Spyro2Classes.Find(source).Name}, whose model the level no longer has. Make this level again.");
            if (free.Count == 0) throw new InvalidDataException($"{name} has no free kind of object left for its new objectives: bring fewer kinds of objects into it.");
            return aliases[source] = free.Dequeue();
        }
        List<(byte[] Record, byte[]? Data, int Start, List<(int Word, int Target)> Inner)> rows = [];
        List<Spyro2TaskProgram.Person> people = [];
        int first = data.Objects.Count;
        int Add(byte[] template, Vector3f at, int heading, byte[] own, List<(int, int)> inner)
        {
            rows.Add((Placed(template, at, heading), own, 0, inner));
            return first + rows.Count - 1;
        }
        Look Find(int index) => LookOf(releaseLogic, name, index) ?? throw new InvalidDataException($"{name}'s object {index} cannot give a new objective.");
        foreach (var task in tasks.OrderBy(t => t.Orb))
        {
            var look = Find(task.Giver);
            byte[] called = task.Name is { } other ? Encoding.Latin1.GetBytes(other) : look.Name;
            string giver = Spyro2TaskWords.Short(Encoding.Latin1.GetString(called)), friend = "";
            Look? friendLook = null; byte[] friendCalled = [];
            if (task is { Kind: Spyro2TaskKind.Friend, Friend: int f, FriendAt: not null })
            {
                friendLook = Find(f);
                friendCalled = task.FriendName is { } n ? Encoding.Latin1.GetBytes(n) : friendLook.Name;
                friend = Spyro2TaskWords.Short(Encoding.Latin1.GetString(friendCalled));
            }
            else if (task.Kind == Spyro2TaskKind.Friend) throw new InvalidDataException($"{name}'s new objective has nobody to look up.");
            var (idle, talk) = People[look.Class];
            string thing = task.Stray is int s && Animals.TryGetValue(s, out var word) ? word : "";
            // What is there to count now: with objects taken out since the objective was made, they ask for as many as are left.
            List<int> list = task.Kind switch
            {
                Spyro2TaskKind.Creatures => [.. Creatures(data, result.ForeignRoles).Select(o => o.Index)],
                Spyro2TaskKind.Containers => [.. Containers(data, result.ForeignRoles).Select(o => o.Index)],
                _ => [],
            };
            if (task.Kind == Spyro2TaskKind.Containers)
            {
                var kinds = list.Select(i => data.Objects[i].Class).ToHashSet();
                bool Basket(int c) => result.ForeignRoles.TryGetValue(c, out var role) ? role == Spyro2Spyro1Role.Basket : c == Spyro2Spyro1Import.BasketClass;
                thing = Spyro2TaskWords.Containers(kinds.Any(Basket), kinds.Any(c => !Basket(c)));
            }
            int need = task.Kind switch { Spyro2TaskKind.Friend => 1, Spyro2TaskKind.Strays => Math.Min(task.Need, task.Places?.Count ?? 0), _ => Math.Min(task.Need, list.Count) };
            if (need < 1) throw new InvalidDataException($"{name}'s new objective has nothing left to count: {giver} {Words(task, [])}. Add some, or take {giver} out (the orb then lies there to be picked up).");
            var (own, inner) = Spyro2TaskProgram.Settings(look.Own, task.Orb, called, Spyro2TaskWords.Lines(task.Kind, need, task.Words, thing, friend));
            int person = Add(look.Record, task.Position, task.Heading, own, inner), entryOf = people.Count;
            int strayAlias = 0, straySource = 0;
            if (task.Kind == Spyro2TaskKind.Strays)
            {
                straySource = task.Stray ?? 0; strayAlias = Alias(straySource);
                var animal = data.Objects.FirstOrDefault(o => o.Class == straySource)?.Record ?? Spyro2LevelData.Parse(level, releaseEntry).Objects.FirstOrDefault(o => o.Class == straySource)?.Record
                    ?? throw new InvalidDataException($"{name} has no animal for its new objective.");
                int turn = 0;
                foreach (var at in task.Places ?? []) list.Add(Add(animal, at, 37 * turn++ & 0xFF, new byte[16], []));
            }
            var (progress, digit) = Spyro2TaskWords.Progress(task.Kind, need, friend, thing);
            people.Add(new(person, Alias(look.Class), look.Class, idle, talk, task.Orb, task.Kind switch { Spyro2TaskKind.Strays => Spyro2TaskProgram.Count.Touched, Spyro2TaskKind.Friend => Spyro2TaskProgram.Count.Spoken, _ => Spyro2TaskProgram.Count.Gone },
                need, 0, list, strayAlias, straySource, progress, digit, Spyro2TaskWords.Finished(giver)));
            if (friendLook is null) continue;
            var (friendIdle, friendTalk) = People[friendLook.Class];
            var (friendOwn, friendInner) = Spyro2TaskProgram.Settings(friendLook.Own, null, friendCalled, Spyro2TaskWords.FriendLines(task.Words, giver));
            people.Add(new(Add(friendLook.Record, task.FriendAt!.Value, task.FriendHeading, friendOwn, friendInner), Alias(friendLook.Class), friendLook.Class, friendIdle, friendTalk, null,
                Spyro2TaskProgram.Count.Spoken, 1, entryOf, [], 0, 0, "", -1, ""));
        }
        byte[] grown = Spyro2ObjectImport.AppendObjects(logic, rows, name);
        byte[] written = [.. entry.AsSpan(0, subs[3].Offset), .. grown];
        BinaryPrimitives.WriteInt32LittleEndian(written.AsSpan(8 * 3 + 4), grown.Length);
        byte[] added = Spyro2FlyIn.AddRoutine(overlay, code.UpdateReturn, at => Spyro2TaskProgram.Build(people, at));
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), added.Length, level, written);
        if (room < Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException($"{name} has no memory left for its new objectives (about {(added.Length - overlay.Length + written.Length - entry.Length) / 1024 + 1:N0} KB). Make this level again, or bring fewer objects into it.");
        return result with { Entry = written, Overlay = added, TaskClasses = [.. aliases.Values] };
    }

    /// <summary>A record as the game's object setup leaves alone until the program shows it: of the inert class, at rest, not remembered.</summary>
    private static byte[] Placed(byte[] template, Vector3f at, int heading)
    {
        byte[] r = (byte[])template.Clone();
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), Spyro2FlyIn.InertClass);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), (int)MathF.Round(at.X * 16));
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x10), (int)MathF.Round(at.Y * 16));
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), (int)MathF.Round(at.Z * 16));
        r[0x3B] = 127; r[0x3C] = r[0x3D] = r[0x3E] = r[0x3F] = 0; r[0x46] = (byte)heading; r[0x50] = 0; r[0x52] = 0xFF;
        // Not there until the program has given it a model: drawn without one it would stop the game.
        r[0x48] = Spyro2TaskProgram.Gone;
        return r;
    }

    /// <summary>The creatures and the containers a level's tasks can count (as the level is written; <paramref name="foreign"/>: what the
    /// kinds from Spyro the Dragon are in it): of the creatures only those Spyro defeats by himself (<see cref="Spyro2Classes.Beatable"/>).</summary>
    internal static IEnumerable<Spyro2Object> Creatures(Spyro2LevelData data, IReadOnlyDictionary<int, Spyro2Spyro1Role>? foreign = null) => data.Objects.Where(o => !o.Removed && o.Position.Z > -4096 &&
        (foreign != null && foreign.TryGetValue(o.Class, out var role) ? role == Spyro2Spyro1Role.Enemy : Spyro2Classes.Beatable.Contains(o.Class)));
    internal static IEnumerable<Spyro2Object> Containers(Spyro2LevelData data, IReadOnlyDictionary<int, Spyro2Spyro1Role>? foreign = null) => data.Objects.Where(o => !o.Removed && o.Position.Z > -4096 &&
        (foreign != null && foreign.TryGetValue(o.Class, out var role) ? role is Spyro2Spyro1Role.Basket or Spyro2Spyro1Role.Vase : Spyro2FlyIn.ChestClasses.Contains(o.Class)));

    // ---- Choosing them for a level made anew ----

    /// <summary>People who are somebody in particular (Hunter, the Professor, Bo Peep, Juliet...): nobody else looks like them.</summary>
    private static readonly IReadOnlySet<int> OneOfAKind = new HashSet<int> { 334, 441, 330, 137, 403, 197, 604, 195, 312, 487 };

    /// <summary>Names of our own, for somebody who looks like one of the level's people and is not them.</summary>
    internal static readonly string[] Names = ["Momo", "Tobi", "Wilma", "Nuri", "Bodo", "Fizz", "Lolo", "Hazel", "Otto", "Kiki", "Rufus", "Mabel", "Pim", "Greta", "Sunny", "Olga"];

    /// <summary>How many creatures or containers a task asks for, of those in reach.</summary>
    internal static int Creature(int reach) => Math.Clamp((int)Math.Round(reach * 0.4), 3, Spyro2TaskProgram.MaxNeed);
    internal static int Container(int reach) => Math.Clamp((int)Math.Round(reach * 0.6), 3, Spyro2TaskProgram.MaxNeed);

    /// <summary>Whether a level's orbs can be won by new objectives (the homeworlds' lie free in the game itself).</summary>
    public static bool Offered(Spyro2Level level) => level is { Kind: Spyro2LevelKind.Level, IsExtraPlace: false };

    /// <summary>New objectives for the orbs laid out in a level made anew (<paramref name="placed"/>), chosen from
    /// <paramref name="seed"/>: somebody of the level near the way asks for something this ground has, each orb in another way.
    /// An orb nobody can ask for, and now and then one of three, stays where it lies. Returns the objectives with their orbs' map
    /// ids; <see cref="Give"/> puts one into the level.</summary>
    public static List<(Spyro2LevelTask Task, string Id)> Choose(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, Spyro2LevelData data, Spyro2LevelWriteResult written,
        Spyro2RewardGround ground, IReadOnlyList<Spyro2PlacedReward> placed, long seed)
    {
        var orbs = placed.Where(p => !p.Talisman && Spyro2Rewards.OrbLying(edits, p.Bit) != null).ToList();
        if (!Offered(level) || orbs.Count == 0) return [];
        var rng = new Random((int)(seed % int.MaxValue) ^ 0x7A5C);
        orbs = [.. orbs.OrderBy(_ => rng.Next())];
        int most = orbs.Count < 3 ? orbs.Count : orbs.Count - rng.Next(2);

        byte[] releaseEntry = Spyro2Levels.ReadEntry(disc, level), overlay = Spyro2Levels.ReadOverlay(disc, level);
        var logicAt = Spyro2LevelData.Subfile(releaseEntry, level.Name)[3];
        byte[] logic = releaseEntry.AsSpan(logicAt.Offset, logicAt.Size).ToArray();
        var models = Models(level, written.Entry, overlay);
        var givers = Spyro2Talk.Givers(level, logic);
        var looks = Spyro2LevelData.Parse(level, releaseEntry).Objects.Select(o => (o.Index, Look: LookOf(logic, level.Name, o.Index))).Where(x => x.Look != null && models.Contains(x.Look.Class))
            .Select(x => (x.Index, Look: x.Look!, Here: x.Index < data.Objects.Count && !data.Objects[x.Index].Removed && data.Objects[x.Index].Class == x.Look!.Class && data.Objects[x.Index].Position.Z > -4096)).ToList();
        var floor = ground.Floor; var survey = ground.Survey;
        var live = data.Objects.Where(o => !o.Removed && o.Position.Z > -4096).ToList();
        bool Reached(Spyro2Object o) => floor.Under(o.Position, 24, 128) is { } at && survey.Reached(at);
        var chooser = new TaskChooser
        {
            Ground = ground, Start = data.Start, Walls = [.. data.Collision.Select(t => (t.A, t.B, t.C))], Drawn = Spyro2TalkGround.Drawn(data),
            Live = [.. live.Select(o => o.Position)],
            Enemies = [.. data.Objects.Where(o => !o.Removed && (written.ForeignRoles.TryGetValue(o.Class, out var role) ? role == Spyro2Spyro1Role.Enemy : Spyro2Scatter.Role(o.Class) == Spyro2ScatterRole.Enemy)).Select(o => o.Position)],
            Talkers = [.. live.Where(o => People.ContainsKey(o.Class) || Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Npc).Select(o => o.Position)],
            Looks = [.. looks.Select(x => new TaskChooser.Look(x.Index, x.Look.Class, x.Look.Called, x.Here))],
            Gives = (index, orb) => givers.TryGetValue(index, out var ids) && ids.Contains(orb), OneOfAKind = OneOfAKind,
            Animals = [.. Animals.Keys.Where(models.Contains)],
            Creatures = Creatures(data, written.ForeignRoles).Count(Reached), Containers = Containers(data, written.ForeignRoles).Count(Reached),
            // On their feet: as high over the floor as the games stand that kind.
            Over = (cls, at) => at with { Z = at.Z + Grounding.ObjectRest.OverFloor(Grounding.RestGame.Spyro2, cls, level.Name) },
            Spots = (count, own, taken) => [.. ground.Spots(count, own, data.Objects, taken, landmarks: edits.NewGround?.RewardSites, routes: (level, edits)).Select(s => s.At)],
        };
        return chooser.Choose([.. orbs.Select(o => (o.Bit, o.Id))], most, [.. placed.Where(p => p.Talisman).Select(p => p.At), .. orbs.Select(p => p.At)], rng, seed);
    }

    /// <summary>Puts an objective into a level's edits: its orb no longer lies there. Returns the orb, for <see cref="TakeBack"/>.</summary>
    public static Spyro2ImportedObject? Give(Spyro2LevelEdits edits, Spyro2LevelTask task)
    {
        var orb = Spyro2Rewards.OrbLying(edits, task.Orb);
        if (orb != null) edits.Imported!.Objects.Remove(orb);
        (edits.Tasks ??= []).Add(task);
        return orb;
    }

    /// <summary>Takes an objective out again, and lets its orb lie where it lay.</summary>
    public static void TakeBack(Spyro2LevelEdits edits, Spyro2LevelTask task, Spyro2ImportedObject? orb)
    {
        edits.Tasks?.Remove(task);
        if (orb != null) (edits.Imported ??= new()).Objects.Add(orb);
    }

    /// <summary>Somebody or something an objective puts into a level, as the editor shows it (part 0: who asks, 1: the friend, 2 on: the lost animals).</summary>
    public sealed record Shown(Spyro2LevelTask Task, int Part, int Class, int Source, string Name, Vector3f Position, int Heading);

    /// <summary>Everybody the objectives of a level's edits put into it.</summary>
    public static List<Shown> Cast(Spyro2Disc disc, Spyro2Level level, IReadOnlyList<Spyro2LevelTask>? tasks)
    {
        List<Shown> cast = [];
        if (tasks is not { Count: > 0 }) return cast;
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var at = Spyro2LevelData.Subfile(entry, level.Name)[3];
        byte[] logic = entry.AsSpan(at.Offset, at.Size).ToArray();
        foreach (var task in tasks)
        {
            if (LookOf(logic, level.Name, task.Giver) is not { } giver) continue;
            cast.Add(new(task, 0, giver.Class, task.Giver, task.Name ?? giver.Called, task.Position, task.Heading));
            if (task.Friend is int f && task.FriendAt is { } there && LookOf(logic, level.Name, f) is { } friend)
                cast.Add(new(task, 1, friend.Class, f, task.FriendName ?? friend.Called, there, task.FriendHeading));
            if (task.Stray is int stray)
                foreach (var (place, i) in (task.Places ?? []).Select((p, i) => (p, i)))
                    cast.Add(new(task, 2 + i, stray, -1, "Lost " + Spyro2Classes.Find(stray).Name.Split(" (")[0].ToLowerInvariant(), place, 37 * i & 0xFF));
        }
        return cast;
    }

    /// <summary>Moves one of them (null: only turned).</summary>
    public static void Move(Spyro2LevelTask task, int part, Vector3f? to, int? heading)
    {
        if (part == 0) (task.Position, task.Heading) = (to ?? task.Position, heading ?? task.Heading);
        else if (part == 1) (task.FriendAt, task.FriendHeading) = (to ?? task.FriendAt, heading ?? task.FriendHeading);
        else if (to is { } at && task.Places is { } places && part - 2 < places.Count) places[part - 2] = at;
    }

    /// <summary>Takes somebody of an objective away: one lost animal of several (false), or the whole objective (true), whose orb then
    /// lies at <paramref name="at"/>.</summary>
    public static bool TakeAway(Spyro2Level level, Spyro2LevelEdits edits, Spyro2LevelTask task, int part, Vector3f at)
    {
        if (part >= 2 && task.Places is { Count: > 1 } places && part - 2 < places.Count)
        {
            places.RemoveAt(part - 2);
            task.Need = Math.Min(task.Need, places.Count);
            return false;
        }
        edits.Tasks?.Remove(task);
        Spyro2Rewards.AddOrb(level, edits, task.Orb, part == 0 ? at : task.Position);
        return true;
    }

    /// <summary>What an objective asks for, in a few words for the editor's windows: "asks to beat 5 creatures".</summary>
    public static string Words(Spyro2LevelTask task, IReadOnlyList<Shown> cast) => Words(task, cast, Animals);
    internal static string Words(Spyro2LevelTask task, IReadOnlyList<Shown> cast, IReadOnlyDictionary<int, string> animals) => "asks to " + task.Kind switch
    {
        Spyro2TaskKind.Creatures => $"beat {task.Need} creatures",
        Spyro2TaskKind.Containers => $"break {task.Need} containers",
        Spyro2TaskKind.Strays => $"find {task.Need} lost {(task.Stray is int s && animals.TryGetValue(s, out var word) ? word : "animals")}",
        _ => $"look up {cast.FirstOrDefault(c => c.Task == task && c.Part == 1)?.Name ?? "a friend"}",
    };

    /// <summary>What the memory of a level must keep free for its new objectives (before anything optional is fitted into it).</summary>
    internal static int Reserve(IReadOnlyList<Spyro2LevelTask>? tasks) => tasks is not { Count: > 0 } ? 0 :
        2 * 2048 + 2048 + tasks.Sum(t => (t.Kind == Spyro2TaskKind.Friend ? 2 : 1) * (Spyro2Object.RecordBytes + 480) + (t.Places?.Count ?? 0) * (Spyro2Object.RecordBytes + 24));
}
