using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>Spyro: Year of the Dragon objects in Spyro the Dragon levels, as <see cref="Spyro2IntoSpyro1"/> brings Spyro 2's:
/// a Year of the Dragon kind keeps its own model and pictures (read from its level's main area on the user's disc) and
/// takes the behaviour of the nearest Spyro the Dragon object (the donor row: its code, sounds, save and treasure rules).
/// Its placements import from a <i>source</i> that is the donor level with the donor class's model replaced by the
/// converted model, the Year of the Dragon pictures laid into its texture image (<see cref="Spyro2PictureSheet"/>).
/// <para>Year of the Dragon keeps its models as Spyro 2 does (its gems and gem basket are Spyro 2's own shapes, stored
/// alike; its animated models decode with the same decoder over its own vertex step table), and draws a static model at
/// twice its stored coordinates as Spyro 2 does (<see cref="DrawScale"/>), its animated models at their decoded size.
/// Class numbers are a level's own in Year of the Dragon (the same number is another object elsewhere), so each kind names
/// its level and class.</para></summary>
public static class YotdIntoSpyro1
{
    public const string KeyPrefix = "yotd:";
    public const string NoDisc = "This comes from Spyro: Year of the Dragon. Choose your Year of the Dragon disc (Create ▾ › New Level from Spyro: Year of the Dragon… › Choose Year of the Dragon disc…) to use it.";
    /// <summary>A static model is drawn at twice its stored coordinates (as Spyro 2 draws one: the two games' gems and gem
    /// basket are the same shapes, stored alike).</summary>
    public const double DrawScale = Spyro2IntoSpyro1.Spyro2DrawScale;

    private static readonly (byte, byte, byte) Red = (235, 40, 40), Green = (40, 220, 60), Blue = (50, 90, 255), Gold = (255, 205, 40), Pink = (235, 70, 225);

    private static Spyro2IntoSpyro1Kind Gem(int value, int part, int donorClass, int donorRow, (byte, byte, byte) colour, string colourName) =>
        new($"gem-{value}", $"Year of the Dragon gem ({colourName}, {value})", Spyro2IntoSpyro1Category.Gem, "Sunny Villa", 0x001, "jacques", donorRow,
            $"A Spyro the Dragon {colourName} gem worth {value} in Year of the Dragon's cut: Spyro collects it by touching it, it counts toward the level's treasure and the game remembers it.")
        { Part = part, LitColour = colour, Group = "gems", DonorClass = donorClass, FromYotd = true };

