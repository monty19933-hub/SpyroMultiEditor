using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>Which collision block a converted model carries (<see cref="Spyro2IntoSpyro1Kind.Collision"/>).</summary>
public enum Spyro2IntoSpyro1Collision { Capsule, Donor, None }

/// <summary>What a Spyro 2 kind becomes in Spyro the Dragon.</summary>
public enum Spyro2IntoSpyro1Category { Gem, Container, Fodder, Enemy, Prop }

/// <summary>A Spyro 2: Ripto's Rage! object kind that can be placed in a Spyro the Dragon level: its own model and pictures
/// (from <see cref="Spyro2Level"/>, class <see cref="Spyro2Class"/>; a static model's <see cref="Part"/>, or an animated
/// model's animations: <see cref="Animations"/>, one per animation of the donor) with the behaviour of a Spyro the Dragon
/// object (the donor: <see cref="DonorLevel"/>'s object <see cref="DonorRow"/>), whose code, sounds, save rule and
/// treasure rule it keeps. <see cref="Behaviour"/>: what it does in the game, in words for Add Object.</summary>
public sealed record Spyro2IntoSpyro1Kind(string Id, string Name, Spyro2IntoSpyro1Category Category, string Spyro2Level, int Spyro2Class,
    string DonorLevel, int DonorRow, string Behaviour)
{
    /// <summary>The donor row's class (checked when the source is built).</summary>
    public int DonorClass { get; init; }
    /// <summary>A static model's part (the gem's part picks its cut by value).</summary>
    public int Part { get; init; }
    /// <summary>For an animated model: per donor animation, the Spyro 2 animation it plays (empty: a static model).</summary>
    public IReadOnlyList<int> Animations { get; init; } = [];
    /// <summary>The colour of faces Spyro 2 lights from their normal (modes 2 and 3) in an animated conversion; a gem takes
    /// its colour from its donor row instead (the game's shine table).</summary>
    public (byte R, byte G, byte B)? LitColour { get; init; }
    /// <summary>Scale on the Spyro 2 model as Spyro 2 draws it (1 = its size beside Spyro in Spyro 2: a static model at
    /// <see cref="Spyro2IntoSpyro1.Spyro2DrawScale"/> times its stored coordinates, an animated one at its own, both games'
    /// world units and Spyro being alike).</summary>
    public double Size { get; init; } = 1;
    /// <summary>The collision block: a capsule round the model (containers: Spyro stands on it and breaks it where it is
    /// drawn), the donor's own (creatures: the hit and contact shapes their code was tuned to), or none (decoration).</summary>
    public Spyro2IntoSpyro1Collision Collision { get; init; } = Spyro2IntoSpyro1Collision.Capsule;
    /// <summary>For a creature on the Stone Hill ram's behaviour: what it plays for each of the ram's animations, at its own
    /// speed (<see cref="BroughtMove"/>), and how it goes about it (<see cref="BroughtTemper"/>). Empty: the donor's timing.</summary>
    public IReadOnlyList<BroughtMove> Moves { get; private init; } = [];
    public BroughtTemper? Temper { get; private init; }
    /// <summary>The kind on the Stone Hill ram's behaviour with its own moves for the ram's (standing; running at Spyro and back
    /// to its place; beaten; the attack; what it does after it).</summary>
    internal Spyro2IntoSpyro1Kind Fights(BroughtTemper temper, BroughtMove stand, BroughtMove run, BroughtMove beaten, BroughtMove attack, BroughtMove after)
    {
        BroughtMove[] moves = [stand with { Loops = true }, run with { Loops = true }, beaten, attack, after];
        return this with { DonorClass = BroughtRam.Class, Collision = Spyro2IntoSpyro1Collision.Donor, Temper = temper, Moves = moves, Animations = [.. moves.Select(m => m.Clips[0].Animation)] };
    }
    /// <summary>Pieces the donor's code throws when the object breaks (classes it spawns, in the donor level), drawn as
    /// Spyro 2's own pieces of the kind (a Spyro 2 class's static part): the pot breaks into pot shards.</summary>
    public IReadOnlyList<(int DonorClass, int Spyro2Class, int Part)> Pieces { get; init; } = [];
    /// <summary>Donor animations whose Spyro 2 animation hides a part of the model on purpose (the bone warrior drops its
    /// bone as it falls: the Spyro 2 animation collapses the bone to a point), which the conversion otherwise refuses.</summary>
    public IReadOnlyList<int> HidesParts { get; init; } = [];
    /// <summary>The most frames kept of each Spyro 2 animation (a level's memory for objects is 7-40 KB).</summary>
    public int MaxFrames { get; init; } = 8;
    /// <summary>Kinds of one group share one source (one donor level, a donor class each): their behaviour code is
    /// brought in once for all of them (the five gems share the game's gem code).</summary>
    public string Group { get; init; } = "";
    /// <summary>False for a kind Add Object no longer offers: it is kept so objects placed with it before still come into
    /// the game (see <see cref="Spyro2IntoSpyro1.Kinds"/> for why each was withdrawn).</summary>
    public bool Offered { get; init; } = true;
    /// <summary>A Spyro: Year of the Dragon kind (<see cref="YotdIntoSpyro1"/>): <see cref="Spyro2Level"/> and
    /// <see cref="Spyro2Class"/> then name its Year of the Dragon level and class, and its source key starts "yotd:".</summary>
    public bool FromYotd { get; init; }
    /// <summary>The source key the placement names (<see cref="UniversalMobyPlacement.SourceLevelKey"/>); its row is
    /// <see cref="DonorRow"/>.</summary>
    public string SourceKey => (FromYotd ? YotdIntoSpyro1.KeyPrefix : Spyro2IntoSpyro1.KeyPrefix) + (Group.Length > 0 ? Group : Id);
}

