using System.Text;
using Spyro.Editor.Core.Spyro2;

/// <summary>Measures on the Spyro 2 disc (read only) what the map's regions rest on (--s2-walk): for every level, where
/// Spyro walks on foot from his start (Spyro2ScatterFloor.Walk: steps, ledges and small gaps; no glide, swim, climb or
/// headbash), how many of the level's gems stand there, and whether each doorway, Moneybags, Elora, the Professor and
/// every person stands on that walk.</summary>
static class Spyro2Lab
{
    /// <summary>--talisman-models &lt;Spyro 2 disc&gt;: the model a level's person hands over (the executable's table of classes), its size, and what a card would take;
    /// on a disc made with the editor, how much of its picture is the placed talisman's too.</summary>
    public static int TalismanModels(string discPath)
    {
        // A card's picture as its faces show it (upright squares of texels), 64 x 48.
        static ushort[] Shown(Spyro2Models models, int cls)
        {
            var a = models.Animations(models.Find(cls)!)[0]; var v = a.Frames[0]; var picture = new ushort[64 * 48];
            int y0 = v.Min(p => p.Y), y1 = v.Max(p => p.Y), z0 = v.Min(p => p.Z), z1 = v.Max(p => p.Z); int wide = cls == 248 ? Spyro2TalismanModel.Width : Spyro2TalismanModel.GivenWidth, high = cls == 248 ? Spyro2TalismanModel.Height : Spyro2TalismanModel.GivenHeight;
            foreach (var f in a.Faces.Where(f => f.Texture != null))
            {
                var t = f.Texture!; int u0 = t.Uv.Min(p => p.U), v0 = t.Uv.Min(p => p.V), size = (int)Math.Round((t.Uv.Max(p => p.U) - u0 + 1) / 8.0) * 8;
                int left = (int)Math.Round((f.Vertices.Min(i => v[i].Y) + wide / 2.0) * 64 / wide), top = (int)Math.Round((f.Vertices.Min(i => v[i].Z) + (cls == 248 ? high : high / 2.0)) * 48 / high);
                int px = (t.Page & 15) * 64 - 512, py = (t.Page >> 4 & 1) * 256;
                ushort Half(int x, int y) => BitConverter.ToUInt16(models.Vram, (y * 512 + x) * 2);
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                    if (left + x is >= 0 and < 64 && top + y is >= 0 and < 48) picture[(top + y) * 64 + left + x] = Half(t.ClutX - 512 + (Half(px + (u0 + x) / 4, py + v0 + y) >> (4 * ((u0 + x) & 3)) & 15), t.ClutY);
            }
            return picture;
        }
        var disc = new Spyro2Disc(discPath, verifyRelease: false); var steps = Spyro2Models.ShiftTable(disc.Executable());
        foreach (var level in Spyro2Levels.All.Take(29))
        {
            var models = Spyro2Models.Parse(level, disc.WadEntry(level.DataEntry), disc.Executable()); int given = disc.Executable()[0x800648F4 - 0x80010000 + 0x800 + level.Index];
            if (models.Find(given) is not { } m) { if (Spyro2TalismanModel.TalismanLevels.Contains(level.Index)) Console.WriteLine($"{level.Index} {level.Name}: none"); continue; }
            var animations = m.Animated ? models.Animations(m) : [];
            var f = animations.Count > 0 ? animations[0].Frames[0] : []; string card = "";
            if (!m.Animated && Spyro2TalismanModel.Picture(disc, level) is { } own)
                card = string.Join(" ", Enum.GetValues<Spyro2ThemedTalisman.Theme>().Select(t => { var spec = Spyro2TalismanModel.Spec(Spyro2ThemedTalisman.Make(own, t, null), (x, y) => (8, x * 16, y * 16), 0, given: true); return Spyro2ModelWriter.Write(spec, steps).Length; }));
            Console.WriteLine($"{level.Index} {level.Name}: slot {m.Slot}, {m.Length} bytes, count {m.Count}, {(animations.Count > 0 ? $"{animations[0].Frames.Count} frames, {animations[0].Faces.Count} faces, x {f.Min(v => v.X)}..{f.Max(v => v.X)} y {f.Min(v => v.Y)}..{f.Max(v => v.Y)} z {f.Min(v => v.Z)}..{f.Max(v => v.Z)}" : "")}; cards {card}");
            if (m.Animated)
            {
                var mine = Shown(models, given); string placed = "";
                if (models.Find(248) is { Animated: true }) { var other = Shown(models, 248); placed = $", {mine.Zip(other).Count(p => p.First == p.Second)} of 3072 as the placed one's"; }
                Console.WriteLine($"   its picture: {mine.Count(c => (c & 0x7FFF) != 0)} texels drawn{placed}");
            }
        }
        return 0;
    }

