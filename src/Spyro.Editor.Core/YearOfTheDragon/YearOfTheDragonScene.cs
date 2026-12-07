using System.Security.Cryptography;
using System.Text;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>An object of the shown area with its catalog entry and a marker the editor's view can draw.</summary>
public sealed record YotdSceneObject(YotdAreaObject Object, YearOfTheDragonClass Class, string Label, Moby Marker);

/// <summary>A Year of the Dragon area made viewable: the scene (terrain faces with their pictures, sky colour, start), the
/// decoded area, its objects and a short report.</summary>
public sealed record YotdSceneResult(SceneDocument Scene, YearOfTheDragonAreaData Data, IReadOnlyList<YotdSceneObject> Objects, IReadOnlyList<string> Report)
{
    /// <summary>Each picture file by texture number (the files <see cref="YearOfTheDragonScene.BuildAsync"/> wrote).</summary>
    public IReadOnlyDictionary<int, string> Pictures { get; init; } = new Dictionary<int, string>();
}

/// <summary>Builds a read-only view of a Year of the Dragon area (a level's main area or one of its sub-areas) as a
/// <see cref="SceneDocument"/>, the way the Spyro 2 tab's <see cref="Spyro2Scene"/> builds Spyro 2's: every near face
/// whose corners make a face becomes an <see cref="AuthoredSurface"/> (editor units, near and far corner colours, its
/// sector, two-sided and reversed flags) textured with a 64x64 PNG picture of its texture's four close-up quarters; sink
/// and hot ground and swimmable water from the collision show as water, lava or ooze; sectors keep their own distant
/// meshes; objects come as markers. The scene is for viewing (<see cref="SceneDocument.ViewOnlyGame"/>): Create BIN
/// refuses it.</summary>
public static class YearOfTheDragonScene
{
    public const string GameName = "Spyro: Year of the Dragon";

