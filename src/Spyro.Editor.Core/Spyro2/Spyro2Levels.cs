using System.Buffers.Binary;
using System.Text;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What a Spyro 2 level is in its game: one of Avalar's three homeworlds, a level, a speedway (flying race), a
/// boss arena, or Dragon Shores (the bonus level the end of the game opens).</summary>
public enum Spyro2LevelKind { Homeworld, Level, Speedway, Boss, Bonus }

/// <summary>A Spyro 2: Ripto's Rage! (USA) level: its index in the game's level order (the order of the executable's
/// level-name table and of WAD.WAD), its name, its homeworld (Summer Forest, Autumn Plains or Winter Tundra; a homeworld
/// is its own), its kind, the WAD entry of its code overlay (14 + 2 x index) and of its data (the entry after it), and
/// the SHA-256 of both entries as the release stores them.</summary>
public sealed record Spyro2Level(int Index, string Name, string Homeworld, Spyro2LevelKind Kind, int OverlayEntry, int DataEntry,
    string OverlaySha256, string DataSha256)
{
    public bool IsHomeworld => Kind == Spyro2LevelKind.Homeworld;
    /// <summary>For a place of the extra homeworld (<see cref="Spyro2NewWorld.Places"/>, indices 29-31): the game's level it is
    /// made from (its code, its data before the edits, its entries in the executable's tables); null for the game's own.</summary>
    public int? Template { get; init; }
    /// <summary>The game's level whose code, release data and table entries this place has: its own index, or the extra
    /// homeworld place's <see cref="Template"/>.</summary>
    public int TemplateIndex => Template ?? Index;
    /// <summary>One of the extra homeworld's places (29-31), not one of the game's 29.</summary>
    public bool IsExtraPlace => Template is not null;
    public override string ToString() => Name;
}

/// <summary>The 29 levels of Spyro 2: Ripto's Rage! (USA, SCUS-94425). The executable's level-name table (29 pointers at
/// file offset 0x551B4, address 0x800649B4; pinned by the SHA-256 of the names) gives the order and names; level i's
/// code overlay is WAD entry 14 + 2i and its data entry 15 + 2i (both pinned per level). Each homeworld is followed by
/// its levels in the table, so the homeworld of a level is the last homeworld before it. <see cref="All"/> needs no
/// disc (for lists); <see cref="Read"/> checks a disc's table against it.</summary>
public static class Spyro2Levels
{
    public const int NameTableOffset = 0x551B4, Count = 29, FirstOverlayEntry = 14;
    /// <summary>SHA-256 of the 29 names joined by line feeds (Latin-1).</summary>
    public const string NamesSha256 = "753d0a0c5bcb0886a76931523e0602c3e2c28385d4dd116fd17f1b779792e54d";
    private const uint ExeLoadAddress = 0x80010000, ExeHeaderBytes = 0x800;

