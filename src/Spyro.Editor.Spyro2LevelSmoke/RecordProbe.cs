using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

/// <summary>Study: an object's record and the start of its own data (block 9), as words.</summary>
internal static class RecordProbe
{
    public static int Run(string image, int levelIndex, int index)
    {
        var disc = new Spyro2Disc(image);
        var level = Spyro2Levels.All[levelIndex];
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var file = Spyro2LogicFile.Parse(logic, level.Name);
        var (objectsAt, _) = file.Block(Spyro2LogicFile.ObjectBlock);
        var (ownAt, ownLength) = file.Block(Spyro2LogicFile.OwnDataBlock);
        byte[] r = logic.AsSpan(objectsAt + 8 + index * Spyro2Object.RecordBytes, Spyro2Object.RecordBytes).ToArray();
        Console.WriteLine($"{level.Name} object {index}: class 0x{BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36)):X3}; block 9 at 0x{ownAt:X} length 0x{ownLength:X}");
        for (int k = 0; k < 0x58; k += 4) Console.Write($"+{k:X2}:{BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(k)):X8} ");
        Console.WriteLine();
        int own = BinaryPrimitives.ReadInt32LittleEndian(r);
        Console.WriteLine($"own data word +00 = 0x{own:X} (block 9 spans 0x{ownAt:X}..0x{ownAt + ownLength:X} in the logic file)");
        if (own > ownAt && own < ownAt + ownLength)
            for (int k = 0; k < 0x60 && own + k + 4 <= logic.Length; k += 4) Console.Write($"+{k:X2}:{BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(own + k)):X8} ");
        Console.WriteLine();
        return 0;
    }
}
