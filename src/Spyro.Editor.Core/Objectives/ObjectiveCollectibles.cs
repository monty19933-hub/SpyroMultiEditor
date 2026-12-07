using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The other games' objectives that can be collected in Spyro the Dragon.</summary>
public enum ObjectiveKind
{
    /// <summary>Spyro 2: Ripto's Rage!'s orb: counted on its own (the inventory's orb column), saved by the game's own
    /// collected bits, part of 100% and of the doorway to Gnasty's Loot.</summary>
    Orb,
    /// <summary>Spyro: Year of the Dragon's dragon egg: one of the game's own eggs (the egg thieves' eggs): counted, saved,
    /// shown and asked for exactly as they are.</summary>
    Egg,
}

/// <summary>Spyro 2's orbs and Spyro: Year of the Dragon's eggs as real collectibles in Spyro the Dragon (USA).
/// <para>Both are the editor's own objects (<see cref="UniversalSpecialBehavior.Objective"/>): their models are converted
/// from the user's discs (the orb: Spyro 2's orb, Glimmer's class 113, its gold cage with its pictures and the glowing ball
/// inside; the egg: Lost Fleet's egg, class 132, with its pictures and sounds), and the editor writes their behaviour: they
/// sparkle before pickup. An orb turns and bounces as in Spyro 2, then bursts when touched. An egg keeps its placed
/// angle and hatches when touched. Both set the game's own "collected" bit (0x8003B854 with no treasure). That bit is
/// saved on the memory card and read back by Load Game, so a collected orb or egg stays collected.</para>
/// <para>Counting. An egg also counts itself where the game counts the egg thieves' eggs (the level's count and the whole
/// game's, both saved): it is one of the game's eggs, so the inventory's egg row, the egg places on a level's line, 100%
/// and the doorway to Gnasty's Loot all include it (<see cref="Exporting.NativeEggTotals"/> counts these eggs with the
/// thieves). Orbs are counted from their collected bits by the inventory's extra column (the column dragonfly eggs use:
/// <see cref="UniversalSpecialBehaviors.PatchExeCave"/>), which also makes them part of 100% and of Gnasty's Loot's
/// doorway. A game without orbs or eggs is built exactly as before.</para></summary>
public static class ObjectiveCollectibles
{
    /// <summary>The source key of the catalogue variants and assets.</summary>
    public const string SourceKey = "objectives";
    public const string OrbId = "objective-orb", EggId = "objective-yotd-egg";
    /// <summary>Class numbers no retail level registers, places or shares, that no small immediate in the executable or
    /// any level's code names, that no other editor object uses, and that only Doctor Shemp's code dispatches (its
    /// switch takes every class: no editor object can go there) (ObjectivesSmoke --free-classes).</summary>
    public const int OrbClass = 0x0A7, EggClass = 0x075;
    public const string OrbName = "Orb (Spyro 2)", EggName = "Dragon egg (Year of the Dragon)";

