using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

/// <summary>Sunny Villa streams six texture and model pairs, in the same order as its egg name table.</summary>
internal static class SunnyVillaHatchlings
{
    internal const int Count = 6, Miles = 5;
    private const int FirstHatchStream = 12, NameBlock = 0x14EFAC, NameRowBytes = 12;
    private const int TextureWidth = 64, TextureRows = 96, TextureBytes = TextureWidth * TextureRows * 2;

    internal sealed record Source(int Egg, string Name, YearOfTheDragonModels Models, int ModelOffset);

    internal static Source Read(YearOfTheDragonDisc disc, int egg)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)egg, (uint)Count);
        var level = YearOfTheDragonLevels.Find("Sunny Villa");
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
        int texture = Word(entry, 8 * (FirstHatchStream + egg));
        int length = Word(entry, 8 * (FirstHatchStream + egg) + 4);
        int model = texture + TextureBytes;
        int subfile = Word(entry, 0);
        if (subfile < 8 * YearOfTheDragonModels.Subfiles || texture < subfile ||
            length <= TextureBytes || texture > entry.Length - length)
            throw new InvalidDataException("Sunny Villa's hatchling stream is outside its level entry.");

        int nameAt = NameBlock + Word(entry, NameBlock + 4 + egg * NameRowBytes);
        int nameLimit = NameBlock + Word(entry, NameBlock);
        if (nameAt < NameBlock + 4 + Count * NameRowBytes || nameAt >= nameLimit || nameLimit > entry.Length)
            throw new InvalidDataException("Sunny Villa's hatchling name is outside its table.");
        int end = Array.IndexOf(entry, (byte)0, nameAt, nameLimit - nameAt);
        if (end <= nameAt)
            throw new InvalidDataException("Sunny Villa's hatchling name is missing.");
        string name = Encoding.ASCII.GetString(entry, nameAt, end - nameAt);

        byte[] vram = entry.AsSpan(subfile, YearOfTheDragonModels.VramBytes).ToArray();
        const int pictureX = 896 - 512, pictureY = 256, rowBytes = TextureWidth * 2;
        for (int y = 0; y < TextureRows; y++)
            entry.AsSpan(texture + y * rowBytes, rowBytes).CopyTo(vram.AsSpan(((pictureY + y) * 512 + pictureX) * 2));
        var models = YearOfTheDragonModels.FromBlock(entry, vram, YearOfTheDragonForeignWriter.Steps(disc.Executable()));
        return new(egg, name, models, model);
    }

    private static int Word(byte[] source, int offset) => BinaryPrimitives.ReadInt32LittleEndian(source.AsSpan(offset));
}