/// <summary>Spyro 2: Ripto's Rage! objects in Spyro the Dragon levels. A Spyro 2 kind keeps its own model and pictures and
/// takes the nearest Spyro the Dragon kind's behaviour: its placements are the donor object's own (code, sounds, what it
/// gives, how the game saves and counts it), imported by the editor's ordinary object import from a <i>source</i> that is
/// the donor level with the donor class's model replaced by the converted Spyro 2 model and the Spyro 2 pictures laid
/// into its texture image (<see cref="Spyro2PictureSheet"/>). The composer gives the class a number of its own whenever
/// the level has the donor's kind already (the model differs), so both can stand in one level.
/// <para>Use: <see cref="Attach"/> the user's Spyro 2 disc to the source library once; place with
/// <see cref="Placement"/> (or a catalog variant: source key <see cref="Spyro2IntoSpyro1Kind.SourceKey"/>, row
/// <see cref="Spyro2IntoSpyro1Kind.DonorRow"/>); Create BIN and the browser's dry runs then resolve the key.</para></summary>
public static class Spyro2IntoSpyro1
{
    public const string KeyPrefix = "spyro2:";
    /// <summary>Catalogue source key of these kinds (the App's source label).</summary>
    public const string SourceKey = "spyro2";
    public const string NoDisc = "This comes from Spyro 2: Ripto's Rage!. Choose your Spyro 2 disc (the Spyro 2 tab's \"Choose disc…\") to use it.";

    /// <summary>Spyro 2 draws its objects at twice their stored coordinates: its object renderer works in half world units
    /// (measured in Glimmer's running game: for static and animated objects alike the translation handed to the geometry
    /// engine is half the object's world offset from the camera, with an unscaled rotation, so a stored unit is two world
    /// units). Spyro the Dragon's object renderer works in world units, so a Spyro 2 model comes in at twice its stored
    /// size to keep its size beside Spyro.</summary>
    public const double Spyro2DrawScale = 2;

