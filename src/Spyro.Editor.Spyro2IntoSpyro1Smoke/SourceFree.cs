using System.Buffers.Binary;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Checks that need no disc: the static-model reader on a made-up model, the picture sheet, the converter (an
/// animated package over a made-up donor, the gem's shine model), the kinds table, the catalogue and its refusals.</summary>
static class SourceFree
{
    static int checks;
    static void Check(bool ok, string label) { if (!ok) throw new InvalidOperationException("FAILED: " + label); checks++; }
    static bool Refuses(Action a) { try { a(); return false; } catch (Exception e) when (e is InvalidDataException or ArgumentException or InvalidOperationException) { return true; } }

    /// <summary>A static vertex word as the game packs it: x's last bit is y's sign, y's last bit is z's sign (the
    /// values given must agree, as the game's own do).</summary>
    static uint Vertex(int x, int y, int z)
    {
        if ((x & 1) != (y < 0 ? 1 : 0) || (y & 1) != (z < 0 ? 1 : 0)) throw new ArgumentException("x's last bit is y's sign, y's last bit is z's");
        return (uint)((x & 0x7FF) << 21) | (uint)((y & 0x7FF) << 11) | (uint)(z & 0xFFF);
    }

    /// <summary>A two-part static model: part 0 a textured quad and a coloured triangle over 4 vertices, part 1 a lit
    /// (mode 3) triangle.</summary>
    public static byte[] MadeUpStatic()
    {
        var m = new List<byte>();
        void W(uint v) { m.AddRange(BitConverter.GetBytes(v)); }
        // header: -2 parts, sounds, trailer 0, 0, face area, two part offsets
        W(unchecked((uint)-2)); W(0xFFFF0142); W(0); W(0); W(0); W(0x1C); W(0);
        int part0 = m.Count;
        m.AddRange([1, 4, 3, 2, 0, 0, 0, 0]); m.AddRange(BitConverter.GetBytes((ushort)0)); m.AddRange(BitConverter.GetBytes((ushort)0x30));
        m.AddRange(BitConverter.GetBytes((ushort)0x2C)); m.AddRange(BitConverter.GetBytes((ushort)0x30));
        W(Vertex(-101, -100, 2)); W(Vertex(101, -100, 2)); W(Vertex(100, 101, -200)); W(Vertex(-100, 101, -200));
        int part1 = m.Count;
        m.AddRange([1, 3, 3, 1, 0, 0, 0, 0]); m.AddRange(BitConverter.GetBytes((ushort)0x40)); m.AddRange(BitConverter.GetBytes((ushort)0x54));
        m.AddRange(BitConverter.GetBytes((ushort)0x50)); m.AddRange(BitConverter.GetBytes((ushort)0x54));
        W(Vertex(0, 0, 2)); W(Vertex(60, 1, -60)); W(Vertex(0, 61, -60));
        int area = m.Count;
        // part 0 faces (offset 0): length 28 = textured quad (20) + triangle (8)
        W(28);
        W(0u | 1u << 7 | 2u << 14 | 3u << 21); W(0x80000000u | 1u << 10 | 2u << 17 | 3u << 24 | 0u << 3);
        m.AddRange([10, 20, 0x30, 0x7E, 40, 20, 0x0E, 0x00, 10, 50, 40, 50]);   // u0 v0 clut(x 768, y 504) u1 v1 page 14 flags u2 v2 u3 v3
        W(0u | 0u << 7 | 1u << 14 | 2u << 21); W(1u << 10 | 2u << 17 | 3u << 24);
        while (m.Count < area + 0x2C) m.Add(0);
        W(0);                                                                       // far list (empty) at 0x2C
        W(0x00101010); W(0x00202020); W(0x00303030); W(0x00404040);                  // colours at 0x30
        while (m.Count < area + 0x40) m.Add(0);
        W(8); W(0u | 0u << 7 | 1u << 14 | 2u << 21); W(0x00004003);                    // part 1: one lit triangle
        while (m.Count < area + 0x60) m.Add(0);
        byte[] b = [.. m];
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x10), area);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x14), part0);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x18), part1);
        return b;
    }

    public static int Run()
    {
        // ---- Static models.
        byte[] model = MadeUpStatic();
        Check(Spyro2StaticModels.IsStatic(model) && !Spyro2StaticModels.IsStatic(new byte[0x20]), "a static model is told by its negative first word");
        var parts = Spyro2StaticModels.Read(model);
        Check(parts.Count == 2 && parts[0].Vertices.Count == 4 && parts[1].Vertices.Count == 3, "two parts with their vertex counts");
        Check(parts[0].Vertices[0] == (-101, -100, 2) && parts[0].Vertices[2] == (100, 101, -200), "vertices: x = w >> 21, y = (w << 10) >> 21, z = (w << 20) >> 20, signed");
        var quad = parts[0].Faces[0]; var tri = parts[0].Faces[1];
        Check(quad.Vertices.SequenceEqual([3, 2, 0, 1]), "a quad's corners in perimeter order i3, i2, i0, i1");
        Check(tri.Vertices.SequenceEqual([0, 1, 2]), "a triangle (i0 = i1) as i1, i2, i3");
        Check(quad.Texture is { Page: 0x0E, ClutX: 768, ClutY: 504 } && quad.Texture.Uv.SequenceEqual([(10, 20), (40, 20), (40, 50), (10, 50)]),
            "a textured face's page, palette and each corner's texture position (u0 with i3 ... u2 with i1)");
        Check(tri.Colours[0] == (0x20, 0x20, 0x20) && tri.Colours[1] == (0x30, 0x30, 0x30) && tri.Colours[2] == (0x40, 0x40, 0x40) && tri.Mode == 0 && !tri.Lit,
            "a coloured face's corner colours from the part's colour list (c0 with i1, c1 with i2, c2 with i3)");
        Check(parts[1].Faces.Single().Lit && parts[1].Faces.Single().Mode == 3, "mode 3 (the gems' glint) is lit by the game, no colours of its own");
        Check(Spyro2StaticModels.SoundSlots(model).SequenceEqual(new byte[] { 0x42, 0x01, 0xFF, 0xFF }), "four sound slots");
        byte[] broken = model.ToArray(); BinaryPrimitives.WriteInt32LittleEndian(broken.AsSpan(0x14), 0x7FFF);
        Check(Refuses(() => Spyro2StaticModels.Read(broken)), "a part outside the model is refused");
        byte[] badCorner = model.ToArray(); badCorner[BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(0x10)) + 4] = 9;
        Check(Refuses(() => Spyro2StaticModels.Read(badCorner)), "a corner naming a vertex the part lacks is refused");

        // ---- Broken containers throw their own pieces (owner 2026-11-30: a Spyro 2 vase or Year of the Dragon basket threw
        // Spyro the Dragon's basket pieces): every container that breaks as the basket does draws the basket's three
        // pieces (0x0FF-0x101) as its own game's pieces, measured (the vase 307, the gem jar 310; Year of the Dragon's
        // basket 0x132, bottle 0x136; the pot 306).
        var breakers = Spyro2IntoSpyro1.Kinds.Concat(YotdIntoSpyro1.Kinds).Where(k => k.DonorClass == 0xC2).ToList();
        Check(breakers.Count == 5 && breakers.All(k => k.Pieces.Select(p => p.DonorClass).Order().SequenceEqual([0x0FF, 0x100, 0x101])),
            "each breaking container draws all three of the basket's pieces as its own");
        Check(breakers.Single(k => k.Id == "pot").Pieces.All(p => p.Spyro2Class == 306) && breakers.Single(k => k.Id == "vase" && !k.FromYotd).Pieces.All(p => p.Spyro2Class == 307)
            && breakers.Single(k => k.Id == "water-pot").Pieces.All(p => p.Spyro2Class == 310), "Spyro 2's: the pot's, the vase's, the jar's own pieces");
        Check(breakers.Single(k => k.Id == "basket" && k.FromYotd).Pieces.All(p => p.Spyro2Class == 0x132) && breakers.Single(k => k.Id == "bottle").Pieces.All(p => p.Spyro2Class == 0x136),
            "Year of the Dragon's: the basket's and the bottle's own pieces");
        Check(breakers.All(k => k.Pieces.Select(p => p.Part).Distinct().Order().SequenceEqual([0, 1])), "both parts of each piece model are thrown");

        // ---- Picture sheet: a Spyro 2 picture moves beside a donor's own pictures; texels and palette travel.
        byte[] s2vram = new byte[0x80000], donorVram = new byte[0x80000];
        for (int y = 20; y <= 50; y++) for (int x = 384 + 2; x <= 384 + 10; x++) BinaryPrimitives.WriteUInt16LittleEndian(s2vram.AsSpan((y * 512 + x) * 2), (ushort)(x * 7 + y));
        for (int k = 0; k < 16; k++) BinaryPrimitives.WriteUInt16LittleEndian(s2vram.AsSpan((504 * 512 + 256 + k) * 2), (ushort)(0x1000 + k));
        var keep = new List<(int, int, int, int)> { (0, 0, 511, 255) };   // the donor's own pictures fill the top half
        var sheet = new Spyro2PictureSheet(donorVram, new byte[0x80000], keep) { Source = s2vram };
        var t = quad.Texture!;
        sheet.Plan([t]);
        var (field, _) = sheet.Field(t, [0, 1, 2]);
        int page = BinaryPrimitives.ReadUInt16LittleEndian(field.AsSpan(6)), clut = BinaryPrimitives.ReadUInt16LittleEndian(field.AsSpan(2));
        int px = (page & 15) * 64 - 512, py = (page >> 4 & 1) * 256;
        Check(py == 256 && (page >> 7 & 3) == 0, "the picture goes where the donor reads nothing (the lower half), 4-bit kept");
        int nu0 = field[0], nv0 = field[1];
        Check(nu0 % 4 == t.Uv[0].U % 4 && nv0 - t.Uv[0].V == field[5] - t.Uv[1].V, "positions move by whole halfwords and rows");
        ushort Src(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(s2vram.AsSpan((y * 512 + x) * 2));
        ushort Dst(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(sheet.Vram.AsSpan((y * 512 + x) * 2));
        Check(Dst(px + nu0 / 4, py + nv0) == Src(384 + 10 / 4, 20) && Dst(px + field[4] / 4, py + field[5]) == Src(384 + 40 / 4, 20), "the texels arrive where the face now reads them");
        int cx = (clut & 63) * 16 - 512, cy = clut >> 6;
        Check(Enumerable.Range(0, 8).All(r => Enumerable.Range(0, 16).All(k => Dst(cx + k, cy + r) == 0x1000 + k)), "the palette and its 7 distance-shade rows (repeated)");
        Check(cy >= 256 && Spyro2PictureSheet.Area(t).X0 == 384 + 2, "the palette also keeps out of the donor's area");
        Check(field[10] == field[8] && field[11] == field[9], "the fourth position repeats the third (a triangle)");
        var full = new Spyro2PictureSheet(donorVram, new byte[0x80000], [(0, 0, 511, 511)]) { Source = s2vram };
        Check(Refuses(() => full.Plan([t])), "pictures that do not fit beside the donor's own are refused in words");

        // ---- Converter: over a made-up donor of 3 animations (frames 4, 1, 6; speeds 32, 64, 16; sounds; a collision block).
        var donor = new Spyro2ToSpyro1Model.Donor([4, 1, 6], [32, 64, 16], [0x41, 0x42, .. Enumerable.Repeat((byte)0xFF, 14)]) { Collision = [1, 2, 3, 4, 5, 6, 7, 8] };
        var frames = Enumerable.Range(0, 10).Select(f => parts[0].Vertices.Select(v => (v.X + f * 10, v.Y, v.Z)).ToArray()).ToArray();
        var shape = new Spyro2Shape("test", [frames, frames[..2]], [.. parts[0].Faces.Select(f => new Spyro2ShapeFace(f.Vertices, f.Colours, false, f.Texture, f.Lit))]);
        var white = new Spyro2ShapeFace([0, 1, 2], [(255, 255, 255), (255, 255, 255), (255, 255, 255)], false, null, false);
        var painted = white with { Colours = [(255, 255, 255), (180, 190, 200), (100, 150, 180)] };
        var metal = new Spyro2Shape("metal", [[[(0, 0, 0), (0, 120, -80), (0, 0, -200)]]],
            [white, painted, white with { Texture = t }, white with { Lit = true }]);
        var shaded = YotdIntoSpyro1.ShadeSwordRhynoc(metal);
        Check(shaded.Faces[0].Colours[2].R > shaded.Faces[0].Colours[0].R &&
            shaded.Faces[0].Colours.All(c => c.B < 255 && c.B > c.R), "white metal has a highlight with room before saturation");
        Check(metal.Animations == shaded.Animations && metal.Faces.Skip(1).SequenceEqual(shaded.Faces.Skip(1)) &&
            metal.Faces[0].Colours.All(c => c == (255, 255, 255)), "the source, animations, painted, textured and lit faces stay intact");
        var sheet2 = new Spyro2PictureSheet(new byte[0x80000], new byte[0x80000], []) { Source = s2vram };
        var built = Spyro2ToSpyro1Model.Build(shape, donor, [0, 1, 0], sheet2, donorCollision: true, maxFrames: 3);
        byte[] p = built.Package;
        int I(int o) => BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(o));
        Check(I(0) == 3, "as many animations as the donor");
        var headers = Enumerable.Range(0, 3).Select(a => I(0x38 + 4 * a)).ToArray();
        Check(headers.Select(h => (int)BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(h))).SequenceEqual([4, 1, 6]), "each animation has the donor's frame count");
        Check(headers.Select(h => (int)p[h + 0xC]).SequenceEqual([32, 64, 16]), "each animation has the donor's speed");
        Check(p.AsSpan(4, 16).ToArray().SequenceEqual(donor.SoundSlots), "the donor's 16 sound slots");
        int coll = (int)((uint)I(0x14) & 0x7FFFFFFF);
        Check(((uint)I(0x14) & 0x80000000) != 0 && p.AsSpan(coll, 8).SequenceEqual(donor.Collision!), "the donor's own collision block");
        // Frames: at most 3 of the source's kept, each stored once (the 6-frame animation shows the same 3).
        var offsets = headers.SelectMany(h => Enumerable.Range(0, BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(h))).Select(f => I(h + 0x24 + 8 * f) & 0x1FFFFF)).ToList();
        Check(offsets.Distinct().Count() <= 3 + 2, $"frames shared: {offsets.Distinct().Count()} stored for {offsets.Count} shown");
        Check(built.FaceCount == 3, "a quad becomes two triangles, a triangle one");
        var capsule = Spyro2ToSpyro1Model.Build(shape, donor, [0, 1, 0], new Spyro2PictureSheet(new byte[0x80000], new byte[0x80000], []) { Source = s2vram });
        int at = (int)((uint)BinaryPrimitives.ReadInt32LittleEndian(capsule.Package.AsSpan(0x14)) & 0x7FFFFFFF);
        Check(at > 0 && BinaryPrimitives.ReadUInt16LittleEndian(capsule.Package.AsSpan(at)) >= 150, "a container's capsule round the model (top at its height)");
        var none = Spyro2ToSpyro1Model.Build(shape, donor, [0, 1, 0], new Spyro2PictureSheet(new byte[0x80000], new byte[0x80000], []) { Source = s2vram }, collision: false);
        Check(BinaryPrimitives.ReadInt32LittleEndian(none.Package.AsSpan(0x14)) == 0, "decoration has no collision block");
        Check(Refuses(() => Spyro2ToSpyro1Model.Build(shape, donor, [0, 1], sheet2)), "one shape animation per donor animation");
        OwnSoundsFree.Run(Check, p, plan => Spyro2ToSpyro1Model.Build(shape, donor, [0, 1, 0], new Spyro2PictureSheet(new byte[0x80000], new byte[0x80000], []) { Source = s2vram }, frameSounds: plan.Frames).Package);

        // ---- Gem shine model (the game's simple model).
        var gemPart = new Spyro2StaticPart([(0, 0, 2), (80, 0, -80), (0, 80, -80), (-80, 0, -80), (0, -80, -80), (0, 0, -122)],
        [
            new([0, 1, 2], [], null, 3), new([0, 2, 3], [], null, 3), new([0, 3, 4], [], null, 3), new([0, 4, 1], [], null, 3),
            new([5, 2, 1], [], null, 3), new([5, 3, 2], [], null, 3), new([5, 4, 3], [], null, 3), new([5, 1, 4], [], null, 3),
        ]);
        byte[] gem = Spyro2ToSpyro1Model.ShineGem(gemPart);
        Check(BinaryPrimitives.ReadInt32LittleEndian(gem) < 0 && gem[0] == 6 && gem[1] == 8, "a simple model: negative header, 6 vertices, 8 faces");
        Check(UniversalSharedModelAssets.CountDerivedSimplePackage(gem).Length == gem.Length, "it reads as the game's own simple model grammar, all bytes owned");
        var (verts, shine) = UniversalHighValueGems.ShineFaces(gem);
        Check(verts[1] == (160, 0, -160) && verts[5] == (0, 0, -244), "Spyro 2 draws a static gem at twice its stored size: the stored half world units are the simple model's own (read back doubled)");
        var (halfVerts, _) = UniversalHighValueGems.ShineFaces(Spyro2ToSpyro1Model.ShineGem(gemPart, 1));
        Check(halfVerts[1] == (80, 0, -80), "a size of 1 keeps the stored coordinates as world units");
        // Gems of another game at Spyro the Dragon's own gem size (the owner: "resized to match"): a donor gem of a known size
        // (a shine model is Spyro the Dragon's still model form), a cut twice as large made to match it.
        var small = new Spyro2StaticPart([.. gemPart.Vertices.Select(v => (v.X / 2, v.Y / 2, v.Z / 2))], gemPart.Faces);
        byte[] donorGem = Spyro2ToSpyro1Model.ShineGem(small, 2);
        var donorSize = Spyro2ToSpyro1Model.Extent(Spyro.Editor.Core.Spyro2.Spyro1Models.Read(donorGem).Animations[0].Frames[0]);
        var big = gemPart;
        var resized = Spyro2ToSpyro1Model.Extent(Spyro.Editor.Core.Spyro2.Spyro1Models.Read(Spyro2ToSpyro1Model.ShineGem(big, Spyro2ToSpyro1Model.HostGemSize(big, donorGem))).Animations[0].Frames[0]);
        Check(Math.Abs(Math.Sqrt((double)resized.H * resized.W) / Math.Sqrt((double)donorSize.H * donorSize.W) - 1) <= 0.06,
            $"another game's gem is drawn at the Spyro the Dragon gem's size it stands in for ({resized.H}x{resized.W}, the donor {donorSize.H}x{donorSize.W})");
        double fallback = Spyro2ToSpyro1Model.HostGemSize(big, null);
        var fall = Spyro2ToSpyro1Model.Extent(Spyro.Editor.Core.Spyro2.Spyro1Models.Read(Spyro2ToSpyro1Model.ShineGem(big, fallback)).Animations[0].Frames[0]);
        var s1 = Spyro2ToSpyro1Model.Spyro1GemSize;
        Check(Math.Abs(Math.Sqrt((double)fall.H * fall.W) / Math.Sqrt((double)s1.H * s1.W) - 1) <= 0.06, $"without the donor's model, Spyro the Dragon's measured gem size ({fall.H}x{fall.W})");
        double cz = verts.Average(v => v.Z);
        Check(shine.Count == 8 && shine.All(f =>
        {
            var c = (X: f.Vertices.Average(i => verts[i].X), Y: f.Vertices.Average(i => verts[i].Y), Z: f.Vertices.Average(i => verts[i].Z) - cz);
            return c.X * f.NormalX + c.Y * f.NormalY + c.Z * f.NormalZ > 0;
        }), "every shine face's normal points out of the gem");
        Check(shine.All(f => f.Vertices.Length == 3), "triangles (the fourth corner repeats the third)");
        Check(Refuses(() => Spyro2ToSpyro1Model.ShineGem(new Spyro2StaticPart([(0, 0, 0), (300, 0, 0), (0, 300, 0)], [new([0, 1, 2], [], null, 3)]))), "a gem too large for signed bytes is refused");

        // ---- Kinds table.
        var kinds = Spyro2IntoSpyro1.Kinds;
        Check(kinds.Select(k => k.Id).Distinct().Count() == kinds.Count, "kind ids are unique");
        foreach (var cat in Enum.GetValues<Spyro2IntoSpyro1Category>())
            Check(kinds.Any(k => k.Category == cat), $"every category has kinds ({cat})");
        Check(kinds.TakeWhile(k => k.Category == Spyro2IntoSpyro1Category.Gem).Count() == 5 &&
              kinds.Select(k => (int)k.Category).Zip(kinds.Select(k => (int)k.Category).Skip(1)).All(p2 => p2.First <= p2.Second), "in the brief's order: gems, containers, fodder, enemies, props");
        foreach (var g in kinds.GroupBy(k => k.SourceKey))
        {
            Check(g.Select(k => k.DonorLevel).Distinct().Count() == 1, $"{g.Key}: one donor level");
            Check(g.Select(k => k.DonorClass).Distinct().Count() == g.Count() && g.Select(k => k.DonorRow).Distinct().Count() == g.Count(), $"{g.Key}: a donor class and row each");
        }
        Check(kinds.Where(k => k.Category == Spyro2IntoSpyro1Category.Gem).Select(k => k.DonorClass).SequenceEqual([0x53, 0x54, 0x55, 0x56, 0x57]) &&
              kinds.Where(k => k.Category == Spyro2IntoSpyro1Category.Gem).Select(k => k.Part).SequenceEqual([0, 1, 2, 3, 4]) &&
              kinds.Where(k => k.Category == Spyro2IntoSpyro1Category.Gem).All(k => k.SourceKey == "spyro2:gems"), "gems: the five values share one source, Spyro 2's cut for each value");
        Check(kinds.Where(k => k.Category is Spyro2IntoSpyro1Category.Fodder or Spyro2IntoSpyro1Category.Enemy).All(k => k.Collision == Spyro2IntoSpyro1Collision.Donor && k.Animations.Count > 0),
            "creatures keep their donor's collision and name an animation for each of its own");
        Check(kinds.Where(k => k.Category == Spyro2IntoSpyro1Category.Prop).All(k => k.Collision == Spyro2IntoSpyro1Collision.None), "props are decoration (no collision)");
        // Sizes: Spyro 2 draws a static model at twice its stored coordinates (its object renderer works in half world
        // units; measured in Glimmer), an animated one at its decoded size; every kind keeps its Spyro 2 size beside Spyro.
        Check(Spyro2IntoSpyro1.Spyro2DrawScale == 2 && kinds.All(k => k.Size == 1), "every kind keeps its size beside Spyro in Spyro 2 (static models drawn at twice their stored coordinates)");
        // Animations: per donor animation, the Spyro 2 animation that fits what the donor's code plays it for.
        int[] Anims(string id) => [.. Spyro2IntoSpyro1.Find(id)!.Animations];
        Check(Anims("sheep").SequenceEqual([0, 1, 0, 1]) && Anims("frog").SequenceEqual([1, 4]) && Anims("rat").SequenceEqual([0, 1]) && Anims("ladybird").SequenceEqual([1, 0, 2]),
            "fodder: the moving animation where the donor moves (frog hop, rat scurry, ladybird scuttle), standing where it stands");
        var warrior = Spyro2IntoSpyro1.Find("bone-warrior")!;
        Check(warrior.Category == Spyro2IntoSpyro1Category.Enemy && warrior.Animations.SequenceEqual([1, 3, 4, 2, 0]) && warrior.HidesParts.SequenceEqual([2]) && warrior.Offered,
            "the bone warrior on the ram: standing, bounding at Spyro, falling flat (its bone gone), swinging, tossing its bone");
        var caveman = Spyro2IntoSpyro1.Find("caveman")!; var figure = Spyro2IntoSpyro1.Find("caveman-figure")!;
        Check(!caveman.Offered && caveman.Category == Spyro2IntoSpyro1Category.Enemy && Spyro2IntoSpyro1.Find(caveman.SourceKey, caveman.DonorRow) == caveman &&
              figure.Offered && figure.Category == Spyro2IntoSpyro1Category.Prop && figure.Spyro2Class == caveman.Spyro2Class && figure.Behaviour.Contains("not an enemy"),
            "the caveman is offered only as a figure (no attack, hurt or defeat moves); the withdrawn enemy still resolves for cavemen placed before");
        Check(kinds.Where(k => !k.Offered).All(k => k.Behaviour.StartsWith("No longer offered")) && kinds.Where(k => k.HidesParts.Count > 0).All(k => k.Id == "bone-warrior"),
            "a withdrawn kind says why; only the bone warrior's fall hides a part");
        var pot = Spyro2IntoSpyro1.Find("pot")!;
        Check(Spyro2IntoSpyro1.Find("spyro2:pot") == pot && Spyro2IntoSpyro1.Find(pot.SourceKey, pot.DonorRow) == pot && Spyro2IntoSpyro1.IsKey("spyro2:gems") &&
              !Spyro2IntoSpyro1.IsKey("stonehill") && Spyro2IntoSpyro1.InSource("spyro2:gems").Count == 5, "kinds found by id, by source key and row");
        var placement = Spyro2IntoSpyro1.Placement(pot, 100, 200, 300, 64, 0x55);
        Check(placement.SourceLevelKey == "spyro2:pot" && placement.SourceRowIndex == pot.DonorRow && placement.X == 100 && placement.Yaw == 64 &&
              placement.RowByteOverrides![0x53] == 0x55 && placement.SpecialId == null, "a placement names the kind's source and donor row, its reward at +0x53");

        // ---- Catalogue.
        var entries = Spyro2IntoSpyro1Catalog.Entries(false);
        Check(entries.Count == kinds.Count(k => k.Offered) && entries.All(e => e.RestrictionReason == Spyro2IntoSpyro1.NoDisc && !e.Placeable), "without the disc every entry says to choose it");
        Check(entries.Any(e => e.Id == "spyro2:caveman-figure" && e.Category == "Props") && entries.Any(e => e.Id == "spyro2:bone-warrior" && e.Category == "Enemies") &&
              entries.All(e => e.Id != "spyro2:caveman"), "Add Object lists the caveman as a figure and the bone warrior as the enemy, not the caveman enemy");
        Check(entries.All(e => e.SubCategory == Spyro2IntoSpyro1Catalog.SubCategory && e.Id!.StartsWith(Spyro2IntoSpyro1.KeyPrefix) && e.Notes is { Length: > 20 }), "entries carry their id and what they do");
        var open = Spyro2IntoSpyro1Catalog.Entries(true);
        Check(open.All(e => e.RestrictionReason == null && e.Default.SourceLevelKey.StartsWith(Spyro2IntoSpyro1.KeyPrefix) && e.Default.HasLocalModel && e.Default.HasBehavior),
            "with the disc, placeable retail-row variants of the kinds' sources");
        Check(open.Where(e => e.Category == "Collectibles").Select(e => e.ClassId).SequenceEqual([0x53, 0x54, 0x55, 0x56, 0x57]), "gems carry their value's class (the treasure line counts them)");
        var flight = new LevelDefinition { Key = "sunnyflight", DisplayName = "Sunny Flight", LevelId = 15 };
        var ground = new LevelDefinition { Key = "stonehill", DisplayName = "Stone Hill", LevelId = 11 };
        Check(Spyro2IntoSpyro1Catalog.Refusal(flight, pot) is { } r && r.Contains("flight level") && Spyro2IntoSpyro1Catalog.Refusal(ground, pot) == null, "flight levels refused in words");
        Check(Spyro2IntoSpyro1Catalog.Refused.Count >= 5 && Spyro2IntoSpyro1Catalog.Refused.All(x => x.Reason.Length > 30) &&
              Spyro2IntoSpyro1Catalog.Refused.Any(x => x.Spyro2Classes.Contains(129)) && Spyro2IntoSpyro1Catalog.Refused.Any(x => x.Spyro2Classes.Contains(272)),
            "orbs, Zoe and the other kinds that do not come are listed with their reasons");
        Check(Spyro2IntoSpyro1Catalog.Refused.SelectMany(x => x.Spyro2Classes).All(c => kinds.All(k => k.Spyro2Class != c)), "nothing refused is also offered");

        // ---- Year of the Dragon's kinds (YotdIntoSpyro1): the same records, their own source keys ("yotd:").
        var yotd = YotdIntoSpyro1.Kinds;
        Check(yotd.Count >= 15 && yotd.All(k => k.FromYotd && k.SourceKey.StartsWith(YotdIntoSpyro1.KeyPrefix, StringComparison.Ordinal)) && kinds.All(k => !k.FromYotd)
            && yotd.Select(k => k.Id).Distinct().Count() == yotd.Count, $"Year of the Dragon: {yotd.Count} kinds of its own, keyed \"yotd:\" (Spyro 2's stay \"spyro2:\")");
        foreach (var cat in Enum.GetValues<Spyro2IntoSpyro1Category>())
            Check(yotd.Count(k => k.Category == cat) >= (cat == Spyro2IntoSpyro1Category.Enemy ? 2 : 3), $"Year of the Dragon: kinds in every category ({cat})");
        Check(yotd.Where(k => k.Category == Spyro2IntoSpyro1Category.Gem).Select(k => (k.DonorClass, k.Part, k.Spyro2Class)).SequenceEqual([(0x53, 0, 1), (0x54, 1, 1), (0x55, 2, 1), (0x56, 3, 1), (0x57, 4, 1)])
            && yotd.Where(k => k.Category == Spyro2IntoSpyro1Category.Gem).All(k => k.SourceKey == "yotd:gems"), "Year of the Dragon: the five gems share one source (its cut for each value)");
        foreach (var g in yotd.GroupBy(k => k.SourceKey))
            Check(g.Select(k => k.DonorLevel).Distinct().Count() == 1 && g.Select(k => k.DonorClass).Distinct().Count() == g.Count(), $"{g.Key}: one donor level, a donor class each");
        Check(yotd.Where(k => k.Category is Spyro2IntoSpyro1Category.Fodder or Spyro2IntoSpyro1Category.Enemy).All(k => k.Collision == Spyro2IntoSpyro1Collision.Donor && k.Animations.Count > 0)
            && yotd.Where(k => k.Category == Spyro2IntoSpyro1Category.Prop).All(k => k.Collision == Spyro2IntoSpyro1Collision.None),
            "Year of the Dragon: creatures keep their donor's collision and name their animations; props are decoration");
        Check(yotd.All(k => YearOfTheDragonLevels.All.Any(l => l.Name == k.Spyro2Level)) && YotdIntoSpyro1.DrawScale == 2,
            "Year of the Dragon: each kind names its level (class numbers are a level's own) and statics are drawn at twice their stored size, as Spyro 2's");
        int[] YAnims(string id) => [.. YotdIntoSpyro1.Find(id)!.Animations];
        Check(YAnims("frog").SequenceEqual([1, 4]) && YAnims("bunny").SequenceEqual([1, 2]) && YAnims("lizard").SequenceEqual([1, 0, 2])
            && YAnims("rhynoc").SequenceEqual([0, 3, 8, 4, 5]) && YAnims("scorpion").SequenceEqual([0, 1, 4, 2, 3]),
            "Year of the Dragon: each creature's moves where its donor's code plays them (hop, leap; stand, run, fall, swing, get up)");
        Check(YAnims("crab").SequenceEqual([1, 0, 5, 2, 4]) && YAnims("cat-witch").SequenceEqual([2, 3, 4, 1, 0]) && YAnims("sword-rhynoc").SequenceEqual([0, 2, 5, 3, 4])
            && new[] { "crab", "cat-witch", "sword-rhynoc" }.All(id => YotdIntoSpyro1.Find(id) is { Category: Spyro2IntoSpyro1Category.Enemy, DonorClass: 0x079, DonorLevel: "stonehill", DonorRow: 0, Collision: Spyro2IntoSpyro1Collision.Donor }),
            "Year of the Dragon's crab, cat witch and sword rhynoc: the ram's job with their own moves (stand, run, fall, strike, get up)");
        var friends = new[] { "moneybags", "sheila", "sgt-byrd", "bentley", "agent-9" }.Select(id => YotdIntoSpyro1.Find(id)).ToList();
        Check(friends.All(k => k is { Category: Spyro2IntoSpyro1Category.Prop, DonorClass: 0x0AC, Collision: Spyro2IntoSpyro1Collision.None } && k.Animations.SequenceEqual([0])
            && Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevels.All.Any(l => l.Name == k.Spyro2Level) && k.Name.Contains("decoration", StringComparison.Ordinal)),
            "Year of the Dragon's friends and Moneybags come as decoration (they do not talk), each from a level of the game");
        Check(yotd.Select(k => k.Id).Distinct().Count() == yotd.Count && yotd.All(k => Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevels.All.Any(l => l.Name == k.Spyro2Level)),
            "every Year of the Dragon kind has its own id and names a level of the game");
        var basket = YotdIntoSpyro1.Find("basket")!;
        Check(YotdIntoSpyro1.Find("yotd:basket") == basket && YotdIntoSpyro1.Find(basket.SourceKey, basket.DonorRow) == basket && YotdIntoSpyro1.IsKey("yotd:gems")
            && !YotdIntoSpyro1.IsKey("spyro2:pot") && !Spyro2IntoSpyro1.IsKey("yotd:basket") && YotdIntoSpyro1.InSource("yotd:gems").Count == 5,
            "Year of the Dragon kinds found by id, by source key and row; the two games' keys apart");
        var yPlacement = YotdIntoSpyro1.Placement(basket, 1, 2, 3, null, 0x54);
        Check(yPlacement.SourceLevelKey == "yotd:basket" && yPlacement.SourceRowIndex == basket.DonorRow && yPlacement.RowByteOverrides![0x53] == 0x54, "a Year of the Dragon placement names its source and donor row");
        var yEntries = YotdIntoSpyro1.Entries(false);
        Check(yEntries.Count == yotd.Count(k => k.Offered) && yEntries.All(e => e.RestrictionReason == YotdIntoSpyro1.NoDisc && e.SubCategory == YotdIntoSpyro1.SubCategory
            && e.Id!.StartsWith(YotdIntoSpyro1.KeyPrefix, StringComparison.Ordinal)), "without the Year of the Dragon disc every entry says how to choose it");
        Check(YotdIntoSpyro1.Entries(true).Where(e => e.Category == "Collectibles").Select(e => e.ClassId).SequenceEqual([0x53, 0x54, 0x55, 0x56, 0x57])
            && YotdIntoSpyro1.Entries(true).All(e => e.RestrictionReason == null && e.Default.HasLocalModel && e.Default.HasBehavior), "with the disc, placeable variants (gems carry their value's class)");
        Check(YotdIntoSpyro1.Refusal(flight, basket) is { } yr && yr.Contains("flight level") && YotdIntoSpyro1.Refusal(ground, basket) == null, "Year of the Dragon kinds: flight levels refused in words");
        Check(YotdIntoSpyro1.Spyro2Kinds.All(k => k.Category != Spyro2IntoSpyro1Category.Gem) && YotdIntoSpyro1.Spyro2Kinds.Count() == yotd.Count(k => k.Offered) - 5
            && YotdIntoSpyro1.Spyro2Kinds.All(k => Spyro.Editor.Core.Spyro2.Spyro2Spyro1Catalog.Find(k.DonorClass) is { } s1 && s1.Role != Spyro.Editor.Core.Spyro2.Spyro2Spyro1Role.Gem),
            "on the Spyro 2 tab: every kind but the gems (Spyro 2's gems are Year of the Dragon's cut already), each with a Spyro 2 job by its donor");
        var o = new Spyro.Editor.Core.Spyro2.Spyro2Spyro1Object { Class = 0xC1, SourceLevel = "yotd:frog" };
        Check(YotdIntoSpyro1.OfSpyro2Object(o)?.Id == "frog" && YotdIntoSpyro1.OfSpyro2Object(new Spyro.Editor.Core.Spyro2.Spyro2Spyro1Object { Class = 0xC1, SourceLevel = "peacekeepers" }) == null,
            "an object brought into Spyro 2 is named by its Year of the Dragon kind");
        // ---- Creatures on the ram's behaviour: their own moves in their own time (BroughtMoves).
        var fighters = kinds.Concat(yotd).Where(k => k.Category == Spyro2IntoSpyro1Category.Enemy && k.Offered).ToList();
        Check(fighters.Count == 6 && fighters.All(k => k.Moves.Count == 5 && k.Temper is not null && k.DonorClass == BroughtRam.Class), "every enemy offered has its own five moves and its own temper on the ram's behaviour");
        Check(fighters.All(k => k.Moves[BroughtMoves.Stand].Loops && k.Moves[BroughtMoves.Run].Loops && !k.Moves[BroughtMoves.Beaten].Loops && !k.Moves[BroughtMoves.Attack].Loops && k.Moves[BroughtMoves.Attack].Blow > 0
            && k.Moves.Sum(m => m.Frames) <= 34), "standing and running go round, the blow falls inside the attack, and no enemy keeps more than 34 poses (level memory)");
        Check(fighters.All(k => k.Behaviour.Contains("ram") && k.Behaviour.Contains("drop")), "each says that it behaves much like the ram and stops before a drop");
        Check(Spyro2IntoSpyro1.Find("caveman") is { Moves.Count: 0, Temper: null, DonorClass: 0x079 } old && old.Animations.SequenceEqual([0, 2, 3, 6, 1]), "a caveman placed as an enemy before still comes in as he was");
        // One point moving 60 forward in 4 ticks' poses: two updates each, drawn at 3, 2 and 5 poses.
        (int X, int Y, int Z)[] P(int x, int z = 0) => [(x, 0, z)];
        IReadOnlyList<IReadOnlyList<(int X, int Y, int Z)[]>> walk = [[P(0), P(10), P(20), P(30), P(40)]];
        IReadOnlyList<int[]> ticks = [[3, 3, 3, 3, 3]], heard = [[-1, -1, -1, 2, -1]];
        var once = BroughtMoves.Time(new(3, new BroughtClip(0)) { Blow = 3 }, walk, ticks, heard);
        Check(once.Frames.Select(f => f[0].X).SequenceEqual([0, 20, 40]) && once.Rate == 16 && once.Sounds.SequenceEqual([-1, -1, 2]) && once.Blow == 2,
            "a move keeps as many poses as asked, evenly in time from its first to its last, lasts as long as at home and keeps its sound and blow in place");
        var round = BroughtMoves.Time(new(4, new BroughtClip(0, 0, 3)) { Loops = true, Pace = 2 }, walk, [[3, 7, 3, 3, 3]], heard);
        Check(round.Frames.Select(f => f[0].X).SequenceEqual([0, 11, 18, 28]) && round.Rate == 51,
            "a loop's poses cover the way back to its first, and Pace plays it faster");
        var joined = BroughtMoves.Time(new(4, new BroughtClip(0, 0, 1), new BroughtClip(0, 3, 4)) { Hold = 2 }, walk, ticks, heard);
        Check(joined.Frames.Select(f => f[0].X).SequenceEqual([0, 10, 30, 40, 40, 40]) && joined.Sounds.Length == 6, "pieces play one after another, and the last pose is held");
        IReadOnlyList<IReadOnlyList<(int X, int Y, int Z)[]>> hop = [[P(0), P(0), P(0, -200), P(0, -200)]];
        var leap = BroughtMoves.Time(new(4, new BroughtClip(0)) { Loops = true, Leaps = true }, hop, [[3, 3, 3, 3]], [[-1, -1, -1, -1]], 100);
        Check(leap.Frames[1][0].X - leap.Frames[0][0].X == -200 && leap.Frames[2][0].X > leap.Frames[1][0].X, "a creature that leaps stays where its feet are down and makes the way in the air");
        var temper = new BroughtTemper { Lunge = 80, Reach = 88 };
        Check(BroughtRam.From(temper, 5, 3) == 157 && BroughtRam.From(temper with { Lunge = 0 }, 5, 3) == 92 && BroughtRam.From(temper with { Lunge = 250 }, 9, 4) == 240,
            "an attack begins as far off as the way run until its blow, and never beyond the ram's own");
        return checks;
    }
}
