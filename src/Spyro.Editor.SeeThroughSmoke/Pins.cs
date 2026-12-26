using System.Buffers.Binary;
using System.Reflection;
using System.Security.Cryptography;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;

/// <summary>Reference levels and a texture write with no see-through faces, built only from what Spyro.Editor.Core had
/// before see-through faces (public types; the compiler through reflection), so this class also runs against that
/// earlier Core: its hashes were taken there and are pinned in <see cref="Free"/>. Any change to them means a level
/// without see-through faces no longer builds byte for byte as before.</summary>
static class Pins
{
    public static int Print()
    {
        foreach (var (name, hash) in Hashes()) Console.WriteLine($"pin {name} {hash}");
        return 0;
    }

    public static IReadOnlyList<(string Name, string Hash)> Hashes() =>
        [.. Levels().Select(l => (l.Name, Sha(l.Bundle))), ("texture-write", Sha(TextureWrite()))];

    public static IReadOnlyList<(string Name, byte[] Bundle)> Levels() =>
        [("editor-level", Compile(EditorLevel(), EditorMaterials)), ("imported-level", Compile(ImportedLevel(), ImportedMaterials))];

    static string Sha(byte[] b) => Convert.ToHexStringLower(SHA256.HashData(b));

    /// <summary>NativeAuthoredMesh.Compile (internal), called as Create BIN calls it.</summary>
    public static byte[] Compile(SceneDocument doc, IReadOnlyList<AuthoredMaterial> materials)
    {
        var type = typeof(SceneDocument).Assembly.GetType("Spyro.Editor.Core.Exporting.NativeAuthoredMesh", true)!;
        var method = type.GetMethod("Compile", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static,
            [typeof(SceneDocument), typeof(IReadOnlyList<AuthoredMaterial>)]) ?? throw new MissingMethodException("NativeAuthoredMesh.Compile");
        try { return (byte[])method.Invoke(null, [doc, materials])!; }
        catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
    }

