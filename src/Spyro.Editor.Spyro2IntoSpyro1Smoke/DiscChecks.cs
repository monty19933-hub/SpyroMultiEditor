using System.Buffers.Binary;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>Checks with the user's discs (manual): every kind's source and converted model, each kind's dry run into a
/// ground level, the composer's words for a flight level, class numbers of their own, treasure.</summary>
static class DiscChecks
{
    static int checks;
    static void Check(bool ok, string label) { if (!ok) throw new InvalidOperationException("FAILED: " + label); checks++; Console.WriteLine("  ok  " + label); }

    /// <summary>A level whose sound memory is nearly full, a Spyro 2 animal in it and one of Spyro the Dragon's own objects
    /// with a higher class number, whose sound is required: the object has its sound, the animal goes without, nothing is
    /// refused (before, the animal's sounds came first and the level was refused for the object's).</summary>
    static void FullLevel(UniversalSourceLibrary lib, LevelDefinition level)
    {
        const int left = 6000, own = 0x0CD;
        var (_, data, overlay) = lib.Get(level.Key);
        var full = new UniversalLevelData(data.Bytes.ToArray());
        int Used() => new NativeLevelSoundLayout(full.Bytes).Sound.Descriptors.Max(d => d.Sample.BankOffset + d.Sample.ByteLength);
        byte[] fill = new byte[(NativeSoundBankCodec.SpuUploadByteLength - Used() - left) / 16 * 16], settings = new byte[20];
        for (int i = 0; i < fill.Length; i += 16) { fill[i] = 0x0C; BinaryPrimitives.WriteInt32LittleEndian(fill.AsSpan(i + 2), i * 7919 + 1); }
        fill[^15] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(settings.AsSpan(6), 0x2CCC); BinaryPrimitives.WriteUInt16LittleEndian(settings.AsSpan(0xC), 0x400); BinaryPrimitives.WriteUInt16LittleEndian(settings.AsSpan(0xE), 0x400);
        UniversalAssetImport.ImportLocalSound(BroughtSounds.ForSpyro1(new(settings, fill)), full, lib.Disc.Exe, 0xFE);
        var donor = lib.Get("icecavern").Data;
        int row = Enumerable.Range(0, donor.Scene().RowCount).First(i => BinaryPrimitives.ReadUInt16LittleEndian(donor.Row(i).AsSpan(0x36)) == own);
        int At(int o) => BinaryPrimitives.ReadInt32LittleEndian(data.Row(0).AsSpan(o));
        var frog = Spyro2IntoSpyro1.Kinds.First(k => k.Id == "frog");
        var r = UniversalMobyComposer.Compose(level, full.Bytes.ToArray(), overlay.Bytes.ToArray(), lib.Disc.Exe, lib.Get, lib.SharedClasses,
            [.. UniversalMobyExport.DefaultProtectedVram(lib.ImagePath, level)],
            [Spyro2IntoSpyro1.Placement(frog, At(0xC), At(0x10), At(0x14)), new("icecavern", row, At(0xC), At(0x10) + 3200, At(0x14), 0)], null, null,
            dropped => UniversalMobyExport.DefaultProtectedVram(lib.ImagePath, level, dropped), lib.SharedModelPackage, lib.PlayerAnimations, nativeSharedEntry8: lib.Disc.EntryBytes(8));
        var needed = r.Classes.Single(c => c.SourceLevelKey == "icecavern" && c.ClassId == own);
        var brought = r.Classes.Single(c => c.SourceLevelKey == frog.SourceKey && c.ClassId == frog.DonorClass);
        Check(brought.DestinationClassId < needed.DestinationClassId && needed.Sounds is { SlotsBound: > 0, SlotsSilenced: 0 } && brought.Sounds is { SlotsSilenced: > 0 },
            $"a level with {left} bytes of sound memory left: its own object (class 0x{own:X3}) has its sound, the frog (class 0x{brought.DestinationClassId:X3}) goes without {brought.Sounds?.SlotsSilenced}");
    }

    /// <summary>The poses an object's row starts with (shown and next) are poses of its model: the game draws them before the
    /// object's first update, and one past the end freezes it.</summary>
    internal static bool StartsInItsModel(byte[] row, byte[] package)
    {
        int animations = BinaryPrimitives.ReadInt32LittleEndian(package);
        if (animations <= 0) return true; // (A still model: its rows hold a part's number, not a pose.)
        return new[] { 0, 1 }.All(i => row[0x3C + i] < animations
            && row[0x3E + i] < BinaryPrimitives.ReadUInt16LittleEndian(package.AsSpan(BinaryPrimitives.ReadInt32LittleEndian(package.AsSpan(0x38 + 4 * row[0x3C + i])))));
    }

