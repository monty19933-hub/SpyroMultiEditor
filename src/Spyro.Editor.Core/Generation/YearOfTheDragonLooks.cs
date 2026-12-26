using System.Text.Json;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Generation;

/// <summary>The looks of Spyro: Year of the Dragon's levels for the random level generator, measured from the user's Year
/// of the Dragon disc the first time (about half a minute) and kept in the project's editor-cache (<see cref="FolderIn"/>),
/// exactly as <see cref="Spyro2Looks"/> measures Spyro 2's (the two games store their ground alike): each level's main
/// area's texture "DNA" (which textures are its ground, banks, paths, rock, rims, ceilings, water, lava and ooze, by how
/// much of the level each covers; the colours the level paints each with), each role's picture (64 x 64 PNG) and the
/// level's sky turned into Spyro the Dragon's sky format. The levels are kept in <see cref="Spyro2LookLevel"/>s (their
/// <see cref="Spyro2LookLevel.Index"/> the Year of the Dragon level's, <see cref="Spyro2LookLevel.Entry"/> its WAD data
/// entry, 97-169). Nothing of the game ships with the editor: all of it is made from the user's own disc.</summary>
public sealed class YearOfTheDragonLooks
{
    /// <summary>Raised whenever the measuring changes: a library of an older version is made again (2: each job takes only a
    /// texture that is for it, <see cref="TextureRoles"/>; 3: a texture the level lights mostly with a light of its own is
    /// painted with the level's daylight, <see cref="Spyro2Looks.LitApartDegrees"/>; 4: a texture's colours by light and hue,
    /// <see cref="LevelPaint.Shades"/>, and the pictures of its walls' lips, bands and feet, <see cref="WallDress"/>).</summary>
    public const int CurrentVersion = 4;
    public const string FileName = "yotd-looks.json", PictureFolder = "pictures", SkyFolder = "skies";

    public int Version { get; init; } = CurrentVersion;
    public IReadOnlyList<Spyro2LookLevel> Levels { get; init; } = [];
    /// <summary>The folder the library was read from or saved in (its pictures and skies lie under it).</summary>
    [JsonIgnore] public string? Folder { get; private set; }

    public static string FolderIn(string editorCacheFolder) => Path.Combine(editorCacheFolder, "yotd-looks");

    /// <summary>The Year of the Dragon levels that give a look: the homeworlds, the levels (Sheila's, Sgt. Byrd's,
    /// Bentley's, Agent 9's and Sparx's among them) and the Super Bonus Round; not the speedways, which are flown over, or
    /// the boss arenas.</summary>
    public static IEnumerable<YearOfTheDragonLevel> LookLevels() =>
        YearOfTheDragonLevels.All.Where(l => l.Kind is YearOfTheDragonLevelKind.Homeworld or YearOfTheDragonLevelKind.Level or YearOfTheDragonLevelKind.Bonus);

    /// <summary>The picture of texture <paramref name="texture"/> of a level (null without a folder).</summary>
    public string? PicturePath(Spyro2LookLevel level, int texture) => Folder is { } f ? Path.Combine(f, PictureFolder, $"s3-{level.Index:00}-{texture:000}.png") : null;
    /// <summary>A level's sky in Spyro the Dragon's format (null without a folder).</summary>
    public string? SkyPath(Spyro2LookLevel level) => Folder is { } f ? Path.Combine(f, SkyFolder, $"s3-{level.Index:00}.sky") : null;
    /// <summary>A level's own sky as Year of the Dragon (and Spyro 2) keep one, for a Spyro 2 level to take (null without a
    /// folder).</summary>
    public string? NativeSkyPath(Spyro2LookLevel level) => Folder is { } f ? Path.Combine(f, SkyFolder, $"s3-{level.Index:00}.s2sky") : null;

    /// <summary>The library saved in <paramref name="folder"/>, made from <paramref name="yotdDisc"/> when there is none
    /// (or it is of an older version). Null without a usable disc and no library. Slow the first time: off the UI thread.</summary>
    public static YearOfTheDragonLooks? LoadOrBuild(string folder, string? yotdDisc, IProgress<string>? progress = null, CancellationToken token = default)
    {
        if (Load(folder) is { } known) return known;
        if (yotdDisc is null || !File.Exists(yotdDisc)) return null;
        YearOfTheDragonDisc disc;
        try { disc = new YearOfTheDragonDisc(yotdDisc); YearOfTheDragonLevels.Read(disc); }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { return null; }
        var made = Build(disc, folder, progress, token);
        made.Save(folder);
        return made;
    }

