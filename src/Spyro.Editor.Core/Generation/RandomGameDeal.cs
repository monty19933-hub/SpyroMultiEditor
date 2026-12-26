namespace Spyro.Editor.Core.Generation;

/// <summary>A Random Game's kinds and looks dealt across the games asked for (the owner: "really make the randomizer choose
/// from all three of the games' assets"): with a choice of several games ("all three games", "both games"), each game gets
/// an equal share of the game's levels (one more for some where they do not divide). New campaigns shuffle each set of
/// source games in turn, so the opening and later stretches include each source. Within a game no kind and no look comes
/// twice until every one of that game's has come once. A choice of one game's ("Year
/// of the Dragon's") deals that game's kinds and looks without repeats the same way. Levels whose kind or look the choices
/// name keep it, and "Spyro the Dragon's" (the choices as before) is left to each level's own seed, as it was.
/// Where no layout was picked, groups of three levels use open areas, connected routes and climbs where their kinds
/// allow, varying the order from one stretch to the next. It uses the least-played shape of the assigned family
/// that suits the level's kind. A level's song
/// comes from its look's game (<see cref="Dealt.SongGame"/>). The levels are dealt in order of their places: the same seed
/// and choices deal the same game.</summary>
public static partial class RandomGameDeal
{
    /// <summary>A level of the game as dealt: its options (its kind and look set where the deal chose them) and the game whose
    /// song it plays (null: its look's own, as before).</summary>
    public sealed record Dealt(int Place, RandomLevelOptions Options, SceneryGame? SongGame = null);

    /// <summary>Mixed into the game's seed for the deal's own random numbers.</summary>
    private const long DealSalt = 0x4445_414C;

    private static readonly string[][] LayoutGroups =
    [
        ["field", "arena", "hub", "courts"],
        ["journey", "loop", "gorge", "web"],
        ["climb", "terraces", "plateaus"],
    ];