    private static readonly (byte, byte, byte) Red = (235, 40, 40), Green = (40, 220, 60), Blue = (50, 90, 255), Gold = (255, 205, 40), Pink = (235, 70, 225);

    private static Spyro2IntoSpyro1Kind Gem(int value, int part, int donorClass, string donorLevel, int donorRow, (byte, byte, byte) colour, string colourName) =>
        new($"gem-{value}", $"Spyro 2 gem ({colourName}, {value})", Spyro2IntoSpyro1Category.Gem, "Glimmer", 1, donorLevel, donorRow,
            $"A Spyro the Dragon {colourName} gem worth {value}: Spyro collects it by touching it, it counts toward the level's treasure and the game remembers it.")
        { Part = part, LitColour = colour, Group = "gems", DonorClass = donorClass };

    /// <summary>Every kind that comes in, in the brief's order: gems, containers, fodder, enemies, props.</summary>
    public static IReadOnlyList<Spyro2IntoSpyro1Kind> Kinds { get; } =
    [
        // Gems: Spyro 2's cut for each value (its part by value: 1 -> 0, 2 -> 1, 5 -> 2, 10 -> 3, 25 -> 4, seen in Glimmer's
        // running game) on a loose Spyro the Dragon gem of the same value.
        // Jacques places a loose gem of every value (rows 59, 56, 66, 107, 40), so the five share one source and one copy
        // of the gem's code.
        Gem(1, 0, 0x53, "jacques", 59, Red, "red"),
        Gem(2, 1, 0x54, "jacques", 56, Green, "green"),
        Gem(5, 2, 0x55, "jacques", 66, Blue, "blue"),
        Gem(10, 3, 0x56, "jacques", 107, Gold, "gold"),
        Gem(25, 4, 0x57, "jacques", 40, Pink, "pink"),
        // Containers.
        new("pot", "Spyro 2 pot", Spyro2IntoSpyro1Category.Container, "Glimmer", 200, "stonehill", 11,
            "Behaves as Spyro the Dragon's basket: a flame or a charge breaks it into Spyro 2's pot shards and it gives the gem it holds (choose which), counted toward the level's treasure; it stays broken.")
        { DonorClass = 0xC2, Pieces = [(0x0FF, 306, 0), (0x100, 306, 1), (0x101, 306, 0)] },
        // (Their pieces: what the Spyro 2 kind's own code throws when it breaks, measured: the vase class 307, the gem jar 310,
        // each a still model of two parts.)
        new("vase", "Spyro 2 vase", Spyro2IntoSpyro1Category.Container, "Summer Forest", 201, "stonehill", 12,
            "Behaves as Spyro the Dragon's basket: a flame or a charge breaks it into Spyro 2's vase pieces and it gives the gem it holds (choose which), counted toward the level's treasure; it stays broken.")
        { DonorClass = 0xC2, Pieces = [(0x0FF, 307, 0), (0x100, 307, 1), (0x101, 307, 0)] },
        new("water-pot", "Spyro 2 gem jar (water levels)", Spyro2IntoSpyro1Category.Container, "Summer Forest", 209, "darkhollow", 61,
            "Behaves as Spyro the Dragon's basket: a flame or a charge breaks it into Spyro 2's jar pieces and it gives the gem it holds (choose which), counted toward the level's treasure; it stays broken.")
        { DonorClass = 0xC2, Pieces = [(0x0FF, 310, 0), (0x100, 310, 1), (0x101, 310, 0)] },
        new("chest", "Spyro 2 chest", Spyro2IntoSpyro1Category.Container, "Skelos Badlands", 207, "stonehill", 23,
            "Behaves as Spyro the Dragon's strong chest: only a charge breaks it open; it gives the gem it holds (choose which), counted toward the level's treasure; it stays open.")
        { DonorClass = 0xC3 },
        new("boulder", "Spyro 2 gem boulder (Winter Tundra)", Spyro2IntoSpyro1Category.Container, "Winter Tundra", 680, "stonehill", 24,
            "Behaves as Spyro the Dragon's strong chest: only a charge breaks it; it gives the gem it holds (choose which), counted toward the level's treasure.")
        { DonorClass = 0xC3 },
        // Fodder: Spyro the Dragon's own fodder, which runs from Spyro and, flamed or charged, turns into a butterfly.
        new("sheep", "Spyro 2 sheep", Spyro2IntoSpyro1Category.Fodder, "Summer Forest", 300, "stonehill", 1,
            "Behaves as Spyro the Dragon's sheep: it grazes, runs from Spyro, and a flame or a charge turns it into a butterfly that refills Sparx.")
        // Animations, per donor animation (the donor's code picks them by number; seen in Stone Hill's running game:
        // 0 grazing, 1 running away, 2 grazing, 3 its end when flamed): Spyro 2's sheep is the same model with grazing (0)
        // and running (1).
        { DonorClass = 0x00A, Animations = [0, 1, 0, 1], Collision = Spyro2IntoSpyro1Collision.Donor },
        new("frog", "Spyro 2 frog", Spyro2IntoSpyro1Category.Fodder, "Summer Forest", 454, "peacekeepers", 95,
            "Behaves as Spyro the Dragon's rabbit: it hops about, runs from Spyro, and a flame or a charge turns it into a butterfly that refills Sparx.")
        // The rabbit's 0 is its hop (it hops all the time, about and away), 1 its end when flamed. The frog's own: 0
        // sitting and breathing, 1 a hop, 2 croaking, 3 looking about, 4 a long leap: it hops (1) and leaps away (4).
        { DonorClass = 0x0C1, Animations = [1, 4], Collision = Spyro2IntoSpyro1Collision.Donor },
        new("ladybird", "Spyro 2 ladybird", Spyro2IntoSpyro1Category.Fodder, "Glimmer", 189, "townsquare", 14,
            "Behaves as Spyro the Dragon's chicken: it wanders, runs from Spyro, and a flame or a charge turns it into a butterfly that refills Sparx.")
        // The chicken's 0 is its run, 1 standing and pecking, 2 its end when flamed. The ladybird's own: 0 standing, 1
        // scuttling with its wing cases open, 2 lifting off, 3 flying: it scuttles (1), stands (0) and lifts off (2).
        { DonorClass = 0x19D, Animations = [1, 0, 2], Collision = Spyro2IntoSpyro1Collision.Donor },
        new("rat", "Spyro 2 rat", Spyro2IntoSpyro1Category.Fodder, "Hurricos", 166, "drycanyon", 1,
            "Behaves as Spyro the Dragon's rabbit: it scurries about, runs from Spyro, and a flame or a charge turns it into a butterfly that refills Sparx.")
        // The rat's own: 0 scurrying, 1 a startled flip, 2 sitting up looking about: it scurries (0) and flips (1).
        { DonorClass = 0x0C1, Animations = [0, 1], Collision = Spyro2IntoSpyro1Collision.Donor },
        // Enemies. The Stone Hill ram's animations as its code plays them (seen in the running game): 0 standing (state
        // 0), 1 running at Spyro and back to its place (states 1 and 100), 2 defeated by a flame (state 2), 3 the charge
        // that hits (state 3), 4 getting over it (state 4).
        // Skelos Badlands' bone warrior: 0 tossing its bone up and catching it, 1 standing with it raised, 2 swinging it
        // down, 3 a bounding leap, 4 struck and falling flat. (Its own moves in their own time: BroughtMoves.cs.)
        new Spyro2IntoSpyro1Kind("bone-warrior", "Spyro 2 bone warrior (Skelos Badlands)", Spyro2IntoSpyro1Category.Enemy, "Skelos Badlands", 89, "stonehill", 0,
            "Behaves much like Spyro the Dragon's ram in Stone Hill, with Skelos Badlands' bone warrior's own moves: it stands with its bone raised, bounds at Spyro when he comes near and swings its bone at him (a Sparx level), then tosses its bone and goes back to its place, and stops before a drop; a flame or a charge knocks it flat and it drops its gem (green, 2), counted toward the level's treasure.")
        { HidesParts = [2] }.Fights(new() { Run = 95, Back = 90, Lunge = 60, Brake = 10, Reach = 88 },
            stand: new(4, new BroughtClip(1)), run: new(8, new BroughtClip(3)) { Pace = 1.8, Leaps = true },
            beaten: new(6, new BroughtClip(4)) { Hold = 1 },
            attack: new(6, new BroughtClip(2)) { Blow = 5, Pace = 1.4 }, after: new(5, new BroughtClip(0)) { Pace = 1.2 }),
        // Withdrawn: the caveman as an enemy. Skelos Badlands' caveman (0 standing, 1 looking about, 2 shouting with his
        // arms out, 3 sitting down, 4 sat, 5 waving his arms, 6 a hop) has no attack, hurt or defeat moves; as the ram he
        // slid at Spyro standing still. Kept, with his nearest moves, only so cavemen placed before still come in; Add
        // Object offers him as a figure (caveman-figure) and the bone warrior as the Skelos Badlands enemy.
        new("caveman", "Spyro 2 caveman (Skelos Badlands, enemy: no longer offered)", Spyro2IntoSpyro1Category.Enemy, "Skelos Badlands", 57, "stonehill", 0,
            "No longer offered: Skelos Badlands' caveman has no attack, hurt or defeat moves, so as an enemy he looked wrong. Cavemen placed before still behave as Stone Hill's ram (standing, running at Spyro with his arms out, hopping at him, sitting down when flamed, dropping a green gem). Place the caveman figure or the bone warrior instead.")
        { DonorClass = 0x079, Animations = [0, 2, 3, 6, 1], Collision = Spyro2IntoSpyro1Collision.Donor, MaxFrames = 6, Offered = false },
        // Props: drawn only, with no behaviour (the donor is a decoration the level's code never touches).
        new("torch", "Spyro 2 torch", Spyro2IntoSpyro1Category.Prop, "Glimmer", 140, "stonehill", 38,
            "Decoration: Glimmer's torch with its flickering flame. Spyro passes through it.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None },
        new("lamp", "Spyro 2 lamp post", Spyro2IntoSpyro1Category.Prop, "Glimmer", 540, "stonehill", 9,
            "Decoration: Glimmer's lamp post. Spyro passes through it.")
        { DonorClass = 0x080, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None },
        // Spyro 2's characters as decoration only (they do not talk, trade or guide: that is Spyro 2's story code).
        new("caveman-figure", "Spyro 2 caveman (Skelos Badlands, figure)", Spyro2IntoSpyro1Category.Prop, "Skelos Badlands", 57, "stonehill", 42,
            "A figure: Skelos Badlands' caveman stands and shifts about as in Spyro 2. He is not an enemy: his model has no attack, hurt or defeat moves (only standing, looking about, shouting, hopping and sitting down). Spyro passes through him. For a Skelos Badlands enemy, place the bone warrior.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None },
        new("hunter", "Hunter (Spyro 2, decoration)", Spyro2IntoSpyro1Category.Prop, "Summer Forest", 444, "stonehill", 39,
            "Decoration only: Hunter stands and moves as in Summer Forest, but does not talk (his lines and his part in the story are Spyro 2's). Spyro passes through him.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None },
        new("elora", "Elora (Spyro 2, decoration)", Spyro2IntoSpyro1Category.Prop, "Summer Forest", 365, "stonehill", 40,
            "Decoration only: Elora stands and moves as in Summer Forest, but does not talk. Spyro passes through her.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None },
        new("moneybags", "Moneybags (Spyro 2, decoration)", Spyro2IntoSpyro1Category.Prop, "Summer Forest", 119, "stonehill", 41,
            "Decoration only: Moneybags stands as in Summer Forest, but does not talk or sell anything (his prices and gates are Spyro 2's). Spyro passes through him.")
        { DonorClass = 0x0AC, Animations = [0], Collision = Spyro2IntoSpyro1Collision.None },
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

    /// <summary>True for a placement's source key that names Spyro 2 kinds.</summary>
    public static bool IsKey(string? key) => InSource(key).Count > 0;

    private sealed record Attached(Spyro2Disc Disc);
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, Attached> AttachedDiscs = new();

    /// <summary>Lets <paramref name="library"/> resolve the Spyro 2 kinds' source keys from the user's Spyro 2 disc (once
    /// per library; a later call changes the disc).</summary>
    public static void Attach(UniversalSourceLibrary library, Spyro2Disc disc)
    {
        bool first = !AttachedDiscs.TryGetValue(library, out _);
        AttachedDiscs.AddOrUpdate(library, new(disc));
        if (first) library.AddSources(key => IsKey(key) && AttachedDiscs.TryGetValue(library, out var a) ? Source(library, a.Disc, key) : null);
    }

    /// <summary>Attaches the workspace's Spyro 2 disc (<see cref="Spyro2DiscLocator.Find"/>) when it is the USA disc;
    /// false when there is none (the catalogue's entries then carry <see cref="NoDisc"/>).</summary>
    public static bool AttachFrom(UniversalSourceLibrary library, Spyro.Editor.Core.Workspace.EditorWorkspace workspace)
    {
        string path = Spyro2DiscLocator.Find(workspace);
        if (!Spyro2DiscLocator.IsUsable(path)) return false;
        if (DiscOf(library) is { } attached && string.Equals(attached.ImagePath, path, StringComparison.Ordinal)) return true;
        Attach(library, new Spyro2Disc(path));
        return true;
    }

    /// <summary>The Spyro 2 disc attached to a library, or null.</summary>
    public static Spyro2Disc? DiscOf(UniversalSourceLibrary library) => AttachedDiscs.TryGetValue(library, out var a) ? a.Disc : null;

    /// <summary>A placement of a kind (editor units are world units / 16; <paramref name="reward"/>: a container's or a
    /// creature's reward byte, 0x53-0x57 a gem of 1, 2, 5, 10, 25, 0xFF a butterfly; null keeps the donor's).</summary>
    public static UniversalMobyPlacement Placement(Spyro2IntoSpyro1Kind kind, int x, int y, int z, int? yaw = null, byte? reward = null) =>
        new(kind.SourceKey, kind.DonorRow, x, y, z, yaw, reward is byte r ? new Dictionary<int, byte> { [0x53] = r } : null);

    private static readonly Dictionary<(string Disc, string Key), (LevelDefinition, UniversalLevelData, UniversalOverlay)> Built = [];

    /// <summary>The source a group's placements import from: the donor level with each kind's donor class's model
    /// replaced by the kind's converted model, all their pictures laid into one texture image.</summary>
    public static (LevelDefinition Level, UniversalLevelData Data, UniversalOverlay Overlay) Source(UniversalSourceLibrary library, Spyro2Disc disc, string sourceKey)
    {
        var kinds = InSource(sourceKey);
        if (kinds.Count == 0) throw new InvalidDataException($"'{sourceKey}' names no Spyro 2 objects.");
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
            // Its moves have their own counts of poses: the donor's row starts at one that they need not have.
            if (moves is not null) data.SetRowFirstPose(kind.DonorRow);
            if (voice is not null) voices.Add((own, voice, local ? donorPackage : null, kind.Category));
            foreach (var (pieceClass, s2class, part) in kind.Pieces)
            {
                if (models.Any(m => m.Class == pieceClass) || !data.Registrations().Any(r => r.ClassId == pieceClass)) continue;
                byte[] piece = data.Package(pieceClass);
                if (BinaryPrimitives.ReadInt32LittleEndian(piece) <= 0) continue;
                models.Add((pieceClass, PieceModel(disc, kind, s2class, part, piece, sheet)));
            }
        }
        BroughtSounds.AddTo(data, voices);
        var replaced = models.Select(m => m.Class).Where(c => data.Registrations().Any(r => r.ClassId == c)).ToArray();
        if (replaced.Length > 0) data.RemoveModels(replaced);
        // Back to back before the donor's first model, so each package ends where the next begins (the composer copies a
        // model up to the next one: appended last, it would carry the sector's padding along).
        int anchor = data.Registrations().OrderBy(r => r.Root).First().ClassId;
        // A placeholder after them takes the sector's padding along, and goes.
        int placeholder = Enumerable.Range(1, 0x1FF).Reverse().First(c => data.Registrations().All(r => r.ClassId != c) && models.All(m => m.Class != c));
        data.AppendModels([.. models, (placeholder, new byte[8])]);
        data.MoveModelsBefore(anchor, [.. models.Select(m => m.Class)]);
        data.RemoveModels([placeholder]);
        sheet.Vram.CopyTo(data.Vram());
        var made = (level, data, overlay);
        lock (Built) Built[(disc.ImagePath, sourceKey.ToLowerInvariant())] = made;
        return made;
    }

    /// <summary>A kind's converted model over a donor package (its pictures laid into <paramref name="sheet"/>): a
    /// donor drawn with the game's simple model (the shared gems) takes a simple shine model of the Spyro 2 cut
    /// (<see cref="Spyro2ToSpyro1Model.ShineGem"/>), any other an animated model with the donor's animations.</summary>
    public static byte[] Model(Spyro2Disc disc, Spyro2IntoSpyro1Kind kind, byte[] donorPackage, Spyro2PictureSheet sheet) => Model(disc, kind, donorPackage, sheet, null, Moves(disc, kind));

    private static byte[] Model(Spyro2Disc disc, Spyro2IntoSpyro1Kind kind, byte[] donorPackage, Spyro2PictureSheet sheet, BroughtSounds.Plan? sounds, IReadOnlyList<BroughtTimed>? moves)
    {
        var s2level = Spyro2Levels.Find(kind.Spyro2Level);
        var models = Spyro2Models.Read(disc, s2level);
        var entry = models.Find(kind.Spyro2Class) ?? throw new InvalidDataException($"{s2level.Name} has no model for Spyro 2 class {kind.Spyro2Class}.");
        if (BinaryPrimitives.ReadInt32LittleEndian(donorPackage) < 0)
        {
            if (entry.Animated) throw new InvalidDataException($"{kind.Name}: a gem's cut must be a static model.");
            // Drawn at Spyro the Dragon's own gem size (the donor's), so every gem of a level looks alike.
            var cut = Spyro2StaticModels.Read(ModelBytes(disc, s2level, entry))[kind.Part];
            return Spyro2ToSpyro1Model.ShineGem(cut, Spyro2ToSpyro1Model.HostGemSize(cut, donorPackage));
        }
        var donor = Spyro2ToSpyro1Model.Donor.Of(donorPackage);
        // (With its own sounds the slots are filled once the source level holds them: BroughtSounds.AddTo.)
        if (sounds is not null) donor = donor with { SoundSlots = [.. donor.SoundSlots.Select(_ => (byte)0xFF)] };
        Spyro2Shape shape;
        double size = kind.Size;
        if (entry.Animated)
            shape = Spyro2Shape.Animated(kind.Name, models.Animations(entry), kind.Animations.Count > 0 ? kind.Animations : [0]);
        else
        {
            shape = Spyro2Shape.Static(kind.Name, Spyro2StaticModels.Read(ModelBytes(disc, s2level, entry))[kind.Part]);
            size *= Spyro2DrawScale;   // Spyro 2 draws a static model at twice its stored coordinates
        }
        int count = shape.Animations.Count;
        var pick = Enumerable.Range(0, donor.FrameCounts.Count).Select(a => Math.Min(a, count - 1)).ToArray();
        sheet.Source = models.Vram;
        return Spyro2ToSpyro1Model.Build(shape, donor, pick, sheet, moves, size, kind.LitColour,
            collision: kind.Collision != Spyro2IntoSpyro1Collision.None, donorCollision: kind.Collision == Spyro2IntoSpyro1Collision.Donor, maxFrames: kind.MaxFrames,
            hidesParts: kind.HidesParts, frameSounds: sounds?.Frames).Package;
    }

    /// <summary>A creature's own moves in the ram's place (<see cref="Spyro2IntoSpyro1Kind.Moves"/>); null for any other kind.</summary>
    internal static IReadOnlyList<BroughtTimed>? Moves(Spyro2Disc disc, Spyro2IntoSpyro1Kind kind)
    {
        if (kind.Moves.Count == 0) return null;
        var level = Spyro2Levels.Find(kind.Spyro2Level);
        var models = Spyro2Models.Read(disc, level);
        var entry = models.Find(kind.Spyro2Class) ?? throw new InvalidDataException($"{level.Name} has no model for Spyro 2 class {kind.Spyro2Class}.");
        return BroughtMoves.Time(kind, models.Animations(entry), Spyro2Spyro1Convert.Host(ModelBytes(disc, level, entry), Spyro2Models.ShiftTable(disc.Executable())));
    }

    /// <summary>What the kind plays in Spyro 2, laid over its donor (null: the donor's sounds stay).</summary>
    private static BroughtSounds.Plan? OwnSounds(Spyro2Disc disc, Spyro2IntoSpyro1Kind kind, byte[] donorPackage, IReadOnlyList<BroughtTimed>? moves)
    {
        try
        {
            var level = Spyro2Levels.Find(kind.Spyro2Level);
            var source = Spyro2SourceLevel.From(level, Spyro2Levels.ReadEntry(disc, level), Spyro2Levels.ReadOverlay(disc, level));
            return source.Model(kind.Spyro2Class) is { } model
                ? BroughtSounds.InSpyro1(kind, BroughtSounds.Sequel(model.Bytes, Spyro2Models.ShiftTable(disc.Executable()), source.Sounds), donorPackage, moves) : null;
        }
        catch (InvalidDataException) { return null; }
    }

    /// <summary>A piece the donor throws when it breaks, drawn as a part of a Spyro 2 static model (its own origin kept).</summary>
    private static byte[] PieceModel(Spyro2Disc disc, Spyro2IntoSpyro1Kind kind, int s2class, int part, byte[] donorPackage, Spyro2PictureSheet sheet)
    {
        var s2level = Spyro2Levels.Find(kind.Spyro2Level);
        var models = Spyro2Models.Read(disc, s2level);
        var entry = models.Find(s2class) ?? throw new InvalidDataException($"{s2level.Name} has no model for Spyro 2 class {s2class}.");
        var donor = Spyro2ToSpyro1Model.Donor.Of(donorPackage);
        var shape = Spyro2Shape.Static(kind.Name + " piece", Spyro2StaticModels.Read(ModelBytes(disc, s2level, entry))[part]);
        sheet.Source = models.Vram;
        return Spyro2ToSpyro1Model.Build(shape, donor, [.. donor.FrameCounts.Select(_ => 0)], sheet, kind.Size * Spyro2DrawScale,
            collision: donor.Collision != null, donorCollision: true, keepOrigin: true).Package;
    }

    private static byte[] ModelBytes(Spyro2Disc disc, Spyro2Level level, Spyro2ModelEntry entry)
    {
        byte[] whole = Spyro2Levels.ReadEntry(disc, level);
        var (start, _) = Spyro2LevelData.Subfile(whole, level.Name)[2];
        return whole.AsSpan(start + entry.Offset, entry.Length).ToArray();
    }
}
