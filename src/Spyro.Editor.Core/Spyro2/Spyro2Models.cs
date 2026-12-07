using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A model the level registers: its slot in the data entry's registration table, the object class it draws,
/// where it lies in sub-file 2 and whether it is animated (its first word, the animation count, is positive) or a
/// static model (negative: minus its number of parts).</summary>
public sealed record Spyro2ModelEntry(int Slot, int Class, int Offset, int Length, int Count)
{
    public bool Animated => Count > 0;
}

/// <summary>One drawable face of a model's first frame: 3 or 4 corners (indices into <see cref="Spyro2Mesh.Vertices"/>,
/// counter-clockwise seen from the side it shows), their colours, and, when textured, each corner's colour sampled
/// from the level's texture memory at its texture position (null: a plain coloured face).</summary>
public sealed record Spyro2MeshFace(int[] Corners, ColorRgba[] Colours, bool TwoSided, YotdTexture? Texture);

/// <summary>A model's first frame for display: vertices in editor units in the object's own frame (x forward, y left,
/// z up; turn by the object's heading, 0 = +x, 64 = +y, and add its position), and faces.</summary>
public sealed record Spyro2Mesh(int Class, Vector3f[] Vertices, IReadOnlyList<Spyro2MeshFace> Faces);

/// <summary>The object models of a Spyro 2 level (USA). The data entry's header after its eight sub-file pairs holds the
/// model registrations as Spyro the Dragon's does at 0x50/0x150 (here 0x40/0x140): 64 entry offsets (words; 0 ends the
/// list) and 64 class ids (16 bits); slot 0 is class 0, Spyro's own animation pieces, at the start of sub-file 2; the
/// next slots point at the models laid back to back in sub-file 2, and a last class-0 slot marks their end. The list
/// still needs a zero offset after that slot. An animated
/// model (positive first word: its animation count; 16 sound slot bytes; +0x38 the data block; +0x3C one header per
/// animation) is laid out and
/// decoded as Year of the Dragon's (<see cref="YearOfTheDragonModels"/>; per-vertex steps from the executable's
/// 125-entry table at 0x80062674, file offset 0x52E74, read here as 128 words as the game indexes it). Static models
/// (negative first word) are not decoded yet.</summary>
public sealed class Spyro2Models
{
    public const int RegistrationOffsets = 0x40, RegistrationClasses = 0x140, Registrations = 64, ShiftTableOffset = 0x52E74;
    // Spyro's own model, the end of the model data and the zero offset each use a slot.
    public const int MaxObjectModels = Registrations - 3;
    public const string ShiftTableSha256 = "2820cb053de7d5241a092b6795b165db18458c47f257815a8d5e55d60485f6a3";
    private readonly YearOfTheDragonModels _decoder;
    private readonly byte[] _block;
    public IReadOnlyList<Spyro2ModelEntry> Entries { get; }
    public byte[] Vram { get; }

    private Spyro2Models(byte[] block, byte[] vram, uint[] shift, IReadOnlyList<Spyro2ModelEntry> entries)
    {
        _block = block; Vram = vram; Entries = entries;
        _decoder = YearOfTheDragonModels.FromBlock(block, vram, shift);
    }

    /// <summary>The level's models from the user's disc (entry and executable checked against the release).</summary>
    public static Spyro2Models Read(Spyro2Disc disc, Spyro2Level level) => Parse(level, Spyro2Levels.ReadEntry(disc, level), disc.Executable());

