using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.RandomLevelSmoke;

/// <summary>A random level's options for a level of Spyro 2 or Year of the Dragon, as the editor's own tabs ask for it
/// (MainWindow.Spyro2NewGround.cs, MainWindow.YearOfTheDragonNewGround.cs): only the liquids the level has.</summary>
internal static class PaintHosts
{
    private static RandomLevelOptions Liquids(RandomLevelOptions options, IReadOnlyList<Spyro2Ground> grounds)
    {
        bool swim = grounds.Contains(Spyro2Ground.Water), sink = grounds.Contains(Spyro2Ground.Sink) || grounds.Contains(Spyro2Ground.DeadlySink), hot = grounds.Contains(Spyro2Ground.Hot);
        if (!swim && !sink && !hot) options = options with { Hazards = false, Rivers = false, Liquid = options.Liquid ?? SurfaceRole.Water };
        else if (!swim && !sink) options = options with { Liquid = SurfaceRole.Lava };
        else if (options.Liquid == null) options = options with { Liquid = swim ? SurfaceRole.Water : SurfaceRole.Goo };
        else if (options.Liquid == SurfaceRole.Lava && !hot || options.Liquid == SurfaceRole.Goo && !sink) options = options with { Liquid = SurfaceRole.Water };
        return swim ? options : options with { Swimming = false };
    }
    public static RandomLevelOptions S2(RandomLevelOptions options, Spyro2Level level, IReadOnlyList<Spyro2Ground> grounds) =>
        Liquids(options, grounds) with { ForGame = SceneryGame.Spyro2, HostLevel = level.Name, Doorways = Spyro2Homeworlds.Places(level) };
    public static RandomLevelOptions Y3(RandomLevelOptions options, YearOfTheDragonLevel level, IReadOnlyList<Spyro2Ground> grounds) =>
        YearOfTheDragonTerrainCompiler.ForPlayer(Liquids(options, grounds), level) with
        { ForGame = SceneryGame.Spyro2, SceneryHome = SceneryGame.YearOfTheDragon, HostLevel = null, Doorways = YearOfTheDragonHomeworlds.Places(level) };
}
