using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Checks on the user's discs (read only; manual): the converted models, the classes against the whole USA game,
/// the composer in several levels, the column and the doorway on the game's own executable and Gnasty's World.</summary>
static class DiscChecks
{
    static int _checks, _failed;
    static void Check(bool ok, string what)
    {
        _checks++;
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what);
        if (!ok) _failed++;
    }
    static bool Refuses(Action a, string? text = null)
    {
        try { a(); return false; }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or InvalidOperationException) { return text == null || e.Message.Contains(text); }
    }

    private static IEnumerable<object> VisibleFaces(Spyro1Animation animation, (int X, int Y, int Z)[] vertices)
    {
        foreach (var face in animation.Faces)
        {
            var a = face.Corners[0];
            var b = face.Corners[1];
            var c = face.Corners[2];
            var av = vertices[a.Vertex];
            var bv = vertices[b.Vertex];
            var cv = vertices[c.Vertex];
            if (av == bv || bv == cv || cv == av) continue;
            yield return (av, bv, cv, (a.R, a.G, a.B), (b.R, b.G, b.B), (c.R, c.G, c.B),
                RelativeUv(a, b), RelativeUv(a, c), face.TwoSided, face.Textured, face.SemiTransparent);
        }

        static (int U, int V) RelativeUv(Spyro1Corner origin, Spyro1Corner corner) => (corner.U - origin.U, corner.V - origin.V);
    }

    /// <summary>The crystal dragon and the egg in Spyro 2's tight levels: finer shapes out of the memory left at the very end, shared
    /// between the two, and nothing else of the level changed for them.</summary>
    static void Shapes(UniversalSourceLibrary lib, string spyro2Path)
    {
        var disc = new Spyro2Disc(spyro2Path);
        string source = Spyro2Objectives.DragonSource(lib)!;
        const int dragon = Spyro2Objectives.DragonClass, egg = Spyro2Objectives.EggClass;
        var options = new Spyro2ExportOptions { Spyro1 = lib, ObjectiveCount = 2 };
        // A level with those kinds and its finished code, as it is before the last step and after it (null: left alone).
        (Spyro2LevelWriteResult Simple, byte[] Entry, byte[] Code, byte[]? Finer, Spyro2LevelEdits Edits) Level(string name, int roomOnDisc = 1 << 20, params Spyro2ObjectiveKind[] kinds)
        {
            var level = Spyro2Levels.Find(name);
            var start = Spyro2LevelData.Read(disc, level).Start;
            var edits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name, FromSpyro1 = new() };
            foreach (var kind in kinds.Length > 0 ? kinds : [Spyro2ObjectiveKind.YotdEgg, Spyro2ObjectiveKind.Dragon]) Spyro2Objectives.Add(edits.FromSpyro1, kind, source, start, 0);
            var simple = Spyro2Export.WriteLevel(disc, level, edits, options);
            Dictionary<int, byte[]> written = new() { [level.DataEntry] = simple.Entry };
            if (simple.Overlay is { } own) written[level.OverlayEntry] = own;
            foreach (var (index, bytes) in Spyro2ObjectiveExe.Overlays(disc, written, simple.Objectives, only: level, rescueSource: lib)) written[index] = bytes;
            byte[] entry = written[level.DataEntry], code = written[level.OverlayEntry];
            return (simple, entry, code, Spyro2Export.FinerShapes(disc, edits, simple, options, entry, code, roomOnDisc), edits);
        }
        static int Corners(byte[] entry, int cls)
        {
            int at = Spyro2Models.Registered(entry).First(m => m.Slot > 0 && m.Class == cls).EntryOffset;
            return entry[at + BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at + 0x3C)) + 4];
        }
        int Room(string name, byte[] code, byte[] entry) => Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), code.Length, Spyro2Levels.Find(name), entry);
        var spare = Level("Crush's Dungeon");
        int wholeDragon = Corners(spare.Entry, dragon), wholeEgg = Corners(spare.Entry, egg);
        Check(spare is { Finer: null, Simple.StandingBytes.Count: 0 } && wholeDragon > 100 && wholeEgg > 50, "a level with memory to spare has the whole dragon and egg from the start");
        foreach (var (name, leastDragon, leastEgg) in new[]
        {
            ("Hurricos", wholeDragon, 26), ("Cloud Temples", wholeDragon, 34), ("Dragon Shores", wholeDragon, wholeEgg), ("Crystal Glacier", 91, 34),
            ("Breeze Harbor", 61, 34), ("Fracture Hills", 52, 42), ("Scorch", 52, 17), ("Idol Springs", 40, 20), ("Autumn Plains", 16, 20), ("Skelos Badlands", 25, 17),
        })
        {
            var (simple, entry, code, finer, _) = Level(name);
            Check(finer != null && Corners(finer, dragon) >= Math.Max(leastDragon, Corners(entry, dragon)) && Corners(finer, egg) >= leastEgg
                && Corners(finer, egg) >= Corners(entry, egg) && Room(name, code, finer) >= Spyro2LevelWriter.MemoryMargin,
                $"{name}: the dragon has {(finer is null ? 0 : Corners(finer, dragon))} corners instead of {Corners(entry, dragon)}, the egg {(finer is null ? 0 : Corners(finer, egg))} instead of {Corners(entry, egg)}");
        }
        var camera = Level("Skelos Badlands");
        Check(Spyro2DemoHatchCamera.IsAttached(camera.Entry, "Skelos Badlands") && camera.Finer is { } kept && kept.Length == camera.Entry.Length
            && Spyro2DemoHatchCamera.IsAttached(kept, "Skelos Badlands") && Room("Skelos Badlands", camera.Code, kept) == Room("Skelos Badlands", camera.Code, camera.Entry),
            "the hatching's own camera stays where its code looks for it");
        var alone = Level("Crystal Glacier", kinds: Spyro2ObjectiveKind.YotdEgg);
        Check(alone.Simple.StandingBytes.Count == 0 ? Corners(alone.Entry, egg) == wholeEgg : alone.Finer is { } round && Corners(round, egg) >= 26, "an egg without a dragon is round too");
        var glacier = Level("Crystal Glacier");
        byte[] changed = glacier.Entry.ToArray(); changed[^1] ^= 1;
        Check(Spyro2Export.FinerShapes(disc, glacier.Edits, glacier.Simple, options, changed, glacier.Code, 1 << 20) == null, "a level something else has changed since is left alone");
        Check(Level("Dragon Shores", roomOnDisc: 0).Finer is not { } held || held.Length <= (Level("Dragon Shores").Entry.Length + 2047 & ~2047),
            "a full disc gives the shapes no more sectors");
        var steps = Spyro2Models.ShiftTable(disc.Executable());
        foreach (var shapes in new[] { Spyro2Spyro1Import.DragonShapes, Spyro2Spyro1Import.EggShapes })
            Check(shapes.Zip(shapes.Skip(1)).All(p => Spyro2Spyro1Import.ShapeBytes(lib, steps, p.First) > Spyro2Spyro1Import.ShapeBytes(lib, steps, p.Second)),
                $"each plainer shape takes fewer bytes: {string.Join(", ", shapes.Select(s => $"{s.Name} {Spyro2Spyro1Import.ShapeBytes(lib, steps, s)}"))}");
    }

    /// <summary>The strip drawn from the discs: each picture read back from it is the disc's, at most a little off in colour.</summary>
    static void Pictures(string spyro2Path, YearOfTheDragonDisc yotd)
    {
        var source = Spyro2OrbPictures.Read(new Spyro2Disc(spyro2Path));
        byte[] strip = PickupPictures.Build(source, YearOfTheDragonModels.LostFleet(yotd));
        int Back(PickupPictures.Place p, int x, int y)
        {
            int at = (p.Page & 15) * 256 + p.U + x, row = (p.Page >> 4) * 256 + p.V + y - PickupPictures.StripY;
            int index = strip[row * 1024 + at / 2] >> 4 * (at & 1) & 15, colours = ((p.Clut >> 6) - PickupPictures.StripY) * 1024 + (p.Clut & 63) * 32;
            return BinaryPrimitives.ReadUInt16LittleEndian(strip.AsSpan(colours + 2 * index));
        }
        (int Holes, double Off) Compare(HudPicture own, PickupPictures.Place p)
        {
            int holes = 0, solid = 0; double off = 0;
            for (int y = 0; y < own.Height; y++)
                for (int x = 0; x < own.Width; x++)
                {
                    int back = Back(p, x, y), first = own[x, y];
                    if (first < 0 != (back == 0)) { holes++; continue; }
                    if (first < 0) continue;
                    solid++; off += new[] { 0, 5, 10 }.Sum(s => Math.Abs((back >> s & 31) - (first >> s & 31))) / 3.0;
                }
            return (holes, off / Math.Max(1, solid));
        }
        var orbs = Enumerable.Range(0, PickupPictures.OrbTurns).Select(t => Compare(Spyro2OrbPictures.Orb(source, 8 * t), PickupPictures.Orb(t))).ToList();
        Check(orbs.All(o => o.Holes == 0 && o.Off < 0.8), $"Spyro 2's orb at 32 turns: no pixel lost, {orbs.Average(o => o.Off):0.00} of 31 off on average (at most {orbs.Max(o => o.Off):0.00})");
        Check(Enumerable.Range(0, 10).All(d => Compare(Spyro2OrbPictures.Digit(source, d), PickupPictures.Digit(d)) == (0, 0.0)), "Spyro 2's ten digits, colour for colour");
        Check(Enumerable.Range(0, 32).Select(t => Convert.ToHexString(ToBytes(Spyro2OrbPictures.Orb(source, 8 * t)))).Distinct().Count() == 32, "no two turns look alike");
        Check(Enumerable.Range(0, PickupPictures.EggSteps).All(s => Compare(PickupPictures.EggPicture(YearOfTheDragonModels.LostFleet(yotd), s, 34, 28), PickupPictures.Egg(s)) is (0, < 1.6)), "Year of the Dragon's egg at its four steps");
        static byte[] ToBytes(HudPicture p) => [.. p.Pixels.SelectMany(c => BitConverter.GetBytes((short)c))];
        Check(PickupPictures.Build(source, null).AsSpan(0, 1024 * 16).ToArray().Any(b => b != 0) && PickupPictures.Build(null, YearOfTheDragonModels.LostFleet(yotd)).Any(b => b != 0), "either kind alone");
    }

    public static int Run(string usa, string catalogRoot, string spyro2, string yotdPath)
    {
        var catalog = LevelCatalog.Load(catalogRoot);
        var lib = new UniversalSourceLibrary(usa, catalog);
        var yotd = new YearOfTheDragonDisc(yotdPath);
        string[] sunnyNames = ["Sanders", "Lucy", "Emily", "Daisy", "Vanessa", "Miles"];
        int[] jumpKeys = [87, 46, 31, 48, 44, 46], reactionKeys = [4, 6, 4, 20, 4, 11];
        for (int i = 0; i < sunnyNames.Length; i++)
        {
            var donor = SunnyVillaHatchlings.Read(yotd, i);
            var clips = donor.Models.Animated(donor.ModelOffset);
            Check(donor.Egg == i && donor.Name == sunnyNames[i] && clips.Count == 2 &&
                clips[0].Frames.Count == jumpKeys[i] && clips[1].Frames.Count == reactionKeys[i] &&
                clips.All(clip => clip.Faces.Any(face => face.Texture != null)),
                $"Sunny Villa egg {i + 1} binds {sunnyNames[i]}'s own textured jump and reaction");
        }
        Check(ObjectiveCollectibles.Assets(lib, yotd).Count == 1 && ObjectiveCollectibles.Assets(lib, yotd)[0].Id == ObjectiveCollectibles.EggId, "without a Spyro 2 disc only the egg is made");
        Spyro2IntoSpyro1.Attach(lib, new Spyro2Disc(spyro2));
        var assets = ObjectiveCollectibles.Assets(lib, yotd);
        var orb = assets.Single(a => a.Id == ObjectiveCollectibles.OrbId); var egg = assets.Single(a => a.Id == ObjectiveCollectibles.EggId);
        int I(byte[] p, int at) => BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(at));
        foreach (var a in assets)
        {
            Check(a.ClassId == ObjectiveCollectibles.ClassFor(ObjectiveCollectibles.KindOf(a.Id)!.Value) && a.Behavior == UniversalSpecialBehavior.Objective && a.SourceKey == ObjectiveCollectibles.SourceKey, $"{a.Name}: class 0x{a.ClassId:X3}, the objectives' behaviour");
            int animations = I(a.Package, 0);
            Check((a.Id == ObjectiveCollectibles.EggId ? animations >= 3 && animations <= EggHatchDeparture.DetailedFrameCount + 2 : animations == 1) &&
                I(a.Package, 0x14) == 0, $"{a.Name}: {animations} animation(s) and no collision ({a.Package.Length} bytes)");
            Check(BinaryPrimitives.ReadUInt16LittleEndian(a.RowTemplate.AsSpan(0x36)) == a.ClassId && a.RowTemplate[0x53] == 0xFF, $"{a.Name}: its row gives nothing");
            Check(a.SourceVram.Length == 0x80000 && a.SourceVram.Any(b => b != 0), $"{a.Name}: its pictures are laid in a texture image");
            Check(UniversalAssetImport.TextureDescriptorOffsets(a.Package).Any(), $"{a.Name}: textured faces");
        }
        var eggAnimations = Spyro1Models.Read(egg.Package, keepBaseFaces: true).Animations;
        Check(eggAnimations[0].Faces.Count(face => face.Textured && face.Corners.Length == 4) >= 40 &&
            Spyro1Models.Read(orb.Package).Animations[0].Faces.Count(face => face.Textured && face.Corners.Length == 4) >= 40,
            "the egg shell and the orb use the game's textured quads");
        var hatch = eggAnimations[1];
        var departure = eggAnimations.Skip(2).ToArray();
        var poses = departure.SelectMany(a => a.Frames).ToArray();
        var widths = poses.Select(p =>
        {
            var light = p.AsSpan(p.Length - EggHatchDeparture.LightVertices).ToArray();
            return light.Max(v => v.X) - light.Min(v => v.X);
        }).ToArray();
        Check(poses.Length == EggHatchDeparture.DetailedFrameCount &&
            departure.All(a => a.Speed == EggHatchDeparture.DetailedSpeed && a.Faces.Count > 24) &&
            Math.Abs(poses[0].Max(v => v.Z)) <= 16 && poses[^1].Max(v => v.Z) < -600,
            "the cut from the feet to above Miles has one pose per game update");
        Check(widths[0] <= 4 && widths[2] < widths[3] && Math.Abs(widths[3] - widths[10]) <= 8 &&
            widths[11] < widths[10] && widths[15] < widths[11],
            $"the original light opens in one update, holds full width, then tapers ({string.Join(", ", widths)})");
        var textures = Spyro1HatchTextures.Read(egg.Package, UniversalAssetImport.TextureDescriptorOffsets(egg.Package));
        Check(textures.Values.Sum(x => x.Count) > 100, "partly cut triangles preserve their original texture placement");
        var blended = egg.Alternatives[0].Build();
        var blendedAnimations = Spyro1Models.Read(blended, keepBaseFaces: true).Animations;
        Check(blendedAnimations.Count > 3 && blendedAnimations[2].Speed == 32 &&
                Enumerable.Range(2, blendedAnimations.Count - 3).All(i => RenderedPose(i, blendedAnimations[i].Frames.Count - 1)
                    .SequenceEqual(RenderedPose(i + 1, 0))),
            "the blended fallback keeps matching positions, winding, colours and clipped textures at each shared pose");

        IEnumerable<object> RenderedPose(int animation, int key)
        {
            byte[] frame = blended.ToArray();
            foreach (var (destination, source, words) in Spyro1HatchTextures.Fields(blended, animation, key))
                blended.AsSpan(source, 4 * words).CopyTo(frame.AsSpan(destination));
            var decoded = Spyro1Models.Read(frame, keepBaseFaces: true).Animations[animation];
            return VisibleFaces(decoded, decoded.Frames[key]);
        }

        bool compactHatchling = hatch.Frames.All(frame =>
            hatch.Faces.All(face => face.Corners.All(a => face.Corners.All(b =>
            {
                var (ax, ay, az) = frame[a.Vertex];
                var (bx, by, bz) = frame[b.Vertex];
                int x = ax - bx, y = ay - by, z = az - bz;
                return x * x + y * y + z * z < 350 * 350;
            }))));
        Check(hatch.Frames.Count == EggHatchAppearance.FrameCount && compactHatchling,
            "the full jump keeps its original poses and the hatchling's wings and limbs stay intact");
        var vanessa = BuildVanessa();
        Check(!egg.Package.SequenceEqual(vanessa), "changing the hatchling on the same source library builds a different egg model");
        Check(EggHatchAppearance.HatchlingName == "Miles", "leaving the export restores the default hatchling");

        byte[] BuildVanessa()
        {
            using var selection = new CrossoverHatchlingScope(CrossoverHatchling.Vanessa);
            var jump = Enumerable.Range(0, 44).Select(key => new[] { (key * 120, 0, 0) }).ToArray();
            var reaction = Enumerable.Range(0, 4).Select(key => new[] { (10000 + key * 120, 0, 0) }).ToArray();
            var timeline = EggHatchAppearance.Timeline(jump, reaction, 0);
            int Pose(int age) => timeline[age + EggHatchAppearance.Lead][0].X;
            Check(EggHatchAppearance.FrameTicks == 1 && EggHatchAppearance.DepartureAt == 67 &&
                EggHatchAppearance.VisibleTicks == 80 && Pose(20) == 1140 && Pose(21) == 1200 &&
                Pose(40) == 3480 && Pose(41) == 3600 && Pose(66) == 5100 && Pose(72) == 10040,
                "Vanessa keeps the retail jump's one-update middle keys and six-update reaction");
            var variant = ObjectiveCollectibles.Assets(lib, yotd).Single(a => a.Id == ObjectiveCollectibles.EggId);
            var pictures = Spyro1Models.Read(variant.Package).Animations[1];
            Check(pictures.Frames.Count == EggHatchAppearance.FrameCount && pictures.Faces.Any(f => f.Textured),
                "Vanessa's textured hatch is packed at its own animation length");
            var s1Words = UniversalSpecialBehaviors.HatchView().Items.SkipWhile(item => item.Label != "HatchlingName")
                .Skip(1).Where(item => item.Word.HasValue).SelectMany(item => BitConverter.GetBytes(item.Word!.Value)).ToArray();
            Check(s1Words.AsSpan().StartsWith("VANESSA\0"u8), "Spyro the Dragon's hatch caption names Vanessa");

            var font = new NativeCaveAssembler.Block("Test hatch caption", true);
            var draw = new NativeCaveAssembler.Block("Test hatch draw", false);
            Spyro2RescueCamera.EmitHatchlingName(draw, font, 220);
            byte[] s2Words = font.Encode(new Dictionary<string, uint>()).SelectMany(BitConverter.GetBytes).ToArray();
            Check(s2Words.AsSpan().IndexOf("Vanessa\0"u8) >= 0, "Spyro 2's hatch caption names Vanessa");
            var compactSweeps = variant.Alternatives.TakeLast(2)
                .Select(option => Spyro1Models.Read(option.Build(), keepBaseFaces: true).Animations[2]);
            Check(compactSweeps.All(sweep => sweep.Frames.Count == 5),
                "both compact Vanessa models keep an endpoint to blend the final visible interval");
            return variant.Package;
        }

        var appearance = EggHatchAppearance.Model(yotd);
        var pieces = YearOfTheDragonForeignWriter.Plain(appearance.Shape with { Animations = appearance.ShellPieces! }, appearance.Pictures);
        var compact = EggHatchFragments.Compact(pieces);
        Check(pieces.Animations.Count == 5 && compact.Animations.Count == 5, "the hatch has five original shell pieces at every detail");
        Check(hatch.Faces.Any(f => f.Textured) && departure.Any(a => a.Faces.Any(f => f.Textured && f.Clut != 0)),
            "the hatch keeps the original colours and texture detail through the departure");
        foreach (var (package, smallest) in egg.Alternatives.Select(variant => variant.Build()).Prepend(egg.Package)
            .Select((p, i) => (p, i == egg.Alternatives.Count)))
        {
            var jump = Spyro1Models.Read(package).Animations[1];
            int stride = jump.Frames.Count == EggHatchAppearance.FrameCount ? EggHatchAppearance.FrameTicks : EggHatchAppearance.CompactTicks;
            var shapes = smallest ? compact : pieces;
            int[] pieceVertices = shapes.Animations.Select(piece => piece.VertexCount).ToArray();
            int offset = jump.VertexCount - pieceVertices.Sum();
            foreach (int size in pieceVertices)
            {
                var launch = jump.Frames[0].AsSpan(offset, size).ToArray();
                var scatter = jump.Frames[24 / stride].AsSpan(offset, size).ToArray();
                var retired = jump.Frames[56 / stride].AsSpan(offset, size).ToArray();
                Check(launch.Distinct().Count() > 2 && scatter.Distinct().Count() > 2
                    && !launch.SequenceEqual(scatter) && retired.Distinct().Count() == 1,
                    $"the {package.Length}-byte hatch scatters then retires shell piece at vertex {offset}");
                offset += size;
            }
        }
        Check(orb.Package.Length <= ObjectiveCollectibles.OrbModelBytes && egg.Package.Length <= ObjectiveCollectibles.EggModelBytes, $"the browser's estimates hold ({orb.Package.Length}, {egg.Package.Length})");
        Check(orb.Package[4] == 0 && orb.Package[5] == 0xFF && egg.Package[4] == 0 && egg.Package[5] == 1 && egg.Package[6] == 0xFF,
            "the orb brings one sound and the egg brings two");
        // The classes against the whole game.
        var used = FreeClasses.Used(lib, catalog);
        Check(!used.Contains(ObjectiveCollectibles.OrbClass) && !used.Contains(ObjectiveCollectibles.EggClass), "no level of the game registers, places, shares or names the two classes");
        // The composer.
        var provider = UniversalMobyExport.SpecialProvider(null, lib, null, yotd)!;
        Check(provider(ObjectiveCollectibles.OrbId) != null && provider(ObjectiveCollectibles.EggId) != null, "Create BIN's provider gives both");
        foreach (var key in new[] { "stonehill", "artisans", "sunnyflight", "dreamweavers", "gnastysloot" })
        {
            var level = catalog.FindByKey(key)!;
            var (_, data, overlay) = lib.Get(key);
            var start = data.Row(0);
            int x = BinaryPrimitives.ReadInt32LittleEndian(start.AsSpan(0xC)), y = BinaryPrimitives.ReadInt32LittleEndian(start.AsSpan(0x10)), z = BinaryPrimitives.ReadInt32LittleEndian(start.AsSpan(0x14));
            var placements = new[] { ObjectiveCollectibles.Placement(ObjectiveKind.Orb, x + 400, y, z) with { PersistentSlot = 0 }, ObjectiveCollectibles.Placement(ObjectiveKind.Egg, x - 400, y, z) with { PersistentSlot = 1 } };
            try
            {
                var c = UniversalMobyComposer.Compose(level, data.Bytes.ToArray(), overlay.Bytes.ToArray(), lib.Disc.Exe.ToArray(), k => lib.Get(k), lib.SharedClasses,
                    UniversalMobyExport.DefaultProtectedVram(lib.ImagePath, level), placements, provider, sharedModelPackage: lib.SharedModelPackage, playerAnimationSource: lib.PlayerAnimations);
                var composed = new UniversalLevelData(c.LevelData);
                Check(ObjectiveCollectibles.In(composed) == (1, 1) && c.PlacementSaveRows.All(r => r < 256), $"{level.DisplayName}: an orb and an egg composed (save rows {string.Join(",", c.PlacementSaveRows)}, room left {c.Ram.FinalHeadroom})");
                if (key == "sunnyflight")
                {
                    var clip = Spyro1Models.Read(composed.Package(ObjectiveCollectibles.EggClass)).Animations[2];
                    Check(clip.Frames.Count == 5 && c.Warnings.Any(w => w.Contains("uses a smaller model")),
                        "Sunny Flight keeps both collectibles with the smaller sweep");
                    // Something added and taken out again before them: started over with the smaller sweep, each still gets its own row.
                    var after = UniversalMobyComposer.Compose(level, data.Bytes.ToArray(), overlay.Bytes.ToArray(), lib.Disc.Exe.ToArray(), k => lib.Get(k), lib.SharedClasses,
                        UniversalMobyExport.DefaultProtectedVram(lib.ImagePath, level),
                        [placements[0] with { EditorId = "gone", Retired = true }, placements[0] with { EditorId = "orb", PersistentSlot = 1 }, placements[1] with { EditorId = "egg", PersistentSlot = 2 }],
                        provider, sharedModelPackage: lib.SharedModelPackage, playerAnimationSource: lib.PlayerAnimations);
                    Check(after.Warnings.Any(w => w.Contains("uses a smaller model")) && after.NewRowIndices.SequenceEqual([-1, .. c.NewRowIndices]) &&
                        after.PlacementSaveRows.SequenceEqual([-1, .. c.PlacementSaveRows.Select(r => r + 1)]),
                        $"rows follow the objects asked for, removed ones and all ({string.Join(",", after.NewRowIndices)}; {string.Join(",", after.PlacementSaveRows)})");

                    using (var selection = new CrossoverHatchlingScope(CrossoverHatchling.Sanders))
                    {
                        var support = UniversalMobyExport.SpecialProvider(null, lib, null, yotd);
                        var posed = UniversalMobyComposer.Compose(level, data.Bytes.ToArray(), overlay.Bytes.ToArray(),
                            lib.Disc.Exe.ToArray(), k => lib.Get(k), lib.SharedClasses,
                            UniversalMobyExport.DefaultProtectedVram(lib.ImagePath, level), placements, support,
                            sharedModelPackage: lib.SharedModelPackage, playerAnimationSource: lib.PlayerAnimations);
                        var models = new UniversalLevelData(posed.LevelData);
                        var clips = Spyro1Models.Read(models.Package(ObjectiveCollectibles.EggClass)).Animations;
                        Check(clips[1].Frames.Count == EggHatchAppearance.BodyKeyCount(EggHatchAppearance.CompactTicks) &&
                            clips[2].Frames.Count == 5 && ObjectiveCollectibles.In(models) == (1, 1) &&
                            posed.Ram.FinalHeadroom >= UniversalMobyComposer.RamSafetyMargin,
                            "Sunny Flight fits thirty Sanders body keys alongside the orb on 2 MB");
                    }
                    using (var selection = new CrossoverHatchlingScope(CrossoverHatchling.Vanessa))
                    {
                        var support = UniversalMobyExport.SpecialProvider(null, lib, null, yotd);
                        var framed = UniversalMobyComposer.Compose(level, data.Bytes.ToArray(), overlay.Bytes.ToArray(),
                            lib.Disc.Exe.ToArray(), k => lib.Get(k), lib.SharedClasses,
                            UniversalMobyExport.DefaultProtectedVram(lib.ImagePath, level), placements, support,
                            sharedModelPackage: lib.SharedModelPackage, playerAnimationSource: lib.PlayerAnimations);
                        Check(framed.Overlay.AsSpan().IndexOf("VANESSA\0"u8) >= 0 &&
                            ObjectiveCollectibles.In(new UniversalLevelData(framed.LevelData)) == (1, 1) &&
                            framed.Ram.FinalHeadroom >= UniversalMobyComposer.RamSafetyMargin,
                            "Sunny Flight fits Vanessa's hatch camera alongside the orb on 2 MB");
                    }
                }
                Check(NativeEggTotals.ThievesIn(c.LevelData) == NativeEggTotals.ThievesIn(data.Bytes.ToArray()) + 1, $"{level.DisplayName}: the egg counted with the level's egg thieves");
                Check(NativeEggTotals.EggCounters(c.Overlay).Own >= 1, $"{level.DisplayName}: the level's code counts the egg as the game counts eggs");
            }
            catch (Exception e) when (e is InvalidDataException or UniversalSourceCollisionException or UniversalBudgetException)
            {
                // A level short of memory or texture room refuses them in plain words (Survey lists every level).
                Check(key is not ("stonehill" or "sunnyflight") && (e.Message.Contains("does not have enough game RAM") || e.Message.Contains("Not enough free texture memory")),
                    $"{level.DisplayName}: refused in plain words: {e.Message}");
            }
        }
        // The column with orbs on the game's own executable.
        byte[] exe = lib.Disc.Exe.ToArray();
        var orbs = new List<(int, int, int)> { (1, 195, ObjectiveCollectibles.OrbColumnColour), (35, 12, ObjectiveCollectibles.OrbColumnColour) };
        UniversalSpecialBehaviors.PatchExeCave(exe, lib.Disc.Exe, false, orbs, null, pictures: true);
        int Off(uint a) => (int)(a - UniversalExeBindings.ExeBase);
        uint[] shown = UniversalSpecialBehaviors.OrbPickupHud.Words;
        Check(Enumerable.Range(0, shown.Length).All(i => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(UniversalSpecialBehaviors.OrbPickupHud.Start) + 4 * i)) == shown[i]) &&
            BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(UniversalSpecialBehaviors.OrbPickupHud.LoadSite))) == UniversalMips.EncodeJ(3, UniversalSpecialBehaviors.OrbPickupHud.Load),
            "the pictures' code is in the column's area, and every level load calls its step");
        Check(Refuses(() => UniversalSpecialBehaviors.PatchExeCave(lib.Disc.Exe.ToArray(), lib.Disc.Exe, false, orbs, null)), "orbs without their pictures refused");
        Pictures(spyro2, yotd);
        uint[] total = UniversalSpecialBehaviors.OrbTotalRoutine();
        Check(Enumerable.Range(0, total.Length).All(i => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(UniversalSpecialBehaviors.OrbTotalAddress) + 4 * i)) == total[i]), "the whole game's orb count after it");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(UniversalSpecialBehaviors.EggInventoryCallSite))) == UniversalMips.EncodeJ(3, UniversalSpecialBehaviors.EggInventoryHost), "the inventory calls the column's header");
        uint render = UniversalSpecialBehaviors.SignHookCallSite;
        uint renderHook = UniversalMips.EncodeJ(3, UniversalSpecialBehaviors.SignHookHost);
        uint orbHudCall = UniversalMips.EncodeJ(3, UniversalSpecialBehaviors.OrbPickupHud.Frame);
        Check(BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(render))) == renderHook &&
            UniversalSpecialBehaviors.SignHookRoutine(orbPickupHud: true).Contains(orbHudCall),
            "an orb enables the in-game pickup display even in a game without signs");
        byte[] eggOnly = lib.Disc.Exe.ToArray();
        UniversalSpecialBehaviors.PatchExeCave(eggOnly, lib.Disc.Exe, true, [(1, 196, ObjectiveCollectibles.EggColumnColour)], null, pictures: true);
        Check(BinaryPrimitives.ReadUInt32LittleEndian(eggOnly.AsSpan(Off(render))) == renderHook &&
            !Enumerable.Range(0, UniversalSpecialBehaviors.SignHookRoutine().Length).Any(i => BinaryPrimitives.ReadUInt32LittleEndian(eggOnly.AsSpan(Off(UniversalSpecialBehaviors.SignHookHost) + 4 * i)) == orbHudCall),
            "an egg-only game with signs keeps the sign hook and leaves the orb counter unused");
        Check(ObjectiveTotals.ReadColumn(exe) is { Total: 2, Orbs: 2 } col && col.OrbsPerLevel[1] == 1 && col.OrbsPerLevel[35] == 1, "the orbs read back from the executable");
        Check(ObjectiveEndGoals.ColumnInstalled(exe, lib.Disc.Exe), "the column's counter is installed");
        byte[] mixed = lib.Disc.Exe.ToArray();
        UniversalSpecialBehaviors.PatchExeCave(mixed, lib.Disc.Exe, true, [.. orbs, (2, 10, 0)], null, pictures: true);
        Check(ObjectiveTotals.ReadColumn(mixed) is { Total: 2, Orbs: 2 } &&
            UniversalSpecialBehaviors.CountedInColumn([.. orbs, (2, 10, 0)]) == 2,
            "Japanese bonuses leave guest rewards and the final door intact");
        Check(UniversalSpecialBehaviors.CountedInColumn([(2, 10, 0)]) == 1, "Japanese-only hunts retain the egg column");
        Check(Refuses(() => UniversalSpecialBehaviors.PatchExeCave(lib.Disc.Exe.ToArray(), lib.Disc.Exe, false,
            [.. Enumerable.Range(0, UniversalSpecialBehaviors.MaxDragonflyEggs + 1).Select(i => (i % 30, i % 200, ObjectiveCollectibles.OrbColumnColour))], null, pictures: true), "orbs"), $"more than {UniversalSpecialBehaviors.MaxDragonflyEggs} orbs refused");
        // The doorway to Gnasty's Loot on the game's own Gnasty's World.
        byte[] gnasty = lib.Disc.EntryBytes(NativeEggTotals.OverlayEntry(ObjectiveEndGoals.GnastysWorldIndex));
        Check(ObjectiveEndGoals.HasDoorway(gnasty) && ObjectiveEndGoals.Read(gnasty) == ObjectiveEndGoal.Everything, "Gnasty's World's own doorway reads as the game's own rule");
        byte[] withTotal = ObjectiveEndGoals.Apply(gnasty, ObjectiveEndGoal.Total(90), true)!;
        Check(ObjectiveEndGoals.Read(withTotal) == ObjectiveEndGoal.Total(90) && withTotal.Length == gnasty.Length, "a whole-game total written into Gnasty's World");
        byte[] portal = gnasty.ToArray(); UniversalEggUnlocks.PortalGate(13).CopyTo(portal, (int)(UniversalEggUnlocks.PortalAddress - UniversalOverlay.Base));
        Check(ObjectiveEndGoals.Read(portal) == ObjectiveEndGoal.Everything && ObjectiveEndGoals.Read(ObjectiveEndGoals.Apply(portal, ObjectiveEndGoal.Percent(80), true)!) == ObjectiveEndGoal.Percent(80), "over the column's doorway test too");
        var totals = ObjectiveTotals.Read(lib.Disc.Exe.ToArray(), gnasty);
        Check(totals is { Dragons: 80, Eggs: 12, Orbs: 0, DragonflyEggs: 0, Treasure: 14000, Divisor: 12000 } && totals.Goal == ObjectiveEndGoal.Everything, $"the game as it is: {totals.Describe()}");
        YotdIntoSpyro1.Attach(lib, yotd);
        Shapes(lib, spyro2);
        Console.WriteLine($"OBJECTIVES_DISC_{(_failed == 0 ? "OK" : "FAILED")} checks={_checks} failed={_failed}");
        return _failed;
    }
}

