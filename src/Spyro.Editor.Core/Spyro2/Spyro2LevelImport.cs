using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Which part of a Spyro 2 level is rebuilt: all of it, or one of two halves (for a level with more faces than a
/// Spyro the Dragon level holds): the half where Spyro 2's level begins, or the rest, which Spyro enters where the first
/// half ends. The level is cut across its longest way at the face in the middle, between whole sectors.</summary>
public enum Spyro2LevelPart { Whole, StartHalf, OtherHalf }

/// <summary>How a Spyro 2 level is rebuilt (see <see cref="Spyro2LevelImport"/>).</summary>
public sealed record Spyro2LevelImportOptions
{
    /// <summary>Folder for the level's pictures (64x64 PNG, one per kept texture); the editor keeps a project's pictures
    /// under the project's custom-terrain-textures/&lt;<see cref="Spyro2LevelImport.Slug"/>&gt;/. Created if missing;
    /// pictures of the same name are replaced.</summary>
    public required string PictureFolder { get; init; }
    /// <summary>Spyro the Dragon levels whose terrain textures may carry the pictures (null: every retail level).</summary>
    public IReadOnlyList<string>? CarrierLevels { get; init; }
    /// <summary>Spyro 2's burning ground (lava) kills at once; false (as in Spyro 2, where lava burns and throws Spyro back):
    /// it only hurts (Spyro the Dragon's own lava and ooze kinds).</summary>
    public bool HotGroundIsDeadly { get; init; }
    /// <summary>Spyro 2's swimmable water becomes Spyro the Dragon's water (Spyro cannot swim in that game: it costs a life);
    /// false keeps it solid ground (Spyro walks on it).</summary>
    public bool WaterCostsALife { get; init; } = true;
    /// <summary>Spyro 2's own collision decides what is solid: faces it has no collision for (leaves, distant scenery) are
    /// drawn only, and its collision where it draws nothing (invisible walls and floors) comes along as undrawn collision.
    /// False: every face is solid and undrawn collision is left out (as the Year of the Dragon importer does).</summary>
    public bool CollisionAsInSpyro2 { get; init; } = true;
    public Spyro2LevelPart Part { get; init; } = Spyro2LevelPart.Whole;
    /// <summary>At most this many textures (the game's materials are numbered 0-127).</summary>
    public int MaxTextures { get; init; } = 127;
    /// <summary>Checks the pictures' carriers against the built level's free texture memory and merges textures until
    /// they fit (the check Create BIN makes). False skips it (tests without the export's bootstrap capture).</summary>
    public bool CheckTextureMemory { get; init; } = true;
    /// <summary>Texture memory (bytes) kept free after the terrain and the level's dragon rescue scenes, for objects.</summary>
    public int TextureMemoryReserve { get; init; } = YearOfTheDragonImportOptions.DefaultTextureMemoryReserve;
    /// <summary>Overrides the start position (editor units) and heading (0-255).</summary>
    public Vector3f? Spawn { get; init; }
    public int? Heading { get; init; }
}

/// <summary>Why a Spyro 2 level could not be rebuilt (a limit it cannot be brought under without losing parts of it). A
/// <see cref="YearOfTheDragonImportException"/>, so the flow that catches that importer's refusals catches it too.</summary>
public sealed class Spyro2LevelImportException(string message) : YearOfTheDragonImportException(message);

/// <summary>New Level from Spyro 2: rebuilds a Spyro 2: Ripto's Rage! level's ground as a Spyro the Dragon level, the way the
/// Year of the Dragon importer does (<see cref="YearOfTheDragonLevelImport"/>; Spyro 2 stores its terrain the same way,
/// <see cref="Spyro2LevelData"/>), with Spyro 2's own rules where they differ:
/// <list type="bullet">
/// <item>every near face becomes a face of the scene (corners, near and far colours, sides, its sector; distant meshes per
/// sector group), with the identity the Spyro 2 tab's view gives it (<see cref="Spyro2Scene"/>);</item>
/// <item>Spyro 2's collision decides what is solid (<see cref="Spyro2LevelImportOptions.CollisionAsInSpyro2"/>): a face its
/// collision does not cover is drawn only, and collision it has where it draws nothing (invisible walls that keep Spyro on
/// the level, invisible floors) becomes undrawn collision faces with their ground;</item>
/// <item>ground: swimmable water (the collision's water bit) costs a life (Spyro the Dragon cannot swim); Spyro 2's
/// sinking ground (type 0) is the same hazard record Spyro the Dragon stores (water; its deadly one kills at once); its
/// burning ground (type 1) is lava, or ooze where drawn green, which hurts as in Spyro 2 unless
/// <see cref="Spyro2LevelImportOptions.HotGroundIsDeadly"/>; ice, ladders, triggers, the speedways' ground and Spyro 2's
/// other kinds have no Spyro the Dragon equivalent and stay solid ground (reported); doorways too;</item>
/// <item>textures become 64x64 pictures carried by Spyro the Dragon texture slots, merged by likeness until they fit the
/// carriers and the built level's free texture memory (special ground never merged);</item>
/// <item>the sky clears to Spyro 2's sky background colour (the level it replaces may borrow a Spyro the Dragon sky);</item>
/// <item>Spyro starts where he starts in Spyro 2, facing the same way, when a doorway arrival is certified there (as the
/// floor is, or with an undrawn landing pad under it), else at the nearest point that takes one (<see cref="StartAt"/>);
/// a half that is not the first starts where the first half ends;</item>
/// <item>the level keeps its heights above the replaced level's lowest kill height (it is lifted when lower), and is
/// compiled as Create BIN compiles it: over the game's face, sector, collision or terrain-data limits it is refused with
/// the numbers. Summer Forest, Autumn Plains and two speedways are too big for one Spyro the Dragon level: they are
/// imported in halves (<see cref="Spyro2LevelImportOptions.Part"/>, <see cref="TooBigWhole"/>).</item>
/// </list>
/// The level records that it came from Spyro 2 (<see cref="SceneDocument.SourceGame"/>) and keeps Spyro 2's rules, but
/// Spyro the Dragon cannot swim: what Spyro 2's Spyro reaches only by swimming is reported (<see cref="Swimming"/>), its
/// gem places there are left out, and Fill In's walk keeps out of water and what lies beyond it.
/// Spyro 2's objects are not brought over: Fill In What the Level Needs adds the replaced level's dragons, egg thieves,
/// Return Home and gems, the gems where Spyro 2 had its gems (<see cref="SceneDocument.GemSpots"/>).</summary>
public static class Spyro2LevelImport
{
    public const string Game = "Spyro 2";

    /// <summary>The level's pictures folder name under custom-terrain-textures (spyro2-glimmer).</summary>
    public static string Slug(Spyro2Level level) => "spyro2-" + YearOfTheDragonLevelImport.Slug(level.Name);

    /// <summary>The level's name as a Spyro the Dragon level name (capitals, spaces and apostrophes, at most 19); the
    /// second half adds TWO.</summary>
    public static string SpyroName(Spyro2Level level, Spyro2LevelPart part = Spyro2LevelPart.Whole)
    {
        string name = new([.. level.Name.ToUpperInvariant().Where(c => c is >= 'A' and <= 'Z' or ' ' or '\'')]);
        name = string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (part == Spyro2LevelPart.OtherHalf) name = (name.Length <= 15 ? name : name[..15].TrimEnd()) + " TWO";
        return name.Length <= 19 ? name : name[..19].TrimEnd();
    }

    /// <summary>The levels too big for one Spyro the Dragon level (checked on the release): more faces than it holds (Summer
    /// Forest 8,158, Autumn Plains 7,360, Metro Speedway 7,822 of 7,167) or more terrain and collision data (Ocean
    /// Speedway). They are imported in halves.</summary>
    public static IReadOnlySet<string> TooBigWhole { get; } = new HashSet<string>(["Summer Forest", "Autumn Plains", "Metro Speedway", "Ocean Speedway"], StringComparer.OrdinalIgnoreCase);

    /// <summary>A plain note on what the level is in Spyro 2 when it is not an ordinary level (shown before importing),
    /// null for an ordinary level or homeworld. (Canyon Speedway and Metro Speedway's first half are refused: no floor near
    /// their starts takes a doorway arrival.)</summary>
    public static string? Note(Spyro2Level level) => level.Kind switch
    {
        Spyro2LevelKind.Speedway => $"{level.Name} is a flying course in Spyro 2: much of it is water and open air, and Spyro walks it here" +
            (TooBigWhole.Contains(level.Name) ? "; it comes in two halves." : "."),
        Spyro2LevelKind.Boss => $"{level.Name} is a boss arena in Spyro 2: a small level, without the boss.",
        Spyro2LevelKind.Homeworld => TooBigWhole.Contains(level.Name) ? $"{level.Name} is a homeworld, too big for one Spyro the Dragon level: it comes in two halves." : null,
        _ => null,
    };

    /// <summary>Imports <paramref name="level"/> from the user's Spyro 2 disc for the blank level <paramref name="binding"/>
    /// (pictures into <see cref="Spyro2LevelImportOptions.PictureFolder"/>; carriers and texture memory from the original
    /// Spyro the Dragon disc <paramref name="spyroDisc"/>).</summary>
    public static async Task<YearOfTheDragonImportResult> ImportAsync(string spyro2Disc, Spyro2Level level, string spyroDisc, LevelCatalog catalog,
        SceneTargetBinding? binding, Spyro2LevelImportOptions options, IProgress<string>? progress = null, CancellationToken token = default)
    {
        progress?.Report($"Reading {level.Name}…");
        var disc = new Spyro2Disc(spyro2Disc);
        Spyro2Levels.Read(disc);
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var data = Spyro2LevelData.Parse(level, entry);
        var moving = MovingTriangles(entry, level.Name);
        token.ThrowIfCancellationRequested();
        progress?.Report("Finding Spyro the Dragon textures that can carry pictures…");
        var lib = new UniversalSourceLibrary(spyroDisc, catalog);
        var carriers = YearOfTheDragonLevelImport.Carriers(lib, catalog, options.CarrierLevels ?? [.. catalog.Levels.Select(l => l.Key)], spyroDisc, token);
        NativeAuthoredPictureVram? vram = null;
        if (options.CheckTextureMemory && carriers.Count > 0)
        {
            progress?.Report("Measuring the built level's free texture memory…");
            vram = await NativeAuthoredPictureVram.CaptureAsync(spyroDisc, new(carriers[0].Wad, carriers[0].Id),
                binding == null ? null : lib.Get(binding.LevelKey).Data.Vram().ToArray(), token);
        }
        return await BuildAsync(data, binding, carriers, vram == null ? null : vram.Test, options, progress, token,
            NativeKillHeights.Minimum(lib.Disc.Exe, binding?.LevelId ?? 65), moving);
    }

    /// <summary>The collision triangles a level moves at run time (rising water, moving floors: Aquaria Towers, Breeze
    /// Harbor, Shady Oasis, Ripto's Arena), from its collision's ranges: a count word, 12 more bytes, then (count, first)
    /// pairs of 16-bit triangle numbers.</summary>
    public static IReadOnlyCollection<int> MovingTriangles(byte[] entry, string name)
    {
        var subs = Spyro2LevelData.Subfile(entry, name);
        var ranges = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), name).Collision.Ranges;
        return MovingTriangles(ranges);
    }

    /// <summary>The triangle numbers of a collision's ranges (see <see cref="MovingTriangles(byte[], string)"/>).</summary>
    public static IReadOnlyCollection<int> MovingTriangles(byte[]? ranges)
    {
        HashSet<int> moving = [];
        if (ranges == null || ranges.Length < 16) return moving;
        int count = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(ranges);
        for (int i = 0; i < count && 16 + 4 * i + 4 <= ranges.Length; i++)
        {
            int n = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(ranges.AsSpan(16 + 4 * i)), first = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(ranges.AsSpan(18 + 4 * i));
            for (int k = 0; k < n; k++) moving.Add(first + k);
        }
        return moving;
    }

    /// <summary>The import without the discs: <paramref name="vram"/> tests a material list against the built level's free
    /// texture memory (null: not checked); <paramref name="killHeight"/> is the lowest kill height the replaced level can
    /// have (<see cref="NativeKillHeights.Minimum"/>); <paramref name="moving"/>: the collision triangles the level moves at
    /// run time (<see cref="MovingTriangles"/>; they never become undrawn collision).</summary>
    public static async Task<YearOfTheDragonImportResult> BuildAsync(Spyro2LevelData data, SceneTargetBinding? binding, IReadOnlyList<YearOfTheDragonLevelImport.Carrier> carriers,
        Func<IReadOnlyList<AuthoredMaterial>, (bool Fits, int FreeBytes, string? Reason)>? vram, Spyro2LevelImportOptions options,
        IProgress<string>? progress = null, CancellationToken token = default, float killHeight = 0, IReadOnlyCollection<int>? moving = null)
    {
        var level = data.Level;
        var (pieces, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(data.Sectors);
        if (options.Part == Spyro2LevelPart.Whole && pieces.Count > SceneDocument.MaxSurfaces)
            throw new Spyro2LevelImportException($"{level.Name} has {pieces.Count:N0} faces; a Spyro the Dragon level holds at most {SceneDocument.MaxSurfaces:N0}. " +
                "Import it in two halves (the half where it begins, then the rest), each a level of its own.");
        var sectors = data.Sectors;
        // The water bit marks swimmable water on flat triangles. Triangles that have it and are not flat are something
        // else (Glimmer's 28 are slivers repeated where its bridge moves): they are left out.
        IReadOnlyList<YotdCollisionTriangle> collision = [.. data.Collision.Where(t => !t.Water || t.A.Z == t.B.Z && t.B.Z == t.C.Z)];
        var movingSet = new HashSet<object>((moving ?? []).Where(i => i >= 0 && i < data.Collision.Count).Select(i => (object)data.Collision[i]), ReferenceEqualityComparer.Instance);
        var gems = data.Objects.Where(o => o.Gems > 0).Select(o => o.Position).ToList();
        Vector3f? anchor = data.Start;
        int? heading = data.StartHeading & 0xFF;
        string words = "Spyro 2's own start", part = "";
        if (options.Part != Spyro2LevelPart.Whole)
        {
            var half = Half(data, collision, pieces, options.Part == Spyro2LevelPart.StartHalf);
            sectors = half.Sectors; collision = half.Collision; gems = [.. gems.Where(half.Keeps)];
            part = options.Part == Spyro2LevelPart.StartHalf ? "the half where it begins" : "the other half";
            if (options.Part == Spyro2LevelPart.OtherHalf) { anchor = half.Entry; heading = half.EntryHeading; words = "where the first half ends"; }
        }
        var source = new YearOfTheDragonLevelImport.TerrainFamilyLevel
        {
            Game = Game, LevelName = level.Name, SceneName = SpyroName(level, options.Part), IdPrefix = $"spyro2:{level.Index}",
            Sectors = sectors, Textures = data.Textures, Picture = data.Picture, SeeThroughPicture = data.SeeThroughPicture,
            Collision = collision, GroundKinds = data.GroundKinds,
            Map = Map, Unmapped = GroundLabel, SkyBackground = data.SkyBackground, GemSpots = gems,
            PicturePath = (folder, t) => Spyro2Scene.PicturePath(folder, level, t),
            Anchor = anchor, AnchorWords = words, AnchorHeading = heading, CollisionFromSource = options.CollisionAsInSpyro2, RepairFlatHalves = true, Part = part,
            StartAt = (doc, at) => StartAt(doc, at, words), Undrawable = t => !movingSet.Contains(t),
            Refuse = m => new Spyro2LevelImportException(m.StartsWith("No floor in this level", StringComparison.Ordinal)
                ? $"{level.Name}{(part.Length > 0 ? $" ({part})" : "")} has no floor near Spyro 2's start, nor anywhere else, open enough for Spyro to arrive on through a doorway " +
                  $"(solid floor 384 units across with no water or lava in it){(level.Kind == Spyro2LevelKind.Speedway ? $": Spyro flies through {level.Name} in Spyro 2" : "")}." : m),
        };
        var shared = new YearOfTheDragonImportOptions
        {
            PictureFolder = options.PictureFolder, CarrierLevels = options.CarrierLevels, HotGroundIsDeadly = options.HotGroundIsDeadly,
            WaterCostsALife = options.WaterCostsALife, MaxTextures = options.MaxTextures, CheckTextureMemory = options.CheckTextureMemory,
            TextureMemoryReserve = options.TextureMemoryReserve, Spawn = options.Spawn, Heading = options.Heading,
        };
        var result = await YearOfTheDragonLevelImport.BuildAsync(source, binding, carriers, vram, shared, progress, token, killHeight);
        progress?.Report("Finding what only swimming reaches…");
        return Swimming(result with { Scene = result.Scene with { SourceGame = Game } }, collision);
    }

    /// <summary>Places smaller than this many 32-unit cells are not named in the swimming report (counted in its total).</summary>
    public const int SwimOnlyPlaceCells = 8;

    /// <summary>The level keeps Spyro 2's own rules (<see cref="SceneDocument.SourceGame"/>): there Spyro swims in deep water,
    /// here water costs a life. What Spyro 2's Spyro reaches only by swimming is found with Fill In's walk
    /// (<see cref="LevelFill.FloorGrid"/>: from the start, steps, jumps, drops and glides) once as Spyro the Dragon's Spyro
    /// walks (no water; floors under water, lava or mud out of reach) and once also swimming across Spyro 2's swimmable water
    /// (the collision's water bit; its sinking mud is no water to swim in) and along the floors under it: dry ground only the
    /// second reaches is reported (places, biggest first). Spyro 2's gem places there or under water are left out of the
    /// level's gem places, so Fill In puts no gems there; its walk avoids those places by itself (it never goes under water
    /// in a level from another game), so dragons, egg thieves and Return Home stay out of them too.</summary>
    internal static YearOfTheDragonImportResult Swimming(YearOfTheDragonImportResult result, IReadOnlyList<YotdCollisionTriangle> collision)
    {
        var scene = result.Scene;
        float lift = result.Report.Lift;
        // Spyro 2's swimmable water: water faces with three corners on a water-bit triangle's corners (heights within a unit).
        HashSet<(int, int, int)> swimCorners = [];
        foreach (var t in collision.Where(t => t.Water))
            foreach (var v in new[] { t.A, t.B, t.C })
                for (int dz = -1; dz <= 1; dz++) swimCorners.Add(((int)v.X, (int)v.Y, (int)(v.Z + lift) + dz));
        bool Swim(Vector3f[] v, AuthoredSurfaceKind? k) => k is { Type: 0, Param2: 0 } && v.Count(p => swimCorners.Contains(((int)p.X, (int)p.Y, (int)MathF.Round(p.Z)))) >= 3;
        // For the swimming walk, water that is not Spyro 2's swimmable water (its sinking mud) is ooze: no water to swim in.
        var analysis = scene with
        {
            Surfaces = [.. scene.Surfaces.Select(s => s.Kind is { Type: 0, Param2: 0 } && !Swim(s.Vertices, s.Kind) ? s with { Kind = AuthoredSurfaceKind.DeadlyOoze } : s)],
            CollisionFaces = scene.CollisionFaces is { } faces ? [.. faces.Select(f => f.Kind is { Type: 0, Param2: 0 } && !Swim(f.Vertices, f.Kind) ? f with { Kind = AuthoredSurfaceKind.DeadlyOoze } : f)] : null,
        };
        var grid = new LevelFill.FloorGrid(analysis);
        var dry = grid.Walk(scene.Spawn);
        var wet = grid.Walk(scene.Spawn, swim: true);
        var dryCells = dry.Keys.ToHashSet();
        // Dry ground (plain, not under anything) reached only when swimming, grouped into places (8 neighbours).
        var only = wet.Keys.Where(p => !dryCells.Contains(p) && !grid.IsWater(p) && !grid.Covered(p)).ToList();
        var byCell = only.GroupBy(p => (p.X, p.Y)).ToDictionary(g => g.Key, g => g.First());
        HashSet<(int, int)> done = [];
        List<List<LevelFill.FloorGrid.Place>> places = [];
        foreach (var start in byCell.Keys)
        {
            if (!done.Add(start)) continue;
            List<LevelFill.FloorGrid.Place> group = [byCell[start]];
            var queue = new Queue<(int, int)>([start]);
            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (byCell.TryGetValue((x + dx, y + dy), out var q) && done.Add((x + dx, y + dy))) { group.Add(q); queue.Enqueue((x + dx, y + dy)); }
            }
            places.Add(group);
        }
        float cellArea = LevelFill.Cell * LevelFill.Cell;
        var named = places.Where(g => g.Count >= SwimOnlyPlaceCells).OrderByDescending(g => g.Count)
            .Select(g => (Centre: new Vector3f(g.Average(p => grid.Point(p).X), g.Average(p => grid.Point(p).Y), g.Average(p => grid.Point(p).Z)), Area: g.Count * cellArea)).ToList();
        int underWater = wet.Keys.Count(p => grid.Covered(p) && !dryCells.Contains(p));
        // Spyro 2's gem places under water or reached only by swimming.
        var gems = scene.GemSpots ?? [];
        var kept = gems.Where(g => { var p = grid.Nearest(g); return dryCells.Contains(p) || !wet.ContainsKey(p) && !grid.Covered(p); }).ToList();
        int dropped = gems.Count - kept.Count;
        List<string> words = [];
        float total = only.Count * cellArea;
        if (only.Count == 0 && underWater == 0 && dropped == 0)
            words.Add("everything Spyro walks to in Spyro 2 he can reach here without swimming (water still costs a life).");
        else
        {
            List<string> parts = [];
            if (named.Count > 0) parts.Add($"{named.Count} {(named.Count == 1 ? "place" : "places")} of dry ground reached only by swimming (about {total:N0} square units)");
            else if (only.Count > 0) parts.Add($"a few small bits of dry ground reached only by swimming (about {total:N0} square units)");
            if (underWater > 0) parts.Add($"about {underWater * cellArea:N0} square units of floor under water");
            words.Add("in Spyro 2 Spyro swims in deep water; here water costs a life (Spyro the Dragon cannot swim)" +
                (parts.Count > 0 ? $", so these are out of reach: {string.Join(", and ", parts)}. Fill In puts nothing there." : "."));
            if (named.Count > 0)
                words.Add("reached only by swimming: " + string.Join("; ", named.Take(5).Select(p => $"about {p.Area:N0} square units around ({p.Centre.X:0}, {p.Centre.Y:0})")) +
                    (named.Count > 5 ? $"; and {named.Count - 5} smaller" : "") + ".");
            if (dropped > 0) words.Add($"{dropped} of Spyro 2's {gems.Count} gem places are under water or reached only by swimming: they are left out (Fill In puts its gems elsewhere).");
        }
        var report = result.Report with { SwimOnlyPlaces = named, SwimOnlyGemPlaces = dropped, Swimming = words };
        return result with { Scene = scene with { GemSpots = kept }, Report = report };
    }

    /// <summary>A Spyro 2 ground kind as Spyro the Dragon's (null: none). Sinking ground (type 0) is the hazard record all
    /// three games store as type 0 (first parameter 1 kills at once); burning ground (type 1) becomes lava, or ooze where
    /// drawn green (<paramref name="texture"/>: its texture's average colour tinted by its corners), as the Year of the
    /// Dragon importer maps them (<see cref="YearOfTheDragonLevelImport.Map"/>). Spyro 2's other kinds have no equivalent.</summary>
    public static AuthoredSurfaceKind? Map(YotdGroundKind kind, (double R, double G, double B)? texture, bool hotIsDeadly = false) =>
        kind.Type is 0 or 1 ? YearOfTheDragonLevelImport.Map(kind, texture, hotIsDeadly) : null;

    /// <summary>The words a Spyro 2 ground kind without a Spyro the Dragon equivalent is reported under (null: doorways,
    /// which a homeworld's portals are made of and need not be named). Kinds other than 0, 1, 4 and 6 are named by their
    /// number: what they do in Spyro 2 is not verified.</summary>
    public static string? GroundLabel(YotdGroundKind kind) => kind.Type switch
    {
        0 => "Spyro 2's sinking", 1 => "Spyro 2's burning", 2 => "Spyro 2's speedway (type 2)", 3 => "Spyro 2's trigger (type 3)", 4 => "Spyro 2's icy (type 4)",
        6 => null, 8 => "Spyro 2's type 8 (ladder)", _ => $"Spyro 2's type {kind.Type}",
    };

    /// <summary>Half the side of the landing pad <see cref="StartAt"/> may lay under the start (as the Crash importer's).</summary>
    public const int PadHalf = 200;

    /// <summary>The start nearest <paramref name="anchor"/> (Spyro 2's start, where Spyro stands 25.6 units above the floor:
    /// the floor 8 to 96 units under it, else, as at a speedway's start in the air, the highest floor below) certified for
    /// a doorway arrival (<see cref="NativeAuthoredSpawn.RequirePortalArrivalSupported"/>: solid floor across 384 units).
    /// Spyro 2 starts Spyro in narrower places than that, so when the floor is too narrow an undrawn square of solid floor
    /// (<see cref="PadHalf"/> each way) is laid 2 units under the lowest floor round the start, as the Crash importer does:
    /// only where every point of the square has ground or something solid within 128 below to 220 above the start's floor
    /// (no hole the pad would bridge), no water, lava or other special ground lies in it, and no floor in it lies more
    /// than 90 units under the start's floor (the pad never makes a floor over a drop; it stays under the drawn floor). The anchor itself first, then the nearest
    /// points round it (every 32 units within 1,200, then every 64 within 3,000) on open, solid floor near its height
    /// whose surroundings take the arrival (as they are or with a pad). Null when none does.</summary>
    internal static (Vector3f Spawn, AuthoredCollisionFace? Pad, string How)? StartAt(SceneDocument doc, Vector3f anchor, string words)
    {
        List<(Vector3f A, Vector3f B, Vector3f C, bool Hazard)> tris = [];
        foreach (var (v, hazard) in doc.Surfaces.Where(s => !s.NoCollision).Select(s => (s.Vertices, s.Kind != null)).Concat((doc.CollisionFaces ?? []).Select(f => (f.Vertices, f.Kind != null))))
        {
            tris.Add((v[0], v[1], v[2], hazard));
            if (v.Length == 4) tris.Add((v[0], v[2], v[3], hazard));
        }
        const int Cell = 64;
        Dictionary<(int, int), List<int>> grid = [];
        for (int i = 0; i < tris.Count; i++)
        {
            var (a, b, c, _) = tris[i];
            for (int gx = (int)Math.Min(a.X, Math.Min(b.X, c.X)) / Cell; gx <= (int)Math.Max(a.X, Math.Max(b.X, c.X)) / Cell; gx++)
                for (int gy = (int)Math.Min(a.Y, Math.Min(b.Y, c.Y)) / Cell; gy <= (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)) / Cell; gy++)
                {
                    if (!grid.TryGetValue((gx, gy), out var l)) grid[(gx, gy)] = l = [];
                    l.Add(i);
                }
        }
        List<(double Z, bool Hazard, bool Floor)> Heights(double x, double y)
        {
            List<(double, bool, bool)> hs = [];
            if (x < 0 || y < 0 || !grid.TryGetValue(((int)x / Cell, (int)y / Cell), out var list)) return hs;
            foreach (int i in list)
            {
                var (a, b, c, hazard) = tris[i];
                double det = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                if (Math.Abs(det) < 1e-9) continue;
                double l1 = ((b.X - x) * (c.Y - y) - (b.Y - y) * (c.X - x)) / det, l2 = ((c.X - x) * (a.Y - y) - (c.Y - y) * (a.X - x)) / det, l3 = 1 - l1 - l2;
                if (l1 < -1e-6 || l2 < -1e-6 || l3 < -1e-6) continue;
                double nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y), ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z), nz = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                hs.Add((l1 * a.Z + l2 * b.Z + l3 * c.Z, hazard, Math.Abs(nz) / Math.Sqrt(nx * nx + ny * ny + nz * nz) >= 0.7));
            }
            return hs;
        }
        double ax = Math.Round(anchor.X), ay = Math.Round(anchor.Y);
        var column = Heights(ax, ay);
        // The height to look round at: the floor under the anchor, else the solid floor below it nearest it across (a
        // speedway starts Spyro in the air, over water or lava), else the anchor's own height.
        double? Below(double x, double y) => Heights(x, y).Where(h => h.Floor && !h.Hazard && h.Z <= anchor.Z - 8).Select(h => (double?)h.Z).Max();
        double reference = column.Where(h => h.Z <= anchor.Z - 8 && h.Z >= anchor.Z - 96).Select(h => (double?)h.Z).Max() ?? Below(ax, ay) ?? anchor.Z - 32;
        if (!column.Any(h => h.Z <= anchor.Z - 8 && h.Z >= anchor.Z - 96) && Below(ax, ay) == null)
        {
            var nearest = Enumerable.Range(-18, 37).SelectMany(i => Enumerable.Range(-18, 37).Select(j => (X: ax + 64 * i, Y: ay + 64 * j)))
                .Where(p => (p.X - ax) * (p.X - ax) + (p.Y - ay) * (p.Y - ay) <= 1200 * 1200).OrderBy(p => (p.X - ax) * (p.X - ax) + (p.Y - ay) * (p.Y - ay))
                .Select(p => Below(p.X, p.Y)).FirstOrDefault(z => z != null);
            if (nearest is double z0) reference = z0;
        }
        List<(double X, double Y, double D)> candidates = [(ax, ay, 0)];
        foreach (var (reach, step) in new[] { (1200, 32), (3000, 64) })
        {
            List<(double, double, double)> ring = [];
            for (int dx = -reach / step * step; dx <= reach; dx += step)
                for (int dy = -reach / step * step; dy <= reach; dy += step)
                {
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > 0 && d <= reach && (reach == 1200 || d > 1200)) ring.Add((ax + dx, ay + dy, d));
                }
            candidates.AddRange(ring.OrderBy(c => c.Item3));
        }
        string origin = $"{words} (at {anchor.X:0},{anchor.Y:0},{anchor.Z:0})";
        int certificates = 0;
        foreach (var (x, y, d) in candidates)
        {
            if (certificates >= 160) break;
            var hs = Heights(x, y);
            var near = d == 0 ? hs.Where(h => h.Z <= anchor.Z - 8 && h.Z >= anchor.Z - 96).ToList() : hs.Where(h => h.Z <= reference + 64 && h.Z >= reference - 160).ToList();
            if (d == 0 && near.Count == 0) near = [.. hs.Where(h => Math.Abs(h.Z - reference) < 1)];
            if (near.Count == 0) continue;
            var top = d == 0 ? near.MaxBy(h => h.Z) : near.MinBy(h => Math.Abs(h.Z - reference));
            if (top.Hazard || !top.Floor || hs.Any(h => h.Z > top.Z + 2 && h.Z < top.Z + 220)) continue;
            double f = top.Z;
            var spawn = new Vector3f((float)x, (float)y, MathF.Round((float)f) + 32);
            string where = d == 0 ? origin : $"{d:0} units from {origin}, the nearest point whose surroundings take a doorway arrival";
            // As it is: level floor all round (a quick look first), then the certificate.
            bool level = true;
            for (int dx = -192; dx <= 192 && level; dx += 48)
                for (int dy = -192; dy <= 192 && level; dy += 48)
                    level = Heights(x + dx, y + dy).Any(h => h.Floor && !h.Hazard && Math.Abs(h.Z - f) <= 24);
            if (level)
            {
                certificates++;
                try { NativeAuthoredSpawn.RequirePortalArrivalSupported(doc with { Spawn = spawn }); return (spawn, null, where + (d == 0 ? ", as it is" : "")); }
                catch (InvalidDataException) { }
            }
            // With a landing pad.
            double lowest = f; bool fits = true;
            for (int dx = -PadHalf; dx <= PadHalf && fits; dx += 16)
                for (int dy = -PadHalf; dy <= PadHalf && fits; dy += 16)
                {
                    var around = Heights(x + dx, y + dy);
                    if (around.Any(h => h.Hazard && h.Z >= f - 128 && h.Z <= f + 24) || !around.Any(h => h.Z >= f - 128 && h.Z <= f + 220)) fits = false;
                    else foreach (var h in around.Where(h => h.Floor && h.Z >= f - 128 && h.Z <= f + 24)) lowest = Math.Min(lowest, h.Z);
                }
            if (!fits || x - PadHalf < 0 || y - PadHalf < 0 || x + PadHalf > 16383 || y + PadHalf > 16383 || lowest < 2 || f - lowest > 90) continue;
            float z = MathF.Floor((float)lowest) - 2;
            var pad = new AuthoredCollisionFace([new((float)x - PadHalf, (float)y - PadHalf, z), new((float)x + PadHalf, (float)y - PadHalf, z),
                new((float)x + PadHalf, (float)y + PadHalf, z), new((float)x - PadHalf, (float)y + PadHalf, z)]);
            certificates++;
            try { NativeAuthoredSpawn.RequirePortalArrivalSupported(doc with { Spawn = spawn, CollisionFaces = [.. doc.CollisionFaces ?? [], pad] }); }
            catch (InvalidDataException) { continue; }
            return (spawn, pad, $"{where}, with an undrawn {2 * PadHalf}-unit landing pad {f - z:0} units under its floor for the doorway arrival");
        }
        return null;
    }

    /// <summary>One half of a level: its sectors, the collision on them (a triangle on a face goes with the face's sector,
    /// one on no face with the side of the cut its middle lies on), whether a point lies in it, and where Spyro enters
    /// it from the other half (the floor nearest the middle of its floors near the cut, facing away from the cut).</summary>
    internal sealed record LevelHalf(IReadOnlyList<YotdSector> Sectors, IReadOnlyList<YotdCollisionTriangle> Collision, Func<Vector3f, bool> Keeps,
        Vector3f Entry, int EntryHeading, double AxisX, double AxisY, double Cut);

    /// <summary>The level cut in two across its longest way (the main axis of its faces' corners, weighted by face): each
    /// sector by its faces' middle, at the face count's middle. <paramref name="start"/>: the half holding Spyro 2's start.</summary>
    internal static LevelHalf Half(Spyro2LevelData data, IReadOnlyList<YotdCollisionTriangle> levelCollision, List<YearOfTheDragonLevelImport.Piece> pieces, bool start)
    {
        var bySector = pieces.GroupBy(p => p.Sector).ToDictionary(g => g.Key, g => g.ToList());
        var centre = bySector.ToDictionary(g => g.Key, g => (X: g.Value.Average(p => p.Points.Average(q => q.X)), Y: g.Value.Average(p => p.Points.Average(q => q.Y))));
        double mx = pieces.Average(p => p.Points.Average(q => q.X)), my = pieces.Average(p => p.Points.Average(q => q.Y));
        double sxx = 0, sxy = 0, syy = 0;
        foreach (var p in pieces)
        {
            double dx = p.Points.Average(q => q.X) - mx, dy = p.Points.Average(q => q.Y) - my;
            sxx += dx * dx; sxy += dx * dy; syy += dy * dy;
        }
        double angle = 0.5 * Math.Atan2(2 * sxy, sxx - syy), ax = Math.Cos(angle), ay = Math.Sin(angle);
        double T(double x, double y) => x * ax + y * ay;
        var order = bySector.Keys.OrderBy(s => T(centre[s].X, centre[s].Y)).ThenBy(s => s).ToList();
        int total = pieces.Count, run = 0, cutIndex = 0;
        for (; cutIndex < order.Count && run + bySector[order[cutIndex]].Count <= total / 2; cutIndex++) run += bySector[order[cutIndex]].Count;
        cutIndex = Math.Clamp(cutIndex, 1, order.Count - 1);
        double cut = (T(centre[order[cutIndex - 1]].X, centre[order[cutIndex - 1]].Y) + T(centre[order[cutIndex]].X, centre[order[cutIndex]].Y)) / 2;
        bool startLow = T(data.Start.X, data.Start.Y) < cut;
        bool low = start == startLow;
        var keep = (low ? order[..cutIndex] : order[cutIndex..]).ToHashSet();
        bool Side(double x, double y) => (T(x, y) < cut) == low;
        // Collision: with the sector of a face it lies on, else by its middle.
        Dictionary<(int, int), List<int>> byXY = [];
        for (int i = 0; i < pieces.Count; i++)
            foreach (var q in pieces[i].Points)
            {
                var key = ((int)q.X, (int)q.Y);
                if (!byXY.TryGetValue(key, out var list)) byXY[key] = list = [];
                if (list.Count == 0 || list[^1] != i) list.Add(i);
            }
        bool Has(YearOfTheDragonLevelImport.Piece p, Vector3f v) => p.Points.Any(q => q.X == v.X && q.Y == v.Y && Math.Abs(q.Z - v.Z) <= 1);
        List<YotdCollisionTriangle> collision = [];
        foreach (var t in levelCollision)
        {
            var on = byXY.TryGetValue(((int)t.A.X, (int)t.A.Y), out var list) ? list.Where(i => Has(pieces[i], t.A) && Has(pieces[i], t.B) && Has(pieces[i], t.C)).ToList() : [];
            if (on.Count > 0 ? on.Any(i => keep.Contains(pieces[i].Sector)) : Side((t.A.X + t.B.X + t.C.X) / 3, (t.A.Y + t.B.Y + t.C.Y) / 3)) collision.Add(t);
        }
        // The entry: of the kept half's floors (faces turned up; ground kinds are not known yet, the start search skips
        // water and lava) within 384 units of the cut (else all of them), the one nearest their middle; Spyro stands 26
        // units above its middle.
        static bool Up(YearOfTheDragonLevelImport.Piece p)
        {
            var (a, b, c) = (p.Points[0], p.Points[1], p.Points[2]);
            double nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y), ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z), nz = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            return Math.Abs(nz) >= 0.9 * Math.Sqrt(nx * nx + ny * ny + nz * nz);
        }
        var floors = pieces.Where(p => keep.Contains(p.Sector) && p.Kind == null && Up(p)).Select(p => new Vector3f(p.Points.Average(q => q.X), p.Points.Average(q => q.Y), p.Points.Average(q => q.Z))).ToList();
        var byCut = floors.Where(q => Math.Abs(T(q.X, q.Y) - cut) <= 384).ToList();
        if (byCut.Count == 0) byCut = floors.Count > 0 ? floors : [.. pieces.Where(p => keep.Contains(p.Sector)).Select(p => p.Points[0])];
        double cx = byCut.Average(q => q.X), cy = byCut.Average(q => q.Y);
        var pick = byCut.MinBy(q => (q.X - cx) * (q.X - cx) + (q.Y - cy) * (q.Y - cy));
        var entry = pick with { Z = pick.Z + 26 };
        double into = low ? Math.PI + angle : angle;
        int entryHeading = (int)Math.Round(into / (2 * Math.PI) * 256) & 0xFF;
        return new([.. data.Sectors.Where(s => keep.Contains(s.Number))], collision, v => Side(v.X, v.Y), entry, entryHeading, ax, ay, cut);
    }
}
