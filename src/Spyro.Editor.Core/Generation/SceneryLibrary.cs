using System.Text.Json;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The game a piece of scenery comes from (and the game a random level is made for).</summary>
public enum SceneryGame { SpyroTheDragon, Spyro2, YearOfTheDragon }

/// <summary>What a piece of scenery is, read from its shape and its pictures.</summary>
public enum SceneryKind
{
    /// <summary>A tree with a crown of leaves on a trunk.</summary>
    Tree,
    /// <summary>A pine: tiers or a cone of needles, to a point.</summary>
    Pine,
    /// <summary>A palm or a tropical tree: a tall bare trunk with its leaves at the top.</summary>
    Palm,
    /// <summary>A bush, a hedge, a low round tree with no trunk to see.</summary>
    Bush,
    /// <summary>A tree without leaves.</summary>
    DeadTree,
    /// <summary>A rock, a boulder, a stone spire.</summary>
    Rock,
    Crystal,
    /// <summary>A lamp post, a torch, a lantern.</summary>
    Lamp,
    /// <summary>A fence, a post, a railing.</summary>
    Fence,
    /// <summary>A crate, a barrel, a box.</summary>
    Crate,
    Tower,
    Arch,
    /// <summary>A statue, a pillar, a monument.</summary>
    Statue,
    Other,
    /// <summary>A house: walls a storey or two high under a roof, a door in front.</summary>
    House,
    /// <summary>A hut, a shed, a tent, a igloo: one small room under a roof.</summary>
    Hut,
    /// <summary>A piece of a castle: a gatehouse, a keep, a stretch of wall with its towers.</summary>
    Castle,
    /// <summary>A temple, a shrine, a pagoda, a ruin of one.</summary>
    Temple,
    Windmill,
    /// <summary>A bridge or a walkway over a gap.</summary>
    Bridge,
}

/// <summary>The look of a level a piece suits (a piece may suit several).</summary>
[Flags]
public enum SceneryLook
{
    None = 0,
    Grassy = 1,
    Snowy = 2,
    /// <summary>Dark, dusk or bog.</summary>
    Dark = 4,
    /// <summary>Desert or canyon.</summary>
    Desert = 8,
    /// <summary>Castle or stone.</summary>
    Castle = 16,
    Seaside = 32,
    Magical = 64,
}

/// <summary>Where a random level's real scenery comes from (<see cref="RandomLevelOptions.SceneryFrom"/>; null: the
/// game the level is made for, with the other game's pieces whose look fits the level added in).</summary>
public enum SceneryFrom
{
    /// <summary>Only the game the level is made for.</summary>
    ThisGame,
    /// <summary>Spyro the Dragon's and Spyro 2's pieces, mixed by the level's look (as before Year of the Dragon came in).</summary>
    BothGames,
    /// <summary>All three games' pieces (Year of the Dragon's where its disc was given), mixed by the level's look.</summary>
    AllGames,
}

/// <summary>A picture a piece of scenery is painted with: a Spyro the Dragon level's own texture (its WAD entry and
/// texture number: a built level carries it as it is), or a Spyro 2 or Year of the Dragon level's (its data entry and
/// texture number, with the picture saved in the library's folder: a built Spyro the Dragon level carries it in a carrier
/// slot, a Spyro 2 level takes it in as a new texture). <see cref="Average"/>: the picture's average colour (what it looks like far away).</summary>
public sealed record SceneryPicture(string Key, SceneryGame Game, string Level, int Entry, int Texture, ColorRgba Average)
{
    /// <summary>A Spyro 2 or Year of the Dragon picture's file, relative to the library's folder (null for Spyro the Dragon's).</summary>
    public string? File { get; init; }
}

