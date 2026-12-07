using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Spyro the Dragon's skies in the other two games (<see cref="Spyro1Skies"/>): the sky a random level's look brings on
/// the Spyro 2 tab when the look is one of Spyro the Dragon's (or a mix with its floors), and on the Year of the Dragon tab the
/// sky of any of the three games' looks.</summary>
public partial class MainWindow
{
    /// <summary>The sky of a Spyro the Dragon level (its look key or name) in the other games' layout, or why there is none
    /// (null, null: no such level).</summary>
    internal static (OtherGameSky? Sky, string? Why) Spyro1SkyOf(string? key, string? spyro1Disc)
    {
        if (Spyro1Skies.Find(key) is not { } level) return (null, null);
        try { return (Spyro2Spyro1SkyForTesting?.Invoke(level.Index) ?? Spyro1Skies.Sky(spyro1Disc ?? "", level), null); }
        catch (InvalidDataException e) { return (null, e.Message); }
    }

    /// <summary>The sky a random level in <paramref name="themeKey"/> brings from Spyro the Dragon: its sky level's (null, null:
    /// the look is another game's).</summary>
    internal static (OtherGameSky? Sky, string? Why) Spyro1LookSky(RandomLevelLooks? looks, string? themeKey, string? spyro1Disc) =>
        (looks?.Find(themeKey) ?? LevelThemes.Find(themeKey)) is { Game: SceneryGame.SpyroTheDragon } look ? Spyro1SkyOf(look.SkyLevel, spyro1Disc) : (null, null);

    /// <summary>Gives a Year of the Dragon level the sky of its new ground's look (a Spyro the Dragon look's level's, turned into
    /// the game's sky layout; a Spyro 2 look's level's; another Year of the Dragon level's), where the level has the memory for
    /// it with all its other changes; the sentence saying what it got (null: the look brings no other sky).</summary>
    private async Task<string?> GiveYotdLookSkyAsync(YearOfTheDragonLevel level, string? themeKey, RandomLevelLooks? looks)
    {
        if (_yotdSource?.Disc is not { } disc) return null;
        var look = looks?.Find(themeKey) ?? LevelThemes.Find(themeKey);
        if (look == null) return null;
        var discs = YotdOtherDiscs();
        var foreign = _yotdSource.Foreign;
        var areaEdits = YotdEdits.FromJson(_yotdEdits.ToJson()).OfLevel(level.Index);
        (OtherGameSky? Sky, string? Why) result;
        try
        {
            result = await Task.Run<(OtherGameSky?, string?)>(() =>
            {
                OtherGameSky? sky = null; string? why = null;
                switch (look.Game)
                {
                    case SceneryGame.SpyroTheDragon:
                        if (Spyro1Skies.Find(look.SkyLevel) is { } s1)
                        {
                            if (YotdSkyForTesting?.Invoke(OtherGameSky.Spyro1, s1.Index) is { } given) sky = given;
                            else (sky, why) = Spyro1SkyOf(s1.Key, discs.Spyro1Image);
                        }
                        break;
                    case SceneryGame.Spyro2:
                        if (Spyro2Levels.Find(look.Spyro2Level ?? "") is { } s2)
                            sky = YotdSkyForTesting?.Invoke(OtherGameSky.Spyro2, s2.Index)
                                ?? (discs.Spyro2Image is { } path ? Spyro2OtherSkies.Sky(new Spyro2Disc(path), s2) : null);
                        break;
                    case SceneryGame.YearOfTheDragon:
                        if (YearOfTheDragonLevels.All.FirstOrDefault(l => l.Name == look.YotdLevel) is { } y3 && y3.Index != level.Index)
                            sky = YotdSkyForTesting?.Invoke(OtherGameSky.YearOfTheDragon, y3.Index) ?? YearOfTheDragonSkies.Sky(disc, y3);
                        break;
                }
                if (sky == null) return (null, why);
                return (sky, YearOfTheDragonSkies.Refusal(disc, level, areaEdits, sky, foreign));
            });
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return $"It keeps its own sky: {e.Message}";
        }
        if (result.Sky == null) return result.Why is { } none ? $"It keeps its own sky: {none}" : null;
        if (result.Why != null) return $"It keeps its own sky: {result.Why}";
        YearOfTheDragonSkies.SetSky(_yotdEdits, level, result.Sky);
        return $"It has the sky of {result.Sky.Name} (Look › Sky changes it).";
    }
}