    private const Spyro2LevelKind H = Spyro2LevelKind.Homeworld, L = Spyro2LevelKind.Level, S = Spyro2LevelKind.Speedway, B = Spyro2LevelKind.Boss;
    private static readonly (string Name, Spyro2LevelKind Kind, string Overlay, string Data)[] Release =
    [
        ("Summer Forest", H, "b84cc060617ed9d0e68f162e0925b1f7e453c81cf05efe9cec41e588c53961d2", "005d62f080a70587ebfa8bff775dbbbfc62509b2d4b98579259936282a7fe3f5"),
        ("Glimmer", L, "5aed542bd09c8ee616ab92ce87059c875ff9e0f8b98e022351ed36ca312d4fc0", "97dbebca11fa32e347abc6f06dc45cc27a8c7528f8e8c55dd074391fd92d2bc8"),
        ("Idol Springs", L, "f8491069f8e1420c7b1b234aa173b9626056272523db09884ce4c9ed5c9bb958", "3d793d534dc0a96937928ba2f1e7f0e3c6860b46d47f1a310057f5807d6fb9b3"),
        ("Colossus", L, "dbb672ff4b0c05e6fab845a42ac3640dca3d3bc59eb84e64d9767d1de076813a", "b839264a4ccb734f5d41051d8a9b309e1068e1796a8db130fd84f561aafbed6e"),
        ("Hurricos", L, "fb1413c382f34e35755f13e96bc9e00eeda2f10899ad14986799275eb605e4e2", "682969b3bd97666e4d0470904377d58741c6b8d2275598ba81b2245367b62082"),
        ("Aquaria Towers", L, "159ab031d9264dbc5c9e3089cad45011e6e56997eb88b244865b333369977adf", "19b628eb4057476e803306c39cb329584443adc76c522e76b5424ec33856330a"),
        ("Sunny Beach", L, "600a5b060b0883ecfbd4a2f9f10a105e184f8aad3d358509cbbd6c88d284ec36", "51114364557bee477f0f21a13d5fc474e36990e400ae06e8d642e7f8001534b7"),
        ("Ocean Speedway", S, "9952828a69dbd38b389a7541b108ffd69cedac69f96f12e56e779462f038e4a4", "d6fab97657d25fb1b9b4c244df6c1bb63474531f518c15593a39c4f79563f8ef"),
        ("Crush's Dungeon", B, "00491d1b784da795a8f2dc39aaf2283380acc0077ef714527b7bd27438755484", "43d5348b0b32bd16a89d06cd6ea778ccbc8750af409f62112157aa62224e3d58"),
        ("Autumn Plains", H, "6660d3ebbefe81a663836bff0e0f0650bc439b7423c262d4853922d03b110db0", "4c6bdc61d8551b0df8da964d6b6578366032502de3b69c12095f2adc129152dc"),
        ("Skelos Badlands", L, "ce6c5a12ce43918519b73c5aa8596096caf0d531885093cf8f4dcbf678ff1211", "14b81fa5fa0d373e96d9ff1ee110a50766d45f7c2f0f38265944872a601516d4"),
        ("Crystal Glacier", L, "7918567d7b06de130f86937473865bf6da5b7aa1f60440c5a3067f2632cdc1e7", "f940a38f854f3b4f6e6e84f37d3baef263d9f9b2f4157e6fde8c41d471499dcb"),
        ("Breeze Harbor", L, "28191606f5f2612f7efaa011e787fa37e90de83dff2aa969ce61816af82202de", "7c99f339f399ae5a8f8c3df70f249282e7a32914c79d964003e50f1fd6368303"),
        ("Zephyr", L, "0381df1ebc41307163bf4c3e6a6e0bb0779e3b814e55eaddbed683e86bbab544", "0668d0d86b343cf73bd5f64e7df964e6d90bad0d369e95bf0f92f094942e5c92"),
        ("Metro Speedway", S, "89b97b1d5be1f8d4629e9eb29c2d17e495d97d6a753cf60901e484854c928afd", "cb9778d46850577777c8a9ab472672b5d911e5312dd1e6b70774457cb940337f"),
        ("Scorch", L, "9e54682de7a3dcac01d8c571f9e9098a88d4f9047b799c312f6c1aaaec54f527", "92b70104fba7ffecdf249c6c04a54ce0e078cd0c40af08b77687cb4b9935b145"),
        ("Shady Oasis", L, "19aebe533eec35d5fa3c3aba09f211b2308b09195b3c5a5f5449cbcf8942e88a", "276479306da17397d7fa136cdcf8b4f9da9673b22b1ca44fae6e80651d7aca60"),
        ("Magma Cone", L, "bfd50188034736872f41c1dbe3087f09660f81c42d658b947247df2eeeac9a94", "a4ccf74a9a24720427842030f0b3c0ca6ba48a1d93fc4636fa1642bb23cb54bd"),
        ("Fracture Hills", L, "de77850d2a36d9e952675d988b0246c60e66c0e6d31837a6c503588c5f8b08c3", "0a9cb1a3bdc534b243340f8558d002607be0910a7e570e7ff2556bb5653498ef"),
        ("Icy Speedway", S, "232842887476c7fb4b4315ce0f2e3cd4bd6b76919638cadb05ea8c6e581b4a2e", "3afef0bc7c327d5dce030fbde168e3b15c76992f56b204f980570a2e54c3ba15"),
        ("Gulp's Overlook", B, "c6ed043c5daac4e6f37a632287e5fdc9b63e95e7a71abe04fa03de94cd236200", "7b2ed043609ab8dd307dfbdbd987d3ab93988e69801e98e5c28a99cf582c8056"),
        ("Winter Tundra", H, "a96144fc4d577ba2ed544dcda129de9ed03e5e15994a43c20354b37b6f81eda1", "645a98c38d67121aa0f8d5dd68418f026fc0a8a9a8a6a2cd508d77e7968d25d3"),
        ("Mystic Marsh", L, "3502efc31f80c6e9215b0b43710966a8e828795d377a2ee5a61bf8c0c7938681", "cfd25b1d1c09343880a4d3c41b08a8fcad05b7b1553525eeea5a77dd710f2a9f"),
        ("Cloud Temples", L, "55cdfd0d6a847fc87e1855f37f636c24a1bae61d57499f67302d19b2aaabd4be", "34dd4587a7c02b4b916f20646019403f548b0172292bc3279b41895b64e329eb"),
        ("Canyon Speedway", S, "b1c4355f3520922f3fcdad0f0cecf793732ae0f318fadbf084a94226f89e5c36", "fc9f1f420aa52c92e060e730cac69e34d8028d1bc765d4541c53e466ad448ad8"),
        ("Robotica Farms", L, "824633f581c600027e5357f04d84c06ffce1328f8369908b4a9e7a83600c7ff4", "97c35549b2cb6f4cffa6ef6a0073f843c749195f5da227dfcf78b167a7a86ab1"),
        ("Metropolis", L, "5acb76af733879062cfae9ab6d389d178c859a726f3455806a40d47cabd1246f", "0203a4f63eb65ad3915687008077dfd36c44c10e1d9bac5307111dcfaabf368b"),
        ("Dragon Shores", Spyro2LevelKind.Bonus, "ac6bc5c2dbeeb63b8ea910fad11ded581a7776504787e7aa00a959f520611cde", "9a8a11b3f33b31e57ea5e6e541fa9242381ebad9f20f11970bea256387f97b00"),
        ("Ripto's Arena", B, "267bed4af7daccf2a5cb54dd2a0eac291528723bf10f5d5aad04a37585903995", "f28f2e84f8701b92049d6f2b34f29a0b6f938079fb8798d80a8e645e116680b9"),
    ];