/// <summary>A face of a piece: corners about the piece's foot (its middle across, its lowest point), in the order a
/// built Spyro the Dragon level stores them (a quad shows its picture's top right, top left, bottom left, bottom right; a
/// triangle top left, bottom left, bottom right); its picture (an index into <see cref="SceneryLibrary.Pictures"/>); its
/// corners' colours; whether it is drawn from both sides or from its other side; whether Spyro bumps into it (as in its
/// own game).</summary>
public sealed record SceneryFace(Vector3f[] Corners, int Picture, ColorRgba[] Paint, bool TwoSided, bool FrontReversed, bool Solid)
{
    /// <summary><see cref="AuthoredSurface.Order"/>, as its own level has it (whole places only).</summary>
    public int Order { get; init; }
}

/// <summary>A piece of one of the games' levels that stands free on the ground: a tree, a rock, a lamp, a fence, a tower…
/// <see cref="Radius"/>: half its widest span across; <see cref="Height"/>: foot to top; <see cref="Trunk"/>: half the
/// span of what stands on the ground (a tree's trunk, a rock's foot); <see cref="Copies"/>: how many of it its level has;
/// <see cref="At"/>: where it stood there (its foot).</summary>
public sealed record SceneryPiece(string Id, SceneryGame Game, string Level, string LevelName, SceneryKind Kind, SceneryLook Look,
    IReadOnlyList<SceneryFace> Faces, float Radius, float Height, float Trunk, int Copies, Vector3f At)
{
    /// <summary>The way the piece's front looks (radians from +x, in its own coordinates): towards the open floor round it
    /// in its level (a house's door looks onto the square, its back to the cliff). Null: open all round.</summary>
    public float? Front { get; init; }
    /// <summary>Its footprint's half length along its front and half depth (a building is stood where that much floor is
    /// free; 0 for pieces cut before footprints were measured).</summary>
    public float HalfWidth { get; init; }
    public float HalfDepth { get; init; }
    /// <summary>A building (house, hut, castle, temple, windmill, tower, arch, bridge, big statue): stood on flat ground
    /// where the level's plan built one, its walls solid.</summary>
    [JsonIgnore] public bool Building => SceneryLibrary.IsBuilding(Kind);
    /// <summary>Looked at and found to be what <see cref="Kind"/> says (<see cref="SceneryReview"/>): the random level
    /// generator stands only these.</summary>
    public bool Reviewed { get; init; }
    /// <summary>The pictures the piece needs (indices into <see cref="SceneryLibrary.Pictures"/>).</summary>
    /// (A piece painted with a level's own textures has none: its faces name surfaces, SceneryPalette.Repaint.)
    [JsonIgnore] public IReadOnlySet<int> Pictures => _pictures ??= Faces.Where(f => f.Picture >= 0).Select(f => f.Picture).ToHashSet();
    private IReadOnlySet<int>? _pictures;
    /// <summary>The piece's name in a level: what it is ("tree", "pine", "rock"…).</summary>
    [JsonIgnore] public string Name => SceneryLibrary.Name(Kind);
}

/// <summary>The games' own scenery for the random level generator: every free-standing piece (trees, pines, palms,
/// bushes, dead trees, rocks, crystals, lamps, fences, crates, towers, arches, statues, and the buildings: houses, huts,
/// castles, temples, windmills, bridges) cut out of every level of Spyro the Dragon (from the project's level cache, read
/// from the user's disc), of Spyro 2 (from the user's Spyro 2 disc) and of Year of the Dragon (from the user's Year of the
/// Dragon disc, when one was chosen), sorted by what it is and the looks it suits. It is made only from the user's own discs and kept in the project
/// (<see cref="FolderIn"/>): nothing of the games ships with the editor. Read-only once made.</summary>
public sealed partial class SceneryLibrary
{
    /// <summary>Raised whenever the way pieces are cut or sorted changes: a library of an older version is made again.</summary>
    public const int CurrentVersion = 6;
    public const string FileName = "scenery-library.json", PictureFolder = "pictures";

