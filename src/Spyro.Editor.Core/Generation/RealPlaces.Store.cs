using System.IO.Compression;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The reviewed places (<see cref="PlaceTable"/>) as cut from the player's own discs, kept in a file of their own in the
/// scenery library's folder: made when it is missing, of an older table, or when the discs now at hand give more.</summary>
internal static class PlaceStore
{
    public const string FileName = "real-places.bin";
    private const int Mark = 0x43414C50;

    /// <summary>The levels of the table (game, name) the inputs give.</summary>
    private static HashSet<(SceneryGame, string)> Given(LevelCatalog catalog, SceneryInputs inputs)
    {
        var levels = PlaceTable.All.Select(d => (d.Game, d.Level)).Distinct();
        var spyro1 = SceneryLibrary.Spyro1Sources(catalog, inputs).Select(l => l.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool spyro2 = inputs.Spyro2Disc is { } a && File.Exists(a), yotd = inputs.YearOfTheDragonDisc is { } b && File.Exists(b);
        return [.. levels.Where(l => l.Game switch { SceneryGame.Spyro2 => spyro2, SceneryGame.YearOfTheDragon => yotd, _ => spyro1.Contains(l.Level) })];
    }

    /// <summary>Makes the places' file in the library's folder unless it is up to date.</summary>
    public static void Keep(string folder, SceneryLibrary library, LevelCatalog catalog, SceneryInputs inputs, IProgress<string>? progress = null, CancellationToken token = default)
    {
        var given = Given(catalog, inputs);
        if (given.Count == 0 || Made(folder) is { } made && given.IsSubsetOf(made)) return;
        var pictures = new SceneryLibrary.PicturesOf(library);
        var places = new List<RealPlace>();
        var tried = new HashSet<(SceneryGame, string)>();
        foreach (var read in PlaceLevel.All(catalog, inputs, (game, level) => given.Contains((game, level))))
        {
            token.ThrowIfCancellationRequested();
            if (read() is not { } level) continue;
            progress?.Report($"Cutting places out of {level.Name}…");
            tried.Add((level.Game, level.Level));
            places.AddRange(Cut(level, pictures, progress == null ? null : why => progress.Report($"{level.Name}: {why}")));
        }
        // (A level that cannot be read is not asked for again each time.)
        given.UnionWith(tried);
        Save(folder, given, pictures.Library(), places);
    }

    /// <summary>Writes places cut from <paramref name="levels"/> into the library's folder.</summary>
    internal static void Save(string folder, HashSet<(SceneryGame, string)> levels, SceneryLibrary library, List<RealPlace> places)
    {
        string path = Path.Combine(folder, FileName), temp = path + ".tmp";
        using (var w = new BinaryWriter(new GZipStream(File.Create(temp), CompressionLevel.Optimal))) Write(w, levels, library, places);
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>The table's places of one level.</summary>
    public static IEnumerable<RealPlace> Cut(PlaceLevel level, SceneryLibrary.PicturesOf pictures, Action<string>? why = null)
    {
        PlaceFinder? find = null;
        foreach (var def in PlaceTable.All.Where(d => d.Game == level.Game && d.Level == level.Level))
        {
            find ??= new PlaceFinder(level);
            // (Each word says of which place.)
            Action<string>? tell = why == null ? null : w => why($"{def.Name}: {w}");
            if (PlaceCutter.Cut(find, def, tell) is not { } cut) continue;
            if (PlaceCutter.Make(find, def, cut, t => pictures.Of(level, t), t => SceneryLibrary.PicturesOf.Average(level, t), tell) is { } place) yield return place;
        }
    }

    private static HashSet<(SceneryGame, string)>? Made(string folder)
    {
        string path = Path.Combine(folder, FileName);
        if (!File.Exists(path)) return null;
        try
        {
            using var r = new BinaryReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress));
            if (Head(r) is not { } levels) return null;
            // (A picture whose file has gone: the places are cut again, which writes it.)
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                r.ReadString(); r.ReadInt32(); r.ReadString(); r.ReadInt32(); r.ReadInt32(); r.ReadByte(); r.ReadByte(); r.ReadByte();
                if (r.ReadString() is { Length: > 0 } file && !File.Exists(Path.Combine(folder, file))) return null;
            }
            return levels;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    private static HashSet<(SceneryGame, string)>? Head(BinaryReader r)
    {
        if (r.ReadInt32() != Mark || r.ReadInt32() != PlaceTable.Version) return null;
        var levels = new HashSet<(SceneryGame, string)>();
        for (int n = r.ReadInt32(); n > 0; n--) levels.Add(((SceneryGame)r.ReadInt32(), r.ReadString()));
        return levels;
    }

    private static void Write(BinaryWriter w, HashSet<(SceneryGame, string)> levels, SceneryLibrary library, List<RealPlace> places)
    {
        w.Write(Mark); w.Write(PlaceTable.Version);
        w.Write(levels.Count); foreach (var (game, level) in levels.Order()) { w.Write((int)game); w.Write(level); }
        void V(Vector3f v) { w.Write((short)v.X); w.Write((short)v.Y); w.Write((short)v.Z); }
        // (Always in the same order, by game, by the level's place on its disc, by the table, and the pictures as the places come to them:
        // a seed deals from them in turn, so it makes the same level whatever order they were cut in.)
        int Entry(RealPlace p) => p.Pictures.Select(k => library.Pictures[k].Entry).DefaultIfEmpty(0).Min();
        int Row(RealPlace p) => PlaceTable.All.TakeWhile(d => d.Game != p.Game || d.Level != p.Level || d.Name != p.Name).Count();
        places = [.. places.OrderBy(p => (int)p.Game).ThenBy(Entry).ThenBy(Row).ThenBy(p => p.Id, StringComparer.Ordinal)];
        var used = places.SelectMany(p => p.Faces.Select(f => f.Picture).Where(k => k >= 0).Concat(p.Pictures.OrderBy(k => library.Pictures[k].Key, StringComparer.Ordinal))).Distinct().ToList(); var at = used.Select((p, i) => (p, i)).ToDictionary(p => p.p, p => p.i);
        w.Write(used.Count);
        foreach (int k in used)
        {
            var p = library.Pictures[k];
            w.Write(p.Key); w.Write((int)p.Game); w.Write(p.Level); w.Write(p.Entry); w.Write(p.Texture); w.Write(p.Average.R); w.Write(p.Average.G); w.Write(p.Average.B); w.Write(p.File ?? "");
        }
        w.Write(places.Count);
        foreach (var p in places)
        {
            w.Write(p.Id); w.Write(p.Name); w.Write((int)p.Game); w.Write(p.Level); w.Write(p.LevelName); w.Write((int)p.Look); w.Write((int)p.Kind); w.Write(p.At.X); w.Write(p.At.Y); w.Write(p.At.Z);
            w.Write(p.Faces.Count);
            foreach (var f in p.Faces)
            {
                w.Write((byte)(f.Corners.Length | (f.TwoSided ? 16 : 0) | (f.FrontReversed ? 32 : 0) | (f.Solid ? 64 : 0))); w.Write((byte)f.Order); w.Write((short)(f.Picture < 0 ? f.Picture : at[f.Picture]));
                foreach (var c in f.Corners) V(c);
                foreach (var c in f.Paint) { w.Write(c.R); w.Write(c.G); w.Write(c.B); }
            }
            w.Write(p.Rim.Length); foreach (var r in p.Rim) { V(r.At); w.Write(r.Floor); w.Write((short)r.FloorZ); w.Write((short)r.Top); }
            w.Write(p.Openings.Count);
            foreach (var o in p.Openings) { w.Write(o.From); w.Write(o.To); w.Write(o.Middle.X); w.Write(o.Middle.Y); w.Write(o.Middle.Z); w.Write(o.Width); w.Write(o.Dx); w.Write(o.Dy); w.Write(o.Front); }
            foreach (var row in p.Through) foreach (bool t in row) w.Write(t);
            w.Write(p.Floor.Length); foreach (var (v, room) in p.Floor) { V(v); w.Write((short)Math.Round(room)); }
            var own = p.Pictures.OrderBy(k => at[k]).ToList();
            w.Write(own.Count); foreach (int k in own) { w.Write(at[k]); w.Write((byte)p.Roles.GetValueOrDefault(k)); w.Write(p.Thumbs.TryGetValue(k, out var t) ? t : new byte[192]); }
        }
    }

    /// <summary>The places kept in the library's folder, their pictures added to the library's (which keep their numbers).</summary>
    public static (IReadOnlyList<SceneryPicture> Pictures, IReadOnlyList<RealPlace> Places) Read(string folder, IReadOnlyList<SceneryPicture> library)
    {
        string path = Path.Combine(folder, FileName);
        if (!File.Exists(path)) return (library, []);
        try
        {
            using var r = new BinaryReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress));
            if (Head(r) == null) return (library, []);
            Vector3f V() => new(r.ReadInt16(), r.ReadInt16(), r.ReadInt16());
            var table = library.ToList(); var known = library.Select((p, i) => (p.Key, i)).ToDictionary(p => p.Key, p => p.i, StringComparer.Ordinal);
            var at = new int[r.ReadInt32()];
            for (int k = 0; k < at.Length; k++)
            {
                string key = r.ReadString(); var game = (SceneryGame)r.ReadInt32(); string level = r.ReadString(); int entry = r.ReadInt32(), texture = r.ReadInt32();
                var average = new ColorRgba(r.ReadByte(), r.ReadByte(), r.ReadByte()); string file = r.ReadString();
                if (known.TryGetValue(key, out at[k])) continue;
                at[k] = known[key] = table.Count; table.Add(new(key, game, level, entry, texture, average) { File = file.Length == 0 ? null : file });
            }
            // (A place without one of its pictures would show another in its stead: it is not offered.)
            var gone = at.Where(k => table[k].File is { } f && !File.Exists(Path.Combine(folder, f))).ToHashSet();
            var places = new RealPlace[r.ReadInt32()];
            for (int i = 0; i < places.Length; i++)
            {
                string id = r.ReadString(), name = r.ReadString(); var game = (SceneryGame)r.ReadInt32(); string level = r.ReadString(), levelName = r.ReadString(); var look = (SceneryLook)r.ReadInt32(); var kind = (PlaceKind)r.ReadInt32();
                var middle = new Vector3f(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var faces = new SceneryFace[r.ReadInt32()];
                for (int k = 0; k < faces.Length; k++)
                {
                    int flags = r.ReadByte(), order = r.ReadByte(), picture = r.ReadInt16(); if (picture >= 0) picture = at[picture];
                    var corners = new Vector3f[flags & 15]; for (int c = 0; c < corners.Length; c++) corners[c] = V();
                    var paint = new ColorRgba[corners.Length]; for (int c = 0; c < paint.Length; c++) paint[c] = new(r.ReadByte(), r.ReadByte(), r.ReadByte());
                    faces[k] = new(corners, picture, paint, (flags & 16) != 0, (flags & 32) != 0, (flags & 64) != 0) { Order = order };
                }
                var rim = new PlaceRim[r.ReadInt32()]; for (int k = 0; k < rim.Length; k++) rim[k] = new(V(), r.ReadBoolean(), r.ReadInt16(), r.ReadInt16());
                var openings = new PlaceOpening[r.ReadInt32()];
                for (int k = 0; k < openings.Length; k++) openings[k] = new(r.ReadInt32(), r.ReadInt32(), new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var through = new bool[openings.Length][]; for (int k = 0; k < through.Length; k++) { through[k] = new bool[openings.Length]; for (int c = 0; c < openings.Length; c++) through[k][c] = r.ReadBoolean(); }
                var floor = new (Vector3f, float)[r.ReadInt32()]; for (int k = 0; k < floor.Length; k++) floor[k] = (V(), r.ReadInt16());
                var thumbs = new Dictionary<int, byte[]>(); var roles = new Dictionary<int, TextureRole>();
                for (int n = r.ReadInt32(); n > 0; n--) { int k = at[r.ReadInt32()]; roles[k] = (TextureRole)r.ReadByte(); thumbs[k] = r.ReadBytes(192); }
                places[i] = new()
                {
                    Id = id, Name = name, Game = game, Level = level, LevelName = levelName, Look = look, Kind = kind, At = middle, Faces = faces, Rim = rim, Openings = openings, Through = through, Floor = floor, Thumbs = thumbs, Roles = roles,
                    Averages = thumbs.Keys.ToDictionary(k => k, k => table[k].Average), Radius = rim.Max(c => MathF.Sqrt(c.At.X * c.At.X + c.At.Y * c.At.Y)),
                };
            }
            return (table, gone.Count == 0 ? places : [.. places.Where(p => !p.Thumbs.Keys.Any(gone.Contains))]);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or IndexOutOfRangeException) { return (library, []); }
    }
}