    public static string Id(string key) => new Guid(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)).AsSpan(0, 16)).ToString("N");
    static ColorRgba Grey(int v) => new((byte)v, (byte)v, (byte)v);

    static readonly AuthoredMaterial Rock = new(10, 3), Grass = new(12, 7);
    static readonly AuthoredMaterial[] EditorMaterials = [Rock, Grass];

    /// <summary>An editor-made level: a 12 x 12 floor of 64-unit tiles in two retail textures, a textured ramp, and
    /// untextured faces (drawn from their collision lattice).</summary>
    public static SceneDocument EditorLevel()
    {
        List<AuthoredSurface> s = [];
        for (int i = 0; i < 12; i++)
            for (int j = 0; j < 12; j++)
            {
                float x = 2000 + 64 * i, y = 3000 + 64 * j;
                s.Add(new(Id($"e:{i}:{j}"), [new(x, y, 600), new(x + 64, y, 600), new(x + 64, y + 64, 600), new(x, y + 64, 600)], Grey(120 + i * 5),
                    (i + j) % 3 == 0 ? Grass : Rock, [Grey(120), Grey(130), Grey(140), Grey(150)], [Grey(60), Grey(70), Grey(80), Grey(90)]));
            }
        s.Add(new(Id("ramp"), [new(2768, 3000, 600), new(2896, 3000, 664), new(2896, 3128, 664), new(2768, 3128, 600)], Grey(100), Rock));
        s.Add(new(Id("plain1"), [new(1800, 3000, 600), new(1864, 3000, 600), new(1864, 3064, 600)], new(140, 90, 60), null));
        s.Add(new(Id("plain2"), [new(1800, 3000, 600), new(1864, 3064, 600), new(1800, 3064, 600)], new(150, 100, 70), null));
        return SceneDocument.New("PIN EDITOR") with { Id = Id("editor-doc"), Spawn = new(2100, 3100, 640), Surfaces = s };
    }

    static readonly AuthoredMaterial Floor = new(14, 2) { Image = "/pins/floor.png" }, Wall = new(14, 5) { Image = "/pins/wall.png" },
        Pool = new(16, 9) { Image = "/pins/pool.png" };
    static readonly AuthoredMaterial[] ImportedMaterials = [Floor, Wall, Pool];

    /// <summary>An imported level (Spyro 2 / Year of the Dragon style): sectors, a 9 x 9 floor with its own distant mesh,
    /// two-sided and reversed walls, faces with no collision, a pool of water, lava and undrawn collision.</summary>
    public static SceneDocument ImportedLevel()
    {
        List<AuthoredSurface> s = [];
        for (int i = 0; i < 9; i++)
            for (int j = 0; j < 9; j++)
            {
                float x = 4000 + 64 * i, y = 4000 + 64 * j;
                bool pool = i is >= 3 and <= 5 && j is >= 3 and <= 5;
                float z = pool ? 560 : 600;
                s.Add(new(Id($"i:{i}:{j}"), [new(x, y, z), new(x + 64, y, z), new(x + 64, y + 64, z), new(x, y + 64, z)], Grey(128),
                    pool ? Pool : Floor, [Grey(128), Grey(120), Grey(110), Grey(100)], [Grey(64), Grey(60), Grey(55), Grey(50)])
                    { Sector = 7, Kind = pool ? AuthoredSurfaceKind.Water : null, TwoSided = pool });
            }
        s.Add(new(Id("wall"), [new(4700, 4000, 600), new(4800, 4000, 600), new(4800, 4000, 700), new(4700, 4000, 700)], Grey(90), Wall) { Sector = 9 });
        s.Add(new(Id("wall-r"), [new(4700, 4200, 600), new(4800, 4200, 600), new(4800, 4200, 700), new(4700, 4200, 700)], Grey(90), Wall) { Sector = 9, FrontReversed = true });
        s.Add(new(Id("leaf"), [new(4700, 4400, 650), new(4800, 4400, 650), new(4800, 4500, 650), new(4700, 4500, 650)], Grey(90), Wall) { Sector = 9, TwoSided = true, NoCollision = true });
        s.Add(new(Id("lava"), [new(4700, 4600, 590), new(4800, 4600, 590), new(4800, 4700, 590), new(4700, 4700, 590)], new(200, 80, 20), Floor) { Sector = 11, Kind = AuthoredSurfaceKind.Lava });
        AuthoredFarMesh far = new(7, [new(4000, 4000, 600), new(4576, 4000, 600), new(4576, 4576, 600), new(4000, 4576, 600)], [Grey(70), Grey(40)],
            [new([0, 1, 2, 3], [0, 0, 1, 1])]);
        return SceneDocument.New("PIN IMPORTED") with
        {
            Id = Id("imported-doc"), Spawn = new(4100, 4100, 640), Surfaces = s, FarMeshes = [far],
            CollisionFaces = [new([new(3900, 3900, 600), new(3900, 3900, 800), new(3900, 4100, 800)]), new([new(4700, 4800, 500), new(4800, 4800, 500), new(4800, 4900, 500)], AuthoredSurfaceKind.Water)],
        };
    }

    /// <summary>A level texture list with one texture in the canonical layout (Spyro the Dragon's own: far 4 bpp tile with 16
    /// distance palettes, four 8 bpp normal quarters, sixteen 8 bpp close tiles) and its texture memory.</summary>
    public static (byte[] Vram, byte[] List) TextureFixture()
    {
        byte[] list = new byte[8 + 184];
        BinaryPrimitives.WriteInt32LittleEndian(list, list.Length);
        BinaryPrimitives.WriteInt32LittleEndian(list.AsSpan(4), 1);
        void Descriptor(int i, byte u0, byte v0, ushort clut, byte u1, byte v1, byte page, byte flags)
        {
            int at = i < 2 ? 8 + i * 8 : 8 + 16 + (i - 2) * 8;
            list[at] = u0; list[at + 1] = v0; BinaryPrimitives.WriteUInt16LittleEndian(list.AsSpan(at + 2), clut);
            list[at + 4] = u1; list[at + 5] = v1; list[at + 6] = page; list[at + 7] = flags;
        }
        // Far (0-2): pixels at byte (0, 0), 16 x 32; palettes at bytes 256.. rows 0-15.
        for (int i = 0; i < 3; i++) Descriptor(i, 0, 0, 40 | 0 << 8, 31, 0, 0x08, 0x80);
        ushort clut = 200 << 6 | 48;   // byte 512, row 200
        for (int q = 0; q < 4; q++) Descriptor(3 + q, (byte)(32 + 32 * q), 32, clut, (byte)(63 + 32 * q), 32, 0x88, 0x80);
        for (int k = 0; k < 16; k++) Descriptor(7 + k, (byte)(32 * (k % 8)), (byte)(100 + 32 * (k / 8)), clut, (byte)(32 * (k % 8) + 31), (byte)(100 + 32 * (k / 8)), 0x88, 0x00);
        byte[] vram = new byte[0x80000];
        for (int i = 0; i < vram.Length; i++) vram[i] = (byte)(i * 7 + (i >> 10) * 13);
        return (vram, list);
    }

    /// <summary>A 64 x 64 / 128 x 128 picture whose alpha varies (0, 128, 255 in stripes): a solid texture ignores it.</summary>
    public static (Rgba32[] Normal, Rgba32[] Close) Picture()
    {
        Rgba32 At(int x, int y, int side) => new((byte)(x * 256 / side), (byte)(y * 256 / side), (byte)((x + y) * 128 / side),
            (byte)(x * 8 / side < 2 ? 0 : x * 8 / side < 5 ? 128 : 255));
        return ([.. Enumerable.Range(0, 64 * 64).Select(i => At(i % 64, i / 64, 64))], [.. Enumerable.Range(0, 128 * 128).Select(i => At(i % 128, i / 128, 128))]);
    }

    static byte[] TextureWrite()
    {
        var (vram, list) = TextureFixture();
        var (normal, close) = Picture();
        return NativeTerrainTextureImageWriter.Write(vram, list, new Dictionary<int, NativeTerrainTextureImageWriter.Image> { [0] = new(normal, close) });
    }
}
