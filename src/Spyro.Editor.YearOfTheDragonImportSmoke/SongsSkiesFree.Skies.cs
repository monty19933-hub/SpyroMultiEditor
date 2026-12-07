using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Skies of the other games (no disc): a Year of the Dragon level's sky found and replaced in its ground file (bigger:
/// the entry re-laid out, every other sub-file kept, every area still reading it; the same: nothing changes; smaller), the sky
/// kept with its block in the edits file; Spyro 2's look edits taking another game's sky (one sky at a time).</summary>
static partial class SongsSkiesFree
{
    /// <summary>A sky in the games' layout: <paramref name="parts"/> parts of one triangle each, background (r, g, b).</summary>
    internal static byte[] MakeSky(int parts, byte r, byte g, byte b)
    {
        const int part = 44;
        int size = 12 + 4 * parts + part * parts;
        byte[] s = new byte[size];
        void W32(int at, int v) => BitConverter.GetBytes(v).CopyTo(s, at);
        W32(0, size); s[4] = r; s[5] = g; s[6] = b; W32(8, parts);
        for (int p = 0; p < parts; p++)
        {
            int offset = 8 + 4 * parts + part * p, a = 4 + offset;
            W32(12 + 4 * p, offset);
            s[a + 12] = 3; s[a + 13] = 1; s[a + 16] = 2; s[a + 18] = 4;
            W32(a + 20, (500 + p) << 21); W32(a + 24, 1000 << 10); W32(a + 28, 900);
            s[a + 32] = r; s[a + 33] = g; s[a + 34] = b; s[a + 35] = 0x30;
            W32(a + 36, 0);
            s[a + 40] = 1; s[a + 41] = 2;
        }
        return s;
    }

