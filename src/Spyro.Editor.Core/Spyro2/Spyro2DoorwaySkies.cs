using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Editing;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The sky seen in a homeworld's doorways (found 2026-12-23: a new level behind a doorway still showed the old level's
/// sky there). The game keeps it twice, both apart from the level itself:
/// <list type="bullet">
/// <item><b>the picture in the arch</b>, in the homeworld's own terrain file: a doorway record's sixteenth word is the place of
/// its picture, counted from the doorway table's first word (<see cref="Spyro2Homeworlds.PortalTable"/>). A picture is two flat
/// models in screen places, one after the other, each [corners, place][colours, place][faces, place] (places from the model's
/// start). A corner's word: bits 21-31 the line, 5-20 the column; a face's two words: three corner numbers and three colour
/// numbers of ten bits, the first in bits 20-29, and bit 31 of the second for a face of one colour (drawn at 0x80029708). The
/// first model is a panel of the sky's background colour over the whole screen, the second the level's sky from its middle,
/// looking one way: 340 pixels to the unit across, 0.625 of that down (fitted to the release's pictures: the checks);</item>
/// <item><b>the sky of the flight into the level</b>: WAD entry 5, 22 equal places, one a level, each with the level's own sky
/// block (without its length word) after the same first bytes.</item>
/// </list>
/// A level's own terrain file holds its doorway's picture once more (a table of one), for the moment the level is read over the
/// homeworld. Year of the Dragon keeps all of it the same way (<see cref="YearOfTheDragon.YearOfTheDragonDoorwaySkies"/>).
/// Both are written anew in their own places, never longer, for the new levels of a game made from now on
/// (<see cref="Spyro2NewGround.TintWhole"/>, on the homeworld and on the level); everything else of the two stays byte for
/// byte. A doorway looks to the liveliest side of its new sky (<see cref="View"/>); a sky whose picture does not fit where the
/// old one lay is painted there as an even net of colours.</summary>
internal static class Spyro2DoorwaySkies
{
    public const int FlightEntry = 5, FlightBytes = 0xA000, FlightSkyAt = 0x1F3C;
    public const int Width = 512, Top = 12, Bottom = 228;
    private const int HeaderBytes = 0x18, PanelBytes = 0x3C;
    private const double Across = 340, Down = Across * 0.625;

    /// <summary>The levels of WAD entry 5's places, in order.</summary>
    public static readonly IReadOnlyList<int> FlightLevels = [1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 22, 23, 24, 25, 26];

    /// <summary>Two skies of Year of the Dragon have a background no level shows: Desert Ruins a bright green, the Super Bonus
    /// Round a magenta. Its makers gave the doorways to the two a colour of their own there (read from the release).</summary>
    private static readonly (ColorRgba Background, ColorRgba Doorway)[] DoorwayColours = [(new(29, 255, 148), new(134, 187, 254)), (new(209, 12, 221), new(151, 79, 255))];

    /// <summary>A sky as doorways and flights show it: with the makers' colour under it where the sky's own is not for showing
    /// (its background and the corners of that colour; the same length), else as it is.</summary>
    internal static Spyro2SkyData Outside(Spyro2SkyData sky)
    {
        foreach (var (background, doorway) in DoorwayColours)
        {
            if (sky.Background.R != background.R || sky.Background.G != background.G || sky.Background.B != background.B) continue;
            byte[] block = (byte[])sky.Block.Clone();
            void Take(int at)
            {
                if (block[at] == background.R && block[at + 1] == background.G && block[at + 2] == background.B) (block[at], block[at + 1], block[at + 2]) = (doorway.R, doorway.G, doorway.B);
            }
            Take(4);
            for (int k = 0; k < I32(block, 8); k++)
            {
                int part = 4 + I32(block, 12 + 4 * k), colours = part + Spyro2Sky.PartHeaderBytes + 4 * block[part + 12];
                for (int c = 0; c < block[part + 13]; c++) Take(colours + 4 * c);
            }
            return Spyro2Sky.Decode(block);
        }
        return sky;
    }

