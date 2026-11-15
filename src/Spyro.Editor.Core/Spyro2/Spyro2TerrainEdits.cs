using System.Text.Json.Serialization;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What a tile of Spyro 2 ground is to Spyro. <see cref="Water"/> is the game's swimmable water (the collision's
/// water bit); the others are ground kinds of the level's kind list (block 4), added to the list when the level lacks
/// them: <see cref="Sink"/> sinking ground as Shady Oasis's quicksand and Crystal Glacier's (type 0), <see cref="DeadlySink"/>
/// Mystic Marsh's deadly kind (type 0, first parameter 1), <see cref="Hot"/> ground that burns as Magma Cone's lava
/// (type 1), <see cref="Ice"/> slippery ground as Colossus's rink (type 4). <see cref="LevelKind"/> is one of the level's
/// own kinds by its number (doorways, triggers, ...). <see cref="Solid"/> is plain ground.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Spyro2Ground>))]
public enum Spyro2Ground { Solid, Water, Sink, DeadlySink, Hot, Ice, LevelKind }

/// <summary>A moved near-mesh vertex: <see cref="Sector"/> and <see cref="Vertex"/> (its number in the sector's near
/// vertex table, shared by every face of the sector that uses it) and its new place in editor units (the game's world
/// units / 16). The writer stores x and y in whole units and z in the sector's height steps (2 units, or a quarter unit
/// in finely stepped sectors).</summary>
public sealed class Spyro2VertexMove
{
    public int Sector { get; set; }
    public int Vertex { get; set; }
    public Vector3f Position { get; set; }
}

/// <summary>A near face painted with another texture of the level (<see cref="Texture"/>: its number in the level's
/// texture list).</summary>
public sealed class Spyro2FacePaint
{
    public int Sector { get; set; }
    public int Face { get; set; }
    public int Texture { get; set; }
}

/// <summary>What a near face's ground is to Spyro (<see cref="Spyro2Ground"/>; <see cref="LevelKind"/> with
/// <see cref="Spyro2Ground.LevelKind"/>).</summary>
public sealed class Spyro2FaceGround
{
    public int Sector { get; set; }
    public int Face { get; set; }
    public Spyro2Ground Ground { get; set; }
    public int? LevelKind { get; set; }
}

/// <summary>One Spyro 2 level's ground (terrain) edits, kept in <see cref="Spyro2LevelEdits.Terrain"/> and so in the
/// project's spyro2-edits.json. Everything is keyed by the release level's own numbering (sector, near vertex, near
/// face), which the writer never changes, so the edits stay valid when the level is read again. The scene's faces
/// (<see cref="Spyro2Scene"/>: one <see cref="Editing.AuthoredSurface"/> per near face) map onto these keys through
/// <see cref="Spyro2TerrainMap"/>; the helpers taking a map turn "this corner of this face went there" into edits.</summary>
public sealed class Spyro2TerrainEdits
{
    public List<Spyro2VertexMove> Vertices { get; set; } = [];
    public List<Spyro2FacePaint> Paints { get; set; } = [];
    public List<Spyro2FaceGround> Grounds { get; set; } = [];

    [JsonIgnore] public bool IsEmpty => Vertices.Count == 0 && Paints.Count == 0 && Grounds.Count == 0;

    // ---- by the game's numbering ----

