using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab (discs needed; not in the gate): <c>--unread-pictures GAME.bin [spyro2|yotd [BUILT.bin]]</c> lists, level by level, the filled parts of its
/// half of texture memory that nothing the editor knows of reads (the ground, the models, what the object and ground files name, the
/// screen's pictures): a picture only the game's own code draws has blank corners a brought texture would take.</summary>
static class UnreadPicturesLab
{
    public static int Run(string path, bool spyro2, string? built = null)
    {
        const int Side = Spyro2TextureSpace.Side, Cell = 4;
        static byte[] Memory(byte[] entry) => entry.AsSpan(BitConverter.ToInt32(entry), Side * Side * 2).ToArray();
        void Show(int index, string name, byte[] vram, Func<int, int, bool> known, Spyro2TextureSpace space, byte[]? now)
        {
            var corners = space.UnknownCorners();
            bool Changed(int x, int y) => (vram[(y * Side + x) * 2] != now![(y * Side + x) * 2] || vram[(y * Side + x) * 2 + 1] != now[(y * Side + x) * 2 + 1]);
            Console.Write($"free {space.FreeHalfwords}, blank corners of unknown pictures {corners.Count}" + (now == null ? "; " : $", overwritten {corners.Count(c => Changed(c.X, c.Y))} (in Spyro's page {corners.Count(c => c.X >= 448 && c.Y >= 256 && Changed(c.X, c.Y))}); "));
            int n = Side / Cell;
            var count = new int[n * n];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                    if ((vram[(y * Side + x) * 2] | vram[(y * Side + x) * 2 + 1]) != 0 && !known(x, y)) count[y / Cell * n + x / Cell]++;
            var seen = new bool[n * n];
            List<(int X0, int Y0, int X1, int Y1, int Count)> boxes = [];
            for (int i = 0; i < n * n; i++)
            {
                if (count[i] == 0 || seen[i]) continue;
                var queue = new Queue<int>([i]); seen[i] = true;
                int x0 = n, y0 = n, x1 = 0, y1 = 0, c = 0;
                while (queue.TryDequeue(out int at))
                {
                    int x = at % n, y = at / n; c += count[at];
                    x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y);
                    foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                        if (nx >= 0 && ny >= 0 && nx < n && ny < n && count[ny * n + nx] > 0 && !seen[ny * n + nx]) { seen[ny * n + nx] = true; queue.Enqueue(ny * n + nx); }
                }
                boxes.Add((x0 * Cell, y0 * Cell, (x1 + 1) * Cell, (y1 + 1) * Cell, c));
            }
            Console.WriteLine($"{index,2} {name}: {boxes.Sum(b => b.Count)} unread; " + string.Join("  ", boxes.Where(b => b.Count >= 24).OrderByDescending(b => b.Count).Take(14).Select(b => $"{b.X0},{b.Y0} {b.X1 - b.X0}x{b.Y1 - b.Y0}:{b.Count}")));
        }
        if (spyro2)
        {
            var disc = new Spyro2Disc(path);
            var after = built == null ? null : new Spyro2Disc(built, false);
            foreach (var level in Spyro2Levels.Read(disc))
            {
                byte[] entry = Spyro2Levels.ReadEntry(disc, level);
                var data = Spyro2LevelData.Parse(level, entry);
                var parts = Spyro2LevelData.Subfile(entry, level.Name);
                var space = new Spyro2TextureSpace(data.Vram.ToArray());
                foreach (var t in data.Textures) space.MarkTerrain(t);
                foreach (var m in Spyro2TerrainCompiler.ModelBytes(entry, level.Name)) try { space.MarkModel(m); Spyro2PaletteStacks.MarkModel(space, m); } catch (InvalidDataException) { }
                space.Mark(448, 256, 511, 511);
                space.MarkHeaderPictures(entry.AsSpan(parts[3].Offset, parts[3].Size));
                space.MarkScreenPictures(level.Index, entry.AsSpan(parts[1].Offset, parts[1].Size));
                Show(level.Index, level.Name, data.Vram.ToArray(), (x, y) => !space.Free(x, y, 1, 1) && (space.IsMarked(x, y) || space.OnScreen(x, y)), space,
                    after == null ? null : Memory(after.WadEntry(level.DataEntry)));
            }
            return 0;
        }
        var third = new YearOfTheDragonDisc(path);
        var made = built == null ? null : new YearOfTheDragonDisc(built);
        foreach (var level in YearOfTheDragonLevels.All)
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(third, level);
            var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
            byte[] vram = entry.AsSpan(subs[0].Offset, YearOfTheDragonAreaData.VramBytes).ToArray();
            var space = new Spyro2TextureSpace(vram);
            YearOfTheDragonForeignWriter.ReserveRuntimePictures(space);
            foreach (var a in YearOfTheDragonAreas.Read(level, entry))
            {
                YearOfTheDragonAreaData d;
                try { d = YearOfTheDragonAreaData.Parse(a, entry); } catch (InvalidDataException e) { Console.WriteLine($"   {level.Name}: {e.Message}"); continue; }
                foreach (var t in d.Textures) space.MarkTerrain(t);
                foreach (var m in d.Models.Where(m => m.Slot > 0 && m.Class != 0 && m.Length > 4))
                    try { byte[] b = d.ModelBytes(m); space.MarkModel(b); Spyro2PaletteStacks.MarkModel(space, b); } catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException) { }
                if (YearOfTheDragonForeignWriter.AreaPicture(entry, subs, a) is { } p) space.Mark(p.X, p.Y, p.X + p.W - 1, p.Y + p.H - 1);
                foreach (var (x, y, w, h) in YearOfTheDragonForeignWriter.SpritePictures(entry, subs, a)) space.Mark(x, y, x + w - 1, y + h - 1);
            }
            byte[]? now = null;
            if (made != null) now = Memory(made.WadEntry(level.WadEntry));
            Show(level.Index, level.Name, vram, space.IsMarked, space, now);
        }
        return 0;
    }
}