    public int Version { get; init; } = CurrentVersion;
    /// <summary>The Spyro the Dragon levels (keys) and Spyro 2 levels (names) it was made from.</summary>
    public IReadOnlyList<string> Spyro1Levels { get; init; } = [];
    public IReadOnlyList<string> Spyro2Levels { get; init; } = [];
    /// <summary>The Year of the Dragon levels (names) it was made from (none without that disc).</summary>
    public IReadOnlyList<string> YearOfTheDragonLevels { get; init; } = [];
    public IReadOnlyList<SceneryPicture> Pictures { get; init; } = [];
    public IReadOnlyList<SceneryPiece> Pieces { get => _pieces; init => _pieces = value; }
    private IReadOnlyList<SceneryPiece> _pieces = [];
    /// <summary>Whole places cut out of the games' levels (<see cref="PlaceStore"/>).</summary>
    [JsonIgnore] internal IReadOnlyList<RealPlace> Places { get; private init; } = [];
    /// <summary>The folder the library was read from or saved in (its Spyro 2 pictures lie under it).</summary>
    [JsonIgnore] public string? Folder { get; private set; }

    public static SceneryLibrary Empty { get; } = new();

    /// <summary>The library's folder in a project's level cache (editor-cache/scenery-library).</summary>
    public static string FolderIn(string editorCacheFolder) => Path.Combine(editorCacheFolder, "scenery-library");

    /// <summary>A Spyro 2 or Year of the Dragon picture's file (null for Spyro the Dragon's, or when the library has no folder).</summary>
    public string? PicturePath(SceneryPicture picture) => picture.File is { } file && Folder is { } folder ? Path.GetFullPath(Path.Combine(folder, file)) : null;

    /// <summary>The pieces of a game.</summary>
    public IEnumerable<SceneryPiece> Of(SceneryGame game) => Pieces.Where(p => p.Game == game);

    /// <summary>The piece's name in a level ("tree", "pine"…; a scenery group is named "tree 3").</summary>
    public static string Name(SceneryKind kind) => kind switch
    {
        SceneryKind.Tree => "tree", SceneryKind.Pine => "pine", SceneryKind.Palm => "palm", SceneryKind.Bush => "bush", SceneryKind.DeadTree => "dead tree",
        SceneryKind.Rock => "rock", SceneryKind.Crystal => "crystal", SceneryKind.Lamp => "lamp", SceneryKind.Fence => "fence", SceneryKind.Crate => "crate",
        SceneryKind.Tower => "tower", SceneryKind.Arch => "arch", SceneryKind.Statue => "statue",
        SceneryKind.House => "house", SceneryKind.Hut => "hut", SceneryKind.Castle => "castle", SceneryKind.Temple => "temple",
        SceneryKind.Windmill => "windmill", SceneryKind.Bridge => "bridge", _ => "piece",
    };

    /// <summary>The kinds that are buildings (stood where the level's plan builds one, on flat ground, walls solid).</summary>
    public static bool IsBuilding(SceneryKind kind) => kind is SceneryKind.House or SceneryKind.Hut or SceneryKind.Castle or SceneryKind.Temple
        or SceneryKind.Windmill or SceneryKind.Tower or SceneryKind.Arch or SceneryKind.Bridge;

    /// <summary>A game's name in plain words.</summary>
    public static string GameName(SceneryGame game) => game switch
    {
        SceneryGame.Spyro2 => "Spyro 2", SceneryGame.YearOfTheDragon => "Year of the Dragon", _ => "Spyro the Dragon",
    };

