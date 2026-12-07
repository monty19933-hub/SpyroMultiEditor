using System.Security.Cryptography;
using System.Text;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>How the editor's view of a Spyro 2 level (<see cref="Spyro2Scene"/>) corresponds to the level's own terrain
/// numbering, for turning what the user does to the view's faces into <see cref="Spyro2TerrainEdits"/>:
/// <list type="bullet">
/// <item>the view makes one <see cref="Editing.AuthoredSurface"/> per near face that draws something, with
/// <see cref="Editing.AuthoredSurface.Id"/> = <see cref="SurfaceId"/>(level, sector, face) and
/// <see cref="Editing.AuthoredSurface.Sector"/> = the sector;</item>
/// <item>its <see cref="Editing.AuthoredSurface.Vertices"/> are the face's drawn corners in order (a triangle leaves out
/// its repeated first corner, a corner equal to the one before it is left out): <see cref="Corner"/> gives the sector's
/// near vertex behind each;</item>
/// <item>a near vertex is shared by the faces of its sector that use it; vertices of other sectors standing at the same
/// place are separate (<see cref="Coincident"/>).</item>
/// </list>
/// Positions are the release's, in editor units, exactly as the game stores them (heights in a sector's steps). The map
/// is the same after any edit (edits never renumber), so the app can keep it for the level.</summary>
public sealed class Spyro2TerrainMap
{
    private readonly Dictionary<string, (int Sector, int Face, int[] Vertices)> _surfaces = new(StringComparer.Ordinal);
    private readonly Vector3f[][] _positions;
    private readonly Dictionary<Vector3f, List<(int Sector, int Vertex)>> _places = [];

    private readonly Spyro2TerrainFile _file;

    public Spyro2Level Level { get; }
    public int TextureCount { get; }
    /// <summary>The grounds the level can be given (<see cref="Spyro2TerrainWriter.Grounds"/>): solid ground and its own
    /// kinds always; water, sinking, burning or icy ground only when the level is made with them.</summary>
    public IReadOnlyList<Spyro2Ground> Grounds { get; }
    /// <summary>The level's ground kinds (block 4) as the release has them: type and parameters.</summary>
    public IReadOnlyList<Spyro2GroundKindRecord> GroundKinds { get; }
    public int SectorCount => _positions.Length;

    private Spyro2TerrainMap(Spyro2Level level, Spyro2TerrainFile file, Spyro2LevelData data)
    {
        Level = level;
        _file = file;
        TextureCount = data.Textures.Count;
        Grounds = Spyro2TerrainWriter.Grounds(file);
        GroundKinds = [.. file.Kinds];
        _positions = [.. file.Sectors.Select(s => s.NearVertices.Select((_, v) => s.Near(v)).ToArray())];
        for (int s = 0; s < file.Sectors.Count; s++)
        {
            for (int v = 0; v < _positions[s].Length; v++)
            {
                if (!_places.TryGetValue(_positions[s][v], out var list)) _places[_positions[s][v]] = list = [];
                list.Add((s, v));
            }
            var sector = file.Sectors[s];
            for (int f = 0; f < sector.NearFaces.Length; f++)
            {
                int[] drawn = data.Sectors[s].NearFaces[f].DrawnCorners();
                if (drawn.Length == 0) continue;
                int[] vi = sector.FaceVertices(f);
                _surfaces[SurfaceId(level, s, f)] = (s, f, [.. drawn.Select(k => vi[k])]);
            }
        }
    }

    /// <summary>The map of a level as the release stores it (read from the user's disc).</summary>
    public static Spyro2TerrainMap Read(Spyro2Disc disc, Spyro2Level level) => FromEntry(level, Spyro2Levels.ReadEntry(disc, level));

    /// <summary>The map of a level's data entry (tests and research; no release check).</summary>
    public static Spyro2TerrainMap FromEntry(Spyro2Level level, byte[] entry)
    {
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        var file = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
        return new(level, file, Spyro2LevelData.Parse(level, entry));
    }

