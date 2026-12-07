using System.Numerics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Small square pictures of Spyro 2's objects, drawn from the game itself: a class's own model as the level holds it
/// (<see cref="Spyro2Models"/>: an animated model's first frame through Year of the Dragon's decoder, or a static model's part
/// through <see cref="Spyro2StaticModels"/>), with its own pictures read from the level's texture memory, seen from the front
/// left and a little above, on a see-through background with a thin dark rim. Nothing is kept but the result (the editor
/// keeps it in the project's editor-cache); no game data is in the editor.
/// <para>Faces are drawn as the PlayStation draws them: a textured face's texel times its corner colour over 128 (128 shows
/// the picture as painted), texel 0 see-through, an untextured face in its corner colours shaded across it; faces the game
/// lights itself (static modes 2 and 3, the gems' glint) take a plain light from the front, in the gem's own colour for a
/// gem. Hidden faces are hidden (a depth test); drawn three times larger and averaged down, so edges are smooth.</para></summary>
public static class Spyro2ModelPictures
{
    /// <summary>The pictures' width and height (pixels).</summary>
    public const int Size = 96;
    /// <summary>Changes when the pictures are drawn differently (the cache keeps pictures per version).</summary>
    public const int Version = 2;
    private const int Supersample = 3;

    /// <summary>The colour the game lights a gem with, by its value (null: not a gem's value).</summary>
    public static (byte R, byte G, byte B)? GemLight(int value) => value switch
    {
        1 => (235, 40, 40), 2 => (40, 220, 60), 5 => (50, 90, 255), 10 => (255, 205, 40), 25 => (235, 70, 225), _ => null,
    };

    /// <summary>The static model part a gem of this value shows (the game picks its cut by value).</summary>
    public static int GemPart(int value) => value switch { 2 => 1, 5 => 2, 10 => 3, 25 => 4, _ => 0 };

    /// <summary>Which picture an object shows: its class, the part (a gem's by its value, other objects' by their animation
    /// byte, +0x3C, which picks a static model's part; an animated model always shows its first animation) and a gem's
    /// light. Objects with the same key share one picture.</summary>
    public static (int Class, int Part, (byte R, byte G, byte B)? Light) KeyFor(int cls, int gems, int animationByte, bool gem) =>
        (gem || cls == SharedGemHolder) && GemLight(gems) is { } light ? (cls, GemPart(gems), light) : (cls, animationByte, null);

    /// <summary>The gem holder no level registers a model for (<see cref="Spyro2Classes"/> 128): it is drawn as the gem it
    /// holds (the level's gem model, its cut and colour by value).</summary>
    public const int SharedGemHolder = 128;

    /// <summary>The picture of a kind of a level: its level's own model; else, for the shared gem holder, the gem it holds;
    /// else the first level that registers a model for the class (<paramref name="modelLevels"/>). Null: no model anywhere.
    /// <paramref name="modelsOf"/> reads (and may keep) a level's models.</summary>
    public static Rgba32[]? Render(int level, int cls, int part, (byte R, byte G, byte B)? light, Func<int, Spyro2Models?> modelsOf,
        IReadOnlyDictionary<int, int> modelLevels, int size = Size)
    {
        var own = modelsOf(level);
        if (own?.Find(cls) is { } entry) return Render(own, cls, entry.Animated ? 0 : part, light, size);
        if (cls == SharedGemHolder && light != null && own?.Find(1) != null) return Render(own, 1, part, light, size);
        if (modelLevels.TryGetValue(cls, out int other) && other != level && modelsOf(other) is { } elsewhere && elsewhere.Find(cls) is { } found)
            return Render(elsewhere, cls, found.Animated ? 0 : part, light, size);
        return null;
    }

    /// <summary>The key of a placed object (<see cref="KeyFor(int,int,int,bool)"/>).</summary>
    public static (int Class, int Part, (byte R, byte G, byte B)? Light) KeyFor(Spyro2Object o) =>
        KeyFor(o.Class, o.Byte50, o.Record.Length > 0x3C ? o.Record[0x3C] : 0, Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Gem);