    /// <summary>Measures every look level of the disc and writes its pictures and skies into <paramref name="folder"/>
    /// (<see cref="Save"/> writes the table).</summary>
    public static YearOfTheDragonLooks Build(YearOfTheDragonDisc disc, string folder, IProgress<string>? progress = null, CancellationToken token = default)
    {
        Directory.CreateDirectory(Path.Combine(folder, PictureFolder));
        Directory.CreateDirectory(Path.Combine(folder, SkyFolder));
        List<Spyro2LookLevel> levels = [];
        foreach (var level in LookLevels())
        {
            token.ThrowIfCancellationRequested();
            progress?.Report($"Measuring the look of Year of the Dragon's {level.Name}…");
            YearOfTheDragonAreaData data;
            try { data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(disc, level)); }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { continue; }
            var look = Measure(level, data, out byte[]? sky);
            if (look == null) continue;
            foreach (var (role, id) in look.Roles.Select(r => (r.Key, r.Value)).Concat(WallDress.BandsOf(RandomLevelLooks.YotdKeyFor(level.Name)).Select(b => (b.Key, b.Value.Id))).Where(r => r.Item2 < data.Textures.Count).DistinctBy(r => r.Item2))
            {
                string path = Path.Combine(folder, PictureFolder, $"s3-{level.Index:00}-{id:000}.png");
                TerrainTexturePngWriter.WriteRgbaAsync(path, 64, 64, PictureFor(data, id, role), token).GetAwaiter().GetResult();
            }
            if (sky != null) File.WriteAllBytes(Path.Combine(folder, SkyFolder, $"s3-{level.Index:00}.sky"), sky);
            if (data.SkyBlock is { } own) File.WriteAllBytes(Path.Combine(folder, SkyFolder, $"s3-{level.Index:00}.s2sky"), own);
            levels.Add(look);
        }
        return new YearOfTheDragonLooks { Levels = levels, Folder = Path.GetFullPath(folder) };
    }

    /// <summary>A level's look measured from its main area (null: it has no floor to take a look from).
    /// <paramref name="sky"/> is its sky in Spyro the Dragon's format (null when it cannot be made).</summary>
    public static Spyro2LookLevel? Measure(YearOfTheDragonLevel level, YearOfTheDragonAreaData data, out byte[]? sky)
    {
        Func<Spyro2SkyData?>? readSky = data.SkyBlock is { } block ? () => Spyro2Sky.Decode(block) : null;
        string key = RandomLevelLooks.YotdKeyFor(level.Name);
        return Spyro2Looks.Measure(level.Index, level.Name, level.WadEntry, data.Textures, data.Sectors, data.Collision, data.GroundKinds, data.SkyBackground,
            (id, role) => PictureFor(data, id, role), readSky, out sky, TextureRoles.Off ? null : id => TextureRoles.RoleOf(key, id));
    }

    /// <summary>A texture's picture as a look keeps it (see-through liquids laid over a bed of their colour, as for Spyro 2).</summary>
    internal static Rgba32[] PictureFor(YearOfTheDragonAreaData data, int id, SurfaceRole role) =>
        Spyro2Looks.PictureFor(data.Textures[id], () => data.Picture(id), () => data.SeeThroughPicture(id), role);

    // ---- storage (the same table as Spyro 2's) ----

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Saves the table (the pictures and skies are written by <see cref="Build"/>).</summary>
    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        static uint U(ColorRgba c) => (uint)(c.R << 16 | c.G << 8 | c.B);
        var dto = new Stored(Version, [.. Levels.Select(l => new StoredLevel(l.Index, l.Name, l.Entry, l.Roles.ToDictionary(r => r.Key.ToString(), r => r.Value),
            [.. l.Textures.Select(t => new StoredTexture(t.Id, U(t.Average), [.. t.Ramp.Select(U)], t.Floor, t.Wall, t.Ceiling, t.Water, t.Hot, t.Sink, t.SeeThrough, [.. (t.Shades ?? []).Select(U)]))],
            U(l.SkyBackground), U(l.SkyTop), U(l.SkyHorizon), U(l.SkyBelow), l.Liquid.ToString()))]);
        string temp = Path.Combine(folder, FileName + ".tmp");
        File.WriteAllText(temp, JsonSerializer.Serialize(dto, Json));
        File.Move(temp, Path.Combine(folder, FileName), overwrite: true);
        Folder = Path.GetFullPath(folder);
    }

    /// <summary>The library saved in <paramref name="folder"/> (null: none, unreadable, of an older version, or its pictures
    /// are missing).</summary>
    public static YearOfTheDragonLooks? Load(string folder)
    {
        string path = Path.Combine(folder, FileName);
        if (!File.Exists(path)) return null;
        try
        {
            var dto = JsonSerializer.Deserialize<Stored>(File.ReadAllText(path), Json);
            if (dto == null || dto.Version != CurrentVersion || dto.Levels == null) return null;
            static ColorRgba C(uint v) => new((byte)(v >> 16), (byte)(v >> 8), (byte)v);
            var levels = dto.Levels.Select(l => new Spyro2LookLevel(l.Index, l.Name, l.Entry,
                l.Roles.ToDictionary(r => Enum.Parse<SurfaceRole>(r.Key), r => r.Value),
                [.. l.Textures.Select(t => new Spyro2LookTexture(t.Id, C(t.Average), [.. t.Ramp.Select(C)], t.Floor, t.Wall, t.Ceiling, t.Water, t.Hot, t.Sink, t.SeeThrough) { Shades = t.Shades is { Length: > 0 } shades ? [.. shades.Select(C)] : null })],
                C(l.Background), C(l.Top), C(l.Horizon), C(l.Below), Enum.Parse<SurfaceRole>(l.Liquid))).ToList();
            var library = new YearOfTheDragonLooks { Version = dto.Version, Levels = levels, Folder = Path.GetFullPath(folder) };
            if (levels.Any(l => l.Roles.Values.Any(id => library.PicturePath(l, id) is not { } p || !File.Exists(p)))) return null;
            return library;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or ArgumentException or FormatException or InvalidDataException) { return null; }
    }

    private sealed record Stored(int Version, IReadOnlyList<StoredLevel>? Levels);
    private sealed record StoredLevel(int Index, string Name, int Entry, Dictionary<string, int> Roles, IReadOnlyList<StoredTexture> Textures,
        uint Background, uint Top, uint Horizon, uint Below, string Liquid);
    private sealed record StoredTexture(int Id, uint Average, uint[] Ramp, int Floor, int Wall, int Ceiling, int Water, int Hot, int Sink, bool SeeThrough, uint[]? Shades = null);
}