    /// <summary>The 128-word step table of the executable.</summary>
    public static uint[] ShiftTable(byte[] exe)
    {
        if (exe.Length < ShiftTableOffset + 512) throw new InvalidDataException("The Spyro 2 executable is too short.");
        if (Spyro2Disc.Hash(exe.AsSpan(ShiftTableOffset, 512).ToArray()) != ShiftTableSha256) throw new InvalidDataException("The Spyro 2 executable's vertex step table differs from the USA release.");
        var table = new uint[128];
        for (int i = 0; i < 128; i++) table[i] = BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(ShiftTableOffset + 4 * i));
        return table;
    }

    /// <summary>The registrations of a data entry (slot, class, entry offset), in slot order.</summary>
    public static List<(int Slot, int Class, int EntryOffset)> Registered(byte[] entry)
    {
        List<(int, int, int)> list = [];
        if (entry.Length < RegistrationClasses + 2 * Registrations) throw new InvalidDataException("The level file is too short.");
        for (int i = 0; i < Registrations; i++)
        {
            int at = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(RegistrationOffsets + 4 * i));
            if (at == 0) break;
            list.Add((i, BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(RegistrationClasses + 2 * i)), at));
        }
        return list;
    }

    internal static void CheckModelRoom(string level, int existing, int added)
    {
        if (existing + added <= MaxObjectModels) return;
        throw new InvalidDataException($"{level} has no room for more kinds of objects: the game lists at most {MaxObjectModels} object models per level, and {level} already has {existing} (these need {added} more).");
    }

    public static Spyro2Models Parse(Spyro2Level level, byte[] entry, byte[] exe)
    {
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        var (start, size) = subs[2];
        byte[] block = entry.AsSpan(start, size).ToArray();
        byte[] vram = entry.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray();
        var registered = Registered(entry);
        List<Spyro2ModelEntry> entries = [];
        var offsets = registered.Select(r => r.EntryOffset - start).ToList();
        for (int i = 0; i < registered.Count; i++)
        {
            int at = offsets[i];
            // After slot 0 (class 0, Spyro's pieces), a class-0 slot marks the end of the models.
            if (registered[i].Slot > 0 && registered[i].Class == 0) break;
            if (at < 0 || at + 0x18 > size) throw new InvalidDataException($"{level.Name}'s model {registered[i].Class} lies outside its model file.");
            int next = offsets.Where(o => o > at).DefaultIfEmpty(size).Min();
            entries.Add(new(registered[i].Slot, registered[i].Class, at, next - at, BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(at))));
        }
        return new(block, vram, ShiftTable(exe), entries);
    }

    /// <summary>The registration of a class (null: the level has no model for it).</summary>
    public Spyro2ModelEntry? Find(int cls) => Entries.FirstOrDefault(e => e.Class == cls && e.Slot > 0);

    /// <summary>A registered model's bytes as the level stores them (its offsets count from its own start).</summary>
    public byte[] ModelBytes(Spyro2ModelEntry model) => _block.AsSpan(model.Offset, model.Length).ToArray();

    /// <summary>An animated model's animations (Year of the Dragon's decoder).</summary>
    public IReadOnlyList<YotdAnimation> Animations(Spyro2ModelEntry model) =>
        model.Animated ? _decoder.Animated(model.Offset) : throw new InvalidDataException($"Model {model.Class} is a static model; static models are not decoded yet.");

    /// <summary>The first frame of the first animation as a display mesh (null for a static model or one that does not
    /// decode). Model units are world units (x forward, y right, z down: a sign's lettering reads correctly so); the mesh is
    /// in editor units with y left and z up.</summary>
    public Spyro2Mesh? Mesh(int cls)
    {
        if (Find(cls) is not { Animated: true } model) return null;
        IReadOnlyList<YotdAnimation> animations;
        try { animations = Animations(model); }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException) { return null; }
        if (animations.Count == 0 || animations[0].Frames.Count == 0) return null;
        var frame = animations[0].Frames[0];
        var vertices = frame.Select(p => new Vector3f(p.X / 16f, -p.Y / 16f, -p.Z / 16f)).ToArray();
        var faces = animations[0].Faces.Where(f => f.Vertices.All(v => v >= 0 && v < vertices.Length))
            .Select(f => new Spyro2MeshFace(f.Vertices, [.. f.Colours.Select(c => new ColorRgba(c.R, c.G, c.B))], f.TwoSided, f.Texture)).ToList();
        return new(cls, vertices, faces);
    }

    /// <summary>A texel of a model texture (15-bit colour; 0 is see-through), from the level's half of texture memory.</summary>
    public ushort Texel(YotdTexture t, int u, int v)
    {
        ushort Half(int x, int y) => x is >= 0 and < 512 && y is >= 0 and < 512 ? BinaryPrimitives.ReadUInt16LittleEndian(Vram.AsSpan(y * 1024 + x * 2)) : (ushort)0;
        int pageX = (t.Page & 15) * 64 - 512, pageY = (t.Page >> 4 & 1) * 256, y = pageY + v;
        return t.Depth switch
        {
            0 => Half(t.ClutX - 512 + (Half(pageX + u / 4, y) >> (u % 4 * 4) & 15), t.ClutY),
            1 => Half(t.ClutX - 512 + (Half(pageX + u / 2, y) >> (u % 2 * 8) & 255), t.ClutY),
            _ => Half(pageX + u, y),
        };
    }
}
