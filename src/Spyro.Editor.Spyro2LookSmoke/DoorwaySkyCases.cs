using System.Buffers.Binary;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The skies in the homeworlds' doorways (<see cref="Spyro2DoorwaySkies"/>): the pictures in the arches and the flights
/// into the levels take a new level's sky, in their own places and nothing else.</summary>
internal static class DoorwaySkyCases
{
    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    private static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    /// <summary>Which way the release's pictures look (degrees from east, and up), found by fitting. (Those of Shady Oasis, Scorch
    /// and Dragon Shores show another sky than the level has.)</summary>
    private static readonly IReadOnlyDictionary<int, (int Heading, int Up)> Looks = new Dictionary<int, (int, int)>
    {
        [1] = (344, 6), [2] = (277, 0), [3] = (345, 0), [4] = (88, 7), [5] = (136, 7), [6] = (24, 7), [7] = (11, 1),
        [10] = (296, 3), [11] = (197, 1), [12] = (201, 8), [13] = (349, 1), [14] = (226, 10), [17] = (127, -8), [18] = (304, 3),
        [19] = (225, 0), [22] = (144, 28), [23] = (180, 3), [24] = (199, -4), [25] = (287, 9), [26] = (219, 2),
    };

    /// <summary>A flat model as the game reads it: its faces (corners and colours) and its bytes.</summary>
    private static (List<((int X, int Y)[] P, (int R, int G, int B)[] C)> Faces, int Bytes) Model(byte[] b, int at)
    {
        (int X, int Y) Corner(uint k) { uint w = U32(b, at + I32(b, at + 4) + 4 * (int)k); return ((short)(w >> 5), (int)w >> 21); }
        (int, int, int) Colour(uint k) { int c = at + I32(b, at + 12) + 4 * (int)k; return (b[c], b[c + 1], b[c + 2]); }
        List<((int, int)[], (int, int, int)[])> faces = [];
        for (int k = 0; k < I32(b, at + 16); k++)
        {
            uint p = U32(b, at + I32(b, at + 20) + 8 * k), c = U32(b, at + I32(b, at + 20) + 8 * k + 4);
            if ((c & 0x80000000) != 0) { uint one = c >> 20 & 1023; c = one << 20 | one << 10 | one; }
            faces.Add(([Corner(p >> 20 & 1023), Corner(p >> 10 & 1023), Corner(p & 1023)], [Colour(c >> 20 & 1023), Colour(c >> 10 & 1023), Colour(c & 1023)]));
        }
        return (faces, I32(b, at + 20) + 8 * I32(b, at + 16));
    }

    /// <summary>What the picture shows at a place of the screen: the last face drawn over it, or null.</summary>
    private static (double R, double G, double B)? Seen(List<((int X, int Y)[] P, (int R, int G, int B)[] C)> faces, double x, double y)
    {
        for (int k = faces.Count - 1; k >= 0; k--)
        {
            var (p, c) = faces[k];
            double d = (p[1].Y - p[2].Y) * (double)(p[0].X - p[2].X) + (p[2].X - p[1].X) * (double)(p[0].Y - p[2].Y);
            if (d == 0) continue;
            double u = ((p[1].Y - p[2].Y) * (x - p[2].X) + (p[2].X - p[1].X) * (y - p[2].Y)) / d, v = ((p[2].Y - p[0].Y) * (x - p[2].X) + (p[0].X - p[2].X) * (y - p[2].Y)) / d, w = 1 - u - v;
            if (u >= 0 && v >= 0 && w >= 0) return (u * c[0].R + v * c[1].R + w * c[2].R, u * c[0].G + v * c[1].G + w * c[2].G, u * c[0].B + v * c[1].B + w * c[2].B);
        }
        return null;
    }