    /// <summary>Moves near vertex <paramref name="vertex"/> of <paramref name="sector"/> (replacing an earlier move).</summary>
    public void MoveVertex(int sector, int vertex, Vector3f position)
    {
        if (sector < 0 || vertex < 0) throw new ArgumentOutOfRangeException(nameof(vertex));
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z)) throw new ArgumentException("A ground corner needs a place.", nameof(position));
        var move = Vertices.FirstOrDefault(v => v.Sector == sector && v.Vertex == vertex);
        if (move is null) Vertices.Add(new Spyro2VertexMove { Sector = sector, Vertex = vertex, Position = position });
        else move.Position = position;
    }

    /// <summary>The moved place of a vertex, or null when it keeps the release's.</summary>
    public Vector3f? Moved(int sector, int vertex) => Vertices.FirstOrDefault(v => v.Sector == sector && v.Vertex == vertex)?.Position;

    public void Paint(int sector, int face, int texture)
    {
        if (sector < 0 || face < 0) throw new ArgumentOutOfRangeException(nameof(face));
        if (texture is < 0 or > 127) throw new ArgumentOutOfRangeException(nameof(texture), "A Spyro 2 level has at most 128 textures.");
        var paint = Paints.FirstOrDefault(p => p.Sector == sector && p.Face == face);
        if (paint is null) Paints.Add(new Spyro2FacePaint { Sector = sector, Face = face, Texture = texture });
        else paint.Texture = texture;
    }

    public void SetGround(int sector, int face, Spyro2Ground ground, int? levelKind = null)
    {
        if (sector < 0 || face < 0) throw new ArgumentOutOfRangeException(nameof(face));
        if (ground == Spyro2Ground.LevelKind && levelKind is not (>= 0 and < 63)) throw new ArgumentOutOfRangeException(nameof(levelKind), "Name the level's ground kind (0-62).");
        var edit = Grounds.FirstOrDefault(g => g.Sector == sector && g.Face == face);
        if (edit is null) Grounds.Add(edit = new Spyro2FaceGround { Sector = sector, Face = face });
        edit.Ground = ground; edit.LevelKind = ground == Spyro2Ground.LevelKind ? levelKind : null;
    }

    /// <summary>Puts a face's texture and ground back as the release has them (its corners are vertices, restored with
    /// <see cref="RestoreVertex"/> or <see cref="RestoreSurface"/>).</summary>
    public void RestoreFace(int sector, int face)
    {
        Paints.RemoveAll(p => p.Sector == sector && p.Face == face);
        Grounds.RemoveAll(g => g.Sector == sector && g.Face == face);
    }

    public void RestoreVertex(int sector, int vertex) => Vertices.RemoveAll(v => v.Sector == sector && v.Vertex == vertex);

    /// <summary>The whole level's ground as the release has it.</summary>
    public void RestoreAll() { Vertices.Clear(); Paints.Clear(); Grounds.Clear(); }

    // ---- from the editor's view (Spyro2Scene's faces) ----

    /// <summary>Moves corner <paramref name="corner"/> of the view's face <paramref name="surfaceId"/> to
    /// <paramref name="position"/>. With <paramref name="weld"/> every near vertex standing where that corner stood (in
    /// any sector) moves with it, so the ground stays closed along sector seams; without it only the face's own vertex
    /// (which the faces of its sector that share it follow).</summary>
    public void MoveCorner(Spyro2TerrainMap map, string surfaceId, int corner, Vector3f position, bool weld = true)
    {
        var (sector, vertex) = map.Corner(surfaceId, corner);
        foreach (var (s, v) in weld ? map.Coincident(sector, vertex) : [(sector, vertex)]) MoveVertex(s, v, position);
    }

    /// <summary>Moves a vertex (and with <paramref name="weld"/> every vertex at its place) by an offset from where the
    /// edits have it now.</summary>
    public void Nudge(Spyro2TerrainMap map, int sector, int vertex, Vector3f offset, bool weld = true)
    {
        var now = Moved(sector, vertex) ?? map.Position(sector, vertex);
        var to = new Vector3f(now.X + offset.X, now.Y + offset.Y, now.Z + offset.Z);
        foreach (var (s, v) in weld ? map.Coincident(sector, vertex) : [(sector, vertex)]) MoveVertex(s, v, to);
    }

    /// <summary>Moves a whole view face (all its corners) by an offset (Shift-drag of a tile: its height).</summary>
    public void MoveSurface(Spyro2TerrainMap map, string surfaceId, Vector3f offset, bool weld = true)
    {
        var corners = map.Corners(surfaceId);
        var targets = corners.SelectMany(c => weld ? map.Coincident(c.Sector, c.Vertex) : [c]).Distinct().ToList();
        foreach (var (s, v) in targets)
        {
            var now = Moved(s, v) ?? map.Position(s, v);
            MoveVertex(s, v, new(now.X + offset.X, now.Y + offset.Y, now.Z + offset.Z));
        }
    }

    public void PaintSurface(Spyro2TerrainMap map, string surfaceId, int texture)
    {
        var (sector, face) = map.Face(surfaceId);
        Paint(sector, face, texture);
    }

    public void SetSurfaceGround(Spyro2TerrainMap map, string surfaceId, Spyro2Ground ground, int? levelKind = null)
    {
        var (sector, face) = map.Face(surfaceId);
        SetGround(sector, face, ground, levelKind);
    }

    /// <summary>Puts a view face back as the release has it: its texture, its ground and its corners (with
    /// <paramref name="corners"/>; the vertices standing where its corners stood too, so seams stay closed).</summary>
    public void RestoreSurface(Spyro2TerrainMap map, string surfaceId, bool corners = true)
    {
        var (sector, face) = map.Face(surfaceId);
        RestoreFace(sector, face);
        if (!corners) return;
        foreach (var c in map.Corners(surfaceId))
            foreach (var (s, v) in map.Coincident(c.Sector, c.Vertex)) RestoreVertex(s, v);
    }

    /// <summary>A ground brush over the vertices whose place (as edited) lies within <paramref name="radius"/> editor
    /// units of <paramref name="centre"/> across (x, y) and no further than that above or below it (so a cliff top or a
    /// ledge over the brushed ground is left alone; <paramref name="centre"/> is the picked point on the ground),
    /// weighted by a smooth falloff (1 at the centre, 0 at the edge):
    /// <list type="bullet">
    /// <item><see cref="Spyro2Brush.Raise"/> / <see cref="Spyro2Brush.Lower"/>: up or down by
    /// <paramref name="strength"/> units at the centre;</item>
    /// <item><see cref="Spyro2Brush.Smooth"/>: each vertex towards the falloff-weighted mean height of the brushed
    /// vertices, by <paramref name="strength"/> (0-1);</item>
    /// <item><see cref="Spyro2Brush.Flatten"/>: towards <paramref name="centre"/>'s height, by
    /// <paramref name="strength"/> (0-1).</item>
    /// </list>
    /// Only heights change; vertices at one place move together. Returns how many places moved.</summary>
    public int Brush(Spyro2TerrainMap map, Spyro2Brush brush, Vector3f centre, float radius, float strength)
    {
        if (!(radius > 0) || !float.IsFinite(strength)) throw new ArgumentOutOfRangeException(nameof(radius), "A brush needs a size and a strength.");
        var spots = new List<(List<(int Sector, int Vertex)> Group, Vector3f At, float Weight)>();
        foreach (var group in map.Places())
        {
            var (s0, v0) = group[0];
            var at = Moved(s0, v0) ?? map.Position(s0, v0);
            float dx = at.X - centre.X, dy = at.Y - centre.Y, d = MathF.Sqrt(dx * dx + dy * dy);
            if (d >= radius || MathF.Abs(at.Z - centre.Z) > radius) continue;
            float t = d / radius, w = 1 - t * t * (3 - 2 * t);
            if (w > 0) spots.Add((group, at, w));
        }
        if (spots.Count == 0) return 0;
        float mean = spots.Sum(s => s.At.Z * s.Weight) / spots.Sum(s => s.Weight);
        foreach (var (group, at, w) in spots)
        {
            float z = brush switch
            {
                Spyro2Brush.Raise => at.Z + strength * w,
                Spyro2Brush.Lower => at.Z - strength * w,
                Spyro2Brush.Smooth => at.Z + (mean - at.Z) * Math.Clamp(strength, 0, 1) * w,
                Spyro2Brush.Flatten => at.Z + (centre.Z - at.Z) * Math.Clamp(strength, 0, 1) * w,
                _ => at.Z,
            };
            foreach (var (s, v) in group) MoveVertex(s, v, at with { Z = z });
        }
        return spots.Count;
    }

    /// <summary>Drops moves that put a vertex back where the release has it.</summary>
    public void Tidy(Spyro2TerrainMap? map = null)
    {
        if (map is not null) Vertices.RemoveAll(v => map.Has(v.Sector, v.Vertex) && map.Position(v.Sector, v.Vertex) == v.Position);
        Vertices.Sort((a, b) => a.Sector != b.Sector ? a.Sector.CompareTo(b.Sector) : a.Vertex.CompareTo(b.Vertex));
        Paints.Sort((a, b) => a.Sector != b.Sector ? a.Sector.CompareTo(b.Sector) : a.Face.CompareTo(b.Face));
        Grounds.Sort((a, b) => a.Sector != b.Sector ? a.Sector.CompareTo(b.Sector) : a.Face.CompareTo(b.Face));
    }
}

/// <summary>Ground brushes (<see cref="Spyro2TerrainEdits.Brush"/>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Spyro2Brush>))]
public enum Spyro2Brush { Raise, Lower, Smooth, Flatten }
