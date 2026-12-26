using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Generation;

/// <summary>How far a level's rewards (orbs, talismans, eggs) lie from each other: measured along Spyro's walk, so that two on
/// either side of one room count as near and two at the ends of two ways as far, however close these ends lie. Each reward gets
/// its own part of the level; only a level with fewer parts than rewards puts two in one.</summary>
internal sealed class RewardSpread
{
    /// <summary>The distances asked for, widest first, as shares of the level's whole walk.</summary>
    internal static readonly double[] Shares = [0.7, 0.55, 0.42, 0.32, 0.24, 0.16, 0.08, 0];
    /// <summary>From here on two rewards lie in parts of their own.</summary>
    internal const double OwnArea = 0.24;
    /// <summary>How far from the level's end a reward stands at least while there is room.</summary>
    internal const double FromEnd = 0.12;

    private readonly Spyro2ScatterSurvey _survey;
    private readonly List<(Dictionary<Spyro2ScatterFloor.Place, int> Walk, bool End)> _from = [];

    internal RewardSpread(Spyro2ScatterSurvey survey, IEnumerable<Vector3f> ends, IEnumerable<Vector3f> rewards)
    {
        _survey = survey;
        foreach (var p in ends) _from.Add((Walk(p), true));
        foreach (var p in rewards) Add(p);
    }

    /// <summary>A reward stands here now.</summary>
    internal void Add(Vector3f p) => _from.Add((Walk(p), false));

    private Dictionary<Spyro2ScatterFloor.Place, int> Walk(Vector3f p) => _survey.Floor.Walk(p with { Z = p.Z + 8 });

    /// <summary>Whether a place lies at least <paramref name="share"/> of the level's walk from every reward, and off its end.</summary>
    internal bool Suits(Spyro2ScatterFloor.Place c, double share) =>
        _from.All(f => !f.Walk.TryGetValue(c, out int steps) || steps >= (f.End ? Math.Min(share, FromEnd) : share) * _survey.Far);

    /// <summary>The share of the level's walk to the nearest reward (1 when there is none, or no way to it).</summary>
    internal double Nearest(Spyro2ScatterFloor.Place c) =>
        _from.Where(f => !f.End).Select(f => f.Walk.TryGetValue(c, out int steps) ? Math.Min(1, steps / (double)Math.Max(1, _survey.Far)) : 1).DefaultIfEmpty(1).Min();
}