    private static byte[] Words(params int[] words) { byte[] b = new byte[4 * words.Length]; for (int k = 0; k < words.Length; k++) BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(4 * k), words[k]); return b; }

    /// <summary>A doorway table with a picture for each level id, each with <paramref name="rooms"/> bytes.</summary>
    private static byte[] Table(int[] ids, int[] rooms)
    {
        byte[] panel = [.. Words(4, 0x18, 1, 0x28, 2, 0x2C), .. Words(0x01800000, 0x01804000, 0x1C800000, 0x1C804000), 9, 8, 7, 0, .. Words(0x402, unchecked((int)0x80000000), 0x100803, unchecked((int)0x80000000))];
        List<byte> records = [], pictures = [];
        int at = 8 + 68 * ids.Length;
        for (int k = 0; k < ids.Length; k++)
        {
            records.AddRange(Words([.. Enumerable.Range(0, 15).Select(n => 100 * k + n), at + pictures.Count, ids[k] << 16 | 5]));
            byte[] own = new byte[rooms[k]];
            panel.CopyTo(own, 0); own.AsSpan(panel.Length).Fill(0x33);
            Words(0, 0x18, 0, 0x18, 0, 0x18).CopyTo(own, panel.Length);
            pictures.AddRange(own);
        }
        return [.. Words(8 + records.Count + pictures.Count, ids.Length), .. records, .. pictures];
    }

    public static void Free(Action<bool, string> check, Func<uint, int, byte[]> sky, Func<byte[], byte[], byte[]> entryWith)
    {
        var level = Spyro2Levels.All[0];
        byte[] own = sky(0x00302010, 0), other = sky(0x00605040, 3);
        var made = Spyro2Sky.Decode(other);
        byte[] entry = entryWith(own, Table([11, 12], [2000, 816]));
        var file = Spyro2LevelData.Subfile(entry, level.Name)[1];
        var pictures = Spyro2DoorwaySkies.Pictures(entry.AsSpan(file.Offset, file.Size).ToArray(), level.Name);
        check(pictures.Select(p => (p.LevelId, p.Room)).SequenceEqual([(11, 2000), (12, 816)]), "doorway skies: each doorway's picture and its room");
        byte[] written = (byte[])entry.Clone();
        check(Spyro2DoorwaySkies.Write(written, level.Name, id => id == 12 ? made : null) == 1, "doorway skies: only the doorway of the new level");
        int at = file.Offset + pictures[1].At, end = at + pictures[1].Room;
        check(written.AsSpan(0, at + 0x28).SequenceEqual(entry.AsSpan(0, at + 0x28)) && written.AsSpan(end).SequenceEqual(entry.AsSpan(end)), "doorway skies: all else stays byte for byte");
        check(written.AsSpan(at + 0x28, 4).SequenceEqual(new byte[] { 0x40, 0x50, 0x60, 0 }) && written.AsSpan(at + 0x2C, 0x10).SequenceEqual(entry.AsSpan(at + 0x2C, 0x10)), "doorway skies: the panel takes the new sky's background");
        var (faces, bytes) = Model(written, at + 0x3C);
        check(faces.Count > 0 && bytes <= 816 - 0x3C && written.AsSpan(at + 0x3C + bytes, 816 - 0x3C - bytes).IndexOfAnyExcept((byte)0) < 0, "doorway skies: the picture lies in the old one's room, zeros after it");
        // The synthetic sky's first part: up, east, north, west; looking east and up a little, the triangle up-east-north fills the left.
        var east = Model(Spyro2DoorwaySkies.Picture(made, 45, 20, 100_000), 0).Faces;
        check(Seen(east, 256, 60) is { } middle && Math.Abs(middle.R + middle.G + middle.B - 300) < 3, "doorway skies: the sky's own triangles, their colours blended");
        // A new sky is seen from its liveliest side.
        double best = Enumerable.Range(0, 24).Max(k => Spyro2DoorwaySkies.Life(made, 15 * k, 3));
        check(best > 0 && Enumerable.Range(0, 24).Any(k => Spyro2DoorwaySkies.Life(made, 15 * k, 3) >= 0.7 * best && Spyro2DoorwaySkies.Picture(made, 15 * k, 3, 100_000).AsSpan().SequenceEqual(Spyro2DoorwaySkies.Picture(made, 100_000))), "doorway skies: a new sky shows its liveliest side");
        // Too little room: an even net over the whole screen.
        foreach (int room in new[] { 756, 2000, 8000 })
        {
            var net = Spyro2DoorwaySkies.Net(made, 45, 20, room);
            var cells = Model(net, 0).Faces;
            double area = cells.Sum(f => Math.Abs((f.P[1].X - f.P[0].X) * (f.P[2].Y - f.P[0].Y) - (f.P[2].X - f.P[0].X) * (f.P[1].Y - f.P[0].Y)) / 2.0);
            check(net.Length <= room && area == 512 * 216 && Seen(cells, 256, 60) is { } same && Math.Abs(same.R + same.G + same.B - 300) < 30, $"doorway skies: a net in {room} bytes covers the screen in the sky's colours");
        }
        // A sky whose background is not for showing: the makers' colour in the arch and in the flight, all else as it was.
        byte[] green = sky(0x94FF1D, 24);
        var (shown, plain) = (Spyro2DoorwaySkies.Outside(Spyro2Sky.Decode(green)), Spyro2Sky.Decode(other));
        check(shown.Block.Length == green.Length && shown.Block.AsSpan(4, 3).SequenceEqual(new byte[] { 134, 187, 254 }) && shown.Block.Where((v, i) => v != green[i]).Count() % 3 == 0 && shown.Block.AsSpan(8, 8).SequenceEqual(green.AsSpan(8, 8)),
            "doorway skies: a background no level shows takes the makers' doorway colour");
        check(ReferenceEquals(Spyro2DoorwaySkies.Outside(plain), plain), "doorway skies: every other sky is shown as it is");
        // The flight's copy.
        byte[] flights = new byte[22 * Spyro2DoorwaySkies.FlightBytes];
        flights.AsSpan().Fill(0x77);
        int slot = 7 * Spyro2DoorwaySkies.FlightBytes + Spyro2DoorwaySkies.FlightSkyAt; // level 10's
        own.AsSpan(4).CopyTo(flights.AsSpan(slot));
        byte[] before = (byte[])flights.Clone();
        check(!Spyro2DoorwaySkies.WriteFlight(flights, 9, own, other) && !Spyro2DoorwaySkies.WriteFlight(flights, 11, own, other) && !Spyro2DoorwaySkies.WriteFlight(flights, 10, own, new byte[0xA000]) && flights.AsSpan().SequenceEqual(before),
            "doorway skies: no place, another sky there or too long: the flights stay");
        check(Spyro2DoorwaySkies.WriteFlight(flights, 10, own, other) && flights.AsSpan(slot, other.Length - 4).SequenceEqual(other.AsSpan(4)) && flights.AsSpan(0, slot).SequenceEqual(before.AsSpan(0, slot))
            && flights.AsSpan(8 * Spyro2DoorwaySkies.FlightBytes).SequenceEqual(before.AsSpan(8 * Spyro2DoorwaySkies.FlightBytes)), "doorway skies: the flight into the level takes its new sky, in its place");
        // Year of the Dragon's: 28 places, the homeworlds' sky farther in than a level's.
        foreach (var (index, place, sky0) in new[] { (1, 1, YearOfTheDragonDoorwaySkies.FlightSkyAt), (9, 7, YearOfTheDragonDoorwaySkies.HomeSkyAt), (33, 27, YearOfTheDragonDoorwaySkies.FlightSkyAt) })
        {
            const int size = YearOfTheDragonDoorwaySkies.FlightBytes;
            byte[] all = new byte[28 * size];
            all.AsSpan().Fill(0x77);
            own.AsSpan(4).CopyTo(all.AsSpan(place * size + sky0));
            byte[] was = (byte[])all.Clone();
            check(!YearOfTheDragonDoorwaySkies.WriteFlight(all, 8, own, other) && !YearOfTheDragonDoorwaySkies.WriteFlight(all, 2, own, other) && !YearOfTheDragonDoorwaySkies.WriteFlight(all, index, own, new byte[size - sky0 + 8]) && all.AsSpan().SequenceEqual(was),
                $"doorway skies, Year of the Dragon: no place, another sky there or too long: the flights stay ({index})");
            check(YearOfTheDragonDoorwaySkies.WriteFlight(all, index, own, other) && all.AsSpan(place * size + sky0, other.Length - 4).SequenceEqual(other.AsSpan(4)) && all.AsSpan(0, place * size + sky0).SequenceEqual(was.AsSpan(0, place * size + sky0))
                && all.AsSpan((place + 1) * size).SequenceEqual(was.AsSpan((place + 1) * size)), $"doorway skies, Year of the Dragon: the flight into a level takes its new sky, in its place ({index})");
        }
    }

    /// <summary>Year of the Dragon's disc: its doorways' pictures are kept and drawn as Spyro 2's, every level has its own once
    /// more, and WAD entry 96 holds the skies of the flights.</summary>
    public static int YearOfTheDragon(string bin)
    {
        int checks = 0, failed = 0;
        void Check(bool ok, string what) { checks++; if (!ok) { failed++; Console.WriteLine("FAILED: " + what); } }
        var disc = new YearOfTheDragonDisc(bin);
        var levels = YearOfTheDragonLevels.Read(disc);
        Dictionary<int, byte[]> arches = [];
        foreach (var level in levels.OrderBy(l => l.Index % 9 == 0 ? 0 : 1))
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
            var (start, size) = YearOfTheDragonAreaData.Subfiles(entry, level.Name)[1];
            byte[] ground = entry.AsSpan(start, size).ToArray();
            IReadOnlyList<(int LevelId, int At, int Room)> pictures;
            try { pictures = YearOfTheDragonDoorwaySkies.Pictures(ground, level.Name); }
            catch (InvalidDataException) { continue; }
            foreach (var (id, at, room) in pictures)
            {
                byte[] picture = ground.AsSpan(at, room).ToArray();
                if (level.Index % 9 != 0)
                {
                    Check(arches.TryGetValue(id, out var arch) && arch.AsSpan().SequenceEqual(picture) && YearOfTheDragonHomeworlds.IndexOfId(id) == level.Index, $"{level.Name} has its own doorway's picture");
                    continue;
                }
                arches[id] = picture;
                var release = Model(picture, 0x3C);
                // (Most of these end before their room does, with faces nothing points to after them.)
                Check(0x3C + release.Bytes <= room, $"{level.Name}: the picture of doorway {id} lies in its room");
                if (YearOfTheDragonHomeworlds.IndexOfId(id) is not { } to || to >= levels.Count) continue;
                var sky = Spyro2Sky.Decode(YearOfTheDragonSkies.Read(levels[to], YearOfTheDragonLevels.ReadEntry(disc, levels[to])));
                (double R, double G, double B) ground0 = (sky.Background.R, sky.Background.G, sky.Background.B);
                // (The panel under the picture has the sky's background colour, or the makers' own for the two skies whose background is not for showing.)
                var shown = Spyro2DoorwaySkies.Outside(sky);
                if (to is not (5 or 6 or 12 or 15 or 32))
                    Check(picture.AsSpan(0x28, 3).SequenceEqual(new[] { shown.Background.R, shown.Background.G, shown.Background.B }), $"{levels[to].Name}'s doorway has our colour under its sky");
                Check(ReferenceEquals(shown, sky) == (to is not (29 or 36)) && shown.Bytes == sky.Bytes && shown.Triangles.Count == sky.Triangles.Count, $"{levels[to].Name}'s sky is shown {(to is 29 or 36 ? "with the makers' colour under it, no longer than it was" : "as it is")}");
                double Difference(int heading, int up, int step)
                {
                    var ours = Model(Spyro2DoorwaySkies.Picture(sky, heading, up, room - 0x3C), 0);
                    double sum = 0; int n = 0;
                    for (int y = 18; y < 226; y += 13 * step)
                        for (int x = 9; x < 512; x += 19 * step)
                        {
                            var (a, b) = (Seen(release.Faces, x, y) ?? ground0, Seen(ours.Faces, x, y) ?? ground0);
                            sum += (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B)) / 3; n++;
                        }
                    return sum / n;
                }
                var rough = Enumerable.Range(0, 45).SelectMany(h => new[] { -4, 2, 8, 14 }.Select(u => (Heading: 8 * h, Up: u))).OrderBy(l => Difference(l.Heading, l.Up, 3)).Take(3).ToList();
                var best = rough.SelectMany(l => Enumerable.Range(-4, 9).SelectMany(h => Enumerable.Range(-3, 7).Select(u => (Heading: (l.Heading + h + 360) % 360, Up: l.Up + u)))).Distinct().Select(l => (l.Heading, l.Up, D: Difference(l.Heading, l.Up, 2))).MinBy(l => l.D);
                Console.WriteLine($"  doorway {id} to {levels[to].Name}: looks {best.Heading} degrees, {best.Up} up, mean difference {best.D:0.0}");
                // (Five show another sky than the level has: Mushroom and Harbor Speedway, Sheila's Alp, Spooky Swamp, Sgt. Byrd's Base.)
                if (to is not (5 or 6 or 12 or 15 or 32)) Check(best.D < 10, $"{levels[to].Name}'s sky in its doorway is drawn as the game draws it");
            }
        }
        Check(arches.Count == 25, $"the four homeworlds' 25 doorways each have a picture ({arches.Count})");
        byte[] flights = disc.WadEntry(YearOfTheDragonDoorwaySkies.FlightEntry);
        Check(flights.Length == YearOfTheDragonDoorwaySkies.FlightLevels.Count * YearOfTheDragonDoorwaySkies.FlightBytes, "the flights' 28 places");
        foreach (int level in YearOfTheDragonDoorwaySkies.FlightLevels)
        {
            byte[] block = YearOfTheDragonSkies.Read(levels[level], YearOfTheDragonLevels.ReadEntry(disc, levels[level])), again = (byte[])flights.Clone();
            Check(YearOfTheDragonDoorwaySkies.WriteFlight(again, level, block, block) && again.AsSpan().SequenceEqual(flights), $"the flight into {levels[level].Name} has its sky");
        }
        Console.WriteLine(failed == 0 ? $"YOTD_DOORWAY_SKIES_OK checks={checks}" : $"YOTD_DOORWAY_SKIES_FAILED {failed} of {checks}");
        return failed == 0 ? 0 : 1;
    }

    public static void Disc(Action<bool, string> check, Spyro2Disc disc, IReadOnlyList<Spyro2Level> levels)
    {
        int found = 0, copies = 0;
        Dictionary<int, byte[]> arches = [];
        foreach (var home in levels.Where(l => l.IsHomeworld))
        {
            byte[] entry = Spyro2Levels.ReadEntry(disc, home);
            var file = Spyro2LevelData.Subfile(entry, home.Name)[1];
            byte[] terrain = entry.AsSpan(file.Offset, file.Size).ToArray();
            foreach (var (id, at, room) in Spyro2DoorwaySkies.Pictures(terrain, home.Name))
            {
                found++;
                arches[id] = terrain.AsSpan(at, room).ToArray();
                var release = Model(terrain, at + 0x3C);
                check(0x3C + release.Bytes == room, $"{home.Name}: the picture of doorway {id} fills its room");
                int level = Spyro2Homeworlds.IndexOfId(id)!.Value;
                var sky = Spyro2Sky.Read(disc, levels[level]);
                if (!Looks.TryGetValue(level, out var look)) continue;
                // The level's own sky, drawn as a new one is, looks like the game's own picture of it.
                byte[] entryAgain = (byte[])entry.Clone();
                Spyro2DoorwaySkies.Write(entryAgain, home.Name, i => i == id ? sky : null, _ => look);
                var ours = Model(entryAgain, file.Offset + at + 0x3C);
                double sum = 0; int n = 0;
                (double R, double G, double B) ground = (sky.Background.R, sky.Background.G, sky.Background.B);
                for (int y = 18; y < 226; y += 13)
                    for (int x = 9; x < 512; x += 19)
                    {
                        var (a, b) = (Seen(release.Faces, x, y) ?? ground, Seen(ours.Faces, x, y) ?? ground);
                        sum += (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B)) / 3; n++;
                    }
                Console.WriteLine($"  doorway {id} to {levels[level].Name}: the game's {release.Faces.Count} faces, ours {ours.Faces.Count}, mean difference {sum / n:0.0}");
                check(sum / n < 15, $"{levels[level].Name}'s sky in its doorway is drawn as the game draws it");
            }
        }
        check(found == 23, "the three homeworlds' 23 doorways each have a picture");
        foreach (var level in levels.Where(l => !l.IsHomeworld))
        {
            byte[] entry = Spyro2Levels.ReadEntry(disc, level);
            var file = Spyro2LevelData.Subfile(entry, level.Name)[1];
            byte[] terrain = entry.AsSpan(file.Offset, file.Size).ToArray();
            foreach (var (id, at, room) in Spyro2DoorwaySkies.Pictures(terrain, level.Name))
            {
                copies++;
                check(arches.TryGetValue(id, out var arch) && terrain.AsSpan(at, room).SequenceEqual(arch.AsSpan(0, Math.Min(room, arch.Length))), $"{level.Name} has the picture of a homeworld's doorway ({id})");
            }
        }
        Console.WriteLine($"  levels with a doorway's picture of their own: {copies}");
        byte[] flights = disc.WadEntry(Spyro2DoorwaySkies.FlightEntry);
        foreach (int level in Spyro2DoorwaySkies.FlightLevels)
        {
            byte[] block = Spyro2Sky.Read(disc, levels[level]).Block, again = (byte[])flights.Clone();
            check(Spyro2DoorwaySkies.WriteFlight(again, level, block, block) && again.AsSpan().SequenceEqual(flights), $"the flight into {levels[level].Name} has its sky");
        }
    }
}