    /// <summary>Every Year of the Dragon kind that comes in: gems, gem holders, fodder, enemies, props.</summary>
    public static IReadOnlyList<Spyro2IntoSpyro1Kind> Kinds { get; } =
    [
        // Gems: Year of the Dragon's cut for each value (part by value, as Spyro 2's) on Jacques' loose gems.
        Gem(1, 0, 0x53, 59, Red, "red"),
        Gem(2, 1, 0x54, 56, Green, "green"),
        Gem(5, 2, 0x55, 66, Blue, "blue"),
        Gem(10, 3, 0x56, 107, Gold, "gold"),
        Gem(25, 4, 0x57, 40, Pink, "pink"),
        // Gem holders.
        // (Their pieces: Year of the Dragon's own, the classes its levels register beside them (Spyro 2's numbers): the
        // basket's 0x132, the bottle's 0x136, each a still model of two parts.)
        new("basket", "Year of the Dragon gem basket", Spyro2IntoSpyro1Category.Container, "Sunny Villa", 0x0C8, "stonehill", 11,
            "Behaves as Spyro the Dragon's basket: a flame or a charge breaks it into its own pieces and it gives the gem it holds (choose which), counted toward the level's treasure; it stays broken.")
        { DonorClass = 0xC2, FromYotd = true, Pieces = [(0x0FF, 0x132, 0), (0x100, 0x132, 1), (0x101, 0x132, 0)] },
        new("vase", "Year of the Dragon gem vase", Spyro2IntoSpyro1Category.Container, "Sunrise Spring Home", 0x0C9, "stonehill", 23,
            "Behaves as Spyro the Dragon's strong chest: only a charge breaks it; it gives the gem it holds (choose which), counted toward the level's treasure; it stays broken.")
        { DonorClass = 0xC3, Animations = [0], FromYotd = true },
        new("bottle", "Year of the Dragon gem bottle", Spyro2IntoSpyro1Category.Container, "Seashell Shore", 0x0D1, "darkhollow", 61,
            "Behaves as Spyro the Dragon's basket: a flame or a charge breaks it into its own pieces and it gives the gem it holds (choose which), counted toward the level's treasure; it stays broken.")
        { DonorClass = 0xC2, FromYotd = true, Pieces = [(0x0FF, 0x136, 0), (0x100, 0x136, 1), (0x101, 0x136, 0)] },
        // Fodder: Spyro the Dragon's own fodder, which runs from Spyro and, flamed or charged, turns into a butterfly. Each
        // kind's animations by the donor's: the rabbit's 0 is its hop (all the time), 1 its end when flamed; the chicken's 0
        // its run, 1 standing and pecking, 2 its end.
        // Midday Garden's bunny: 0 sitting and looking about, 1 a hop, 2 a startled leap, 3 standing up, 4 tumbling.
        new("bunny", "Year of the Dragon bunny", Spyro2IntoSpyro1Category.Fodder, "Midday Garden Home", 0x07A, "peacekeepers", 95,
            "Behaves as Spyro the Dragon's rabbit: it hops about, runs from Spyro, and a flame or a charge turns it into a butterfly that refills Sparx.")
        { DonorClass = 0x0C1, Animations = [1, 2], Collision = Spyro2IntoSpyro1Collision.Donor, FromYotd = true },
        // Sunny Villa's frog (the same moves as Spyro 2's): 0 sitting and breathing, 1 a hop, 2 croaking, 3 looking about, 4 a long leap.
        new("frog", "Year of the Dragon frog", Spyro2IntoSpyro1Category.Fodder, "Sunny Villa", 0x0F1, "peacekeepers", 95,
            "Behaves as Spyro the Dragon's rabbit: it hops about, runs from Spyro, and a flame or a charge turns it into a butterfly that refills Sparx.")
        { DonorClass = 0x0C1, Animations = [1, 4], Collision = Spyro2IntoSpyro1Collision.Donor, FromYotd = true },
        // Midnight Mountain's lizard: 0 creeping, 1 scuttling with its tail swinging, 2 flipping over.
        new("lizard", "Year of the Dragon lizard", Spyro2IntoSpyro1Category.Fodder, "Midnight Mountain Home", 0x108, "townsquare", 14,
            "Behaves as Spyro the Dragon's chicken: it scuttles about, runs from Spyro, and a flame or a charge turns it into a butterfly that refills Sparx.")
        { DonorClass = 0x19D, Animations = [1, 0, 2], Collision = Spyro2IntoSpyro1Collision.Donor, FromYotd = true },
        // Enemies on the Stone Hill ram's behaviour, each with its own moves for the ram's (standing; running at Spyro and back
        // to its place; beaten; the attack; what it does after it) in their own time, and its own speed, reach and moment of
        // the blow (BroughtMoves.cs).
        // Sunny Villa's rhynoc with his gong-shield: 0 standing and looking about, 1 shading his eyes, 2 running with the gong
        // over his head, 3 running with it in front, 4 a leap with it raised, 5 laughing, 6 bowled over and getting up, 7 and 10
        // behind his gong, 8 knocked off his feet, 9 tumbling on, 11 and 12 the gong raised, 13 coming down behind it.
        new Spyro2IntoSpyro1Kind("rhynoc", "Year of the Dragon rhynoc (Sunny Villa)", Spyro2IntoSpyro1Category.Enemy, "Sunny Villa", 0x0FD, "stonehill", 0,
            "Behaves much like Spyro the Dragon's ram in Stone Hill, with Sunny Villa's rhynoc's own moves: he stands looking about, runs at Spyro behind his gong when he comes near, leaps and brings the gong down on him (a Sparx level), laughs and goes back to his place, and stops before a drop; a flame or a charge sends him tumbling and he drops his gem (green, 2), counted toward the level's treasure.")
        { FromYotd = true }.Fights(new() { Run = 125, Back = 100, Lunge = 80, Brake = 14, Reach = 88 },
            stand: new(4, new BroughtClip(0)), run: new(6, new BroughtClip(3)) { Pace = 0.67 },
            beaten: new(6, new BroughtClip(8), new BroughtClip(9, 0, 4)) { Hold = 5 },
            attack: new(6, new BroughtClip(4), new BroughtClip(13)) { Blow = 7 }, after: new(4, new BroughtClip(5))),
        // Desert Ruins' scorpion: 0 standing with its tail raised, 1 scuttling (three quick poses), 2 rearing up, 3 snapping its
        // claws reared up, 4 the sting (its tail over its head, flat on the ground, and up again), 5 coming down.
        new Spyro2IntoSpyro1Kind("scorpion", "Year of the Dragon scorpion (Desert Ruins)", Spyro2IntoSpyro1Category.Enemy, "Desert Ruins", 0x1F0, "stonehill", 0,
            "Behaves much like Spyro the Dragon's ram in Stone Hill, with Desert Ruins' scorpion's own moves: it waits with its tail raised, scuttles at Spyro when he comes near, rears up and stings him (a Sparx level), snaps its claws and goes back to its place, and stops before a drop; a flame or a charge flattens it and it drops its gem (green, 2), counted toward the level's treasure.")
        { FromYotd = true }.Fights(new() { Run = 95, Back = 85, Lunge = 60, Brake = 10, Reach = 88, Turn = 6 },
            stand: new(5, new BroughtClip(0)), run: new(3, new BroughtClip(1)) { Pace = 0.8 },
            beaten: new(4, new BroughtClip(4, 3, 6)) { Pace = 0.6, Hold = 5 },
            attack: new(9, new BroughtClip(2), new BroughtClip(4)) { Blow = 11 }, after: new(6, new BroughtClip(3), new BroughtClip(5))),
        // Lost Fleet's crab: 0 scuttling (two quick poses), 1 standing and breathing, 2 both claws thrown up and clapped down in
        // front, 3 still, 4 snapping its small claw, 5 crushed flat behind its claws.
        new Spyro2IntoSpyro1Kind("crab", "Year of the Dragon crab (Lost Fleet)", Spyro2IntoSpyro1Category.Enemy, "Lost Fleet", 0x09B, "stonehill", 0,
            "Behaves much like Spyro the Dragon's ram in Stone Hill, with Lost Fleet's crab's own moves: it stands its ground, scuttles at Spyro when he comes near and claps its claws down on him (a Sparx level), then snaps a claw at him and goes back to its place, and stops before a drop; a flame or a charge flattens it behind its claws and it drops its gem (green, 2), counted toward the level's treasure.")
        { FromYotd = true }.Fights(new() { Run = 90, Back = 80, Lunge = 60, Brake = 10, Reach = 92, Turn = 6 },
            stand: new(4, new BroughtClip(1)), run: new(2, new BroughtClip(0)),
            beaten: new(3, new BroughtClip(5)) { Pace = 0.5, Hold = 5 },
            attack: new(6, new BroughtClip(2)) { Blow = 4 }, after: new(5, new BroughtClip(4)) { Pace = 1.5 }),
        // Charmed Ridge's cat witch: 0 looking about, 1 her arms thrown up and the spell cast, 2 swinging her tail, 3 gliding
        // along, 4 thrown up and shrinking into her hat.
        new Spyro2IntoSpyro1Kind("cat-witch", "Year of the Dragon cat witch (Charmed Ridge)", Spyro2IntoSpyro1Category.Enemy, "Charmed Ridge", 0x16E, "stonehill", 0,
            "Behaves much like Spyro the Dragon's ram in Stone Hill, with Charmed Ridge's cat witch's own moves: she stands swinging her tail, glides at Spyro when he comes near and casts her spell at him from close by (a Sparx level), then looks about and goes back to her place, and stops before a drop; a flame or a charge shrinks her into her hat and she drops her gem (green, 2), counted toward the level's treasure.")
        { FromYotd = true }.Fights(new() { Run = 90, Back = 80, Lunge = 40, Brake = 8, Reach = 100 },
            stand: new(4, new BroughtClip(2)), run: new(4, new BroughtClip(3)),
            beaten: new(8, new BroughtClip(4)) { Hold = 1 },
            attack: new(7, new BroughtClip(1)) { Blow = 5 }, after: new(6, new BroughtClip(0)) { Pace = 1.4 }),
        // Molten Crater's rhynoc with sword and shield (its class 0x0E7 is a sheep elsewhere: classes are a level's own): 0
        // looking about, 1 sword raised, 2 running, 3 a slash with a turn on his heel, 4 roaring, 5 struck, 6 thrown back, 7
        // landing on his seat.
        new Spyro2IntoSpyro1Kind("sword-rhynoc", "Year of the Dragon rhynoc with a sword (Molten Crater)", Spyro2IntoSpyro1Category.Enemy, "Molten Crater", 0x0E7, "stonehill", 0,
            "Behaves much like Spyro the Dragon's ram in Stone Hill, with Molten Crater's sword rhynoc's own moves: he stands looking about, runs at Spyro when he comes near and slashes at him with his sword (a Sparx level), then roars and goes back to his place, and stops before a drop; a flame or a charge knocks him on his seat and he drops his gem (green, 2), counted toward the level's treasure.")
        { FromYotd = true }.Fights(new() { Run = 110, Back = 95, Lunge = 70, Brake = 10, Reach = 92 },
            stand: new(4, new BroughtClip(0)), run: new(6, new BroughtClip(2)) { Pace = 0.9 },
            beaten: new(8, new BroughtClip(5), new BroughtClip(6, 0, 3), new BroughtClip(7, 0, 9)) { Hold = 1 },
            attack: new(8, new BroughtClip(3)) { Blow = 4 }, after: new(5, new BroughtClip(4))),
        // Props: drawn only, with no behaviour (the donor is a decoration the level's code never touches).
        new("torch", "Year of the Dragon torch", Spyro2IntoSpyro1Category.Prop, "Sheila's Alp", 0x048, "stonehill", 38,
            "Decoration: Year of the Dragon's torch with its flickering flame. Spyro passes through it.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None, FromYotd = true },
        new("pine", "Year of the Dragon pine tree", Spyro2IntoSpyro1Category.Prop, "Sheila's Alp", 0x082, "stonehill", 9,
            "Decoration: Sheila's Alp's pine tree. Spyro passes through it.")
        { DonorClass = 0x080, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None, FromYotd = true },
        new("cactus", "Year of the Dragon cactus", Spyro2IntoSpyro1Category.Prop, "Dino Mines", 0x2E3, "stonehill", 39,
            "Decoration: Dino Mines' cactus. Spyro passes through it.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None, FromYotd = true },
        new("flower-pot", "Year of the Dragon flower pot", Spyro2IntoSpyro1Category.Prop, "Spider Town", 0x284, "stonehill", 40,
            "Decoration: Spider Town's flower pot. Spyro passes through it.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None, FromYotd = true },
        // Year of the Dragon's friends and Moneybags as figures (2026-11-24): they stand and move as at their own levels' starts,
        // but do not talk, sell or play (that is Year of the Dragon's story code).
        new("moneybags", "Moneybags (Year of the Dragon, decoration)", Spyro2IntoSpyro1Category.Prop, "Sunrise Spring Home", 0x0C6, "stonehill", 41,
            "Decoration only: Moneybags stands as in Sunrise Spring, but does not talk or sell anything. Spyro passes through him.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None, FromYotd = true },
        new("sheila", "Sheila (Year of the Dragon, decoration)", Spyro2IntoSpyro1Category.Prop, "Sheila's Alp", 0x039, "stonehill", 42,
            "Decoration only: Sheila stands as at the start of her alp, but does not talk. Spyro passes through her.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None, FromYotd = true },
        new("sgt-byrd", "Sgt. Byrd (Year of the Dragon, decoration)", Spyro2IntoSpyro1Category.Prop, "Sgt. Byrd's Base", 0x059, "stonehill", 38,
            "Decoration only: Sgt. Byrd stands as at the start of his base, but does not talk or fly. Spyro passes through him.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None, FromYotd = true },
        new("bentley", "Bentley (Year of the Dragon, decoration)", Spyro2IntoSpyro1Category.Prop, "Bentley's Outpost", 0x00F, "stonehill", 39,
            "Decoration only: Bentley stands as at the start of his outpost, but does not talk. Spyro passes through him.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None, FromYotd = true },
        new("agent-9", "Agent 9 (Year of the Dragon, decoration)", Spyro2IntoSpyro1Category.Prop, "Agent 9's Lab", 0x063, "stonehill", 40,
            "Decoration only: Agent 9 stands as at the start of his lab, but does not talk. Spyro passes through him.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None, FromYotd = true },
    ];

    public static Spyro2IntoSpyro1Kind? Find(string? sourceKeyOrId)
    {
        if (sourceKeyOrId == null) return null;
        string id = sourceKeyOrId.StartsWith(KeyPrefix, StringComparison.OrdinalIgnoreCase) ? sourceKeyOrId[KeyPrefix.Length..] : sourceKeyOrId;
        return Kinds.FirstOrDefault(k => string.Equals(k.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The kind a placement names (its source key and row).</summary>
    public static Spyro2IntoSpyro1Kind? Find(string? sourceKey, int row) =>
        sourceKey == null ? null : Kinds.FirstOrDefault(k => string.Equals(k.SourceKey, sourceKey, StringComparison.OrdinalIgnoreCase) && k.DonorRow == row);

    /// <summary>The kinds that share a source key.</summary>
    public static IReadOnlyList<Spyro2IntoSpyro1Kind> InSource(string? sourceKey) =>
        sourceKey == null ? [] : [.. Kinds.Where(k => string.Equals(k.SourceKey, sourceKey, StringComparison.OrdinalIgnoreCase))];

    /// <summary>True for a placement's source key that names Year of the Dragon kinds.</summary>
    public static bool IsKey(string? key) => InSource(key).Count > 0;

    private sealed record Attached(YearOfTheDragonDisc Disc);
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, Attached> AttachedDiscs = new();

    /// <summary>Lets <paramref name="library"/> resolve the Year of the Dragon kinds' source keys from the user's disc (once
    /// per library; a later call changes the disc).</summary>
    public static void Attach(UniversalSourceLibrary library, YearOfTheDragonDisc disc)
    {
        bool first = !AttachedDiscs.TryGetValue(library, out _);
        AttachedDiscs.AddOrUpdate(library, new(disc));
        if (first) library.AddSources(key => IsKey(key) && AttachedDiscs.TryGetValue(library, out var a) ? Source(library, a.Disc, key) : null);
    }

    /// <summary>Attaches the workspace's Year of the Dragon disc (<see cref="YearOfTheDragonDiscLocator.Find"/>) when it is the
    /// release the editor reads; false when there is none (the catalogue's entries then carry <see cref="NoDisc"/>).</summary>
    public static bool AttachFrom(UniversalSourceLibrary library, Spyro.Editor.Core.Workspace.EditorWorkspace workspace)
    {
        string path = YearOfTheDragonDiscLocator.Find(workspace);
        if (string.IsNullOrEmpty(path) || !YearOfTheDragonDiscLocator.IsUsable(path)) return false;
        if (DiscOf(library) is { } attached && string.Equals(attached.ImagePath, path, StringComparison.Ordinal)) return true;
        Attach(library, new YearOfTheDragonDisc(path));
        return true;
    }

    /// <summary>The Year of the Dragon disc attached to a library, or null.</summary>
    public static YearOfTheDragonDisc? DiscOf(UniversalSourceLibrary library) => AttachedDiscs.TryGetValue(library, out var a) ? a.Disc : null;

    /// <summary>A placement of a kind (as <see cref="Spyro2IntoSpyro1.Placement"/>).</summary>
    public static UniversalMobyPlacement Placement(Spyro2IntoSpyro1Kind kind, int x, int y, int z, int? yaw = null, byte? reward = null) =>
        Spyro2IntoSpyro1.Placement(kind, x, y, z, yaw, reward);

    private static readonly Dictionary<(string Disc, string Key), (LevelDefinition, UniversalLevelData, UniversalOverlay)> Built = [];
    private static readonly Dictionary<(string Disc, int Level), YearOfTheDragonAreaData> Areas = [];
    private static readonly Dictionary<string, uint[]> Shifts = [];

    /// <summary>A Year of the Dragon level's main area (kept while the editor runs).</summary>
    public static YearOfTheDragonAreaData Area(YearOfTheDragonDisc disc, string levelName)
    {
        var level = YearOfTheDragonLevels.Find(levelName);
        lock (Areas)
        {
            if (Areas.TryGetValue((disc.ImagePath, level.Index), out var hit)) return hit;
            var area = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(disc, level));
            return Areas[(disc.ImagePath, level.Index)] = area;
        }
    }

    private static uint[] Shift(YearOfTheDragonDisc disc)
    {
        lock (Shifts) return Shifts.TryGetValue(disc.ImagePath, out var s) ? s : Shifts[disc.ImagePath] = YearOfTheDragonModelPictures.ShiftTable(disc);
    }

    /// <summary>The animations of an animated model of an area (Year of the Dragon's decoder over the executable's vertex
    /// step table <paramref name="shift"/>; world units, x forward, y right, z down).</summary>
    public static IReadOnlyList<YotdAnimation> Animations(YearOfTheDragonAreaData area, uint[] shift, int offset) =>
        YearOfTheDragonModels.FromBlock(area.ModelBlock, area.Vram, shift).Animated(offset);

    /// <summary>The source a group's placements import from: the donor level with each kind's donor class's model replaced
    /// by the kind's converted model, all their pictures laid into one texture image (as Spyro 2's kinds are).</summary>
    public static (LevelDefinition Level, UniversalLevelData Data, UniversalOverlay Overlay) Source(UniversalSourceLibrary library, YearOfTheDragonDisc disc, string sourceKey)
    {
        var kinds = InSource(sourceKey);
        if (kinds.Count == 0) throw new InvalidDataException($"'{sourceKey}' names no Year of the Dragon objects.");
        if (kinds.Select(k => k.DonorLevel).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 1) throw new InvalidDataException($"The objects of '{sourceKey}' do not share a donor level.");
        lock (Built) if (Built.TryGetValue((disc.ImagePath, sourceKey.ToLowerInvariant()), out var hit)) return hit;
        var (level, donorData, overlay) = library.Get(kinds[0].DonorLevel);
        var data = new UniversalLevelData(donorData.Bytes.ToArray());
        var sheet = new Spyro2PictureSheet(donorData.Vram().ToArray(), new byte[Spyro2PictureSheet.Side * Spyro2PictureSheet.Side * 2], Spyro2PictureSheet.DonorAreas(donorData));
        List<(int Class, byte[] Package)> models = [];
        List<(byte[] Package, BroughtSounds.Plan Plan, byte[]? Donor, Spyro2IntoSpyro1Category Category)> voices = [];
        foreach (var kind in kinds)
        {
            int cls = BinaryPrimitives.ReadUInt16LittleEndian(data.Row(kind.DonorRow).AsSpan(0x36));
            if (kind.DonorClass != 0 && cls != kind.DonorClass) throw new InvalidDataException($"{kind.Name}: {kind.DonorLevel}'s object {kind.DonorRow} is not the donor it should be.");
            if (models.Any(m => m.Class == cls)) throw new InvalidDataException($"Two objects of '{sourceKey}' take the behaviour of one class (0x{cls:X3}).");
            bool local = data.Registrations().Any(r => r.ClassId == cls);
            byte[] donorPackage = local ? data.Package(cls) : library.SharedModelPackage(cls);
            var moves = Moves(disc, kind);
            var voice = OwnSounds(disc, kind, donorPackage, moves);
            byte[] own = Model(disc, kind, donorPackage, sheet, voice, moves);
            if (kind.Temper is { } temper && moves is not null) overlay = BroughtRam.With(overlay, temper, moves[BroughtMoves.Attack]);
            models.Add((cls, own));
            // (See Spyro2IntoSpyro1.Source: the donor's row starts at a pose these moves need not have.)
            if (moves is not null) data.SetRowFirstPose(kind.DonorRow);
            if (voice is not null) voices.Add((own, voice, local ? donorPackage : null, kind.Category));
            // The pieces it throws when it breaks: Year of the Dragon's own (as Spyro 2's pot's are).
            foreach (var (pieceClass, yotdClass, part) in kind.Pieces)
            {
                if (models.Any(m => m.Class == pieceClass) || !data.Registrations().Any(r => r.ClassId == pieceClass)) continue;
                byte[] piece = data.Package(pieceClass);
                if (BinaryPrimitives.ReadInt32LittleEndian(piece) <= 0) continue;
                models.Add((pieceClass, PieceModel(disc, kind, yotdClass, part, piece, sheet)));
            }
        }
        BroughtSounds.AddTo(data, voices);
        var replaced = models.Select(m => m.Class).Where(c => data.Registrations().Any(r => r.ClassId == c)).ToArray();
        if (replaced.Length > 0) data.RemoveModels(replaced);
        // Back to back before the donor's first model, so each package ends where the next begins (as Spyro 2's kinds).
        int anchor = data.Registrations().OrderBy(r => r.Root).First().ClassId;
        int placeholder = Enumerable.Range(1, 0x1FF).Reverse().First(c => data.Registrations().All(r => r.ClassId != c) && models.All(m => m.Class != c));
        data.AppendModels([.. models, (placeholder, new byte[8])]);
        data.MoveModelsBefore(anchor, [.. models.Select(m => m.Class)]);
        data.RemoveModels([placeholder]);
        sheet.Vram.CopyTo(data.Vram());
        var made = (level, data, overlay);
        lock (Built) Built[(disc.ImagePath, sourceKey.ToLowerInvariant())] = made;
        return made;
    }

    /// <summary>A kind's converted model over a donor package (its pictures laid into <paramref name="sheet"/>): a donor
    /// drawn with the game's simple model (the shared gems) takes a simple shine model of the cut, any other an animated
    /// model with the donor's animations.</summary>
    public static byte[] Model(YearOfTheDragonDisc disc, Spyro2IntoSpyro1Kind kind, byte[] donorPackage, Spyro2PictureSheet sheet) => Model(disc, kind, donorPackage, sheet, null, Moves(disc, kind));

    private static byte[] Model(YearOfTheDragonDisc disc, Spyro2IntoSpyro1Kind kind, byte[] donorPackage, Spyro2PictureSheet sheet, BroughtSounds.Plan? sounds, IReadOnlyList<BroughtTimed>? moves)
    {
        var area = Area(disc, kind.Spyro2Level);
        var entry = area.FindModel(kind.Spyro2Class) ?? throw new InvalidDataException($"{kind.Spyro2Level} has no model for Year of the Dragon class 0x{kind.Spyro2Class:X3}.");
        if (BinaryPrimitives.ReadInt32LittleEndian(donorPackage) < 0)
        {
            if (entry.Animated) throw new InvalidDataException($"{kind.Name}: a gem's cut must be a static model.");
            // Drawn at Spyro the Dragon's own gem size (the donor's), so every gem of a level looks alike.
            var cut = Spyro2StaticModels.Read(area.ModelBytes(entry))[kind.Part];
            return Spyro2ToSpyro1Model.ShineGem(cut, Spyro2ToSpyro1Model.HostGemSize(cut, donorPackage));
        }
        var donor = Spyro2ToSpyro1Model.Donor.Of(donorPackage);
        // (With its own sounds the slots are filled once the source level holds them: BroughtSounds.AddTo.)
        if (sounds is not null) donor = donor with { SoundSlots = [.. donor.SoundSlots.Select(_ => (byte)0xFF)] };
        Spyro2Shape shape;
        double size = kind.Size;
        if (entry.Animated)
            shape = Spyro2Shape.Animated(kind.Name, Animations(area, Shift(disc), entry.Offset), kind.Animations.Count > 0 ? kind.Animations : [0]);
        else
        {
            shape = Spyro2Shape.Static(kind.Name, Spyro2StaticModels.Read(area.ModelBytes(entry))[kind.Part]);
            size *= DrawScale;
        }
        if (kind.Id == "sword-rhynoc") shape = ShadeSwordRhynoc(shape);
        int count = shape.Animations.Count;
        var pick = Enumerable.Range(0, donor.FrameCounts.Count).Select(a => Math.Min(a, count - 1)).ToArray();
        sheet.Source = area.Vram;
        return Spyro2ToSpyro1Model.Build(shape, donor, pick, sheet, moves, size, kind.LitColour,
            collision: kind.Collision != Spyro2IntoSpyro1Collision.None, donorCollision: kind.Collision == Spyro2IntoSpyro1Collision.Donor, maxFrames: kind.MaxFrames,
            hidesParts: kind.HidesParts, frameSounds: sounds?.Frames).Package;
    }

    /// <summary>A creature's own moves in the ram's place (<see cref="Spyro2IntoSpyro1Kind.Moves"/>); null for any other kind.</summary>
    internal static IReadOnlyList<BroughtTimed>? Moves(YearOfTheDragonDisc disc, Spyro2IntoSpyro1Kind kind)
    {
        if (kind.Moves.Count == 0) return null;
        var area = Area(disc, kind.Spyro2Level);
        var entry = area.FindModel(kind.Spyro2Class) ?? throw new InvalidDataException($"{kind.Spyro2Level} has no model for Year of the Dragon class 0x{kind.Spyro2Class:X3}.");
        return BroughtMoves.Time(kind, Animations(area, Shift(disc), entry.Offset), Spyro2Spyro1Convert.Host(area.ModelBytes(entry), Shift(disc)));
    }

    /// <summary>What the kind plays in Year of the Dragon, laid over its donor (null: the donor's sounds stay).</summary>
    private static BroughtSounds.Plan? OwnSounds(YearOfTheDragonDisc disc, Spyro2IntoSpyro1Kind kind, byte[] donorPackage, IReadOnlyList<BroughtTimed>? moves)
    {
        try
        {
            var level = YearOfTheDragonLevels.Find(kind.Spyro2Level);
            var area = Area(disc, kind.Spyro2Level);
            if (area.FindModel(kind.Spyro2Class) is not { } entry) return null;
            return BroughtSounds.InSpyro1(kind, BroughtSounds.Sequel(area.ModelBytes(entry), Shift(disc), YearOfTheDragonForeignWriter.LevelSounds(YearOfTheDragonLevels.ReadEntry(disc, level), level.Name)), donorPackage, moves);
        }
        catch (InvalidDataException) { return null; }
    }

    // On the Molten Crater sword rhynoc the blade and shield have 23
    // completely white polygons. In the first game those lose every edge
    // against each other. Bake a cool metal highlight into the existing
    // corners in the idle pose. The same colours then move with the weapon.
    internal static Spyro2Shape ShadeSwordRhynoc(Spyro2Shape shape)
    {
        var points = shape.Animations[0][0];
        bool Metal(Spyro2ShapeFace f) => f.Texture == null && !f.Lit && f.Vertices.Length >= 3 &&
            f.Colours.Length == f.Vertices.Length && f.Colours.All(c => c == (255, 255, 255)) &&
            f.Vertices.All(i => i >= 0 && i < points.Length);
        var corners = shape.Faces.Where(Metal).SelectMany(f => f.Vertices).ToArray();
        if (corners.Length == 0) return shape;
        int top = corners.Min(i => points[i].Z), bottom = corners.Max(i => points[i].Z);
        System.Numerics.Vector3 Vertex(int i) => new(points[i].X, points[i].Y, points[i].Z);
        var light = new System.Numerics.Vector3(0.35f, 0.30f, -0.89f);
        Spyro2ShapeFace Shade(Spyro2ShapeFace face)
        {
            if (!Metal(face)) return face;
            var v = face.Vertices;
            var normal = System.Numerics.Vector3.Cross(Vertex(v[1]) - Vertex(v[0]), Vertex(v[2]) - Vertex(v[0]));
            float exposure = Math.Abs(System.Numerics.Vector3.Dot(normal, light)) / Math.Max(1, normal.Length());
            (byte, byte, byte) Steel(int i)
            {
                float height = (bottom - points[i].Z) / (float)Math.Max(1, bottom - top);
                int tone = (int)MathF.Round(78 + 104 * height + 48 * exposure);
                return ((byte)(tone - 8), (byte)tone, (byte)(tone + 20));
            }
            return face with { Colours = [.. v.Select(Steel)] };
        }
        return shape with { Faces = [.. shape.Faces.Select(Shade)] };
    }

    /// <summary>A piece the donor throws when it breaks, drawn as a part of a Year of the Dragon still model (its own origin
    /// kept), as Spyro 2's pieces are (<see cref="Spyro2IntoSpyro1"/>).</summary>
    private static byte[] PieceModel(YearOfTheDragonDisc disc, Spyro2IntoSpyro1Kind kind, int cls, int part, byte[] donorPackage, Spyro2PictureSheet sheet)
    {
        var area = Area(disc, kind.Spyro2Level);
        var entry = area.FindModel(cls) ?? throw new InvalidDataException($"{kind.Spyro2Level} has no model for Year of the Dragon class 0x{cls:X3}.");
        if (entry.Animated) throw new InvalidDataException($"{kind.Name}: its pieces' model must be a still one.");
        var donor = Spyro2ToSpyro1Model.Donor.Of(donorPackage);
        var shape = Spyro2Shape.Static(kind.Name + " piece", Spyro2StaticModels.Read(area.ModelBytes(entry))[part]);
        sheet.Source = area.Vram;
        return Spyro2ToSpyro1Model.Build(shape, donor, [.. donor.FrameCounts.Select(_ => 0)], sheet, kind.Size * DrawScale,
            collision: donor.Collision != null, donorCollision: true, keepOrigin: true).Package;
    }

    // ---- Add Object ----

    public const string SubCategory = "Spyro: Year of the Dragon";

    /// <summary>One Add Object entry per kind (as <see cref="Spyro2IntoSpyro1Catalog.Entries"/> makes Spyro 2's). Without the
    /// disc every entry carries <see cref="NoDisc"/> as its restriction.</summary>
    public static IReadOnlyList<UniversalMobyCatalogEntry> Entries(bool discAvailable, UniversalSourceLibrary? library = null)
    {
        List<UniversalMobyCatalogEntry> entries = [];
        foreach (var kind in Kinds.Where(k => k.Offered))
        {
            string? restriction = discAvailable ? null : NoDisc;
            int cls = kind.DonorClass, model = 4096, behaviour = 4096, props = 16;
            if (library != null && DiscOf(library) != null && discAvailable)
            {
                try
                {
                    var (_, data, overlay) = library.Get(kind.SourceKey);
                    cls = BinaryPrimitives.ReadUInt16LittleEndian(data.Row(kind.DonorRow).AsSpan(0x36));
                    model = data.Package(cls).Length;
                    props = data.CaptureRow(kind.SourceKey, kind.DonorRow).Properties.Length;
                    behaviour = UniversalBehaviorBundleBuilder.BuildPrunedUpdate(overlay, [cls], "e").Bytes;
                }
                catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException) { restriction = e.Message; }
            }
            var variant = new UniversalMobyVariant(cls, kind.SourceKey, kind.DonorRow, props, model, behaviour, true, false, true) { RestrictionReason = restriction };
            entries.Add(new(cls, kind.Name, Spyro2IntoSpyro1Catalog.Category(kind.Category), SubCategory, [variant], variant, [kind.SourceKey], restriction, kind.Behaviour)
            { Id = KeyPrefix + kind.Id });
        }
        return entries;
    }

    // ---- Spyro 2's tab ----

    /// <summary>The kinds the Spyro 2 tab offers: every kind but the gems (Spyro 2's gems are Year of the Dragon's own cut
    /// already).</summary>
    public static IEnumerable<Spyro2IntoSpyro1Kind> Spyro2Kinds => Kinds.Where(k => k.Offered && k.Category != Spyro2IntoSpyro1Category.Gem);

    /// <summary>The Year of the Dragon kinds a Spyro 2 level can take, each with its refusal (as
    /// <see cref="Spyro2Spyro1Catalog.ForLevel"/> gives Spyro the Dragon's). A Year of the Dragon kind comes into Spyro 2 the
    /// way Spyro the Dragon's objects do (<see cref="Spyro2Spyro1Import"/>): as its Spyro the Dragon conversion (the donor's
    /// class, its source key as the "level" its model comes from: <paramref name="spyro1"/> must have the Year of the Dragon
    /// disc attached, <see cref="Attach"/>), doing the job of the nearest Spyro 2 kind (a gem basket a Spyro 2 basket, a
    /// vase a vase, an animal Spyro 2's fodder, the rhynoc and the scorpion an enemy, the props scenery).</summary>
    public static IReadOnlyList<(Spyro2IntoSpyro1Kind Yotd, Spyro2Spyro1Choice Choice)> Spyro2Choices(Spyro2Disc disc, Spyro2Level level, UniversalSourceLibrary spyro1)
    {
        List<(Spyro2IntoSpyro1Kind, Spyro2Spyro1Choice)> result = [];
        bool attached = DiscOf(spyro1) != null;
        foreach (var kind in Spyro2Kinds)
        {
            var s1 = Spyro2Spyro1Catalog.Find(kind.DonorClass);
            var spyro1Kind = new Spyro2Spyro1Kind(kind.DonorClass, kind.Name, s1?.Role ?? Spyro2Spyro1Role.Prop);
            string? refusal = !attached ? NoDisc : s1 is null ? $"{kind.Name} has no Spyro 2 job to do." : null;
            var host = refusal is null ? Spyro2Spyro1Import.HostFor(disc, level, spyro1Kind) : null;
            if (refusal is null && host is null && spyro1Kind.Role is not (Spyro2Spyro1Role.Prop or Spyro2Spyro1Role.Statue))
                refusal = $"{level.Name} has nothing a {kind.Name} could do there: no Spyro 2 level's code fits it.";
            if (refusal is null)
            {
                var edits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name, FromSpyro1 = new() };
                edits.FromSpyro1.Add(kind.DonorClass, kind.SourceKey, new(4096, 4096, 64), 0);
                try { refusal = Spyro2Spyro1Import.Refusal(disc, level, edits, spyro1); }
                catch (Exception e) when (e is IOException or ArgumentException) { refusal = e.Message; }
            }
            result.Add((kind, new Spyro2Spyro1Choice(spyro1Kind, kind.SourceKey, host?.Class ?? 0, host is { } h ? Spyro2Classes.Find(h.Class).Name : "", host?.Level.Name ?? "", refusal)));
        }
        return result;
    }

    /// <summary>The Year of the Dragon kind an object brought into Spyro 2 is (its "level" is a Year of the Dragon source
    /// key), or null.</summary>
    public static Spyro2IntoSpyro1Kind? OfSpyro2Object(Spyro2Spyro1Object o) => IsKey(o.SourceLevel) ? Find(o.SourceLevel, DonorRowOf(o)) : null;
    private static int DonorRowOf(Spyro2Spyro1Object o) => InSource(o.SourceLevel).FirstOrDefault(k => k.DonorClass == o.Class)?.DonorRow ?? -1;

    /// <summary>Why a kind cannot go into a level (null: it can, as far as the level's kind goes): the kinds take the
    /// behaviour of Spyro the Dragon's ground objects, which flight levels lack.</summary>
    public static string? Refusal(LevelDefinition destination, Spyro2IntoSpyro1Kind kind) =>
        destination.Key.EndsWith("flight", StringComparison.OrdinalIgnoreCase)
            ? $"{kind.Name} behaves as one of Spyro the Dragon's ground objects; {destination.DisplayName} is a flight level, where Spyro only flies. Place it in a ground level."
            : null;
}
