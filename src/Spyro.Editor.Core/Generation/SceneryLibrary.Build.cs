using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Generation;

/// <summary>What a scenery library is made from: the project's level cache (Spyro the Dragon's levels as the editor read
/// them from the user's disc), the user's original Spyro the Dragon disc (to tell which of a level's textures a built level
/// can carry, for levels the editor has no table of), and the user's Spyro 2 disc. Any may be missing: the library then
/// holds what the others give.</summary>
public sealed record SceneryInputs(string? LevelCache, string? Spyro1Disc, string? Spyro2Disc);

public static class SceneryLibraryMaking
{
    /// <summary>The project's library, made when it has none, when it is of an older version, or when the inputs now give
    /// more than it was made from (a Spyro 2 disc chosen since, levels read since). Null when there is nothing to make it
    /// from. Slow the first time (every level of both games is read): call it off the UI thread.</summary>
    public static SceneryLibrary? LoadOrBuild(string folder, LevelCatalog catalog, SceneryInputs inputs, IProgress<string>? progress = null, CancellationToken token = default)
    {
        var known = SceneryLibrary.Load(folder);
        var spyro1 = SceneryLibrary.Spyro1Sources(catalog, inputs);
        bool spyro2 = inputs.Spyro2Disc is { } d && File.Exists(d);
        if (known != null && spyro1.All(l => known.Spyro1Levels.Contains(l.Key, StringComparer.OrdinalIgnoreCase)) && (!spyro2 || known.Spyro2Levels.Count > 0))
            return known;
        if (spyro1.Count == 0 && !spyro2) return known;
        var made = SceneryLibrary.Build(catalog, inputs, progress, token, out var pictures);
        made.Save(folder, pictures);
        return made;
    }
}

public sealed partial class SceneryLibrary
{
    /// <summary>The Spyro the Dragon levels the inputs can give pieces of: read into the level cache, with a table of the
    /// textures a built level can carry or the original disc to tell them.</summary>
    internal static List<(string Key, string Name, int Wad, string Path)> Spyro1Sources(LevelCatalog catalog, SceneryInputs inputs)
    {
        List<(string, string, int, string)> list = [];
        if (inputs.LevelCache is not { } cache || !Directory.Exists(cache)) return list;
        bool disc = inputs.Spyro1Disc is { } d && File.Exists(d);
        foreach (var level in catalog.Levels.OrderBy(l => l.SourceWadEntry))
        {
            if (level.SourceWadEntry is < 10 or > 78) continue;
            string path = System.IO.Path.Combine(cache, level.Key + "-runtime-scene-editor-overlay.json");
            if (!File.Exists(path)) continue;
            if (!disc && !LevelDnaTable.Static.ContainsKey(level.Key)) continue;
            list.Add((level.Key, level.DisplayName, level.SourceWadEntry, path));
        }
        return list;
    }

