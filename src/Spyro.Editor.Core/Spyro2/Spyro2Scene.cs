using System.Security.Cryptography;
using System.Text;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>An object of the shown level with its catalog entry and a marker the editor's view can draw
/// (<see cref="Marker"/>: position in editor units, heading, label and colour; its Type is the Spyro 2 class).</summary>
public sealed record Spyro2SceneObject(Spyro2Object Object, Spyro2Class Class, string Label, Moby Marker);

/// <summary>A Spyro 2 level made viewable: the scene (terrain faces with their pictures, sky colour, start), the decoded
/// level, its objects and a short report.</summary>
public sealed record Spyro2SceneResult(SceneDocument Scene, Spyro2LevelData Data, IReadOnlyList<Spyro2SceneObject> Objects, IReadOnlyList<string> Report)
{
    /// <summary>Each picture file by texture number (the files <see cref="Spyro2Scene.Build"/> wrote).</summary>
    public IReadOnlyDictionary<int, string> Pictures { get; init; } = new Dictionary<int, string>();
}

/// <summary>Builds a read-only view of a Spyro 2 level as a <see cref="SceneDocument"/>, as the Year of the Dragon importer
/// makes its faces (<see cref="YearOfTheDragonLevelImport"/>): every near face whose corners make a face becomes an
/// <see cref="AuthoredSurface"/> (editor units, near and far corner colours, its sector, two-sided and reversed flags),
/// textured with a 64x64 PNG picture of its texture's four close-up quarters (<see cref="AuthoredMaterial.Image"/>; the
/// material's numbers are the Spyro 2 data entry and texture number, not a Spyro the Dragon texture: the scene is for
/// viewing, not for Create BIN). Sink and hot ground and swimmable water from the collision show as water, lava or
/// ooze. Sectors keep their own distant meshes. The objects come as markers.</summary>
public static class Spyro2Scene
{
    /// <summary>The scenes' <see cref="SceneDocument.ViewOnlyGame"/>.</summary>
    public const string GameName = "Spyro 2: Ripto's Rage!";

    /// <summary>Reads and builds the level (off the UI thread), writing its pictures into <paramref name="pictureFolder"/>
    /// (created if missing; pictures of the same name are replaced).</summary>
    public static Spyro2SceneResult Build(Spyro2Disc disc, Spyro2Level level, string pictureFolder) =>
        BuildAsync(Spyro2LevelData.Read(disc, level), pictureFolder).GetAwaiter().GetResult();