    /// <summary>A file name for a key: class, part and light (e.g. <c>0A0-p2-325AFF</c>).</summary>
    public static string FileName((int Class, int Part, (byte R, byte G, byte B)? Light) key) =>
        $"{key.Class:X3}-p{key.Part}" + (key.Light is { } l ? $"-{l.R:X2}{l.G:X2}{l.B:X2}" : "");

    /// <summary>A face to draw: corners (3 or 4, perimeter order, counter-clockwise seen from its shown side) into the point
    /// list, each corner's colour, its texture (null: plain), whether the game lights it itself (static modes 2 and 3)
    /// and whether both sides show. A textured face whose texture asks for it is blended as the PlayStation blends it
    /// (<see cref="YotdTexture.SeeThrough"/>, mode in page bits 5-6: half and half, added, taken away, a quarter added)
    /// wherever its texel's top bit is set.</summary>
    public sealed record PictureFace(int[] Corners, (byte R, byte G, byte B)[] Colours, YotdTexture? Texture, bool Lit, bool TwoSided);

    /// <summary>The picture of the class's model in this level (null: the level has no model for the class, or it draws
    /// nothing): <paramref name="size"/> x <paramref name="size"/> pixels, row by row. <paramref name="part"/> picks a static
    /// model's part (the object's animation byte, or <see cref="GemPart"/>); <paramref name="light"/> colours the faces the
    /// game lights itself (a gem's colour).</summary>
    public static Rgba32[]? Render(Spyro2Models models, int cls, int part = 0, (byte R, byte G, byte B)? light = null, int size = Size)
    {
        if (models.Find(cls) is not { } entry) return null;
        Vector3[] points;
        List<PictureFace> faces;
        if (entry.Animated)
        {
            if (models.Mesh(cls) is not { } mesh) return null;
            points = [.. mesh.Vertices.Select(v => new Vector3(v.X, v.Y, v.Z))];
            faces = [.. mesh.Faces.Select(f => new PictureFace(f.Corners, [.. f.Colours.Select(c => (c.R, c.G, c.B))], f.Texture, false, f.TwoSided))];
        }
        else
        {
            IReadOnlyList<Spyro2StaticPart> parts;
            try { parts = Spyro2StaticModels.Read(models.ModelBytes(entry)); }
            catch (InvalidDataException) { return null; }
            if (parts.Count == 0) return null;
            var chosen = parts[part >= 0 && part < parts.Count ? part : 0];
            // The game's model axes (x forward, y right, z down) as the editor's (x forward, y left, z up).
            points = [.. chosen.Vertices.Select(v => new Vector3(v.X, -v.Y, -v.Z))];
            faces = [.. chosen.Faces.Select(f => new PictureFace(f.Vertices, f.Colours, f.Texture, f.Lit, false))];
        }
        return Draw(models.Texel, points, faces, light, size);
    }

    /// <summary>Where each class's model is in the game: the first level (index) that registers one, for a kind whose own
    /// level has none (it is drawn from that level's model and pictures).</summary>
    public static Dictionary<int, int> ModelLevels(Spyro2Disc disc)
    {
        Dictionary<int, int> found = [];
        foreach (var level in Spyro2Levels.All)
        {
            byte[] entry;
            try { entry = Spyro2Levels.ReadEntry(disc, level); }
            catch (InvalidDataException) { continue; }
            foreach (var (slot, cls, _) in Spyro2Models.Registered(entry))
                if (slot > 0 && cls != 0) found.TryAdd(cls, level.Index);
        }
        return found;
    }