    public static void Run(string usa, string catalogRoot, string spyro2)
    {
        var catalog = LevelCatalog.Load(catalogRoot);
        var lib = new UniversalSourceLibrary(usa, catalog);
        var disc = new Spyro2Disc(spyro2);
        Spyro2IntoSpyro1.Attach(lib, disc);
        Check(Spyro2IntoSpyro1.DiscOf(lib) == disc, "the Spyro 2 disc is attached to the source library");
        var stone = catalog.FindByKey("stonehill")!;
        foreach (var kind in Spyro2IntoSpyro1.Kinds)
        {
            var (level, data, overlay) = lib.Get(kind.SourceKey);
            var donor = lib.Get(kind.DonorLevel);
            var moves = Spyro2IntoSpyro1.Moves(disc, kind);
            // (An enemy with its own moves has the ram's code with its own numbers in it: as long, a few dozen bytes changed.)
            int changed = overlay.Bytes.Length == donor.Overlay.Bytes.Length ? overlay.Bytes.ToArray().Zip(donor.Overlay.Bytes.ToArray()).Count(b => b.First != b.Second) : -1;
            Check(level.Key == kind.DonorLevel && (moves is null ? ReferenceEquals(overlay, donor.Overlay) : changed is > 10 and < 80), $"{kind.Id}: its source is {kind.DonorLevel} with that level's code{(moves is null ? "" : $" ({changed} bytes its own)")}");
            Check(BinaryPrimitives.ReadUInt16LittleEndian(data.Row(kind.DonorRow).AsSpan(0x36)) == kind.DonorClass, $"{kind.Id}: row {kind.DonorRow} is the donor class 0x{kind.DonorClass:X3}");
            byte[] p = data.Package(kind.DonorClass);
            Check(StartsInItsModel(data.Row(kind.DonorRow), p), $"{kind.Id}: it starts with a pose its own model has");
            if (kind.Category == Spyro2IntoSpyro1Category.Gem)
            {
                var (v, faces) = UniversalHighValueGems.ShineFaces(UniversalSharedModelAssets.CountDerivedSimplePackage(p));
                Check(v.Count > 3 && faces.Count > 3, $"{kind.Id}: a shine gem of {v.Count} vertices and {faces.Count} faces");
            }
            else
            {
                byte[] native = donor.Data.Registrations().Any(r => r.ClassId == kind.DonorClass) ? donor.Data.Package(kind.DonorClass) : lib.SharedModelPackage(kind.DonorClass);
                var want = Spyro2ToSpyro1Model.Donor.Of(native);
                var got = Spyro2ToSpyro1Model.Donor.Of(p);
                // (Containers and creatures bring their own sounds, each in its source level's bank; scenery keeps its donor's.)
                bool loud = kind.Category is Spyro2IntoSpyro1Category.Container or Spyro2IntoSpyro1Category.Fodder or Spyro2IntoSpyro1Category.Enemy;
                int numbers = new NativeLevelSoundLayout(data.Bytes).Sound.Descriptors.Count, donors = new NativeLevelSoundLayout(donor.Data.Bytes).Sound.Descriptors.Count;
                Check(got.FrameCounts.SequenceEqual(moves?.Select(m => m.Frames.Count) ?? want.FrameCounts) && got.Speeds.SequenceEqual(moves?.Select(m => m.Rate) ?? want.Speeds)
                    && (loud ? got.SoundSlots.Any(s => s != 0xFF && s >= donors) && got.SoundSlots.All(s => s == 0xFF || s < numbers) : got.SoundSlots.SequenceEqual(want.SoundSlots)),
                    $"{kind.Id}: {p.Length} bytes, {(moves is null ? "the donor's" : "its own moves for the donor's")} {want.FrameCounts.Count} animations ({string.Join(",", got.FrameCounts)} frames) and speeds, {(loud ? "its own" : "the donor's")} sounds");
                uint coll = BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0x14));
                Check(kind.Collision == Spyro2IntoSpyro1Collision.None ? coll == 0 : coll != 0, $"{kind.Id}: collision {kind.Collision}");
                foreach (int f in UniversalAssetImport.TextureDescriptorOffsets(p))
                    if ((BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(f + 6)) & 15) < 8) throw new InvalidOperationException($"{kind.Id}: a picture outside the level's half");
            }
            var (r, error) = UniversalMobyCatalogBuilder.DryRun(lib, stone, [Spyro2IntoSpyro1.Placement(kind, 8500 * 16, 7700 * 16, 1280 * 16)]);
            Console.WriteLine($"  {kind.Id} into Stone Hill: {(r != null ? $"fits (treasure {r.TreasureDelta:+0;-0}, headroom {r.Ram.FinalHeadroom} bytes, pictures {r.VramBytesUsed} bytes)" : error)}");
            if (r != null)
            {
                var own = r.Classes.Where(c => c.SourceLevelKey == kind.SourceKey && c.ClassId == kind.DonorClass).ToList();
                Check(own.Count == 1 && own[0].ModelImported, $"{kind.Id}: its model comes in under class 0x{own[0].DestinationClassId:X3}");
            }
        }
        if (Environment.GetEnvironmentVariable("YOTD_DISC") is { Length: > 0 } yotd)
        {
            YotdIntoSpyro1.Attach(lib, new Spyro.Editor.Core.Music.YearOfTheDragonDisc(yotd));
            foreach (var kind in YotdIntoSpyro1.Kinds)
            {
                var data = lib.Get(kind.SourceKey).Data;
                Check(StartsInItsModel(data.Row(kind.DonorRow), data.Package(kind.DonorClass)), $"{kind.Id} (Year of the Dragon): it starts with a pose its own model has");
            }
        }
        FullLevel(lib, catalog.FindByKey("alpineridge")!);
        // Gems into their own donor level: a class number of their own, so the level's own gems keep theirs.
        var jacques = catalog.FindByKey("jacques")!;
        var gems = Spyro2IntoSpyro1.Kinds.Where(k => k.Category == Spyro2IntoSpyro1Category.Gem).ToList();
        var (gr, gerr) = UniversalMobyCatalogBuilder.DryRun(lib, jacques, [.. gems.Select((k, i) => Spyro2IntoSpyro1.Placement(k, (2000 + 100 * i) * 16, 4000 * 16, 1715 * 16))]);
        Check(gr != null && gr.Classes.Where(c => c.SourceLevelKey == "spyro2:gems").All(c => c.DestinationClassId is < 0x53 or > 0x57) && gr.TreasureDelta == 43,
            $"the five gems in Jacques (their donor level) take classes of their own ({gerr}) and add 43 to its treasure");
        // Two kinds over one donor class (pot and vase both basket) beside the level's own basket: three classes.
        var pot = Spyro2IntoSpyro1.Find("pot")!; var vase = Spyro2IntoSpyro1.Find("vase")!;
        var (br, berr) = UniversalMobyCatalogBuilder.DryRun(lib, stone, [Spyro2IntoSpyro1.Placement(pot, 8500 * 16, 7700 * 16, 1280 * 16, null, 0x55),
            Spyro2IntoSpyro1.Placement(vase, 8600 * 16, 7700 * 16, 1280 * 16, null, 0x56), new("stonehill", 11, 8700 * 16, 7700 * 16, 1280 * 16)]);
        var basketClasses = br?.Classes.Where(c => c.ClassId == 0xC2).Select(c => c.DestinationClassId).Distinct().ToList();
        Check(br != null && basketClasses!.Count == 3 && br.TreasureDelta == 5 + 10 + 2,
            $"pot, vase and Stone Hill's own basket in one level: three basket classes ({string.Join(",", basketClasses ?? [])}), treasure 5 + 10 + 2 ({berr})");
        // A flight level: the composer's own words.
        var flight = catalog.FindByKey("sunnyflight")!;
        Check(Spyro2IntoSpyro1Catalog.Refusal(flight, pot) != null, "the catalogue refuses a flight level for every kind");
        var (fr, ferr) = UniversalMobyCatalogBuilder.DryRun(lib, flight, [Spyro2IntoSpyro1.Placement(pot, 0, 0, 0)]);
        Console.WriteLine($"  pot into Sunny Flight (composer): {(fr != null ? "composes" : ferr)}");
        // Catalogue with sizes.
        var entries = Spyro2IntoSpyro1Catalog.Entries(true, lib);
        Check(entries.All(e => e.RestrictionReason == null && e.Default.ModelBytes > 0 && e.Default.BehaviorBytes >= 0), "catalogue entries with the converted sizes");
        Console.WriteLine($"SPYRO2_INTO1_DISC_OK checks={checks}");
    }
}