    /// <summary>The view's id for near face <paramref name="face"/> of <paramref name="sector"/> (as
    /// <see cref="Spyro2Scene"/> numbers its faces).</summary>
    public static string SurfaceId(Spyro2Level level, int sector, int face) =>
        new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"spyro2:{level.Index}:{sector}:{face}")).AsSpan(0, 16)).ToString("N");

    public bool Contains(string surfaceId) => _surfaces.ContainsKey(surfaceId);
    public IEnumerable<string> SurfaceIds => _surfaces.Keys;

    private (int Sector, int Face, int[] Vertices) Find(string surfaceId) =>
        _surfaces.TryGetValue(surfaceId, out var s) ? s : throw new ArgumentException($"{Level.Name} has no such ground face in view.", nameof(surfaceId));

    /// <summary>The sector and near face behind a view face.</summary>
    public (int Sector, int Face) Face(string surfaceId) { var s = Find(surfaceId); return (s.Sector, s.Face); }

    /// <summary>The near vertex behind corner <paramref name="corner"/> of a view face.</summary>
    public (int Sector, int Vertex) Corner(string surfaceId, int corner)
    {
        var s = Find(surfaceId);
        if (corner < 0 || corner >= s.Vertices.Length) throw new ArgumentOutOfRangeException(nameof(corner), $"That face has {s.Vertices.Length} corners.");
        return (s.Sector, s.Vertices[corner]);
    }

    /// <summary>Every corner's near vertex, in the view face's corner order.</summary>
    public IReadOnlyList<(int Sector, int Vertex)> Corners(string surfaceId) { var s = Find(surfaceId); return [.. s.Vertices.Select(v => (s.Sector, v))]; }

    public bool Has(int sector, int vertex) => sector >= 0 && sector < _positions.Length && vertex >= 0 && vertex < _positions[sector].Length;

    /// <summary>A near vertex's place in the release (editor units).</summary>
    public Vector3f Position(int sector, int vertex) =>
        Has(sector, vertex) ? _positions[sector][vertex] : throw new ArgumentOutOfRangeException(nameof(vertex), $"{Level.Name} has no ground corner {vertex} in sector {sector}.");

    public int VertexCount(int sector) => _positions[sector].Length;

    /// <summary>The near vertices (any sector) standing where this one stands in the release, itself first.</summary>
    public IReadOnlyList<(int Sector, int Vertex)> Coincident(int sector, int vertex)
    {
        var list = _places[Position(sector, vertex)];
        return [(sector, vertex), .. list.Where(x => x != (sector, vertex))];
    }

    /// <summary>Whether Spyro touches a view face (it has collision triangles): a face without is scenery whose ground
    /// cannot be changed (<see cref="Spyro2TerrainWriter"/> refuses it), only its look.</summary>
    public bool HasGround(string surfaceId) => (_ground ??= Spyro2TerrainWriter.FacesWithGround(_file)).Contains(Face(surfaceId));
    private HashSet<(int Sector, int Face)>? _ground;

    /// <summary>The scene of a level with its edits written (objects and ground), as the game will have it: the view to
    /// show after reopening or after an edit. Its faces keep the release's ids (<see cref="SurfaceId"/>), so this map
    /// still applies. Edits the writer refuses throw <see cref="InvalidDataException"/> with the reason.</summary>
    public static async Task<Spyro2SceneResult> EditedSceneAsync(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits? edits, string pictureFolder, CancellationToken token = default,
        UniversalSourceLibrary? spyro1 = null)
    {
        var data = edits is null || edits.IsEmpty ? Spyro2LevelData.Read(disc, level) : Spyro2Export.Preview(disc, level, edits, spyro1).Level;
        return await Spyro2Scene.BuildAsync(data, pictureFolder, token);
    }

    /// <summary>Every place where near vertices stand in the release, with the vertices there.</summary>
    public IEnumerable<List<(int Sector, int Vertex)>> Places() => _places.Values;
}