    /// <summary>The pictures of a homeworld's doorways: the level id each doorway leads to, where the picture lies in the terrain
    /// file and its room (up to the next one). Only those laid out as the game's.</summary>
    public static IReadOnlyList<(int LevelId, int At, int Room)> Pictures(byte[] terrain, string name)
    {
        var (skyAt, skyBytes) = Spyro2Sky.Locate(terrain, name);
        return Spyro2Homeworlds.PortalTable(terrain[skyAt..]) is { } table ? Pictures(terrain, skyAt + skyBytes, table.Count) : [];
    }

    /// <summary>The pictures of the doorway table at a place of a terrain file.</summary>
    internal static IReadOnlyList<(int LevelId, int At, int Room)> Pictures(byte[] terrain, int at, int count)
    {
        int length = I32(terrain, at);
        var records = Enumerable.Range(0, count).Select(k => at + 8 + Spyro2Homeworlds.PortalRecordBytes * k)
            .Select(r => (Id: I32(terrain, r + 64) >> 16, Place: I32(terrain, r + 60))).ToList();
        var ends = records.Select(r => r.Place).Append(length).Distinct().Order().ToList();
        List<(int, int, int)> result = [];
        foreach (var (id, place) in records)
        {
            int room = ends.FirstOrDefault(e => e > place) - place;
            if (place < 8 + Spyro2Homeworlds.PortalRecordBytes * count || place % 4 != 0 || room < PanelBytes + HeaderBytes || place + room > length) continue;
            int p = at + place;
            if (I32(terrain, p) != 4 || I32(terrain, p + 4) != HeaderBytes || I32(terrain, p + 8) != 1 || I32(terrain, p + 12) != 0x28 || I32(terrain, p + 16) != 2 || I32(terrain, p + 20) != 0x2C) continue;
            result.Add((id, p, room));
        }
        return result;
    }

    /// <summary>Writes the pictures of the doorways that lead to new skies into a homeworld's data entry, or a level's own copy
    /// of its picture (in place); how many.</summary>
    public static int Write(byte[] entry, string name, Func<int, Spyro2SkyData?> made, Func<int, (int Heading, int Up)>? look = null)
    {
        var file = Spyro2LevelData.Subfile(entry, name)[1];
        return Write(entry, file.Offset, Pictures(entry.AsSpan(file.Offset, file.Size).ToArray(), name), made, look);
    }

    /// <summary>Writes the pictures that show new skies, their places counted from <paramref name="start"/>; how many.</summary>
    internal static int Write(byte[] entry, int start, IReadOnlyList<(int LevelId, int At, int Room)> pictures, Func<int, Spyro2SkyData?> made, Func<int, (int Heading, int Up)>? look = null)
    {
        int written = 0;
        foreach (var (id, at, room) in pictures)
        {
            if (made(id) is not { } sky) continue;
            byte[] picture = look?.Invoke(id) is { } way ? Picture(sky, way.Heading, way.Up, room - PanelBytes) : Picture(sky, room - PanelBytes);
            var place = entry.AsSpan(start + at, room);
            Colour(place[0x28..], sky.Background);
            place[PanelBytes..].Clear();
            picture.CopyTo(place[PanelBytes..]);
            written++;
        }
        return written;
    }

    /// <summary>Writes a level's new sky into its place in WAD entry 5; false when it has none or the sky is too long for it.</summary>
    public static bool WriteFlight(byte[] flights, int level, byte[] release, byte[] block)
    {
        int slot = FlightLevels.ToList().IndexOf(level);
        return slot >= 0 && WriteFlight(flights, slot * FlightBytes + FlightSkyAt, FlightBytes - FlightSkyAt, release, block);
    }

    /// <summary>Writes a new sky over the release's at a place of the flights' entry; false when another sky lies there or the
    /// new one is too long for it.</summary>
    internal static bool WriteFlight(byte[] flights, int at, int room, byte[] release, byte[] block)
    {
        if (at < 0 || at + room > flights.Length || block.Length - 4 > room || !flights.AsSpan(at, release.Length - 4).SequenceEqual(release.AsSpan(4))) return false;
        flights.AsSpan(at, room).Clear();
        block.AsSpan(4).CopyTo(flights.AsSpan(at));
        return true;
    }

