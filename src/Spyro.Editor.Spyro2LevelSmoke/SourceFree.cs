using Spyro.Editor.Core.Spyro2;

/// <summary>Checks that need no disc.</summary>
internal static class SourceFree
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    public static int Run()
    {
        try
        {
            Levels();
            Console.WriteLine($"SPYRO2_LEVEL_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED: " + e.Message);
            return 1;
        }
    }

    private static void Levels()
    {
        var all = Spyro2Levels.All;
        Check(all.Count == 29, "29 levels");
        Check(all.Select((l, i) => l.Index == i && l.OverlayEntry == 14 + 2 * i && l.DataEntry == 15 + 2 * i).All(x => x), "entries 14 + 2i and 15 + 2i");
        Check(string.Join(",", Spyro2Levels.Homeworlds.Select(h => h.Name)) == "Summer Forest,Autumn Plains,Winter Tundra", "three homeworlds");
        Check(Spyro2Levels.InHomeworld("Summer Forest").Count == 9 && Spyro2Levels.InHomeworld("Autumn Plains").Count == 12 && Spyro2Levels.InHomeworld("Winter Tundra").Count == 8, "levels per homeworld");
        Check(all.Count(l => l.Kind == Spyro2LevelKind.Speedway) == 4 && all.Count(l => l.Kind == Spyro2LevelKind.Boss) == 3, "four speedways, three bosses");
        Check(Spyro2Levels.Find("crush's dungeon").Index == 8 && Spyro2Levels.Find("RIPTOSARENA").Index == 28 && Spyro2Levels.Find("13").Name == "Zephyr", "find by name and index");
        Check(Spyro2Levels.Find("Dragon Shores").Kind == Spyro2LevelKind.Bonus && Spyro2Levels.Find("Dragon Shores").Homeworld == "Winter Tundra", "Dragon Shores");
        Check(all.All(l => l.DataSha256.Length == 64 && l.OverlaySha256.Length == 64) && all.Select(l => l.DataSha256).Distinct().Count() == 29, "pinned entries");
        // The name table reader on a synthetic executable: 29 pointers to names after it.
        byte[] exe = new byte[Spyro2Levels.NameTableOffset + 4 * 29 + 29 * 20];
        int text = Spyro2Levels.NameTableOffset + 4 * 29;
        for (int i = 0; i < 29; i++)
        {
            byte[] name = System.Text.Encoding.Latin1.GetBytes(all[i].Name);
            int at = text + 20 * i;
            name.CopyTo(exe, at);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Spyro2Levels.NameTableOffset + 4 * i), (uint)(0x80010000 + at - 0x800));
        }
        Check(Spyro2Levels.ReadNames(exe).SequenceEqual(all.Select(l => l.Name)), "name table reader");
        string hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.Latin1.GetBytes(string.Join('\n', all.Select(l => l.Name)))));
        Check(hash == Spyro2Levels.NamesSha256, "names hash");
    }
}