    public static IReadOnlyList<Dealt> Deal(RandomGameOptions game, IReadOnlyList<(int Place, RandomLevelOptions Options)> levels, RandomLevelLooks? looks)
    {
        if (game.Sources is { } requested && !requested.Valid())
            throw new InvalidDataException("Choose at least one game for every source.");
        var ordered = levels.OrderBy(l => l.Place).Select(l => (l.Place, Options: l.Options)).ToList();
        var rnd = new LevelRandom(game.Seed ^ DealSalt);
        var kinds = new Dictionary<int, LevelStyle>();
        // Kinds: a homeworld keeps its own seed's (its doorways want its plaza).
        if (game.Kinds != null || game.Sources != null)
        {
            var dealt = ordered.Where(l => l.Options.Style == null && l.Options.Doorways == 0).ToList();
            var gameOf = Deck(game.Sources is { } source ? RandomSources.Pool(source.Terrain) : LevelKinds.GamesOf(game.Kinds), dealt.Count, rnd.Fork("kinds"), game.SpreadSourceGames, game.Sources != null);
            var bags = new Dictionary<SceneryGame, Bag<LevelStyle>>();
            var pick = rnd.Fork("kind");
            for (int i = 0; i < dealt.Count; i++)
            {
                var g = gameOf[i];
                if (!bags.TryGetValue(g, out var bag)) bags[g] = bag = new Bag<LevelStyle>(LevelKinds.Of(g));
                kinds[dealt[i].Place] = bag.Take(pick, _ => 1);
            }
        }
        // Looks: the games whose looks are here (a game without its disc is left out, as each level's own pick leaves it out).
        if (game.Sources != null) looks ??= new RandomLevelLooks([]);
        var lookGames = looks == null || game.Sources == null && game.Looks is null or LookGames.SpyroTheDragon ? []
            : (game.Sources is { } recipe ? RandomSources.Pool(recipe.Looks) : LevelKinds.GamesOf(game.Looks))
                .Where(g => looks.OfGame(g).Count > 0).ToList();
        var music = game.Sources is { } mix
            ? Deck(RandomSources.Pool(mix.Music), ordered.Count, rnd.Aside("soundtrack"), true, avoidRepeat: true) : null;
        var result = new List<Dealt>();
        var lookDeck = Deck(lookGames, ordered.Count(l => l.Options.Theme == null), rnd.Fork("looks"), game.SpreadSourceGames, game.Sources != null);
        var used = new Dictionary<SceneryGame, Bag<LevelTheme>>();
        var choose = rnd.Fork("look");
        var matched = game.MatchCampaignLooks && lookDeck.Count != 0
            ? MatchLooks(ordered, kinds, lookDeck, looks!, choose) : null;
        var layouts = LayoutGroups.Select(group => group.ToArray()).ToArray();
        var layoutRandom = rnd.Aside("layouts");
        foreach (var group in layouts) layoutRandom.Shuffle(group);
        var layoutUses = new Dictionary<string, int>();
        var layoutFamilies = PlanLayoutFamilies(ordered, kinds, layoutRandom);
        int layoutAt = 0;
        int at = 0;
        foreach (var (place, given) in ordered)
        {
            SceneryGame? song = music?[result.Count];
            var options = kinds.TryGetValue(place, out var k) ? given with { Style = k } : given;
            long originalSeed = options.OriginalCampaignSeed ?? options.Seed;
            if (layoutFamilies.TryGetValue(place, out int familyIndex))
            {
                var family = layouts[familyIndex];
                int round = layoutAt++ / layouts.Length;
                var slotRandom = layoutRandom.Aside(FormattableString.Invariant($"place {place}"));
                var allowed = SpyroPlanner.LayoutsFor(KindOf(options, originalSeed), homeworld: false);
                string layout = PickLayout(family, round, allowed, layoutUses, slotRandom);
                // Later places see the same assignment even when this place is remade.
                layoutUses[layout] = layoutUses.GetValueOrDefault(layout) + 1;
                if (originalSeed != options.Seed && options.Style is null)
                {
                    var remakeLayouts = SpyroPlanner.LayoutsFor(KindOf(options, options.Seed), homeworld: false);
                    if (!remakeLayouts.Any(l => l.Shape == layout))
                        layout = PickLayout(family, round, remakeLayouts, layoutUses, slotRandom);
                }
                options = options with { Layout = layout };
            }
            if (lookGames.Count == 0 || options.Theme != null) { result.Add(new(place, options, song)); continue; }
            // A new terrain seed can change an automatic kind. Weight the shared bag by the original
            // kind so this and later places keep their assigned look and song.
            var kind = KindOf(options, originalSeed);
            var g = lookDeck[at++];
            LevelTheme first;
            if (matched != null) first = matched[place];
            else
            {
                if (!used.TryGetValue(g, out var bag)) used[g] = bag = new Bag<LevelTheme>(looks!.OfGame(g));
                first = bag.Take(choose, t => RandomLevelLooks.Weight(t, kind));
            }
            var look = first;
            // A mix: the rock of another game's look of the same kind (green, snowy, dark…) whose rock matches the first's own.
            if (game.Looks is LookGames.Mixed or LookGames.MixedAll)
            {
                var others = lookGames.Where(o => o != g).SelectMany(o => looks!.OfGame(o))
                    .Where(t => SceneryPalette.LookOf(t.Spyro1Key) == SceneryPalette.LookOf(first.Spyro1Key) && RandomLevelLooks.RockMatches(first, t)).ToList();
                if (others.Count > 0)
                {
                    var rock = choose.Pick<LevelTheme>([.. others.Select(t => (t, RandomLevelLooks.Weight(t, kind)))]);
                    // The selected source supplies the floor, sky and song even when the rock takes another game's look.
                    look = game.SpreadSourceGames || choose.Chance(0.5)
                        ? RandomLevelLooks.Mix(first, rock) : RandomLevelLooks.Mix(rock, first);
                }
            }
            result.Add(new(place, options with { Theme = look.Key }, song ?? look.Game));
        }
        return WithDoorways(result, looks);
    }

    /// <summary>Each homeworld told the looks the game gives the levels behind its doorways (<see cref="DoorwayStyles"/>).</summary>
    private static IReadOnlyList<Dealt> WithDoorways(List<Dealt> dealt, RandomLevelLooks? looks)
    {
        var made = dealt.ToDictionary(d => d.Place, d => d.Options);
        string? Look(int place) => !made.TryGetValue(place, out var level) ? null : level.Theme ?? RandomLevelGenerator.KindAndLook(level, looks).Look.Key;
        return [.. dealt.Select(d => d.Options.DoorwayLooks == null ? d : d with { Options = d.Options with { DoorwayLooks = DoorwayStyles.WithLooks(d.Options.DoorwayLooks, Look) } })];
    }

    private static LevelStyle KindOf(RandomLevelOptions options, long seed) =>
        options.Style ?? RandomLevelGenerator.KindAndLook(options with { Seed = seed, Looks = null }, null).Kind;