    /// <summary>A texel of a level's half of texture memory (x 512-1023, 512 rows, 1,024 bytes a row: Spyro 2's and Spyro
    /// the Dragon's levels keep theirs alike), 15-bit, 0 see-through.</summary>
    public static ushort Texel(byte[] vram, YotdTexture t, int u, int v)
    {
        ushort Half(int x, int y) => x is >= 0 and < 512 && y is >= 0 and < 512 && (y * 1024 + x * 2 + 2) <= vram.Length ? (ushort)(vram[y * 1024 + x * 2] | vram[y * 1024 + x * 2 + 1] << 8) : (ushort)0;
        int pageX = (t.Page & 15) * 64 - 512, pageY = (t.Page >> 4 & 1) * 256, y = pageY + v;
        return t.Depth switch
        {
            0 => Half(t.ClutX - 512 + (Half(pageX + u / 4, y) >> (u % 4 * 4) & 15), t.ClutY),
            1 => Half(t.ClutX - 512 + (Half(pageX + u / 2, y) >> (u % 2 * 8) & 255), t.ClutY),
            _ => Half(pageX + u, y),
        };
    }

    /// <summary>The picture of a Spyro the Dragon model (its package, and its level's texture memory; a shared model's
    /// pictures are not in a level, so it is drawn in its own colours): the first frame of its first animation. Its faces are
    /// stored as strips (corners 0 1 2, then 1 2 3) in the game's model axes (x forward, y right, z down).</summary>
    public static Rgba32[]? RenderSpyro1(byte[] package, byte[] vram, int size = Size)
    {
        Spyro1Model model;
        try { model = Spyro1Models.Read(package); }
        catch (InvalidDataException) { return null; }
        if (model.Animations.FirstOrDefault(a => a.Frames.Count > 0) is not { } animation) return null;
        var points = animation.Frames[0].Select(p => new Vector3(p.X, -p.Y, -p.Z)).ToArray();
        var faces = new List<PictureFace>();
        foreach (var f in animation.Faces)
        {
            var corners = f.Corners.Length == 4 ? new[] { f.Corners[0], f.Corners[1], f.Corners[3], f.Corners[2] } : f.Corners;
            YotdTexture? texture = null;
            if (f.Textured)
            {
                // GPU words: the page (x/64 bits 0-3, y/256 bit 4, blend bits 5-6, depth bits 7-8) and the palette.
                int depth = (f.Page >> 7) & 3;
                texture = new YotdTexture((f.Page & 0x7F) | ((depth & 1) << 7), depth >> 1, (f.Clut & 0x3F) * 16, (f.Clut >> 6) & 0x1FF,
                    [.. corners.Select(c => ((int)c.U, (int)c.V))]);
            }
            faces.Add(new PictureFace([.. corners.Select(c => c.Vertex)], [.. corners.Select(c => (c.R, c.G, c.B))], texture, false, true));
        }
        return Draw((t, u, v) => Texel(vram, t, u, v), points, faces, null, size);
    }

