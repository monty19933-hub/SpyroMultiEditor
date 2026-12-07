using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Spyro 2's fall heights: one signed word per level in the USA executable (RAM 0x80060234, file offset 0x50A34,
/// world units = editor units x 16, by level number), e.g. Sunny Beach 17,500, Skelos Badlands 24,000, Fracture Hills
/// 28,000; 0 in Glimmer, Aquaria Towers and 15 other levels. Two places read it (seen in the emulator, 2026-11-22):
/// <list type="bullet">
/// <item>every frame Spyro lower than his level's falls to his death (0x8002A314: his state 6, the camera looking down at
/// him);</item>
/// <item>a gem lower than it is lost: the gem code (0x80071A08 in Sunny Beach's code) sends it to Spyro, who collects
/// it at once, and each collected gem brings a number (class 260, 0x80038F90), which needs a free object.</item>
/// </list>
/// A new ground (<see cref="Spyro2NewGround"/>) that lies lower than its level's fall height therefore killed Spyro on
/// arrival and gave him every gem below it; in Sunny Beach (84 gems) the numbers filled the level's free objects and the
/// game stopped as the level started (the number code stores through the null it gets back). So Create BIN lowers a
/// level's word to <see cref="Margin"/> under its new ground's lowest point (never above the level's own, never under 0),
/// as Spyro the Dragon's kill heights are lowered for rebuilt levels (<see cref="Exporting.NativeKillHeights"/>). A new
/// ground whose deadly liquids have no collision (<see cref="HurtWater"/>) gives the word itself
/// (<see cref="Spyro2NewGround.FallHeight"/>, above the level's own too): Spyro falling into them loses a life.</summary>
public static class Spyro2FallHeights
{
    public const uint TableAddress = 0x80060234;
    /// <summary>Editor units kept between a new ground's lowest point and its fall height: Spyro stands (and swims to a
    /// lake's bed) on the lowest floor; a fall off the ground still ends in his death.</summary>
    public const float Margin = 256;

    /// <summary>File offset of level <paramref name="levelIndex"/>'s word in the executable.</summary>
    public static int Offset(int levelIndex)
    {
        if (levelIndex is < 0 or >= Spyro2Levels.Count) throw new ArgumentOutOfRangeException(nameof(levelIndex));
        return Spyro2Names.Offset(TableAddress) + 4 * levelIndex;
    }

    /// <summary>Level <paramref name="levelIndex"/>'s fall height in world units, as <paramref name="exe"/> holds it.</summary>
    public static int Read(byte[] exe, int levelIndex)
    {
        int at = Offset(levelIndex);
        if (at + 4 > exe.Length) throw new InvalidDataException("The Spyro 2 executable is too short.");
        return BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(at));
    }

    /// <summary>The lowest point (editor units) of a new ground's collision: where Spyro can be lowest.</summary>
    public static float Lowest(Spyro2NewGround ground)
    {
        var collision = Spyro2Collision.Read(ground.Collision, 0, Spyro2Levels.All[Math.Clamp(ground.Level, 0, Spyro2Levels.Count - 1)].Name);
        float lowest = float.MaxValue;
        for (int i = 0; i < collision.Count; i++)
        {
            var (a, b, c, _) = collision.Triangle(i);
            lowest = MathF.Min(lowest, MathF.Min(a.Z, MathF.Min(b.Z, c.Z)));
        }
        return lowest == float.MaxValue ? 0 : lowest;
    }

    /// <summary>The fall height (world units) a level whose own is <paramref name="own"/> gets under a new ground whose lowest
    /// point is <paramref name="lowest"/> (editor units): <see cref="Margin"/> under it, never above its own, never under 0.</summary>
    public static int For(int own, float lowest) => Math.Min(own, Math.Max(0, (int)MathF.Floor((lowest - Margin) * 16)));

    /// <summary>The executable with the fall height of every level the edits give a new ground lowered for it; the same
    /// array when none needs it.</summary>
    public static byte[] Write(byte[] exe, Spyro2Edits edits)
    {
        byte[]? result = null;
        foreach (var level in edits.Levels)
        {
            if (level.NewGround is not { IsEmpty: false } ground || level.Level is < 0 or >= Spyro2Levels.Count) continue;
            // (A ground with deadly liquids Spyro falls into sets its own, just under them: HurtWater.)
            int own = Read(exe, level.Level), lowered = ground.FallHeight is int deadly ? Math.Max(0, deadly) : For(own, Lowest(ground));
            if (lowered == own) continue;
            result ??= (byte[])exe.Clone();
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(Offset(level.Level)), lowered);
        }
        return result ?? exe;
    }
}