    /// <summary>The release's levels in the game's order (no disc needed; <see cref="Read"/> checks them against a disc).</summary>
    public static IReadOnlyList<Spyro2Level> All { get; } = Build();

    private static List<Spyro2Level> Build()
    {
        List<Spyro2Level> list = [];
        string home = Release[0].Name;
        for (int i = 0; i < Release.Length; i++)
        {
            var r = Release[i];
            if (r.Kind == H) home = r.Name;
            list.Add(new(i, r.Name, home, r.Kind, FirstOverlayEntry + 2 * i, FirstOverlayEntry + 2 * i + 1, r.Overlay, r.Data));
        }
        return list;
    }

    /// <summary>The three homeworlds in the game's order.</summary>
    public static IReadOnlyList<Spyro2Level> Homeworlds { get; } = [.. All.Where(l => l.IsHomeworld)];

    /// <summary>The levels of a homeworld (the homeworld first), in the game's order.</summary>
    public static IReadOnlyList<Spyro2Level> InHomeworld(string homeworld) => [.. All.Where(l => string.Equals(l.Homeworld, homeworld, StringComparison.OrdinalIgnoreCase))];

    /// <summary>The level of that name (case and punctuation ignored: "crush's dungeon", "CRUSHSDUNGEON"), or by its
    /// index ("8").</summary>
    public static Spyro2Level Find(string name)
    {
        static string Key(string s) => new([.. s.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);
        if (int.TryParse(name, out int index) && index is >= 0 and < Count) return All[index];
        return All.FirstOrDefault(l => Key(l.Name) == Key(name))
            ?? throw new ArgumentException($"'{name}' is not a Spyro 2: Ripto's Rage! level. Levels: {string.Join(", ", All.Select(l => l.Name))}.");
    }

    /// <summary>The level names as the disc's executable lists them; throws when they differ from the release.</summary>
    public static IReadOnlyList<Spyro2Level> Read(Spyro2Disc disc)
    {
        var names = ReadNames(disc.Executable());
        if (Spyro2Disc.Hash(Encoding.Latin1.GetBytes(string.Join('\n', names))) != NamesSha256)
            throw new InvalidDataException("This Spyro 2: Ripto's Rage! disc's level list differs from the USA release.");
        return All;
    }

    /// <summary>The 29 names of the executable's level-name table.</summary>
    public static IReadOnlyList<string> ReadNames(byte[] exe)
    {
        if (exe.Length < NameTableOffset + 4 * Count) throw new InvalidDataException("The Spyro 2: Ripto's Rage! executable is too short.");
        List<string> names = [];
        for (int i = 0; i < Count; i++)
        {
            uint pointer = BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(NameTableOffset + 4 * i));
            long at = pointer - ExeLoadAddress + ExeHeaderBytes;
            if (at < ExeHeaderBytes || at >= exe.Length) throw new InvalidDataException("The level-name table does not point into the executable.");
            int end = Array.IndexOf(exe, (byte)0, (int)at);
            if (end < 0 || end - at > 40) throw new InvalidDataException("A level name is not terminated.");
            names.Add(Encoding.Latin1.GetString(exe, (int)at, end - (int)at));
        }
        return names;
    }

    /// <summary>The level's data entry as stored, checked against the release.</summary>
    public static byte[] ReadEntry(Spyro2Disc disc, Spyro2Level level)
    {
        byte[] entry = disc.WadEntry(level.DataEntry);
        if (Spyro2Disc.Hash(entry) != level.DataSha256)
            throw new InvalidDataException($"This Spyro 2: Ripto's Rage! disc's {level.Name} differs from the USA release.");
        return entry;
    }

    /// <summary>The level's code overlay as stored, checked against the release.</summary>
    public static byte[] ReadOverlay(Spyro2Disc disc, Spyro2Level level)
    {
        byte[] entry = disc.WadEntry(level.OverlayEntry);
        if (Spyro2Disc.Hash(entry) != level.OverlaySha256)
            throw new InvalidDataException($"This Spyro 2: Ripto's Rage! disc's {level.Name} code differs from the USA release.");
        return entry;
    }
}