    /// <summary>Makes the library from the inputs (<see cref="SceneryLibraryMaking.LoadOrBuild"/> saves it):
    /// <paramref name="pictures"/> gives the Spyro 2 pictures to save with it, by key.</summary>
    public static SceneryLibrary Build(LevelCatalog catalog, SceneryInputs inputs, IProgress<string>? progress, CancellationToken token,
        out Dictionary<string, Rgba32[]> pictures)
    {
        var table = new List<SceneryPicture>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var pieces = new List<SceneryPiece>();
        pictures = [];
        List<string> spyro1Levels = [], spyro2Levels = [];
        foreach (var (key, name, wad, path) in Spyro1Sources(catalog, inputs))
        {
            token.ThrowIfCancellationRequested();
            progress?.Report($"Cutting the scenery out of {name}…");
            GeometryCandidate geometry;
            try { geometry = GeometryOverlayLoader.LoadFirstCandidate(path); }
            catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException) { continue; }
            IReadOnlySet<int> still;
            if (LevelDnaTable.Static.TryGetValue(key, out var ids)) still = ids.ToHashSet();
            else
            {
                // Not the original disc, or the level cannot be read there: the level gives no pieces.
                try { still = NativeStaticTerrainTextureSource.CapturableIds(inputs.Spyro1Disc!, wad); }
                catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or UnauthorizedAccessException) { continue; }
            }
            string textures = System.IO.Path.Combine(inputs.LevelCache!, "terrain-textures", key);
            int Picture(int texture)
            {
                string k = $"s1:{wad}:{texture}";
                if (index.TryGetValue(k, out int at)) return at;
                var average = LevelDna.Average(key, texture) ?? AverageOf(System.IO.Path.Combine(textures, $"{key}-texture-{texture:000}-close.png")) ?? new ColorRgba(128, 128, 128);
                table.Add(new(k, SceneryGame.SpyroTheDragon, key, wad, texture, average));
                return index[k] = table.Count - 1;
            }
            var made = FromSpyro1(key, name, geometry, still, Picture, at => table[at].Average);
            pieces.AddRange(made);
            spyro1Levels.Add(key);
        }
        Spyro2Disc? disc = null;
        if (inputs.Spyro2Disc is { } disc2 && File.Exists(disc2))
        {
            // Not the release this reads (or not readable): no Spyro 2 pieces.
            try { disc = new Spyro2Disc(disc2); global::Spyro.Editor.Core.Spyro2.Spyro2Levels.Read(disc); }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { disc = null; }
        }
        if (disc != null)
        {
            foreach (var level in global::Spyro.Editor.Core.Spyro2.Spyro2Levels.All)
            {
                token.ThrowIfCancellationRequested();
                progress?.Report($"Cutting the scenery out of Spyro 2's {level.Name}…");
                Spyro2LevelData data;
                try { data = Spyro2LevelData.Read(disc, level); }
                catch (InvalidDataException) { continue; }
                var local = new Dictionary<int, Rgba32[]>();
                int Picture(int texture)
                {
                    string k = $"s2:{level.Index}:{texture}";
                    if (index.TryGetValue(k, out int at)) return at;
                    var pixels = local[texture];
                    table.Add(new(k, SceneryGame.Spyro2, level.Name, level.DataEntry, texture, AverageOf(pixels))
                    { File = $"{PictureFolder}/s2-{level.Index:00}-{texture:000}.png" });
                    return index[k] = table.Count - 1;
                }
                bool Usable(int t)
                {
                    if (t < 0 || t >= data.Textures.Count || data.Textures[t].SeeThrough) return false;
                    if (!local.TryGetValue(t, out var p)) local[t] = p = data.Picture(t);
                    return p.Any(c => c.A != 0);
                }
                var made = FromSpyro2(level, data, Usable, Picture, at => table[at].Average);
                foreach (var piece in made)
                    foreach (int t in piece.Faces.Select(f => f.Picture).Distinct())
                        pictures[table[t].Key] = local[table[t].Texture];
                pieces.AddRange(made);
                spyro2Levels.Add(level.Name);
            }
        }
        return new SceneryLibrary { Spyro1Levels = spyro1Levels, Spyro2Levels = spyro2Levels, Pictures = table, Pieces = pieces };
    }

    /// <summary>A Spyro the Dragon level's pieces (from the editor's level cache): <paramref name="still"/> are the textures
    /// a built level can carry; <paramref name="picture"/> gives a texture's place in the library's pictures.</summary>
    internal static List<SceneryPiece> FromSpyro1(string key, string name, GeometryCandidate geometry, IReadOnlySet<int> still, Func<int, int> picture, Func<int, ColorRgba> average)
    {
        var cut = SceneryCutter.Cut(Spyro1Faces(key, geometry), still.Contains);
        return PiecesOf(SceneryGame.SpyroTheDragon, key, name, cut, picture, average, id => $"s1:{key}:{id}");
    }

    /// <summary>A Spyro the Dragon level's faces for the cutter, from the editor's level cache: in a built level's corner
    /// order, solid where the level's collision lies on them; pictures are the level's texture numbers.</summary>
    internal static List<CutFace> Spyro1Faces(string key, GeometryCandidate geometry)
    {
        var source = LevelPropSource.FromGeometry(key, geometry);
        var solid = Spyro1Collision(geometry);
        var faces = new List<CutFace>(source.Faces.Count);
        foreach (var f in source.Faces)
        {
            // The game's own corners start at their texture's bottom left; a built level's at its top right (a triangle:
            // the game's doubled corner is the texture's bottom; a built triangle shows top left, bottom left, bottom right).
            int[] order = f.Corners.Length == 4 ? [2, 3, 0, 1] : [2, 0, 1];
            var corners = order.Select(k => f.Corners[k]).ToArray();
            faces.Add(new(corners, f.TextureId, [.. order.Select(k => f.Near[k])], f.TwoSided, f.Flip, solid(f.Corners)));
        }
        return faces;
    }

    /// <summary>A Spyro 2 level's pieces: its near faces as a built level keeps them (<see cref="YearOfTheDragonLevelImport"/>'s
    /// reading), solid where its own collision lies on them.</summary>
    internal static List<SceneryPiece> FromSpyro2(Spyro2Level level, Spyro2LevelData data, Func<int, bool> usable, Func<int, int> picture, Func<int, ColorRgba> average)
    {
        var (raw, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(data.Sectors);
        var (covered, _) = YearOfTheDragonLevelImport.Cover(data.Collision, raw);
        var faces = raw.Select((p, i) => new CutFace(p.Points, p.Texture, p.Near, p.TwoSided, p.FrontReversed, covered.Contains(i))).ToList();
        // Which way the level's faces look up: most of a level's floor area looks up.
        double sum = 0;
        foreach (var f in faces)
        {
            double up = SceneryCutter.Up(f.Corners, f.FrontReversed);
            if (Math.Abs(up) >= 0.9) sum += Math.Sign(up) * SceneryCutter.Area(f.Corners);
        }
        var cut = SceneryCutter.Cut(faces, usable, sum < 0 ? -1 : 1);
        return PiecesOf(SceneryGame.Spyro2, level.Name, level.Name, cut, picture, average, id => $"s2:{level.Index:00}:{id}");
    }

    private static List<SceneryPiece> PiecesOf(SceneryGame game, string level, string levelName, List<CutPiece> cut, Func<int, int> picture, Func<int, ColorRgba> average, Func<int, string> id)
    {
        var look = SceneryClassifier.LevelLook(game, level);
        var result = new List<SceneryPiece>();
        for (int i = 0; i < cut.Count; i++)
        {
            var c = cut[i];
            var faces = c.Faces.Select(f => new SceneryFace(f.Corners, picture(f.Picture), f.Paint, f.TwoSided, f.FrontReversed, f.Solid)).ToList();
            var m = SceneryClassifier.Measure(c, t => average(picture(t)));
            var reviewed = SceneryReview.Find(game, level, c.At);
            if (SceneryClassifier.Fragment(m) && reviewed == null) continue;
            var kind = reviewed?.Kind ?? SceneryClassifier.Kind(m);
            var looks = SceneryClassifier.Look(look, m) | (reviewed?.Look ?? SceneryLook.None);
            // A tree Spyro could walk through in its own game still has a trunk to bump into here.
            if (reviewed != null && kind is SceneryKind.Tree or SceneryKind.Palm or SceneryKind.DeadTree && !faces.Any(f => f.Solid && f.Corners.Max(v => v.Z) <= 0.45f * c.Height))
                faces = [.. faces.Select(f => f.Corners.Max(v => v.Z) <= 0.45f * c.Height ? f with { Solid = true } : f)];
            result.Add(new(id(i), game, level, levelName, kind, looks, faces, c.Radius, c.Height, c.Trunk, c.Copies, c.At) { Reviewed = reviewed != null });
        }
        return result;
    }

    /// <summary>A Spyro the Dragon level's collision as a test of a face: true when a collision triangle lies on three of its
    /// corners (the game's corners, heights within a unit).</summary>
    private static Func<Vector3f[], bool> Spyro1Collision(GeometryCandidate geometry)
    {
        var set = new HashSet<(int, int, int, int, int, int, int, int, int)>();
        static (int, int, int) P(int x, int y, int z) => (x, y, z);
        foreach (var t in geometry.NativeTerrainOcclusion?.CollisionTriangles ?? [])
        {
            var c = new[] { P(t.P1.X, t.P1.Y, t.P1.Z), P(t.P2.X, t.P2.Y, t.P2.Z), P(t.P3.X, t.P3.Y, t.P3.Z) }.Order().ToArray();
            set.Add((c[0].Item1, c[0].Item2, c[0].Item3, c[1].Item1, c[1].Item2, c[1].Item3, c[2].Item1, c[2].Item2, c[2].Item3));
        }
        return corners =>
        {
            if (set.Count == 0) return true;
            var p = corners.Select(v => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z))).ToArray();
            int[][] tris = p.Length == 4 ? [[0, 1, 2], [0, 2, 3], [1, 2, 3], [0, 1, 3]] : [[0, 1, 2]];
            foreach (var t in tris)
                for (int dz = -1; dz <= 1; dz++)
                {
                    var c = t.Select(k => (p[k].Item1, p[k].Item2, p[k].Item3 + dz)).Order().ToArray();
                    if (set.Contains((c[0].Item1, c[0].Item2, c[0].Item3, c[1].Item1, c[1].Item2, c[1].Item3, c[2].Item1, c[2].Item2, c[2].Item3))) return true;
                }
            return false;
        };
    }

    private static ColorRgba? AverageOf(string png)
    {
        if (!File.Exists(png)) return null;
        try { return AverageOf(PngRgbaImage.ReadRgba(png, out _, out _)); }
        catch (Exception e) when (e is IOException or InvalidDataException) { return null; }
    }

    internal static ColorRgba AverageOf(IReadOnlyList<Rgba32> pixels)
    {
        double r = 0, g = 0, b = 0; int n = 0;
        foreach (var c in pixels) { if (c.A == 0) continue; r += c.R; g += c.G; b += c.B; n++; }
        return n == 0 ? new ColorRgba(128, 128, 128) : new ColorRgba((byte)Math.Round(r / n), (byte)Math.Round(g / n), (byte)Math.Round(b / n));
    }
}