    /// <summary>A new sky's picture: towards its liveliest side (a sun, a moon, bright clouds), or one nearly as lively where the
    /// sky's own triangles fit.</summary>
    internal static byte[] Picture(Spyro2SkyData sky, int room)
    {
        const int up = 3;
        var sides = Enumerable.Range(0, 24).Select(k => 15 * k).Select(h => (Heading: h, Life: Life(sky, h, up))).OrderByDescending(s => s.Life).ThenBy(s => s.Heading).ToList();
        foreach (var (heading, life) in sides.Where(s => s.Life >= 0.7 * sides[0].Life))
            if (Fitting(sky, heading, up, room) is { } drawn) return drawn;
        return Net(sky, sides[0].Heading, up, room);
    }

    /// <summary>How much the colours differ in the middle of the picture looking one way.</summary>
    internal static double Life(Spyro2SkyData sky, int heading, int up)
    {
        var (ahead, right, above) = View(heading, up);
        double n = 0, r = 0, g = 0, b = 0, squares = 0;
        for (int y = Top + 12; y < Bottom; y += 24)
            for (int x = Width / 4 + 16; x < 3 * Width / 4; x += 32)
            {
                var c = Colour(sky, ahead, right, above, x, y);
                n++; r += c.R; g += c.G; b += c.B; squares += c.R * c.R + c.G * c.G + c.B * c.B;
            }
        return squares / n - (r * r + g * g + b * b) / (n * n);
    }

    private static Rgba32 Colour(Spyro2SkyData sky, SkyVector ahead, SkyVector right, SkyVector above, double x, double y)
    {
        var image = _panorama is { } had && ReferenceEquals(had.Sky, sky) ? had.Image : (_panorama = (sky, Spyro2Sky.Render(sky, 512))).Value.Image;
        var (u, v) = SkyDirections.ToUv(ahead + right * ((x - Width / 2.0) / Across) + above * ((120 - y) / Down));
        return image.Pixels[Math.Clamp((int)(v * image.Height), 0, image.Height - 1) * image.Width + Math.Clamp((int)(u * image.Width), 0, image.Width - 1)];
    }

    [ThreadStatic] private static (Spyro2SkyData Sky, SkyImage Image)? _panorama;

    /// <summary>A sky as a doorway's second model, in at most <paramref name="room"/> bytes: its triangles as the game draws them
    /// from its middle, or an even net of its colours when they don't fit.</summary>
    internal static byte[] Picture(Spyro2SkyData sky, int heading, int up, int room) => Fitting(sky, heading, up, room) ?? Net(sky, heading, up, room);

    private static byte[]? Fitting(Spyro2SkyData sky, int heading, int up, int room)
    {
        var (ahead, right, above) = View(heading, up);
        // (Colours a few steps apart are one where the room is short.)
        foreach (int step in new[] { 1, 4, 8 })
            if (Triangles(sky, ahead, right, above, step) is { } drawn && drawn.Length <= room) return drawn;
        return null;
    }

    private static (SkyVector Ahead, SkyVector Right, SkyVector Above) View(int heading, int up)
    {
        double h = heading * Math.PI / 180, p = up * Math.PI / 180;
        return (new(Math.Cos(h) * Math.Cos(p), Math.Sin(h) * Math.Cos(p), Math.Sin(p)), new(Math.Sin(h), -Math.Cos(h), 0),
            new(-Math.Cos(h) * Math.Sin(p), -Math.Sin(h) * Math.Sin(p), Math.Cos(p)));
    }