    // Spyro 2: the orb's cage is Glimmer's static model of class 113 (registered in all 26 levels with orbs).
    public const string OrbSpyro2Level = "Glimmer";
    public const int OrbSpyro2Class = 113;
    /// <summary>Scale on Spyro 2's stored orb: Spyro 2 draws still models at twice their stored size (314 world units
    /// across; it was 2.2 until 2026-11-29).</summary>
    public const double OrbSize = Spyro2OrbLook.DrawScale;
    /// <summary>World units between the ground and the orb's middle at the bottom of its bounce (its foot touches the
    /// ground there, as Spyro 2's orbs land; the code bounces it from there: <see cref="Spyro2OrbLook"/>).</summary>
    public const int OrbCentre = Spyro2OrbLook.Centre;
    /// <summary>The ball inside the cage (faces Spyro 2 lights itself): Spyro 2's green (it was a pale blue until 2026-11-29).</summary>
    public static (byte R, byte G, byte B) OrbGlow => Spyro2OrbLook.Ball;
    // Year of the Dragon: the egg is Lost Fleet's animated model set at 0x8F58C of its model block (class 132): one
    // animation of one frame, 58 vertices, 62 textured faces, three sound slots (Lost Fleet's sounds 73-75: 73 loops, the
    // glow's hum; 74 and 75 are one-shots).
    public const int EggYotdSet = 0x8F58C, EggYotdClass = 132;
    public const double EggSize = 0.75;
    /// <summary>The crack and departure cues occupy the first two slots in the converted package.</summary>
    public static readonly int[] EggSoundSlots = [1, 2];
    /// <summary>The original collection hum occupies an optional third slot in the converted package.</summary>
    internal const int EggHumSlot = 2;
    /// <summary>Most of each per game (the inventory column tracks <see cref="UniversalSpecialBehaviors.MaxDragonflyEggs"/>;
    /// the egg row shows <see cref="Exporting.NativeEggTotals.MaxTotal"/> eggs, the egg thieves' included).</summary>
    public static int MaxOrbs => UniversalSpecialBehaviors.MaxDragonflyEggs;
    public static int MaxEggs => Exporting.NativeEggTotals.MaxTotal;
    /// <summary>The column's colour byte for an orb (dragonfly eggs use 0-6, their colour variant).</summary>
    public const int OrbColumnColour = 0x7F;
    /// <summary>The column's mark for a Year of the Dragon egg (shown in the column as its own kind; counted as an egg).</summary>
    public const int EggColumnColour = 0x7E;

    public const string NoSpyro2 = "This orb comes from Spyro 2: Ripto's Rage!. Choose your Spyro 2 disc (the Spyro 2 tab's \"Choose disc…\") to use it.";
    public const string NoYotd = "This egg comes from Spyro: Year of the Dragon. Choose your disc with \"Year of the Dragon disc…\" in Look › Music.";

    public static bool IsId(string? id) => id is OrbId or EggId;
    public static bool IsClass(int classId) => classId is OrbClass or EggClass;
    public static string? IdForClass(int classId) => classId switch { OrbClass => OrbId, EggClass => EggId, _ => null };
    public static string? NameForClass(int classId) => classId switch { OrbClass => OrbName, EggClass => EggName, _ => null };
    public static ObjectiveKind? KindOf(string? id) => id switch { OrbId => ObjectiveKind.Orb, EggId => ObjectiveKind.Egg, _ => null };
    public static string IdFor(ObjectiveKind kind) => kind == ObjectiveKind.Orb ? OrbId : EggId;
    public static int ClassFor(ObjectiveKind kind) => kind == ObjectiveKind.Orb ? OrbClass : EggClass;
    /// <summary>The placement is listed in the inventory's extra column (orbs and Year of the Dragon eggs).</summary>
    public static bool InColumn(string? id) => id is OrbId or EggId;
    /// <summary>Its mark there.</summary>
    public static int ColumnMark(string id) => id == OrbId ? OrbColumnColour : EggColumnColour;
    /// <summary>A mark of the objectives' (not a dragonfly egg's colour).</summary>
    public static bool IsColumnMark(int colour) => colour is OrbColumnColour or EggColumnColour;

    /// <summary>A placed orb or egg (world units = editor units x 16, as every placement).</summary>
    public static UniversalMobyPlacement Placement(ObjectiveKind kind, int x, int y, int z, int? yaw = null, string? editorId = null) =>
        new(SourceKey, -1, x, y, z, yaw, EditorId: editorId ?? Guid.NewGuid().ToString("N"), SpecialId: IdFor(kind));

    /// <summary>Why a kind cannot go in a level (null: it can). Orbs are counted from the collected bits of the game's 36
    /// level places, which a new world's levels (70-74) share in turns: an orb there could not be counted.</summary>
    public static string? Refusal(int levelId, ObjectiveKind kind) =>
        kind == ObjectiveKind.Orb && levelId is >= Exporting.NativeLevelWindow.FirstId and <= Exporting.NativeLevelWindow.LastId
            ? "Orbs can be placed in the game's own levels and in the New Level, not yet in a new world's levels (their collected bits are swapped in and out, so the inventory could not count them)."
            : null;

    // Sizes for the browser's estimate (the converted packages are a little smaller; code once per level).
    public const int OrbModelBytes = 6600, EggModelBytes = 78_000, CodeBytes = 0xA00;
    internal const int OrbCodeBytes = 0xC00;