/// <summary>Every level of the game: does an orb, an egg, both fit, in 2 MB and 8 MB (prints a table).</summary>
static class Survey
{
    public static void Run(string usa, string catalogRoot, string spyro2, string yotdPath)
    {
        var catalog = LevelCatalog.Load(catalogRoot);
        var lib = new UniversalSourceLibrary(usa, catalog);
        Spyro2IntoSpyro1.Attach(lib, new Spyro2Disc(spyro2));
        var yotd = new YearOfTheDragonDisc(yotdPath);
        var provider = UniversalMobyExport.SpecialProvider(null, lib, null, yotd)!;
        Console.WriteLine("level | 2 MB: free KB before: orb / egg / both (KB left, or why not) | 8 MB: the same");
        foreach (var level in catalog.Levels.Where(l => l.SourceWadEntry > 0 && l.LevelId < 65).OrderBy(l => l.LevelId))
        {
            var (_, data, overlay) = lib.Get(level.Key);
            var start = data.Row(0);
            int x = BinaryPrimitives.ReadInt32LittleEndian(start.AsSpan(0xC)), y = BinaryPrimitives.ReadInt32LittleEndian(start.AsSpan(0x10)), z = BinaryPrimitives.ReadInt32LittleEndian(start.AsSpan(0x14));
            string Try(UniversalMobyPlacement[] p)
            {
                try
                {
                    var c = UniversalMobyComposer.Compose(level, data.Bytes.ToArray(), overlay.Bytes.ToArray(), lib.Disc.Exe.ToArray(), k => lib.Get(k), lib.SharedClasses,
                        UniversalMobyExport.DefaultProtectedVram(lib.ImagePath, level), p, provider, sharedModelPackage: lib.SharedModelPackage, playerAnimationSource: lib.PlayerAnimations);
                    return $"{c.Ram.FinalHeadroom / 1024.0:0.0}";
                }
                catch (Exception e) when (e is InvalidDataException or UniversalSourceCollisionException or UniversalBudgetException)
                {
                    return e.Message.Contains("texture") ? "no texture room" : e.Message.Contains("RAM") ? "no RAM" : "refused: " + e.Message[..Math.Min(60, e.Message.Length)];
                }
            }
            var orb = ObjectiveCollectibles.Placement(ObjectiveKind.Orb, x + 400, y, z) with { PersistentSlot = 0 };
            var egg = ObjectiveCollectibles.Placement(ObjectiveKind.Egg, x - 400, y, z) with { PersistentSlot = 1 };
            string Row(GameMemoryMode mode)
            {
                using var _ = GameRam.Use(mode);
                string row = $"{Try([orb])} / {Try([egg with { PersistentSlot = 0 }])} / {Try([orb, egg])}";
                return $"free {(int)GameRam.ModelRoom(data, overlay.CopyBuffer) / 1024.0:0.0}: {row}";
            }
            Console.WriteLine($"{level.DisplayName} ({level.LevelId}) | {Row(GameMemoryMode.PlayStation2MB)} | {Row(GameMemoryMode.Emulator8MB)}");
        }
    }
}