    /// <summary>Builds the scene of decoded level data.</summary>
    public static async Task<Spyro2SceneResult> BuildAsync(Spyro2LevelData data, string pictureFolder, CancellationToken token = default)
    {
        var level = data.Level;
        var (pieces, empty, repaired, duplicate, collinear) = YearOfTheDragonLevelImport.Pieces(data.Sectors);
        var use = pieces.GroupBy(p => p.Texture).ToDictionary(g => g.Key, g => g.Count());
        var pictures = use.Keys.Order().ToDictionary(t => t, data.Picture);
        var average = pictures.ToDictionary(p => p.Key, p => (R: p.Value.Average(c => c.R), G: p.Value.Average(c => c.G), B: p.Value.Average(c => c.B)));
        var options = new YearOfTheDragonImportOptions { PictureFolder = pictureFolder, HotGroundIsDeadly = false, WaterCostsALife = true };
        var (kindCounts, _, _) = YearOfTheDragonLevelImport.AssignKinds(data.Collision, data.GroundKinds, pieces, average, options, MapGround);
        token.ThrowIfCancellationRequested();

        Directory.CreateDirectory(pictureFolder);
        Dictionary<int, string> files = [];
        foreach (var (t, picture) in pictures)
        {
            string path = PicturePath(pictureFolder, level, t);
            await TerrainTexturePngWriter.WriteRgbaAsync(path, 64, 64, picture, token);
            files[t] = path;
        }

        var surfaces = pieces.Select(p => new AuthoredSurface(StableId($"spyro2:{level.Index}:{p.Sector}:{p.Index}"), p.Points, p.Near[0],
            new AuthoredMaterial(level.DataEntry, p.Texture) { Image = files[p.Texture] }, p.Near, p.Far)
            { Kind = p.Kind, Sector = p.Sector, TwoSided = p.TwoSided, FrontReversed = p.FrontReversed }).ToList();
        var far = data.Sectors.Where(s => s.Far != null && pieces.Any(p => p.Sector == s.Number)).Select(s => s.Far!).ToList();
        var objects = data.Objects.Select(o => new Spyro2SceneObject(o, Spyro2Classes.Find(o.Class), Spyro2Classes.Label(o), Marker(o))).ToList();
        var doc = SceneDocument.New(level.Name) with
        {
            Id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"spyro2-scene:{level.Index}:{level.DataSha256}")).AsSpan(0, 16)).ToString("N"),
            Surfaces = surfaces, FarMeshes = far, Spawn = Clamp(data.Start), Heading = data.StartHeading & 0xFF,
            SkyColor = data.SkyBackground ?? new ColorRgba(80, 128, 112),
            GemSpots = [.. data.Objects.Where(o => o.Gems > 0).Select(o => o.Position)], ViewOnlyGame = GameName,
        };
        doc.Validate();
        List<string> report =
        [
            $"{level.Name} ({level.Kind}, {level.Homeworld}): {surfaces.Count} faces from {data.Sectors.Sum(s => s.NearFaces.Count)} " +
                $"({repaired} repaired triangles, {empty} empty, {duplicate} duplicate and {collinear} flat faces left out) in {data.Sectors.Count} sectors, {far.Count} distant meshes",
            $"textures: {data.Textures.Count} ({use.Count} used); collision: {data.Collision.Count} triangles; ground kinds: {string.Join(", ", data.GroundKinds.Select(k => k.Label))}",
            $"ground shown: {(kindCounts.Count == 0 ? "none" : string.Join(", ", kindCounts.Select(k => $"{k.Value} {k.Key}")))}",
            $"objects: {objects.Count} ({objects.Count(o => o.Class.Known)} of a named class); gems placed: {data.PlacedGems}",
            $"start: ({data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0}) heading {data.StartHeading}; sky colour " +
                (data.SkyBackground is { } sky ? $"({sky.R},{sky.G},{sky.B})" : "none found"),
        ];
        return new(doc, data, objects, report) { Pictures = files };
    }

    /// <summary>The marker the editor's view draws for an object.</summary>
    public static Moby Marker(Spyro2Object o) => new()
    {
        Index = o.Index, TrueIndex = o.Index, Position = o.Position, OriginalPosition = o.Position, Type = o.Class, OriginalType = o.Class,
        YawByte = o.Heading, OriginalYawByte = o.Heading, Label = Spyro2Classes.Label(o), OriginalLabel = Spyro2Classes.Label(o), Color = Spyro2Classes.Colour(o),
        UniversalPlacementId = StableId($"spyro2-object:{o.Index}:{Convert.ToHexStringLower(o.Record)}"),
    };

    /// <summary>Ground shown in the view: Spyro 2's sink ground (type 0) and hot ground (type 1) as the Year of the Dragon
    /// importer maps them; its other kinds (doorways, ladders, ice, ...) stay plain ground.</summary>
    private static AuthoredSurfaceKind? MapGround(YotdGroundKind kind, (double R, double G, double B)? texture, bool hotIsDeadly) =>
        kind.Type is 0 or 1 ? YearOfTheDragonLevelImport.Map(kind, texture, hotIsDeadly) : null;

    private static Vector3f Clamp(Vector3f v) => new(Math.Clamp(v.X, 0, 16383), Math.Clamp(v.Y, 0, 16383), Math.Clamp(v.Z, 0, 16383));

    /// <summary>Where a texture's picture is written: &lt;folder&gt;/spyro2-&lt;level&gt;-NN.png.</summary>
    public static string PicturePath(string folder, Spyro2Level level, int texture) =>
        Path.GetFullPath(Path.Combine(folder, $"spyro2-{YearOfTheDragonLevelImport.Slug(level.Name)}-{texture:00}.png"));

    private static string StableId(string key) => new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16)).ToString("N");
}