    static void Skies()
    {
        var villa = L[1];
        byte[] entry = AreasFree.Entry(2);
        byte[] own = YearOfTheDragonSkies.Read(villa, entry);
        Check(Spyro2Sky.Decode(own) is { Parts: 1 } d && d.Background == new ColorRgba(40, 80, 200), "a Year of the Dragon level's sky is found in its ground file (Spyro 2's layout)");

        // A bigger sky: the ground file grows, the entry is re-laid out, everything else kept.
        byte[] big = MakeSky(60, 10, 20, 30);
        Check(Spyro2Sky.Decode(big).Parts == 60, "a made sky of 60 parts decodes");
        byte[] grown = YearOfTheDragonSkies.Replace(villa, entry, big);
        Check(YearOfTheDragonSkies.Read(villa, grown).AsSpan().SequenceEqual(big), "the level holds the new sky byte for byte");
        var a = YearOfTheDragonAreaData.Subfiles(entry, villa.Name); var b = YearOfTheDragonAreaData.Subfiles(grown, villa.Name);
        Check(b[1].Size > a[1].Size && Enumerable.Range(0, a.Length).Where(k => k != 1).All(k => entry.AsSpan(a[k].Offset, a[k].Size).SequenceEqual(grown.AsSpan(b[k].Offset, b[k].Size))),
            "the ground file grew; every other sub-file is kept byte for byte");
        byte[] ownTerrain = entry.AsSpan(a[1].Offset, a[1].Size).ToArray(), newTerrain = grown.AsSpan(b[1].Offset, b[1].Size).ToArray();
        var (skyAt, _) = YearOfTheDragonSkies.Locate(ownTerrain, villa.Name);
        Check(ownTerrain.AsSpan(0, skyAt).SequenceEqual(newTerrain.AsSpan(0, skyAt)), "everything before the sky in the ground file is kept");
        foreach (var area in YearOfTheDragonAreas.Of(villa))
            Check(YearOfTheDragonAreaData.Parse(area, grown).SkyBlock!.AsSpan().SequenceEqual(big), $"{area.Name} reads and shows the new sky");
        Check(ReferenceEquals(YearOfTheDragonSkies.Replace(villa, grown, big), grown), "the same sky again changes nothing");
        byte[] back = YearOfTheDragonSkies.Replace(villa, grown, own);
        Check(YearOfTheDragonSkies.Read(villa, back).AsSpan().SequenceEqual(own) && YearOfTheDragonAreaData.Subfiles(back, villa.Name)[1].Size == b[1].Size, "a smaller sky fits the grown file (it keeps its size)");
        Check(ReferenceEquals(YearOfTheDragonSkies.Apply(villa, entry, null), entry), "no sky chosen: the entry as it is");
        Check(Refused(() => YearOfTheDragonSkies.Replace(villa, entry, [1, 2, 3, 4]), "not a Spyro 2 sky"), "a block that is not a sky is refused");

        // The edits: the sky with its block, the level's own back to none.
        var edits = new YotdEdits();
        var sky = OtherGameSky.Of(OtherGameSky.Spyro2, 1, "Glimmer (Spyro 2)", big);
        YearOfTheDragonSkies.SetSky(edits, villa, sky);
        Check(edits.LookOf(1)?.Sky?.Key == "spyro2:1" && !edits.IsEmpty, "a level keeps another game's sky");
        var json = YotdEdits.FromJson(edits.ToJson());
        Check(json.LookOf(1)!.Sky!.Bytes().AsSpan().SequenceEqual(big) && json.LookOf(1)!.Sky!.Name == "Glimmer (Spyro 2)", "the sky's block and name read back from the edits");
        YearOfTheDragonSkies.SetSky(edits, villa, OtherGameSky.Of(OtherGameSky.YearOfTheDragon, 1, "Sunny Villa (Year of the Dragon)", own));
        Check(edits.LookOf(1) == null && edits.IsEmpty, "the level's own sky chosen: no edit");
        var damaged = new OtherGameSky { Name = "Glimmer (Spyro 2)", Block = "not base64!" };
        Check(Refused(() => damaged.Bytes(), "damaged"), "a damaged sky in the edits is refused in words");

        // Spyro 2: one sky at a time (another Spyro 2 level's, or another game's).
        var glimmer = Spyro2Levels.All[1];
        var s2 = new Spyro2Edits();
        Spyro2LookEditing.SetSky(s2, glimmer, Spyro2Levels.All[16]);
        Spyro2OtherSkies.SetSky(s2, glimmer, OtherGameSky.Of(OtherGameSky.YearOfTheDragon, 27, "Midnight Mountain Home (Year of the Dragon)", big));
        Check(s2.Find(1)?.Look is { SkyFrom: null, OtherSky.Level: 27 } && Spyro2OtherSkies.SkyOf(s2, glimmer)?.Game == "yotd", "a Year of the Dragon sky replaces another Spyro 2 level's");
        Check(Spyro2Edits.FromJson(s2.ToJson()).Find(1)?.Look?.OtherSky?.Bytes().Length == big.Length, "the Spyro 2 edits file keeps it with its block");
        Spyro2LookEditing.SetSky(s2, glimmer, Spyro2Levels.All[0]);
        Check(s2.Find(1)?.Look is { SkyFrom: 0, OtherSky: null }, "and a Spyro 2 level's sky replaces it");
        Spyro2OtherSkies.SetSky(s2, glimmer, OtherGameSky.Of(OtherGameSky.YearOfTheDragon, 27, "Midnight Mountain Home (Year of the Dragon)", big));
        Spyro2OtherSkies.SetSky(s2, glimmer, null);
        Check(s2.Find(1) == null || s2.Find(1)!.Look == null, "no sky of another game and no other change: the look is empty again");
        s2.EnsureWholeGame().SpyroColours = new() { ["body"] = "#20A040" };
        Spyro2OtherSkies.SetSky(s2, glimmer, OtherGameSky.Of(OtherGameSky.YearOfTheDragon, 27, "x", big));
        Check(Spyro2LookWriter.Find(s2, glimmer)?.Look is { OtherSky.Level: 27, Game: not null }, "with Spyro's colours for the whole game the level's sky still goes to the writer");
    }
}
