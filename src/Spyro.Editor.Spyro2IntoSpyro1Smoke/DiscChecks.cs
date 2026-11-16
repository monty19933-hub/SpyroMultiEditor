using System.Buffers.Binary;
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
            Check(level.Key == kind.DonorLevel && ReferenceEquals(overlay, donor.Overlay), $"{kind.Id}: its source is {kind.DonorLevel} with that level's code");
            Check(BinaryPrimitives.ReadUInt16LittleEndian(data.Row(kind.DonorRow).AsSpan(0x36)) == kind.DonorClass, $"{kind.Id}: row {kind.DonorRow} is the donor class 0x{kind.DonorClass:X3}");
            byte[] p = data.Package(kind.DonorClass);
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
                Check(got.FrameCounts.SequenceEqual(want.FrameCounts) && got.Speeds.SequenceEqual(want.Speeds) && got.SoundSlots.SequenceEqual(want.SoundSlots),
                    $"{kind.Id}: {p.Length} bytes, the donor's {want.FrameCounts.Count} animations ({string.Join(",", want.FrameCounts)} frames), speeds and sounds");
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