    private static byte[]? Triangles(Spyro2SkyData sky, SkyVector ahead, SkyVector right, SkyVector above, int step)
    {
        Parts parts = new(step);
        foreach (var t in sky.Triangles)
        {
            (double Near, int X, int Y) Seen(SkyVector v)
            {
                double near = v.Dot(ahead) / 1024;
                return near < 0.1 ? (near, 0, 0) : (near, (int)Math.Round(Width / 2 + Across * v.Dot(right) / 1024 / near), (int)Math.Round(120 - Down * v.Dot(above) / 1024 / near));
            }
            var (a, b, c) = (Seen(t.A), Seen(t.B), Seen(t.C));
            if (a.Near < 0.1 && b.Near < 0.1 && c.Near < 0.1) continue;
            // (One corner behind the viewer: only a sky of a few huge triangles has those near the picture.)
            if (a.Near < 0.1 || b.Near < 0.1 || c.Near < 0.1) { if (Math.Max(a.Near, Math.Max(b.Near, c.Near)) > 0.6) return null; continue; }
            int x0 = Math.Min(a.X, Math.Min(b.X, c.X)), x1 = Math.Max(a.X, Math.Max(b.X, c.X)), y0 = Math.Min(a.Y, Math.Min(b.Y, c.Y)), y1 = Math.Max(a.Y, Math.Max(b.Y, c.Y));
            if (x1 <= 0 || x0 >= Width || y1 <= Top || y0 >= Bottom) continue;
            if (x1 - x0 > 1000 || y1 - y0 > 500 || y0 < -1000 || y1 > 1000) return null; // the console draws nothing larger
            int area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
            if (area == 0 || Beside(a, b, c, area) || Beside(b, c, a, area) || Beside(c, a, b, area)) continue;
            if (!parts.Face((a.X, a.Y), (b.X, b.Y), (c.X, c.Y), t.ColorA, t.ColorB, t.ColorC)) return null;
        }
        return parts.Bytes();

        // The whole screen lies on the outer side of an edge.
        static bool Beside((double, int X, int Y) p, (double, int X, int Y) q, (double, int, int) _, int area) =>
            new[] { (0, Top), (Width, Top), (0, Bottom), (Width, Bottom) }.All(s => Math.Sign((long)(q.X - p.X) * (s.Item2 - p.Y) - (long)(s.Item1 - p.X) * (q.Y - p.Y)) != Math.Sign(area));
    }

    /// <summary>A sky as an even net of its colours over the whole screen, as fine as <paramref name="room"/> bytes allow.</summary>
    internal static byte[] Net(Spyro2SkyData sky, int heading, int up, int room)
    {
        var (ahead, right, above) = View(heading, up);
        // Twice as many cells across as down; a corner takes a place and a colour (8 bytes), a cell two faces (16).
        int down = 1;
        while (down < 20 && HeaderBytes + 8 * (2 * (down + 1) + 3) * (down + 2) + 16 * (2 * (down + 1) + 2) * (down + 1) <= room) down++;
        int across = 2 * down + 2;
        Rgba32 At(double x, double y)
        {
            // The mean of the sky round the corner, half a cell each way.
            double r = 0, g = 0, b = 0;
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                {
                    var c = Colour(sky, ahead, right, above, x + i * Width / 5.0 / across, y + j * (Bottom - Top) / 5.0 / down);
                    r += c.R; g += c.G; b += c.B;
                }
            return new((byte)Math.Round(r / 25), (byte)Math.Round(g / 25), (byte)Math.Round(b / 25), 255);
        }
        Parts parts = new(1);
        for (int j = 0; j < down; j++)
            for (int i = 0; i < across; i++)
            {
                (int X, int Y) P(int k, int l) => ((i + k) * Width / across, Top + (j + l) * (Bottom - Top) / down);
                var (a, b, c, d) = (P(0, 0), P(1, 0), P(0, 1), P(1, 1));
                var (ca, cb, cc, cd) = (At(a.X, a.Y), At(b.X, b.Y), At(c.X, c.Y), At(d.X, d.Y));
                parts.Face(a, b, c, ca, cb, cc);
                parts.Face(b, d, c, cb, cd, cc);
            }
        return parts.Bytes();
    }

    /// <summary>A model's corners and colours, each kept once, and its faces.</summary>
    private sealed class Parts(int step)
    {
        private readonly List<(int X, int Y)> _corners = [];
        private readonly List<uint> _colours = [];
        private readonly Dictionary<(int, int), int> _corner = [];
        private readonly Dictionary<uint, int> _colour = [];
        private readonly List<(uint, uint)> _faces = [];

        public bool Face((int X, int Y) a, (int X, int Y) b, (int X, int Y) c, Rgba32 ca, Rgba32 cb, Rgba32 cc)
        {
            uint corners = (uint)(Corner(a) << 20 | Corner(b) << 10 | Corner(c)), colours = (uint)(Shade(ca) << 20 | Shade(cb) << 10 | Shade(cc));
            if (ca == cb && cb == cc) colours |= 0x80000000;
            _faces.Add((corners, colours));
            return _corners.Count <= 1023 && _colours.Count <= 1023;
        }