    /// <summary>What the library holds, in a few lines: pieces by game, by kind and by look.</summary>
    public IReadOnlyList<string> Summary()
    {
        List<string> lines = [$"{Pieces.Count} pieces ({Of(SceneryGame.SpyroTheDragon).Count()} from Spyro the Dragon's {Spyro1Levels.Count} levels, {Of(SceneryGame.Spyro2).Count()} from Spyro 2's {Spyro2Levels.Count}, {Of(SceneryGame.YearOfTheDragon).Count()} from Year of the Dragon's {YearOfTheDragonLevels.Count}), {Pictures.Count} pictures"];
        lines.Add($"looked at one by one (what random levels stand): {Pieces.Count(p => p.Reviewed)}: " + string.Join(", ", Pieces.Where(p => p.Reviewed)
            .GroupBy(p => (p.Game, p.Kind)).OrderBy(g => g.Key.Game).ThenBy(g => g.Key.Kind).Select(g => $"{g.Count()} {GameName(g.Key.Game)} {Name(g.Key.Kind)}")));
        foreach (var game in Enum.GetValues<SceneryGame>())
        {
            var of = Of(game).ToList();
            if (of.Count == 0) continue;
            lines.Add($"{GameName(game)} by kind: " + string.Join(", ", of.GroupBy(p => p.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            lines.Add($"{GameName(game)} by look: " + string.Join(", ", Enum.GetValues<SceneryLook>().Where(l => l != SceneryLook.None)
                .Select(l => (l, n: of.Count(p => p.Look.HasFlag(l)))).Where(x => x.n > 0).Select(x => $"{x.l} {x.n}")));
        }
        return lines;
    }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = false, Converters = { new JsonStringEnumConverter() }, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>The pieces and places that show a picture whose file is not in the library's folder (none in a library as made:
    /// such a face could only be drawn with another picture).</summary>
    internal IReadOnlyList<string> WithoutFiles()
    {
        var gone = Enumerable.Range(0, Pictures.Count).Where(k => Pictures[k].File != null && (PicturePath(Pictures[k]) is not { } path || !File.Exists(path))).ToHashSet();
        return gone.Count == 0 ? [] : [.. Pieces.Where(p => p.Pictures.Any(gone.Contains)).Select(p => p.Id), .. Places.Where(p => p.Pictures.Any(gone.Contains)).Select(p => p.Id)];
    }

    /// <summary>Saves the library (and the pictures it was given) in <paramref name="folder"/>.</summary>
    public void Save(string folder, IReadOnlyDictionary<string, Rgba32[]>? pictures = null)
    {
        Directory.CreateDirectory(folder);
        foreach (var p in Pictures)
            if (p.File != null && pictures != null && pictures.TryGetValue(p.Key, out var pixels))
            {
                string path = Path.Combine(folder, p.File);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                TerrainTexturePngWriter.WriteRgbaAsync(path, 64, 64, pixels).GetAwaiter().GetResult();
            }
        var dto = new Stored(Version, Spyro1Levels, Spyro2Levels, Pictures, [.. Pieces.Select(StoredPiece.From)]) { YearOfTheDragonLevels = YearOfTheDragonLevels };
        string temp = Path.Combine(folder, FileName + ".tmp");
        File.WriteAllText(temp, JsonSerializer.Serialize(dto, Json));
        File.Move(temp, Path.Combine(folder, FileName), overwrite: true);
        Folder = Path.GetFullPath(folder);
    }

    /// <summary>The library saved in <paramref name="folder"/>; null when there is none, it cannot be read or it is of an
    /// older version (it is then made again).</summary>
    public static SceneryLibrary? Load(string folder)
    {
        string path = Path.Combine(folder, FileName);
        if (!File.Exists(path)) return null;
        try
        {
            var dto = JsonSerializer.Deserialize<Stored>(File.ReadAllText(path), Json);
            if (dto == null || dto.Version != CurrentVersion) return null;
            var library = new SceneryLibrary
            {
                Version = dto.Version, Spyro1Levels = dto.Spyro1Levels ?? [], Spyro2Levels = dto.Spyro2Levels ?? [], YearOfTheDragonLevels = dto.YearOfTheDragonLevels ?? [],
                Pictures = dto.Pictures ?? [],
                Pieces = [.. (dto.Pieces ?? []).Select(p => p.ToPiece())],
            };
            if (library.Pieces.Any(p => p.Faces.Any(f => f.Picture < 0 || f.Picture >= library.Pictures.Count))) return null;
            library.Folder = Path.GetFullPath(folder);
            var (pictures, places) = PlaceStore.Read(folder, library.Pictures);
            return places.Count == 0 ? library : library.With(pictures, places);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidDataException or FormatException) { return null; }
    }

    /// <summary>The library with places and their pictures (added after its own, which keep their numbers).</summary>
    internal SceneryLibrary WithPieces(IReadOnlyList<SceneryPiece> pieces)
    {
        var to = (SceneryLibrary)MemberwiseClone(); to._pieces = pieces; return to;
    }
    internal SceneryLibrary With(IReadOnlyList<SceneryPicture> pictures, IReadOnlyList<RealPlace> places) => new()
    {
        Version = Version, Spyro1Levels = Spyro1Levels, Spyro2Levels = Spyro2Levels, YearOfTheDragonLevels = YearOfTheDragonLevels, Pictures = pictures, Pieces = Pieces, Folder = Folder, Places = places,
    };

    private sealed record Stored(int Version, IReadOnlyList<string>? Spyro1Levels, IReadOnlyList<string>? Spyro2Levels, IReadOnlyList<SceneryPicture>? Pictures, IReadOnlyList<StoredPiece>? Pieces)
    {
        public IReadOnlyList<string>? YearOfTheDragonLevels { get; init; }
    }

    /// <summary>A piece as stored: its faces as whole-unit corners (x, y, z after each other), pictures, colours (0xRRGGBB per
    /// corner) and flags (1 both sides, 2 reversed, 4 solid).</summary>
    private sealed record StoredPiece(string Id, SceneryGame Game, string Level, string LevelName, SceneryKind Kind, SceneryLook Look, bool Reviewed, float Radius, float Height,
        float Trunk, int Copies, int[] At, int[][] Corners, int[] Pictures, int[][] Paint, int[] Flags)
    {
        public float? Front { get; init; }
        public float HalfWidth { get; init; }
        public float HalfDepth { get; init; }

        public static StoredPiece From(SceneryPiece p) => new(p.Id, p.Game, p.Level, p.LevelName, p.Kind, p.Look, p.Reviewed, p.Radius, p.Height, p.Trunk, p.Copies,
            [(int)MathF.Round(p.At.X), (int)MathF.Round(p.At.Y), (int)MathF.Round(p.At.Z)],
            [.. p.Faces.Select(f => f.Corners.SelectMany(c => new[] { (int)MathF.Round(c.X), (int)MathF.Round(c.Y), (int)MathF.Round(c.Z) }).ToArray())],
            [.. p.Faces.Select(f => f.Picture)], [.. p.Faces.Select(f => f.Paint.Select(c => c.R << 16 | c.G << 8 | c.B).ToArray())],
            [.. p.Faces.Select(f => (f.TwoSided ? 1 : 0) | (f.FrontReversed ? 2 : 0) | (f.Solid ? 4 : 0))])
        { Front = p.Front, HalfWidth = p.HalfWidth, HalfDepth = p.HalfDepth };

        public SceneryPiece ToPiece()
        {
            if (Corners.Length != Pictures.Length || Paint.Length != Pictures.Length || Flags.Length != Pictures.Length || At.Length != 3)
                throw new InvalidDataException($"Scenery piece {Id} is not stored whole.");
            var faces = new SceneryFace[Corners.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                var c = Corners[i];
                if (c.Length is not (9 or 12) || Paint[i].Length != c.Length / 3) throw new InvalidDataException($"Scenery piece {Id} has a broken face.");
                faces[i] = new([.. Enumerable.Range(0, c.Length / 3).Select(k => new Vector3f(c[3 * k], c[3 * k + 1], c[3 * k + 2]))], Pictures[i],
                    [.. Paint[i].Select(v => new ColorRgba((byte)(v >> 16), (byte)(v >> 8), (byte)v))], (Flags[i] & 1) != 0, (Flags[i] & 2) != 0, (Flags[i] & 4) != 0);
            }
            return new(Id, Game, Level, LevelName, Kind, Look, faces, Radius, Height, Trunk, Copies, new(At[0], At[1], At[2]))
            { Reviewed = Reviewed, Front = Front, HalfWidth = HalfWidth, HalfDepth = HalfDepth };
        }
    }
}
