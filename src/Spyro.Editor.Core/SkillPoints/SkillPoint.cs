using System.Buffers.Binary;
using System.Text;

namespace Spyro.Editor.Core.SkillPoints;

/// <summary>What a skill point asks for.</summary>
public enum SkillPointKind
{
    /// <summary>Defeat (or catch, or open) a number of the level's objects of some kinds in one visit.</summary>
    Defeat = 1,
    /// <summary>In one flight: everything (the speedways' 32 things), or all of one kind and nothing else.</summary>
    Flight = 2,
    /// <summary>Come down this far from where Spyro jumped off.</summary>
    Glide = 3,
    /// <summary>Stand at a place.</summary>
    Place = 4,
}

/// <summary>A level's skill point: a small challenge the game doesn't tell about, as Spyro 2 and Year of the Dragon have them.</summary>
/// <param name="Name">What the game shows when it is earned (capitals, digits, ! ? ' and spaces; up to <see cref="MaxName"/>).</param>
/// <param name="Hint">What to do, shown on the pause screen (up to <see cref="MaxHint"/>).</param>
public sealed record SkillPoint(string Name, string Hint, SkillPointKind Kind)
{
    public const int MaxName = 24, MaxHint = 36, MaxClasses = 32, MaxCount = 32;

    /// <summary><see cref="SkillPointKind.Defeat"/>: the object classes that count, and how many of them.</summary>
    public IReadOnlyList<int> Classes { get; init; } = [];
    public int Count { get; init; }
    /// <summary>Defeats: the state the game leaves a beaten one in, for those it doesn't put away (three of the bosses); -1: none.</summary>
    public int EndState { get; init; } = -1;
    /// <summary>Defeats: each within this many seconds of the one before, in one go (0: any time in the visit).</summary>
    public int Seconds { get; init; }
    /// <summary>Without being hurt since Spyro came to the level.</summary>
    public bool Unhurt { get; init; }
    /// <summary><see cref="SkillPointKind.Flight"/>: the one of the flight's four counts to fill with nothing else hit (-1: all four).</summary>
    public int Only { get; init; } = -1;
    /// <summary><see cref="SkillPointKind.Glide"/>: how far, in the editor's units.</summary>
    public int Distance { get; init; }
    /// <summary><see cref="SkillPointKind.Place"/>: where (editor units) and how near.</summary>
    public (int X, int Y, int Z) Spot { get; init; }
    public int Radius { get; init; } = 60;

    /// <summary>What is wrong with it; null when the game can show and check it.</summary>
    public string? Problem()
    {
        if (Words(Name, MaxName) is { } n) return "its name " + n;
        if (Words(Hint, MaxHint) is { } h) return "its hint " + h;
        return Kind switch
        {
            SkillPointKind.Defeat when Classes.Count is < 1 or > MaxClasses || Classes.Any(c => c is < 1 or >= 0x400) => "it has no kinds of objects to count",
            SkillPointKind.Defeat when EndState is < -1 or > 0x7F => "its end is out of range",
            SkillPointKind.Defeat when Count is < 1 or > MaxCount => $"it asks for {Count} (1 to {MaxCount} can be counted)",
            SkillPointKind.Flight when Only is < -1 or > 3 => "a flight counts four kinds of things",
            SkillPointKind.Glide when Distance is < 100 or > 20000 => "its distance is out of range",
            SkillPointKind.Place when Radius is < 20 or > 2000 => "its place is out of range",
            _ when Seconds is < 0 or > 600 => "its time is out of range",
            _ => null,
        };
    }

    private static string? Words(string text, int most) => text.Length == 0 ? "is empty" : text.Length > most ? $"is longer than {most} letters"
        : text.Any(c => !(c is >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ' or '!' or '?' or '\'')) ? "has letters the game can't draw" : null;
}
