using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

/// <summary>Study: per animated model of a level, each animation header's first 16 bytes, its colour table's distance to
/// the next pointer target, and the largest colour index its faces use (plain and textured).</summary>
internal static class ColourProbe
{
    public static int Run(string image, int levelIndex)
    {
        var disc = new Spyro2Disc(image);
        var level = Spyro2Levels.All[levelIndex];
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        foreach (var m in Spyro2CreatureColours.Models(entry).Take(40))
        {
            byte[] model = entry.AsSpan(m.Offset, m.Length).ToArray();
            int count = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan());
            if (count is < 1 or > 64) continue;
            int data = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(0x38));
            for (int a = 0; a < Math.Min(count, 2); a++)
            {
                int h = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(0x3C + 4 * a));
                int list = data + BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(h + 0x10)), colours = data + BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(h + 0x14));
                int maxPlain = -1, maxAll = -1;
                int p = list + 4, end = p + BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(list));
                while (p < end)
                {
                    uint e = BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(p + 4));
                    int[] c = [(int)(e >> 10 & 0x7F), (int)(e >> 17 & 0x7F), (int)(e >> 24 & 0x7F), (int)(e >> 3 & 0x7F)];
                    bool tex = (e >> 31) != 0;
                    maxAll = Math.Max(maxAll, c.Max()); if (!tex) maxPlain = Math.Max(maxPlain, c.Max());
                    p += tex ? 20 : 8;
                }
                var ptrs = new[] { 0x0C, 0x10, 0x14, 0x18, 0x1C, 0x20 }.Select(k => data + BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(h + k))).Where(t => t > colours).DefaultIfEmpty(m.Length).Min();
                Console.WriteLine($"0x{m.Class:X3} anim {a}: header {Convert.ToHexString(model.AsSpan(h, 16))} colours@{colours:X} next@{ptrs:X} room {(ptrs - colours) / 4} max plain {maxPlain} max any {maxAll}");
            }
        }
        return 0;
    }
}