    /// <summary>Draws faces (any game's model: <paramref name="texel"/> reads its texture memory, 15-bit, 0 see-through).</summary>
    public static Rgba32[]? Draw(Func<YotdTexture, int, int, ushort> texel, Vector3[] points, IReadOnlyList<PictureFace> faces,
        (byte R, byte G, byte B)? light = null, int size = Size)
    {
        var drawn = faces.Where(f => f.Corners.Length >= 3 && f.Corners.All(c => c >= 0 && c < points.Length)).ToList();
        if (drawn.Count == 0) return null;
        var used = drawn.SelectMany(f => f.Corners).Distinct().ToList();

        // Seen from the front left, a little above (the object faces +x; its left is +y); a flat thing (a hole, a pad, a
        // sign lying down) from higher up, as the game's camera sees it from Spyro's height.
        float zLow = used.Min(i => points[i].Z), zHigh = used.Max(i => points[i].Z);
        float xSpan = used.Max(i => points[i].X) - used.Min(i => points[i].X), ySpan = used.Max(i => points[i].Y) - used.Min(i => points[i].Y);
        float across = Math.Max(xSpan, ySpan);
        bool flat = zHigh - zLow < 0.3f * across;
        // A thing standing as a thin sheet (a leaf, a sign, a banner) is seen from its broad side, not edge on.
        double yawDegrees = ySpan < 0.25f * xSpan && !flat ? 70 : xSpan < 0.25f * ySpan && !flat ? 18 : 35;
        double yaw = yawDegrees * Math.PI / 180, pitch = (flat ? 52 : 22) * Math.PI / 180;
        var toCamera = new Vector3((float)(Math.Cos(pitch) * Math.Cos(yaw)), (float)(Math.Cos(pitch) * Math.Sin(yaw)), (float)Math.Sin(pitch));
        var right = Vector3.Normalize(Vector3.Cross(-toCamera, Vector3.UnitZ));
        var up = Vector3.Cross(right, -toCamera);
        // The light the game's own lit faces take: from above, in front and a little to the left of the viewer.
        var lightFrom = Vector3.Normalize(toCamera * 0.7f + new Vector3(0, 0, 1) + right * -0.35f);
        var half = Vector3.Normalize(lightFrom + toCamera);

        var screen = new Vector3[points.Length];
        foreach (int i in used) screen[i] = new Vector3(Vector3.Dot(points[i], right), -Vector3.Dot(points[i], up), Vector3.Dot(points[i], toCamera));
        float minX = used.Min(i => screen[i].X), maxX = used.Max(i => screen[i].X), minY = used.Min(i => screen[i].Y), maxY = used.Max(i => screen[i].Y);
        float extent = Math.Max(maxX - minX, maxY - minY);
        if (extent <= 0.0001f) return null;
        int big = size * Supersample;
        float margin = big * 0.06f, scale = (big - 2 * margin) / extent;
        float offsetX = big / 2f - (minX + maxX) / 2f * scale, offsetY = big / 2f - (minY + maxY) / 2f * scale;
        foreach (int i in used) screen[i] = new Vector3(screen[i].X * scale + offsetX, screen[i].Y * scale + offsetY, screen[i].Z);

        // Premultiplied colour and coverage per pixel, with depth for the solid faces.
        var buffer = new Buffer(big);
        bool any = false;
        // Solid faces first, then the blended ones from far to near over them, as the game draws its see-through faces last.
        var order = drawn.Select(f => (Face: f, Blend: f.Texture is { SeeThrough: true } t ? (t.Page >> 5) & 3 : -1,
                Depth: f.Corners.Average(c => screen[c].Z)))
            .OrderBy(f => f.Blend >= 0).ThenBy(f => f.Blend >= 0 ? f.Depth : 0).ToList();
        foreach (var (face, blend, _) in order)
        {
            // One-sided faces turned away are not drawn (the game culls them too).
            var a3 = screen[face.Corners[0]]; var b3 = screen[face.Corners[1]]; var c3 = screen[face.Corners[2]];
            float turn = (b3.X - a3.X) * (c3.Y - a3.Y) - (b3.Y - a3.Y) * (c3.X - a3.X);
            if (!face.TwoSided && CullSign * turn < 0) continue;
            (byte R, byte G, byte B)[] shades = face.Colours;
            if (face.Lit) shades = Lit(face, points, toCamera, lightFrom, half, light);
            for (int k = 1; k + 1 < face.Corners.Length; k++)
                any |= Triangle(texel, screen, face, shades, 0, k, k + 1, buffer, blend);
        }
        if (!any) return null;
        return Finish(buffer, size);
    }

    /// <summary>Which turn of a face's corners on the picture means it faces the viewer (counter-clockwise in the model,
    /// seen on a picture whose rows run down).</summary>
    private const float CullSign = -1;

