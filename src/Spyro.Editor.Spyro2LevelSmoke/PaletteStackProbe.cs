using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

/// <summary>Study: the rows under (and over) each palette a kind's model reads: average brightness of rows y-2..y+9, to
/// see the stack of variants the game draws with (it adds whole rows to the CLUT word).</summary>
internal static class PaletteStackProbe
{
    public static int Run(string image, int levelIndex, int cls)
    {
        var disc = new Spyro2Disc(image);
        var level = Spyro2Levels.All[levelIndex];
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        int vram = Spyro2LevelData.Subfile(entry, level.Name)[0].Offset;
        foreach (var m in Spyro2CreatureColours.Models(entry).Where(m => m.Class == cls))
        {
            var cluts = Spyro2ModelFaces.TextureFields(entry.AsSpan(m.Offset, m.Length)).Where(f => f.Depth == 4 && f.ClutX >= 0).Select(f => f.Clut).Distinct().OrderBy(c => c).ToList();
            foreach (int clut in cluts)
            {
                int x = (clut & 0x3F) * 16 - 512, y = clut >> 6 & 0x1FF;
                Console.Write($"0x{cls:X3} clut {clut:X4} (x {x}, y {y}):");
                for (int dy = -2; dy <= 9; dy++)
                {
                    int yy = y + dy; if (yy < 0 || yy >= 512) { Console.Write(" --"); continue; }
                    double sum = 0; int n = 0;
                    for (int i = 1; i < 16; i++)
                    {
                        int w = BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(vram + (yy * 512 + x + i) * 2));
                        sum += (w & 31) + (w >> 5 & 31) + (w >> 10 & 31); n++;
                    }
                    Console.Write($" {(dy == 0 ? "[" : "")}{sum / n:0}{(dy == 0 ? "]" : "")}");
                }
                Console.WriteLine();
            }
        }
        return 0;
    }
}
