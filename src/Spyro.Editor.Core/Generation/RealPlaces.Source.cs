using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Generation;

/// <summary>One whole level of one of the three games as the places cutter reads it: every near face in a built level's
/// corner order with its picture and corner colours, solid where the level's collision lies on it.</summary>
internal sealed class PlaceLevel
{
    public required SceneryGame Game { get; init; }
    /// <summary>As the scenery library names it: a Spyro the Dragon level's key, the others' level name.</summary>
    public required string Level { get; init; }
    public required string Name { get; init; }
    /// <summary>The level's place in its game's list (a Spyro the Dragon level's WAD entry).</summary>
    public required int Index { get; init; }
    public required int Entry { get; init; }
    public required List<CutFace> Faces { get; init; }
    /// <summary>1 when the level's faces look up as <see cref="SceneryCutter.Up"/> reads them, -1 when its game winds them the other way.</summary>
    public required int UpSign { get; init; }
    /// <summary>The textures a built level can carry.</summary>
    public required Func<int, bool> Usable { get; init; }
    /// <summary>A texture's picture (64 by 64); null when it cannot be read.</summary>
    public required Func<int, Rgba32[]?> Pixels { get; init; }
    public string Key => Game switch { SceneryGame.Spyro2 => $"s2:{Index:00}", SceneryGame.YearOfTheDragon => $"s3:{Index:00}", _ => $"s1:{Level}" };
    /// <summary>The level's name in the texture role table.</summary>
    public string RoleKey => Game == SceneryGame.SpyroTheDragon ? Level : (Game == SceneryGame.Spyro2 ? "spyro2:" : "yotd:") + new string([.. Level.Where(char.IsLetterOrDigit)]).ToLowerInvariant();

    /// <summary>Every level the inputs give (Spyro the Dragon's from the editor's level cache, the others from their discs),
    /// each read when asked for; <paramref name="want"/> picks levels by game and name.</summary>
    public static IEnumerable<Func<PlaceLevel?>> All(LevelCatalog catalog, SceneryInputs inputs, Func<SceneryGame, string, bool>? want = null)
    {
        foreach (var (key, name, wad, path) in SceneryLibrary.Spyro1Sources(catalog, inputs))
        {
            if (want != null && !want(SceneryGame.SpyroTheDragon, key)) continue;
            yield return () => Spyro1(inputs, key, name, wad, path);
        }
        Spyro2Disc? disc2 = null;
        if (inputs.Spyro2Disc is { } p2 && File.Exists(p2))
            try { disc2 = new Spyro2Disc(p2); Spyro2Levels.Read(disc2); }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { disc2 = null; }
        if (disc2 != null)
            foreach (var level in Spyro2Levels.All)
                if (want == null || want(SceneryGame.Spyro2, level.Name)) yield return () => Second(disc2, level);
        Music.YearOfTheDragonDisc? disc3 = null;
        if (inputs.YearOfTheDragonDisc is { } p3 && File.Exists(p3))
            try { disc3 = new Music.YearOfTheDragonDisc(p3); YearOfTheDragonLevels.Read(disc3); }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { disc3 = null; }
        if (disc3 != null)
            foreach (var level in YearOfTheDragonLevels.All)
                if (level.Kind is YearOfTheDragonLevelKind.Level or YearOfTheDragonLevelKind.Homeworld && (want == null || want(SceneryGame.YearOfTheDragon, level.Name)))
                    yield return () => Third(disc3, level);
    }

    private static PlaceLevel? Spyro1(SceneryInputs inputs, string key, string name, int wad, string path)
    {
        GeometryCandidate geometry;
        try { geometry = GeometryOverlayLoader.LoadFirstCandidate(path); }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException) { return null; }
        IReadOnlySet<int> still;
        if (LevelDnaTable.Static.TryGetValue(key, out var ids)) still = ids.ToHashSet();
        else
            try { still = NativeStaticTerrainTextureSource.CapturableIds(inputs.Spyro1Disc!, wad); }
            catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or UnauthorizedAccessException) { return null; }
        string textures = System.IO.Path.Combine(inputs.LevelCache!, "terrain-textures", key);
        return new()
        {
            Game = SceneryGame.SpyroTheDragon, Level = key, Name = name, Index = wad, Entry = wad, Faces = SceneryLibrary.Spyro1Faces(key, geometry), UpSign = 1, Usable = still.Contains,
            Pixels = Kept(t => PngRgbaImage.ReadRgba(System.IO.Path.Combine(textures, $"{key}-texture-{t:000}-close.png"), out _, out _)),
        };
    }

    private static PlaceLevel? Second(Spyro2Disc disc, Spyro2Level level)
    {
        Spyro2LevelData data;
        try { data = Spyro2LevelData.Read(disc, level); }
        catch (InvalidDataException) { return null; }
        return Sectors(SceneryGame.Spyro2, level.Name, level.Name, level.Index, level.DataEntry, data.Sectors, data.Collision, data.Textures, data.Picture);
    }

    private static PlaceLevel? Third(Music.YearOfTheDragonDisc disc, YearOfTheDragonLevel level)
    {
        YearOfTheDragonLevelData data;
        try { data = YearOfTheDragonLevelData.Read(disc, level); }
        catch (InvalidDataException) { return null; }
        string name = level.Name.EndsWith(" Home", StringComparison.Ordinal) ? level.Name[..^5] : level.Name;
        return Sectors(SceneryGame.YearOfTheDragon, level.Name, name, level.Index, level.WadEntry, data.Sectors, data.Collision, data.Textures, data.Picture);
    }

    internal static PlaceLevel Sectors(SceneryGame game, string level, string name, int index, int entry, IReadOnlyList<YotdSector> sectors, IReadOnlyList<YotdCollisionTriangle> collision,
        IReadOnlyList<YotdTerrainTexture> textures, Func<int, Rgba32[]> picture)
    {
        var (raw, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(sectors);
        var (covered, _) = YearOfTheDragonLevelImport.Cover(collision, raw);
        var faces = raw.Select((p, i) => new CutFace(p.Points, p.Texture, p.Near, p.TwoSided, p.FrontReversed, covered.Contains(i)) { Order = p.Order }).ToList();
        double sum = 0;
        foreach (var f in faces)
        {
            double up = SceneryCutter.Up(f.Corners, f.FrontReversed);
            if (Math.Abs(up) >= 0.9) sum += Math.Sign(up) * SceneryCutter.Area(f.Corners);
        }
        var pixels = Kept(t => t < 0 || t >= textures.Count ? null : picture(t));
        return new()
        {
            Game = game, Level = level, Name = name, Index = index, Entry = entry, Faces = faces, UpSign = sum < 0 ? -1 : 1, Pixels = pixels,
            Usable = t => t >= 0 && t < textures.Count && !textures[t].SeeThrough && pixels(t) is { } p && p.Any(c => c.A != 0),
        };
    }

    private static Func<int, Rgba32[]?> Kept(Func<int, Rgba32[]?> read)
    {
        var kept = new Dictionary<int, Rgba32[]?>();
        return t =>
        {
            lock (kept)
            {
                if (kept.TryGetValue(t, out var p)) return p;
                try { p = read(t); } catch (Exception e) when (e is IOException or InvalidDataException) { p = null; }
                return kept[t] = p;
            }
        };
    }
}