    /// <summary>A face the game lights itself: a plain light on its own slope, and for a gem (lit in its value's colour) the
    /// glint its facets throw: a strong highlight where a facet turns the light toward the viewer, so the cut reads.</summary>
    private static (byte R, byte G, byte B)[] Lit(PictureFace face, Vector3[] points, Vector3 toCamera, Vector3 lightFrom, Vector3 half, (byte R, byte G, byte B)? light)
    {
        var a = points[face.Corners[0]]; var n = Vector3.Cross(points[face.Corners[1]] - a, points[face.Corners[2]] - a);
        if (n.LengthSquared() < 1e-12f) n = toCamera;
        n = Vector3.Normalize(n);
        if (Vector3.Dot(n, toCamera) < 0) n = -n;
        float diffuse = Math.Max(0, Vector3.Dot(n, lightFrom)), facing = Math.Max(0, Vector3.Dot(n, toCamera));
        Vector3 shade;
        if (light is { } gem)
        {
            var colour = new Vector3(gem.R, gem.G, gem.B);
            float glint = MathF.Pow(Math.Max(0, Vector3.Dot(n, half)), 9);
            // As the game shows them: facets turned away a deep version of the colour, those toward the light the colour
            // itself, and the glint going toward white, so the cut reads.
            shade = colour * (0.18f + 0.7f * diffuse + 0.2f * facing) + new Vector3(255) * (1.0f * glint);
        }
        else shade = new Vector3(196) * (0.42f + 0.58f * diffuse);
        // A textured lit face: the light multiplies its picture, 128 showing it as painted.
        if (face.Texture != null) shade *= 128f / 196f;
        var c = Vector3.Clamp(shade, Vector3.Zero, new Vector3(255));
        var rgb = ((byte)c.X, (byte)c.Y, (byte)c.Z);
        return [.. face.Corners.Select(_ => rgb)];
    }

    private sealed class Buffer(int size)
    {
        public readonly int Size = size;
        public readonly Vector3[] Colour = new Vector3[size * size];   // premultiplied
        public readonly float[] Alpha = new float[size * size];
        public readonly float[] Depth = Enumerable.Repeat(float.NegativeInfinity, size * size).ToArray();
    }

