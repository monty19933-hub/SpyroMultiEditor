using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Small square pictures of Year of the Dragon's objects, drawn from the game itself as the Spyro 2 tab draws Spyro
/// 2's (<see cref="Spyro2ModelPictures.Draw"/>: the PlayStation's texel-times-colour, see-through texels, blending, a depth
/// test, three times larger and averaged down): a class's own model as its area registers it (an animated model's first
/// frame through <see cref="YearOfTheDragonModels"/>' decoder over the executable's step table; a static model's part
/// through <see cref="Spyro2StaticModels"/>, the same layout), with its pictures read from the level's texture memory.
/// Nothing is kept but the result (the editor keeps it in the project's editor-cache).</summary>
public static class YearOfTheDragonModelPictures
{
    public const int Size = Spyro2ModelPictures.Size;
    /// <summary>Changes when the pictures are drawn differently (the cache keeps pictures per version).</summary>
    public const int Version = 1;

    /// <summary>The executable's 128-word vertex step table (checked against the release).</summary>
    public static uint[] ShiftTable(byte[] exe)
    {
        if (exe.Length < YearOfTheDragonModels.ShiftTableOffset + 512) throw new InvalidDataException("The Spyro: Year of the Dragon executable is too short.");
        byte[] table = exe.AsSpan(YearOfTheDragonModels.ShiftTableOffset, 512).ToArray();
        if (Convert.ToHexStringLower(SHA256.HashData(table)) != YearOfTheDragonModels.ShiftTableSha256)
            throw new InvalidDataException("This Spyro: Year of the Dragon disc's vertex step table differs from the USA Rev 1 release.");
        var shift = new uint[128];
        for (int i = 0; i < 128; i++) shift[i] = BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan(4 * i));
        return shift;
    }

    public static uint[] ShiftTable(YearOfTheDragonDisc disc) => ShiftTable(disc.Executable());

    /// <summary>Which picture an object shows: its class and part (a gem's by its value, any other static model's by its
    /// animation byte; an animated model always shows its first animation), and a gem's light.</summary>
    public static (int Class, int Part, (byte R, byte G, byte B)? Light) KeyFor(YotdAreaObject o)
    {
        bool gem = YearOfTheDragonClasses.Find(o.Class).Kind == "gem";
        return gem && Spyro2ModelPictures.GemLight(o.Byte50) is { } light ? (o.Class, Spyro2ModelPictures.GemPart(o.Byte50), light) : (o.Class, o.AnimationByte, null);
    }

    /// <summary>The picture of the class's model in this area (null: the area has no model for it, or it draws nothing).</summary>
    public static Rgba32[]? Render(YearOfTheDragonAreaData area, uint[] shift, int cls, int part = 0, (byte R, byte G, byte B)? light = null, int size = Size)
    {
        if (area.FindModel(cls) is not { } entry) return null;
        Vector3[] points;
        List<Spyro2ModelPictures.PictureFace> faces;
        try
        {
            if (entry.Animated)
            {
                var animations = YearOfTheDragonModels.FromBlock(area.ModelBlock, area.Vram, shift).Animated(entry.Offset);
                if (animations.Count == 0 || animations[0].Frames.Count == 0) return null;
                var frame = animations[0].Frames[0];
                // Model units are world units, x forward, y right, z down: the editor's are y left, z up.
                points = [.. frame.Select(p => new Vector3(p.X / 16f, -p.Y / 16f, -p.Z / 16f))];
                faces = [.. animations[0].Faces.Where(f => f.Vertices.All(v => v >= 0 && v < points.Length))
                    .Select(f => new Spyro2ModelPictures.PictureFace(f.Vertices, f.Colours, f.Texture, false, f.TwoSided))];
            }
            else
            {
                var parts = Spyro2StaticModels.Read(area.ModelBytes(entry));
                if (parts.Count == 0) return null;
                var chosen = parts[part >= 0 && part < parts.Count ? part : 0];
                points = [.. chosen.Vertices.Select(v => new Vector3(v.X, -v.Y, -v.Z))];
                faces = [.. chosen.Faces.Select(f => new Spyro2ModelPictures.PictureFace(f.Vertices, f.Colours, f.Texture, f.Lit, false))];
            }
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException or ArgumentException) { return null; }
        byte[] vram = area.Vram;
        return Spyro2ModelPictures.Draw((t, u, v) => Spyro2ModelPictures.Texel(vram, t, u, v), points, faces, light, size);
    }

    /// <summary>A file name for a key: class, part and light (e.g. <c>001-p2-325AFF</c>).</summary>
    public static string FileName((int Class, int Part, (byte R, byte G, byte B)? Light) key) => Spyro2ModelPictures.FileName(key);
}
