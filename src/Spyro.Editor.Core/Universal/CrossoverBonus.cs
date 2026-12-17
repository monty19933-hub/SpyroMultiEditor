using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Universal;

/// <summary>Only model identifiers are saved in a project. Resolve the package and its texture
/// memory from the selected discs on each machine. The host provides collision, credit and AI.</summary>
public static class CrossoverBonus
{
    public const int Egg = 0x1E9, Sign = UniversalDragonflyEggs.SignClass, Crate = 0x114, Frog = 0x165, Knight = 0x16E, Wizard = 0x16F;
    public static readonly Spyro2Spyro1Kind[] Kinds =
    [
        .. UniversalDragonflyEggs.Variants.Select(v => new Spyro2Spyro1Kind(v.Class, v.Name + " · Japan, bonus hunt", Spyro2Spyro1Role.Prop)),
        new(Sign, "Sign (Japan, flame to read)", Spyro2Spyro1Role.Prop),
        new(Crate, "Crash Warped crate (basket)", Spyro2Spyro1Role.Basket),
        new(Frog, "Crash Warped frog (enemy)", Spyro2Spyro1Role.Enemy),
        new(Knight, "Crash Warped knight (enemy)", Spyro2Spyro1Role.Enemy),
        new(Wizard, "Crash Warped wizard (enemy)", Spyro2Spyro1Role.Enemy),
    ];
    public static readonly YotdForeignKind[] Third = [.. Kinds.Select(k => new YotdForeignKind(
        Key(k.Class), k.Name, YotdForeignGame.SpyroTheDragon, k.Class switch
        {
            Crate => YotdForeignRole.Holder,
            Frog or Knight or Wizard => YotdForeignRole.Enemy, _ => YotdForeignRole.Prop,
        }, k.Class, Key(k.Class), k.Class switch
        {
            _ when IsEgg(k.Class) => "Find it by touch. Saved separately from gems and story eggs.",
            Sign => "Flame the sign up close to read a gameplay hint.",
            Crate => "A breakable crate with the level’s own basket reward.",
            _ => "Uses the host level’s enemy behaviour.",
        }))];

    /// <summary>Use heights from the final placements, so a moved or deleted egg cannot leave
    /// a misleading clue. A shared clue must be true from every automatic sign.</summary>
    public static string HuntHint(IEnumerable<(int Class, float Height)> eggs, IEnumerable<float> signs)
    {
        var targets = eggs.ToList();
        var posts = signs.ToList();
        if (targets.Count == 0) return "Jump again to glide";
        string noun = targets.Count == 1 ? "Egg" : "Eggs";
        if (posts.Count != 0)
        {
            if (targets.Min(t => t.Height) > posts.Max() + 90) return noun + " on higher ground";
            if (targets.Max(t => t.Height) < posts.Min() - 90) return noun + " on lower ground";
        }
        if (targets.Count == 1)
        {
            var variant = UniversalDragonflyEggs.Variants.FirstOrDefault(v => v.Class == targets[0].Class);
            if (variant.Id is { } key && targets[0].Class != Egg)
                return "Find the " + key.Split('-')[^1] + " egg";
            return "Find the dragonfly egg";
        }
        if (targets.Count <= RandomSources.MaxHuntSize && targets.All(t => t.Class == targets[0].Class))
        {
            var variant = UniversalDragonflyEggs.Variants.FirstOrDefault(v => v.Class == targets[0].Class);
            if (variant.Id is { } id && targets[0].Class != Egg)
                return $"Find {targets.Count} {id.Split('-')[^1]} eggs";
            return $"Find {targets.Count} dragonfly eggs";
        }
        return "Find dragonfly eggs";
    }

    public static bool IsJapanese(int cls) => cls == Sign || IsEgg(cls);
    public static bool IsEgg(int cls) => UniversalDragonflyEggs.Variants.Any(v => v.Class == cls);
    public static bool IsCreature(int cls) => cls is Frog or Knight or Wizard;

    /// <summary>One colour and one guest creature per stage. Avoid loading an entire family
    /// of models for a single pickup. The same seed always gets the same compatible choices.</summary>
    public static int Pick(IEnumerable<int> offered, long seed, bool creature)
    {
        var choices = offered.Where(c => creature ? IsCreature(c) : IsEgg(c)).Distinct().Order().ToList();
        return choices.Count == 0 ? 0 : new LevelRandom(seed).Aside(creature ? "guest creature" : "egg colour").Pick(choices);
    }

    public static BonusAssets Flag(int cls) => cls switch
    {
        _ when IsEgg(cls) => BonusAssets.DragonflyEggs, Sign => BonusAssets.Signs,
        Crate or Frog or Knight or Wizard => BonusAssets.Crash, _ => BonusAssets.None,
    };
    public static bool IsBonus(int cls) => Flag(cls) != 0;
    public static bool IsBonus(YotdForeignKind kind) => kind.Game == YotdForeignGame.SpyroTheDragon && IsBonus(kind.SourceClass);
    public static string Key(int cls) => "bonus:" + UniversalSpecialCatalog.SpecialIdForClass(cls);
    public static string Missing(int cls) => "Select your " + (Flag(cls) == BonusAssets.Crash ? "Crash Warped" : "Japanese Spyro") + " disc in Spyro 1 › Add Object first.";

    public static void Attach(UniversalSourceLibrary library, string? japan, string? crash)
    {
        var jp = new Lazy<Func<string, UniversalSpecialAsset?>?>(() =>
            japan != null && UniversalJapaneseDiscLocator.IsOriginal(japan)
                ? UniversalMobyExport.SpecialProvider(new UniversalJapaneseSource(japan), library) : null);
        var boxes = new Lazy<Func<string, UniversalSpecialAsset?>?>(() =>
            crash != null && CrashWarpedDiscLocator.IsUsable(crash)
                ? UniversalMobyExport.SpecialProvider(null, library, new CrashWarpedDisc(crash)) : null);
        library.BonusModel = cls => !IsBonus(cls) ? null :
            (Flag(cls) == BonusAssets.Crash ? boxes : jp).Value?.Invoke(UniversalSpecialCatalog.SpecialIdForClass(cls)!);
        library.BonusDiscs = (File.Exists(japan) ? BonusAssets.DragonflyEggs | BonusAssets.Signs : 0) |
            (File.Exists(crash) ? BonusAssets.Crash : 0);
    }
}