    private static bool Triangle(Func<YotdTexture, int, int, ushort> texel, Vector3[] screen, PictureFace face, (byte R, byte G, byte B)[] shades,
        int ia, int ib, int ic, Buffer buffer, int blend)
    {
        int big = buffer.Size;
        Vector3 a = screen[face.Corners[ia]], b = screen[face.Corners[ib]], c = screen[face.Corners[ic]];
        float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        if (Math.Abs(area) < 1e-6f) return false;
        int x0 = Math.Max(0, (int)MathF.Floor(Math.Min(a.X, Math.Min(b.X, c.X)))), x1 = Math.Min(big - 1, (int)MathF.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
        int y0 = Math.Max(0, (int)MathF.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)))), y1 = Math.Min(big - 1, (int)MathF.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
        Vector3 Shade(int corner) => new(shades[corner].R, shades[corner].G, shades[corner].B);
        Vector3 sa = Shade(ia), sb = Shade(ib), sc = Shade(ic);
        var t = face.Texture;
        Vector2 ua = default, ub = default, uc = default;
        int uMin = 0, uMax = 0, vMin = 0, vMax = 0;
        if (t != null)
        {
            ua = new(t.Uv[ia].U + 0.5f, t.Uv[ia].V + 0.5f); ub = new(t.Uv[ib].U + 0.5f, t.Uv[ib].V + 0.5f); uc = new(t.Uv[ic].U + 0.5f, t.Uv[ic].V + 0.5f);
            uMin = t.Uv.Min(p => p.U); uMax = t.Uv.Max(p => p.U); vMin = t.Uv.Min(p => p.V); vMax = t.Uv.Max(p => p.V);
        }
        bool drew = false;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float w0 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                float w1 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                float w2 = 1 - w0 - w1;
                if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
                float z = w0 * a.Z + w1 * b.Z + w2 * c.Z;
                int i = y * big + x;
                if (z <= buffer.Depth[i]) continue;
                Vector3 shade = sa * w0 + sb * w1 + sc * w2;
                Vector3 pixel;
                bool blended = blend >= 0;
                if (t != null)
                {
                    Vector2 uv = ua * w0 + ub * w1 + uc * w2;
                    int u = Math.Clamp((int)MathF.Floor(uv.X), uMin, Math.Max(uMin, uMax)), v = Math.Clamp((int)MathF.Floor(uv.Y), vMin, Math.Max(vMin, vMax));
                    ushort tx = texel(t, u, v);
                    if (tx == 0) continue;
                    // Only texels with the top bit set are blended; the others of a see-through face are solid.
                    blended &= (tx & 0x8000) != 0;
                    pixel = new Vector3((tx & 31) << 3, (tx >> 5 & 31) << 3, (tx >> 10 & 31) << 3) * shade / 128f;
                }
                else pixel = shade;
                pixel = Vector3.Clamp(pixel, Vector3.Zero, new Vector3(255));
                if (!blended)
                {
                    buffer.Depth[i] = z;
                    buffer.Colour[i] = pixel; buffer.Alpha[i] = 1;
                }
                else
                {
                    // Over what is there (or over nothing: then only what it adds shows, as a glow does on the screen).
                    Vector3 dst = buffer.Colour[i]; float da = buffer.Alpha[i];
                    switch (blend)
                    {
                        case 0: buffer.Colour[i] = dst * 0.5f + pixel * 0.5f; buffer.Alpha[i] = da * 0.5f + 0.5f; break;
                        case 1: buffer.Colour[i] = Vector3.Min(dst + pixel, new Vector3(255)); buffer.Alpha[i] = Math.Max(da, Math.Max(pixel.X, Math.Max(pixel.Y, pixel.Z)) / 255f); break;
                        case 2: buffer.Colour[i] = Vector3.Max(dst - pixel, Vector3.Zero); buffer.Alpha[i] = da + (1 - da) * (pixel.X + pixel.Y + pixel.Z) / 765f; break;
                        default: buffer.Colour[i] = Vector3.Min(dst + pixel * 0.25f, new Vector3(255)); buffer.Alpha[i] = Math.Max(da, Math.Max(pixel.X, Math.Max(pixel.Y, pixel.Z)) / 1020f); break;
                    }
                }
                drew = true;
            }
        return drew;
    }

    /// <summary>Averaged down to the picture's size, then a thin dark rim under the edges so it reads on any ground.</summary>
    private static Rgba32[]? Finish(Buffer buffer, int size)
    {
        int big = buffer.Size;
        var result = new Rgba32[size * size];
        var alpha = new float[size * size];
        var sum = new Vector3[size * size];
        float cell = 1f / (Supersample * Supersample);
        for (int y = 0; y < big; y++)
            for (int x = 0; x < big; x++)
            {
                int i = y * big + x, o = y / Supersample * size + x / Supersample;
                alpha[o] += buffer.Alpha[i] * cell;
                sum[o] += buffer.Colour[i] * (buffer.Alpha[i] <= 0 ? 0 : 1) * cell * (buffer.Alpha[i] >= 1 ? 1 : 1);
            }
        bool any = false;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int o = y * size + x;
                float a = Math.Min(1, alpha[o]), rim = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (x + dx >= 0 && y + dy >= 0 && x + dx < size && y + dy < size) rim = Math.Max(rim, Math.Min(1, alpha[(y + dy) * size + x + dx]));
                rim *= 0.72f;
                // sum holds premultiplied colour (a solid pixel: colour x 1; a blended one: its premultiplied sum).
                Vector3 c = a > 0 ? sum[o] / a : Vector3.Zero;
                float outA = a + rim * (1 - a);
                if (outA <= 0.002f) continue;
                var rimColour = new Vector3(22, 28, 36);
                Vector3 mixed = (c * a + rimColour * rim * (1 - a)) / outA;
                result[o] = new Rgba32((byte)Math.Clamp(mixed.X, 0, 255), (byte)Math.Clamp(mixed.Y, 0, 255), (byte)Math.Clamp(mixed.Z, 0, 255), (byte)Math.Clamp(outA * 255, 0, 255));
                any |= a > 0.05f;
            }
        return any ? result : null;
    }
}