        private int Corner((int, int) p) { if (_corner.TryGetValue(p, out int k)) return k; _corners.Add(p); return _corner[p] = _corners.Count - 1; }
        private int Shade(Rgba32 c)
        {
            int Near(byte v) => Math.Min(255, (v + step / 2) / step * step);
            uint w = (uint)(Near(c.R) | Near(c.G) << 8 | Near(c.B) << 16);
            if (_colour.TryGetValue(w, out int k)) return k;
            _colours.Add(w);
            return _colour[w] = _colours.Count - 1;
        }

        public byte[] Bytes()
        {
            int colours = HeaderBytes + 4 * _corners.Count, faces = colours + 4 * _colours.Count;
            byte[] r = new byte[faces + 8 * _faces.Count];
            foreach (var (k, w) in new[] { _corners.Count, HeaderBytes, _colours.Count, colours, _faces.Count, faces }.Index()) BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4 * k), w);
            for (int k = 0; k < _corners.Count; k++) BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(HeaderBytes + 4 * k), (uint)(_corners[k].Y & 0x7FF) << 21 | (uint)(_corners[k].X & 0xFFFF) << 5);
            for (int k = 0; k < _colours.Count; k++) BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(colours + 4 * k), _colours[k]);
            for (int k = 0; k < _faces.Count; k++) { BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(faces + 8 * k), _faces[k].Item1); BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(faces + 8 * k + 4), _faces[k].Item2); }
            return r;
        }
    }

    /// <summary>The doorways' skies of a built game: every new homeworld's pictures (and the extra homeworld's) and the flights
    /// into the new levels. <paramref name="replaced"/>: the WAD entries as written so far; <paramref name="world"/>: the extra
    /// homeworld's six entries.</summary>
    public static (int Pictures, int Flights) Apply(Spyro2Disc disc, Spyro2Edits edits, IReadOnlyList<Spyro2Level> levels, Dictionary<int, byte[]> replaced, IReadOnlyList<byte[]>? world)
    {
        var places = Spyro2NewWorld.Places(edits.NewWorld);
        Dictionary<int, Spyro2SkyData?> skies = [];
        bool New(Spyro2Level level) => Spyro2LookWriter.Find(edits, level)?.NewGround is { IsEmpty: false, TintWhole: true };
        Spyro2SkyData? Made(Spyro2Level level)
        {
            if (skies.TryGetValue(level.Index, out var had)) return had;
            // The sky as chosen, before its lower half takes the new ground's colour (NativeSkyBelow): the doorway shows no ground.
            var sky = New(level) ? Spyro2Sky.Read(level, Spyro2LookWriter.Entry(disc, level, Spyro2LookWriter.Find(edits, level))) : null;
            return skies[level.Index] = sky is null || sky.Block.AsSpan().SequenceEqual(Spyro2Sky.Read(level, Spyro2Levels.ReadEntry(disc, level)).Block) ? null : Outside(sky);
        }
        Spyro2SkyData? Behind(int id)
        {
            int place = Spyro2NewWorld.Ids.ToList().IndexOf(id);
            if (place >= 0) return place < places.Count ? Made(places[place]) : null;
            return Spyro2Homeworlds.IndexOfId(id) is { } index && index < levels.Count ? Made(levels[index]) : null;
        }
        int pictures = 0, flights = 0;
        foreach (var level in levels.Where(New))
        {
            if (!replaced.TryGetValue(level.DataEntry, out var entry)) continue;
            byte[] own = (byte[])entry.Clone();
            int n = Write(own, level.Name, Behind);
            if (n > 0) { replaced[level.DataEntry] = own; pictures += n; }
        }
        if (world is { Count: > 1 } && places.Count > 0 && New(places[0])) pictures += Write(world[1], places[0].Name, Behind);
        byte[]? all = null;
        foreach (int level in FlightLevels)
        {
            if (Made(levels[level]) is not { } to) continue;
            all ??= (byte[])(replaced.TryGetValue(FlightEntry, out var had) ? had : disc.WadEntry(FlightEntry)).Clone();
            if (WriteFlight(all, level, Spyro2Sky.Read(disc, levels[level]).Block, to.Block)) flights++;
        }
        if (flights > 0) replaced[FlightEntry] = all!;
        return (pictures, flights);
    }

    private static void Colour(Span<byte> at, ColorRgba c) { at[0] = c.R; at[1] = c.G; at[2] = c.B; at[3] = 0; }
    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
}