    /// <summary>Add Object entries (Collectibles › Objectives) for the Spyro the Dragon tab: the orb needs the Spyro 2 disc,
    /// the egg the Year of the Dragon disc.</summary>
    public static IReadOnlyList<UniversalMobyCatalogEntry> CatalogEntries(bool spyro2DiscAvailable, bool yotdDiscAvailable)
    {
        var orb = new UniversalMobyVariant(OrbClass, SourceKey, -1, 16, OrbModelBytes, OrbCodeBytes, true, false, true);
        var egg = new UniversalMobyVariant(EggClass, SourceKey, -1, 16, EggModelBytes, CodeBytes, true, false, true);
        return
        [
            new(OrbClass, OrbName, "Collectibles", "Objectives", [orb], orb, [SourceKey], spyro2DiscAvailable ? null : NoSpyro2,
                "Spyro 2's green and gold orb, bouncing and turning as in Spyro 2. When Spyro touches it, it bursts into sparkles and is counted: the inventory shows the orbs found and placed for every level and the whole game, the memory card remembers it, it counts toward 100%, and the doorway to Gnasty's Loot asks for every orb (or the whole-game total you set)."),
            new(EggClass, EggName, "Collectibles", "Objectives", [egg], egg, [SourceKey], yotdDiscAvailable ? null : NoYotd,
                "A dragon egg from Spyro: Year of the Dragon. When Spyro touches it, the shell rocks, breaks apart and reveals a hatchling. It counts as one of the game's eggs: the egg row, the level's line, 100% and the doorway to Gnasty's Loot count it with the egg thieves' eggs, and the memory card remembers it."),
        ];
    }

    private sealed record Cache(string? Spyro2, string? Yotd, CrossoverHatchling Hatchling, IReadOnlyList<UniversalSpecialAsset> Assets);
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, Cache> Cached = new();