    public static async Task<YotdSceneResult> BuildAsync(YearOfTheDragonAreaData data, string pictureFolder, CancellationToken token = default)
    {
        var area = data.Area;
        var (pieces, empty, repaired, duplicate, collinear) = YearOfTheDragonLevelImport.Pieces(data.Sectors);
        var use = pieces.GroupBy(p => p.Texture).ToDictionary(g => g.Key, g => g.Count());
        // See-through textures (water, glass, ice) with their texels' alpha: the view shows the face's own shade where
        // the game draws nothing, instead of black.
        var pictures = use.Keys.Order().ToDictionary(t => t, t => data.Textures[t].SeeThrough ? data.SeeThroughPicture(t) : data.Picture(t));
        var average = pictures.ToDictionary(p => p.Key, p => (R: p.Value.Average(c => c.R), G: p.Value.Average(c => c.G), B: p.Value.Average(c => c.B)));
        var options = new YearOfTheDragonImportOptions { PictureFolder = pictureFolder, HotGroundIsDeadly = false, WaterCostsALife = true };
        var (kindCounts, _, _) = YearOfTheDragonLevelImport.AssignKinds(data.Collision, data.GroundKinds, pieces, average, options, MapGround);
        token.ThrowIfCancellationRequested();

        // The level's textures are shared by its areas: one picture file per texture for the whole level.
        Directory.CreateDirectory(pictureFolder);
        Dictionary<int, string> files = [];
        foreach (var (t, picture) in pictures)
        {
            string path = PicturePath(pictureFolder, area.Level, t, data.Textures[t].SeeThrough);
            if (!File.Exists(path)) await TerrainTexturePngWriter.WriteRgbaAsync(path, 64, 64, picture, token);
            files[t] = path;
        }

        var surfaces = pieces.Select(p => new AuthoredSurface(StableId($"yotd:{area.Level.Index}:{area.Number}:{p.Sector}:{p.Index}"), p.Points, p.Near[0],
            new AuthoredMaterial(area.Level.WadEntry, p.Texture) { Image = files[p.Texture], SeeThrough = data.Textures[p.Texture].SeeThrough ? data.Textures[p.Texture].Blend : null }, p.Near, p.Far)
            { Kind = p.Kind, Sector = p.Sector, TwoSided = p.TwoSided, FrontReversed = p.FrontReversed }).ToList();
        var far = data.Sectors.Where(s => s.Far != null && pieces.Any(p => p.Sector == s.Number)).Select(s => s.Far!).ToList();
        var objects = data.Objects.Select(o => new YotdSceneObject(o, YearOfTheDragonClasses.Find(o.Class), YearOfTheDragonClasses.Label(o), Marker(area, o))).ToList();
        var doc = SceneDocument.New(area.Level.SpyroName) with
        {
            Id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"yotd-scene:{area.Level.Index}:{area.Number}:{area.Level.EntrySha256}")).AsSpan(0, 16)).ToString("N"),
            Surfaces = surfaces, FarMeshes = far, Spawn = Clamp(data.Start), Heading = data.StartHeading & 0xFF,
            SkyColor = data.SkyBackground ?? new ColorRgba(80, 128, 112),
            GemSpots = [.. data.Objects.Where(o => YearOfTheDragonClasses.Find(o.Class).Kind == "gem").Select(o => o.Position)], ViewOnlyGame = GameName,
        };
        doc.Validate();
        List<string> report =
        [
            $"{area.Name} ({YearOfTheDragonAreas.KindWords(area.Level)} of {YearOfTheDragonAreas.Homeworld(area.Level)}): {surfaces.Count} faces from {data.Sectors.Sum(s => s.NearFaces.Count)} " +
                $"({repaired} repaired triangles, {empty} empty, {duplicate} duplicate and {collinear} flat faces left out) in {data.Sectors.Count} sectors, {far.Count} distant meshes",
            $"textures: {data.Textures.Count} ({use.Count} used); collision: {data.Collision.Count} triangles; ground kinds: {string.Join(", ", data.GroundKinds.Select(k => k.Label))}",
            $"ground shown: {(kindCounts.Count == 0 ? "none" : string.Join(", ", kindCounts.Select(k => $"{k.Value} {k.Key}")))}",
            $"objects: {objects.Count} ({objects.Count(o => o.Class.Known)} of a named class); models: {data.Models.Count(m => m.Slot > 0)}",
            $"start: ({data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0}) heading {data.StartHeading}; sky colour " +
                (data.SkyBackground is { } sky ? $"({sky.R},{sky.G},{sky.B})" : "none found"),
        ];
        return new(doc, data, objects, report) { Pictures = files };
    }

    /// <summary>The marker the editor's view draws for an object.</summary>
    public static Moby Marker(YearOfTheDragonArea area, YotdAreaObject o)
    {
        string label = YearOfTheDragonClasses.Label(o);
        return new()
        {
            Index = o.Index, TrueIndex = o.Index, Position = o.Position, OriginalPosition = o.Position, Type = o.Class, OriginalType = o.Class,
            YawByte = o.Heading, OriginalYawByte = o.Heading, Label = label, OriginalLabel = label, CandidateKind = YearOfTheDragonClasses.Find(o.Class).Kind,
            UniversalPlacementId = StableId($"yotd-object:{area.Level.Index}:{area.Number}:{o.Index}"),
        };
    }

    /// <summary>Ground shown in the view: sink ground (type 0) and hot ground (type 1) as the importer maps them.</summary>
    private static AuthoredSurfaceKind? MapGround(YotdGroundKind kind, (double R, double G, double B)? texture, bool hotIsDeadly) =>
        kind.Type is 0 or 1 ? YearOfTheDragonLevelImport.Map(kind, texture, hotIsDeadly) : null;

    private static Vector3f Clamp(Vector3f v) => new(Math.Clamp(v.X, 0, 16383), Math.Clamp(v.Y, 0, 16383), Math.Clamp(v.Z, 0, 16383));

    /// <summary>Where a texture's picture is written: &lt;folder&gt;/yotd-&lt;level&gt;-NN.png (shared by the level's areas).</summary>
    public static string PicturePath(string folder, YearOfTheDragonLevel level, int texture, bool seeThrough = false) =>
        Path.GetFullPath(Path.Combine(folder, $"yotd-{YearOfTheDragonLevelImport.Slug(level.Name)}-{texture:00}{(seeThrough ? "-see-through" : "")}.png"));

    private static string StableId(string key) => new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16)).ToString("N");
}