    /// <summary>--talismans &lt;Spyro 2 disc&gt; &lt;out folder&gt;: every theme's talisman (Spyro2ThemedTalisman) for each level that has one, with a
    /// level of that look's own wall in the plate: the Guidebook's picture (g) and the card's in the level (c), and the game's own.</summary>
    public static int Talismans(string discPath, string folder)
    {
        var disc = new Spyro2Disc(discPath); Directory.CreateDirectory(folder);
        void Save(string name, IEnumerable<ushort> colours, int w = 64, int h = 48) => Spyro.Editor.Core.Editing.TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(folder, name + ".png"), w, h,
            [.. colours.Select(c => new Spyro.Editor.Core.Editing.Rgba32((byte)((c & 31) * 255 / 31), (byte)((c >> 5 & 31) * 255 / 31), (byte)((c >> 10 & 31) * 255 / 31), (byte)((c & 0x7FFF) == 0 ? 0 : 255)))]).GetAwaiter().GetResult();
        // The pause screen's two small pictures, side by side (hollow, talisman).
        static IEnumerable<ushort> PausePair(byte[] entry)
        {
            ushort Half(int x, int y) => BitConverter.ToUInt16(entry, 0x80800 + (y * 192 + x) * 2);
            return from y in Enumerable.Range(0, 32) from x in Enumerable.Range(0, 80) let u = x < 40 ? 216 + x : 136 + x select Half(160 + (Half(128 + u / 4, y) >> 4 * (u & 3) & 15), x < 40 ? 60 : 61);
        }
        int[] walls = [1, 19, 22, 10, 11, 4, 22, 23, 3, 12];
        foreach (var theme in Enum.GetValues<Spyro2ThemedTalisman.Theme>())
        {
            var wall = Spyro2Levels.All[walls[(int)theme]];
            var pattern = Spyro2ThemedTalisman.Pattern(wall, Spyro2Levels.ReadEntry(disc, wall));
            Console.WriteLine($"{theme}: the wall of {wall.Name}{(pattern == null ? ", no pattern" : "")}");
            foreach (int level in Spyro2TalismanModel.TalismanLevels)
            {
                if (Spyro2TalismanModel.Picture(disc, Spyro2Levels.All[level]) is not { } own) continue;
                var made = Spyro2ThemedTalisman.Make(own, theme, pattern); var (texels, palette) = Spyro2TalismanModel.FourBit(Spyro2ThemedTalisman.Make(own, theme, pattern, card: true));
                if (theme == 0) Save($"{level:00}-own", own);
                Save($"{level:00}-{theme}-g", made);
                Save($"{level:00}-{theme}-c", Enumerable.Range(0, 64 * 48).Select(i => palette[texels[i / 2] >> 4 * (i & 1) & 15]));
                var paused = Spyro2ThemedTalisman.OnPauseScreen(Spyro2Levels.ReadEntry(disc, Spyro2Levels.All[level]), own, theme, pattern);
                Save($"{level:00}-{theme}-p", PausePair(paused), 80, 32);
                if (theme == 0) Save($"{level:00}-own-p", PausePair(Spyro2Levels.ReadEntry(disc, Spyro2Levels.All[level])), 80, 32);
                if (level == 1) Console.WriteLine($"  {made.Distinct().Count()} colours");
            }
        }
        return 0;
    }

    /// <summary>--s2-gems: a level's gems by where they lie (a line: x or y against a value), for splitting a homeworld's gems
    /// between its halves.</summary>
    public static int Gems(string discPath, string levelName, string axis, float value)
    {
        var data = Spyro2LevelData.Read(new Spyro2Disc(discPath), Spyro2Levels.Find(levelName));
        int below = 0, above = 0;
        foreach (var o in data.Objects.Where(o => o.Gems > 0))
            if ((axis == "x" ? o.Position.X : o.Position.Y) < value) below += o.Gems; else above += o.Gems;
        Console.WriteLine($"{data.Level.Name}: gems with {axis} < {value}: {below}; {axis} >= {value}: {above}");
        return 0;
    }

    public static int Walk(string discPath, string outPath)
    {
        var disc = new Spyro2Disc(discPath);
        var sb = new StringBuilder("# Spyro 2 (USA): what Spyro reaches on foot from each level's start (Spyro2ScatterFloor.Walk; no glide/swim/climb/headbash)\n");
        foreach (var level in Spyro2Levels.All)
        {
            var data = Spyro2LevelData.Read(disc, level);
            var floor = Spyro2ScatterFloor.From(data);
            var survey = floor.Survey(data.Start);
            bool On(Spyro.Editor.Core.Primitives.Vector3f p) => (floor.Under(p, up: 16, down: 300) ?? floor.Nearest(p)) is { } u && survey.Reached(u);
            int gems = data.PlacedGems, reached = data.Objects.Where(o => On(o.Position)).Sum(o => o.Gems);
            sb.AppendLine($"\n## {level.Index} {level.Name}: start ({data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0}); walk {survey.Walk.Count} places; gems placed {gems}, on foot {reached}");
            foreach (var o in data.Objects)
            {
                var c = Spyro2Classes.Find(o.Class);
                bool key = o.Class is 1034 or 1045 or 571 or 119 or 544 or 329 or 174 or 254 or 365 or 438 || c.Category is Spyro2ClassCategory.Npc or Spyro2ClassCategory.Orb or Spyro2ClassCategory.Talisman or Spyro2ClassCategory.Portal;
                if (!key || o.Removed) continue;
                string own = "";
                if (o.Class == 1034 && o.PropertiesOffset > 0)
                {
                    int at = (int)o.PropertiesOffset;
                    var entry = Spyro2Levels.ReadEntry(disc, level);
                    var sub = Spyro2LevelData.Subfile(entry, "logic");
                    if (sub.Length > 3 && at + 2 < sub[3].Size) own = $" → {Spyro2Levels.All.ElementAtOrDefault(entry[sub[3].Offset + at])?.Name}" + (entry[sub[3].Offset + at + 1] != 0 ? " (flag)" : "");
                }
                sb.AppendLine($"  {(On(o.Position) ? "foot" : "----")} obj {o.Index,3} class {o.Class,4} {c.Name}{own} at ({o.Position.X:0},{o.Position.Y:0},{o.Position.Z:0}) state {o.Record[0x48]}");
            }
        }
        File.WriteAllText(outPath, sb.ToString());
        Console.WriteLine($"SPYRO2_WALK_DONE {outPath}");
        return 0;
    }
}