    /// <summary>The orb (when a Spyro 2 disc is attached to the library: <see cref="Spyro2IntoSpyro1.Attach"/>) and the egg
    /// (when <paramref name="yotd"/> is given), ready for the composer.</summary>
    public static IReadOnlyList<UniversalSpecialAsset> Assets(UniversalSourceLibrary library, YearOfTheDragonDisc? yotd)
    {
        var spyro2 = Spyro2IntoSpyro1.DiscOf(library);
        var hatchling = CrossoverHatchlingScope.Selected;
        if (Cached.TryGetValue(library, out var hit) && hit.Spyro2 == spyro2?.ImagePath &&
            hit.Yotd == yotd?.ImagePath && hit.Hatchling == hatchling) return hit.Assets;
        var dark = library.Get("darkhollow").Data;
        int basketRow = Enumerable.Range(0, dark.Scene().RowCount).First(i => BinaryPrimitives.ReadUInt16LittleEndian(dark.Row(i).AsSpan(0x36)) == UniversalCrashBoxes.BasketClass);
        byte[] row = dark.Row(basketRow);
        byte[] Template(int cls, byte[] package)
        {
            byte[] template = row.ToArray();
            BinaryPrimitives.WriteUInt16LittleEndian(template.AsSpan(0x36), (ushort)cls);
            template[0x53] = 0xFF;                                   // gives nothing: it is the reward
            template.AsSpan(0x3C, 5).Clear();                         // animation 0 from its first frame
            template[0x41] = package[BinaryPrimitives.ReadInt32LittleEndian(package.AsSpan(0x38)) + 0xC];
            return template;
        }
        List<UniversalSpecialAsset> assets = [];
        if (spyro2 != null)
        {
            // The pickup is required by the model. Admit the landing cue separately once the level fits.
            var sound = Spyro2OrbLook.Sound(spyro2);
            var landing = Spyro2OrbLook.LandingSound(spyro2);
            var (package, vram) = OrbModel(spyro2, sound is not null);
            List<(byte[] Descriptor, byte[] Sample)> cues = [];
            if (sound is { } pickup) cues.Add(pickup);
            byte? landingIndex = null;
            if (landing is { } bounce)
            {
                landingIndex = (byte)cues.Count;
                cues.Add(bounce);
            }
            var source = cues.Count == 0 ? dark : UniversalCrashBoxes.SoundSource(dark,
                [.. cues.Select(c => c.Sample)],
                [.. cues.Select(c => (BinaryPrimitives.ReadUInt16LittleEndian(c.Descriptor.AsSpan(0xC)) +
                    BinaryPrimitives.ReadUInt16LittleEndian(c.Descriptor.AsSpan(0xE))) / 2)]);
            assets.Add(new(OrbId, OrbName, OrbClass, UniversalSpecialBehavior.Objective, package, vram, source, Template(OrbClass, package))
            {
                SourceKey = SourceKey,
                OptionalSound = landingIndex is byte cue
                    ? (Spyro2OrbLook.LandingSoundSlot, cue, "orb landing cue") : null,
            });
        }
        if (yotd != null)
        {
            var level = YearOfTheDragonModels.LostFleet(yotd);
            var art = new YearOfTheDragonSpyroModel.Art(level);
            var ids = level.SoundSlots(EggYotdSet);
            var sounds = EggSoundSlots.Append(0).Select(k => level.Sound(ids[k])).ToArray();
            var source = UniversalCrashBoxes.SoundSource(dark, [.. sounds.Select(s => s.Adpcm)],
                [.. sounds.Select(s => s.Pitch)], loopingSlot: EggHumSlot);
            var built = YearOfTheDragonSpyroModel.Build(level, EggYotdSet, "Year of the Dragon egg", [new(0, false)], EggSize, collision: false, art: art, soundSlots: EggSoundSlots, packStaticQuads: true);
            var hatch = EggHatchAppearance.Model(yotd);
            var glow = hatch.HatchGlow is { } sample ? EggHatchDeparture.Place(art, sample.Sample) : (EggHatchDeparture.Material?)null;
            var (package, blendedCut, joinedCut, face) = EggHatchAppearance.AddPicturesToSpyro1(built.Package, hatch, art);
            UniversalModelAlternative Load(EggHatchAppearance.Spyro1Detail detail, bool fewerTextures, EggHatchDeparture.Material? light = null)
            {
                var model = new Lazy<byte[]>(() =>
                {
                    using var selection = new CrossoverHatchlingScope(hatchling);
                    return EggHatchAppearance.AddToSpyro1(built.Package, yotd, detail, light);
                });
                return new(() => model.Value, fewerTextures);
            }
            List<UniversalModelAlternative> alternatives = [];
            if (package != blendedCut)
                alternatives.Add(new(() => blendedCut, false));
            if (blendedCut != joinedCut)
                alternatives.Add(new(() => joinedCut, false));
            alternatives.Add(new(() => face, true));
            if (glow is not null)
                alternatives.Add(Load(EggHatchAppearance.Spyro1Detail.Full, true, glow));
            alternatives.Add(Load(EggHatchAppearance.Spyro1Detail.Full, true));
            alternatives.Add(Load(EggHatchAppearance.Spyro1Detail.Compact, false));
            alternatives.Add(Load(EggHatchAppearance.Spyro1Detail.Minimum, false));
            if (EggHatchAppearance.UsesLongClock)
                alternatives.Add(Load(EggHatchAppearance.Spyro1Detail.Smallest, false));
            assets.Add(new(EggId, EggName, EggClass, UniversalSpecialBehavior.Objective, package, art.Vram, source, Template(EggClass, package))
            {
                SourceKey = SourceKey,
                Alternatives = alternatives,
                OptionalSound = (EggHumSlot, EggHumSlot, "egg collection hum"),
            });
        }
        Cached.AddOrUpdate(library, new(spyro2?.ImagePath, yotd?.ImagePath, hatchling, assets));
        return assets;
    }