    private static Dictionary<int, int> PlanLayoutFamilies(
        IReadOnlyList<(int Place, RandomLevelOptions Options)> levels, IReadOnlyDictionary<int, LevelStyle> kinds, LevelRandom random)
    {
        var automatic = levels.Where(level => level.Options.Doorways == 0 && level.Options.Layout == null).ToArray();
        var assigned = new Dictionary<int, int>();
        if (automatic.Length < 2) return assigned;

        int[] previous = [];
        foreach (var stretch in automatic.Chunk(LayoutGroups.Length))
        {
            var allowed = stretch.Select(level =>
            {
                var kind = kinds.TryGetValue(level.Place, out var dealt)
                    ? dealt : KindOf(level.Options, level.Options.OriginalCampaignSeed ?? level.Options.Seed);
                var shapes = SpyroPlanner.LayoutsFor(kind, homeworld: false);
                return Enumerable.Range(0, LayoutGroups.Length)
                    .Where(family => shapes.Any(layout => LayoutGroups[family].Contains(layout.Shape))).ToArray();
            }).ToArray();

            // With at most three places and three families there are at most 27 assignments.
            // Leave a family to the kind that needs it if a neighbouring kind can take another.
            var choices = FamilyPlans(allowed).ToList();
            random.Aside(FormattableString.Invariant($"family order {stretch[0].Place}")).Shuffle(choices);
            int lastFamily = previous.LastOrDefault(-1);
            var plan = choices
                .OrderByDescending(choice => choice.Distinct().Count())
                .ThenBy(choice => choice.Prepend(lastFamily).Zip(choice).Count(pair => pair.First == pair.Second))
                .ThenBy(choice => previous.Length == 0 && choice[0] != 0)
                .ThenBy(choice => choice.SequenceEqual(previous))
                .First();
            for (int i = 0; i < stretch.Length; i++) assigned.Add(stretch[i].Place, plan[i]);
            previous = plan;
        }
        return assigned;
    }

    private static IEnumerable<int[]> FamilyPlans(IReadOnlyList<int[]> allowed, int at = 0)
    {
        if (at == allowed.Count)
        {
            yield return [];
            yield break;
        }

        foreach (int family in allowed[at])
            foreach (int[] rest in FamilyPlans(allowed, at + 1))
                yield return [family, .. rest];
    }

    private static string PickLayout(IReadOnlyList<string> family, int round,
        IReadOnlyList<(string Shape, double Weight)> allowed, IReadOnlyDictionary<string, int> uses, LevelRandom random)
    {
        var matching = allowed.Where(l => family.Contains(l.Shape)).ToList();
        var candidates = matching.Count > 0 ? matching : allowed;
        int leastUsed = candidates.Min(l => uses.GetValueOrDefault(l.Shape));
        string preferred = family[round % family.Count];
        if (uses.GetValueOrDefault(preferred) == leastUsed && candidates.Any(l => l.Shape == preferred))
            return preferred;
        return random.Pick<string>([.. candidates.Where(l => uses.GetValueOrDefault(l.Shape) == leastUsed)]);
    }

    /// <summary>Deal one of each source in short groups. Saved campaigns with the original order shuffle one full deck.</summary>
    private static List<SceneryGame> Deck(IReadOnlyList<SceneryGame> games, int count, LevelRandom rnd, bool spreadSources, bool avoidRepeat = false)
    {
        var deck = new List<SceneryGame>();
        if (games.Count == 0) return deck;
        var order = games.ToList();
        rnd.Shuffle(order);
        if (!spreadSources)
        {
            for (int i = 0; i < count; i++) deck.Add(order[i % order.Count]);
            rnd.Shuffle(deck);
            return deck;
        }
        for (int i = 0; i < count; i += order.Count)
        {
            var next = order.Take(avoidRepeat ? order.Count : count - i).ToList();
            rnd.Shuffle(next);
            if (avoidRepeat && next.Count > 1 && deck.Count > 0 && next[0] == deck[^1])
                (next[0], next[1]) = (next[1], next[0]);
            deck.AddRange(next.Take(count - i));
        }
        return deck;
    }

    /// <summary>Things taken by weight, none twice until all have been taken.</summary>
    private sealed class Bag<T>(IReadOnlyList<T> all)
    {
        private readonly HashSet<int> _taken = [];
        public T Take(LevelRandom rnd, Func<T, double> weight)
        {
            if (_taken.Count >= all.Count) _taken.Clear();
            var left = Enumerable.Range(0, all.Count).Where(i => !_taken.Contains(i)).ToList();
            int pick = rnd.Pick<int>([.. left.Select(i => (i, Math.Max(1e-6, weight(all[i]))))]);
            _taken.Add(pick);
            return all[pick];
        }
    }
}