/// <summary>--s2-reach &lt;built bin&gt; &lt;level index…&gt;: what Spyro reaches on a built game's level (Spyro2GameLogic.Reach): the
/// gems, and each person off his walk with the floors under them and the spot they would be moved to.</summary>
static class Spyro2ReachLab
{
    public static int Run(string bin, IEnumerable<int> levels)
    {
        var disc = (Spyro2Disc)typeof(Spyro2Disc).GetConstructor(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([bin, false]);
        foreach (int i in levels)
        {
            var level = Spyro2Levels.All[i];
            var data = Spyro2LevelData.Parse(level, disc.WadEntry(level.DataEntry));
            var reach = Spyro.Editor.Core.Logic.Spyro2GameLogic.Reach(data); var (gems, all, off) = (reach.Gems, reach.AllGems, reach.PeopleOff);
            var floor = Spyro2ScatterFloor.From(data);
            Console.WriteLine($"{level.Name}: start ({data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0}); gems reached {gems} of {all}; people off the walk {off.Count}");
            var walk = floor.Walk(data.Start);
            int cells = floor.AllCells().Sum(c => floor.Floors(c.X * Spyro2ScatterFloor.Cell + 1, c.Y * Spyro2ScatterFloor.Cell + 1).Count());
            var unreached = floor.AllCells().SelectMany(c => floor.Floors(c.X * Spyro2ScatterFloor.Cell + 1, c.Y * Spyro2ScatterFloor.Cell + 1).Select((f, k) => (c, f, k))).Where(t => !walk.ContainsKey(new Spyro2ScatterFloor.Place(t.c.X, t.c.Y, t.k))).ToList();
            Console.WriteLine($"  floors {cells}, walked {walk.Count}; unreached plain level floors {unreached.Count(t => t.f.Ground == Spyro2ScatterFloor.Ground.Plain && !t.f.Steep)}, steep {unreached.Count(t => t.f.Steep)}; walked steep {walk.Keys.Count(p => !floor.IsLevel(p))}");
            foreach (var band in unreached.Where(t => t.f.Ground == Spyro2ScatterFloor.Ground.Plain && !t.f.Steep).GroupBy(t => (int)(t.f.Z / 100) * 100).OrderBy(g => g.Key))
                Console.WriteLine($"    unreached at z {band.Key}-{band.Key + 99}: {band.Count()} cells");
            foreach (var o in data.Objects.Where(o => !o.Removed && o.Gems > 0 && !(floor.Under(o.Position, 48, 160) is { } at && walk.ContainsKey(at))).Take(8))
                Console.WriteLine($"  gem #{o.Index} class {o.Class} value {o.Gems} at ({o.Position.X:0},{o.Position.Y:0},{o.Position.Z:0}) floors here: [{string.Join(", ", floor.Floors(o.Position.X, o.Position.Y).Select(f => $"{f.Z:0}{(f.Ground != Spyro2ScatterFloor.Ground.Plain ? " " + f.Ground : "")}{(f.Steep ? " steep" : "")}"))}] under {floor.Under(o.Position, 48, 160)}");
            foreach (var (p, spot) in off)
                Console.WriteLine($"  #{p.Index} {Spyro2Classes.Find(p.Class).Name} ({p.Class}) at ({p.Position.X:0},{p.Position.Y:0},{p.Position.Z:0}) floors here: [{string.Join(", ", floor.Floors(p.Position.X, p.Position.Y).Select(f => $"{f.Z:0}{(f.Ground != Spyro2ScatterFloor.Ground.Plain ? " " + f.Ground : "")}{(f.Steep ? " steep" : "")}"))}] -> {(spot is { } s ? $"({s.X:0},{s.Y:0},{s.Z:0})" : "no spot")}");
        }
        return 0;
    }
}