    /// <summary>Spyro 2's orb as a Spyro the Dragon object package and the texture image its faces point into: the cage
    /// with its pictures, the ball inside in <see cref="OrbGlow"/>, its middle raised <see cref="OrbCentre"/> above its origin.</summary>
    public static (byte[] Package, byte[] Vram) OrbModel(Spyro2Disc disc, bool sound = false)
    {
        var s2level = Spyro2Levels.Find(OrbSpyro2Level);
        var models = Spyro2Models.Read(disc, s2level);
        var entry = models.Find(OrbSpyro2Class) ?? throw new InvalidDataException($"{s2level.Name} has no orb model (class {OrbSpyro2Class}).");
        if (entry.Animated) throw new InvalidDataException("Spyro 2's orb is not the static model it should be.");
        byte[] whole = Spyro2Levels.ReadEntry(disc, s2level);
        var (start, _) = Spyro2LevelData.Subfile(whole, s2level.Name)[2];
        var part = Spyro2StaticModels.Read(whole.AsSpan(start + entry.Offset, entry.Length).ToArray())[0];
        int middle = (part.Vertices.Min(v => v.Z) + part.Vertices.Max(v => v.Z)) / 2;
        // z down: the middle OrbCentre / size above the origin, so the scaled orb's middle is OrbCentre above the ground.
        int lift = middle + (int)Math.Round(OrbCentre / OrbSize);
        var vertices = part.Vertices.ToArray();
        var faces = part.Faces.Select(f => f.Lit
            ? f with { Mode = 0, Colours = YearOfTheDragonForeignWriter.LitColours(vertices, f.Vertices) }
            : f).ToArray();
        var raised = new Spyro2StaticPart([.. vertices.Select(v => (v.X, v.Y, v.Z - lift))], faces);
        var sheet = new Spyro2PictureSheet(new byte[Spyro2PictureSheet.Side * Spyro2PictureSheet.Side * 2], models.Vram, []);
        // Its first sound slot: the source's first sound (Spyro 2's orb sound, Spyro2OrbLook.Sound), when given.
        var slots = Enumerable.Repeat((byte)0xFF, 16).ToArray();
        if (sound) slots[0] = 0;
        var donor = new Spyro2ToSpyro1Model.Donor([1], [64], slots);
        var built = Spyro2ToSpyro1Model.Build(Spyro2Shape.Static("Spyro 2 orb", raised), donor, [0], sheet, OrbSize, collision: false, keepOrigin: true, packStaticQuads: true);
        return (built.Package, sheet.Vram);
    }

    /// <summary>Try an optional cue on a copy of the composed level, so sound or RAM limits preserve the required sounds.</summary>
    internal static (UniversalLevelData Data, UniversalSoundReport Report)? BindOptionalSound(
        UniversalSpecialAsset asset, int slot, byte source, UniversalLevelData level, byte[] executable, uint copyBuffer)
    {
        var edited = new UniversalLevelData(level.Bytes.ToArray());
        byte[] soundOnly = Enumerable.Repeat((byte)0xFF, 20).ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(soundOnly, 1);
        int field = 4 + slot;
        soundOnly[field] = source;
        UniversalSoundReport report;
        try
        {
            report = UniversalAssetImport.ImportSounds(soundOnly, asset.SourceData, edited, executable);
        }
        catch (InvalidDataException)
        {
            return null;
        }
        if (GameRam.Exceeds(edited, copyBuffer, level, copyBuffer)) return null;
        int root = edited.Registrations().Single(r => r.ClassId == asset.ClassId).Root;
        edited.Bytes[root + field] = soundOnly[field];
        return (edited, report);
    }

    /// <summary>The orbs and eggs in a level's data (rows of their classes that are not put out of the way).</summary>
    public static (int Orbs, int Eggs) In(UniversalLevelData data)
    {
        int orbs = 0, eggs = 0, rows = data.Scene().RowCount;
        for (int i = 0; i < rows; i++)
        {
            byte[] row = data.Row(i);
            int cls = BinaryPrimitives.ReadUInt16LittleEndian(row.AsSpan(0x36));
            if (!IsClass(cls) || BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(0x0C)) <= -400000) continue;
            if (cls == OrbClass) orbs++; else eggs++;
        }
        return (orbs, eggs);
    }

    /// <summary>The Year of the Dragon eggs in a level's data (0 when it registers no model of the egg's class).</summary>
    public static int EggsIn(UniversalLevelData data) =>
        data.Registrations().Any(r => r.ClassId == EggClass) ? In(data).Eggs : 0;
}
