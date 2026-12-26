using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Chooses the places a random level is laid out from: ones whose ground and rock go with the level's look, from
/// different levels and, as a rule, from more than one game, no more of them than the level's faces and textures allow.</summary>
internal static class PlaceDealer
{
    private const long Salt = 0x504C414345;

    /// <summary>As before 2026-12-22: a level whose places do not go together is made land without a word (checks only).</summary>
    [ThreadStatic] internal static bool SilentRuleOff;
    /// <summary>A place that none of a level's plans joins to its ground so that Spyro walks in and out.</summary>
    public sealed class NoRoomException(string place) : Exception($"No plan has room for {place}.") { public string Place { get; } = place; }

    /// <summary>The faces a size of level can give its places (the land round them has the rest).</summary>
    public static int FacesFor(LevelSize size) => size switch { LevelSize.Small => 1000, LevelSize.Large => 2300, _ => 1700 };

    /// <summary>The places for a level; null when it has none (not asked for, a homeworld, islands, no places at hand).</summary>
    /// <param name="shrink">How often the level turned out too much for the game: fewer places each time.</param>
    public static PlaceDeal? Deal(RandomLevelOptions options, SceneryLibrary? library, LevelTheme theme, LevelStyle style, bool carriers, int textures, int shrink)
    {
        if (options.Places == PlacesMix.None || options.Doorways > 0 || library is not { Places.Count: > 0 } || options.Textures != LevelTextureMode.GameTextures && options.ForGame == SceneryGame.SpyroTheDragon) return null;
        // (Land apart in the water or the sky has no ground to join a place's walls to.)
        if (style is LevelStyle.Islands or LevelStyle.SkyIslands) return null;
        var rnd = new LevelRandom(options.Seed ^ Salt);
        var left = Allowed(options, library, carriers).Select(p => (Place: p, Apart: Apart(p, library, theme))).Where(p => p.Apart < Most).ToList();
        bool many = options.Places == PlacesMix.Many;
        int count = options.Size switch
        {
            LevelSize.Small => many ? rnd.Next(2, 4) : 1, LevelSize.Large => many ? rnd.Next(5, 8) : rnd.Next(2, 4), _ => many ? rnd.Next(4, 6) : rnd.Next(1, 3),
        };
        // (A level made by itself has as many as it has room for; a Random Game's share theirs.)
        if (many && options.PlaceShare == 0) count = options.Size switch { LevelSize.Small => 3, LevelSize.Large => 7, _ => 5 };
        if (options.PlaceShare > 0) count = Math.Min(count, Math.Max(1, (int)Math.Round(Allowed(options, library, carriers).Count() / (double)options.PlaceShare)));
        count = Math.Max(1, Math.Min(count, textures / 7) - shrink);
        int faces = (int)(FacesFor(options.Size) * (many ? 1 : 0.6) * Math.Pow(0.75, shrink));
        var dealt = new List<RealPlace>();
        // Its pictures have to be its own: places are dealt as long as those of them all fit nearly as they are (the more of a place
        // is painted with another's stone, the less it is the place Spyro knows).
        int pictures = PicturesFor(textures == RandomLevelGenerator.TextureBudget ? RandomLevelGenerator.PlaceTextures : textures);
        var own_ = new Dictionary<string, RealPlace>();
        RealPlace Ready(RealPlace p) => own_.TryGetValue(p.Id, out var had) ? had : own_[p.Id] = options.Textures == LevelTextureMode.GameTextures ? Native(new([p]), theme).Places[0] : p;
        bool Fits(RealPlace p)
        {
            if (Off) return true;
            var with = new PlaceDeal([.. dealt.Select(Ready), Ready(p)]); int n = with.Pictures;
            if (n <= pictures) return true;
            if (n > pictures * 1.7) return false;
            with.Folded(pictures, out double lost); return lost <= MostLost;
        }
        void Take(RealPlace p)
        {
            dealt.Add(p); faces -= p.Faces.Count;
            // (A second room of a level costs few pictures, being built of the same stone: it may come too, never a third.)
            left.RemoveAll(q => q.Place.Id == p.Id || q.Place.LevelName == p.LevelName && (dealt.Count(d => d.LevelName == p.LevelName) > 1 || Shared(q.Place, p) < Kin));
        }
        // (The place the level's look was chosen by, first.)
        if (options.MainPlace is { } main && left.FirstOrDefault(p => p.Place.Id == main).Place is { } own && own.Faces.Count <= faces) Take(own);
        double nearest = left.Count == 0 ? 0 : left.Min(p => p.Apart);
        while (dealt.Count < count && left.Count > 0)
        {
            // (A game not in it yet first; ways through before dead ends.)
            var games = dealt.Select(p => p.Game).ToHashSet();
            int ends = dealt.Count(p => !Leads(p)), levels = dealt.Select(p => p.LevelName).Distinct().Count();
            var fit = left.Where(p => p.Place.Faces.Count <= faces && (Leads(p.Place) || ends < 1 + count / 4)
                && (levels > 1 || !dealt.Any(d => d.LevelName == p.Place.LevelName))).ToList();
            if (fit.Count == 0) break;
            var pick = Luck(options.Seed ^ Salt, fit.Select(p => (p.Place, p.Place.Id, Weight(p.Apart, nearest) * (Home(p.Place, theme) ? 3 : 1) / Common(p.Place, library) * (games.Contains(p.Place.Game) ? 0.45 : 1) * Rich(p.Place) * Wide(p.Place))));
            if (dealt.Count > 0 && !Fits(pick)) { left.RemoveAll(p => p.Place.Id == pick.Id); continue; }
            Take(pick);
        }
        return dealt.Count == 0 ? null : new(dealt);
    }

    /// <summary>One of several, each as likely as its weight, by a luck of its own: what else there is to choose from changes nothing
    /// for it, so a place more or fewer in the library leaves the seeds that did not have it as they were.</summary>
    private static T Luck<T>(long seed, IEnumerable<(T Item, string Id, double Weight)> of) => of.MaxBy(i =>
        Math.Log(Math.Max(1e-12, i.Weight)) - Math.Log(-Math.Log(Math.Clamp(new LevelRandom(seed).Aside(i.Id).NextDouble(), 1e-12, 1 - 1e-12)))).Item;

    /// <summary>A long or wide place is dealt more often than a nook: one large place on the way shows more than two small beside it.</summary>
    private static double Wide(RealPlace p) => Math.Clamp(Math.Pow(p.Radius / 900, 1.5), 0.4, 2.2) * (Leads(p) ? 1.5 : 1);

    /// <summary>The part of a place's pictures that another has too, and how much of them makes two rooms kin.</summary>
    private static double Shared(RealPlace p, RealPlace with) => p.Pictures.Count == 0 ? 0 : p.Pictures.Count(with.Pictures.Contains) / (double)p.Pictures.Count;
    private const double Kin = 0.4;

    /// <summary>Big places of few pictures are dealt more often: more of the level is real for the same texture memory.</summary>
    private static double Rich(RealPlace p) => Off ? 1 : Math.Clamp(Math.Sqrt(p.Faces.Count / 250.0) * 20 / Math.Max(10, p.Pictures.Count), 0.3, 1.6);

    /// <summary>How many of a level's textures are its places'; the land has the others.</summary>
    public static int PicturesFor(int all) => Math.Max(8, all * 4 / 5);
    /// <summary>How much of its places may look like something else for want of textures (<see cref="PlaceDeal.Folded(int, out double)"/>).</summary>
    private const double MostLost = 0.05;
    /// <summary>Lab: places dealt whatever their pictures come to.</summary>
    [ThreadStatic] internal static bool Off;

    /// <summary>The places the options let a level have.</summary>
    private static IEnumerable<RealPlace> Allowed(RandomLevelOptions options, SceneryLibrary library, bool carriers)
    {
        bool From(SceneryGame game) => options.SceneryGames is { } games ? games.HasFlag(game switch { SceneryGame.Spyro2 => SourceGames.Spyro2, SceneryGame.YearOfTheDragon => SourceGames.Spyro3, _ => SourceGames.Spyro1 })
            : options.SceneryFrom switch { SceneryFrom.ThisGame => game == (options.SceneryHome ?? options.ForGame), SceneryFrom.BothGames => game != SceneryGame.YearOfTheDragon, _ => true };
        return library.Places.Where(p => From(p.Game) && (carriers || options.ForGame != SceneryGame.SpyroTheDragon || p.Game == SceneryGame.SpyroTheDragon)
            && !string.Equals(p.LevelName, options.HostLevel, StringComparison.OrdinalIgnoreCase) && options.NotPlaces?.Contains(p.Id) != true);
    }

    /// <summary>A level whose look is the seed's to choose takes the look its main place is most at home in, so what is made round
    /// the places and the places themselves are one land: the place first (a big one with a way through more often), then a look
    /// near its own colours.</summary>
    /// <returns>The place and the look; null when the level has no places or its look was asked for.</returns>
    public static (RealPlace Place, LevelTheme Look)? Main(RandomLevelOptions options, SceneryLibrary? library, IReadOnlyList<LevelTheme> looks, LevelStyle style, bool carriers)
    {
        if (options.Places == PlacesMix.None || options.GivenPlaces != null || options.Theme != null || options.Doorways > 0 || library is not { Places.Count: > 0 } || options.Textures != LevelTextureMode.GameTextures
            || style is LevelStyle.Islands or LevelStyle.SkyIslands || looks.Count == 0) return null;
        long luck = options.Seed ^ Salt ^ 0x4D41494E;
        int faces = FacesFor(options.Size);
        var may = Allowed(options, library, carriers).Where(p => p.Faces.Count <= 0.6 * faces && Slim(p, library)).ToList();
        if (may.Count == 0) return null;
        var place = Luck(luck, may.Select(p => (p, p.Id, Math.Sqrt(p.Faces.Count) * Wide(p))));
        var near = looks.Select(t => (Look: t, Apart: Apart(place, library, t))).OrderBy(t => t.Apart).Take(4).ToList();
        return (place, Luck(luck, near.Select(t => (t.Look, t.Look.Key, Math.Exp(-Math.Pow((t.Apart - near[0].Apart) / 3, 2)) * (Home(place, t.Look) ? 2 : 1)))));
    }

    /// <summary>Whether a place leaves pictures for others: few of its own, or many that are so alike that hardly any of it changes
    /// with <see cref="Few"/> of them.</summary>
    private static bool Slim(RealPlace p, SceneryLibrary library) => p.Pictures.Count <= Few || Slims.GetValue(library, _ => new()).GetOrAdd(p.Id, _ => { new PlaceDeal([p]).Folded(Few, out double lost); return lost <= 0.04; });
    private const int Few = 28;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneryLibrary, System.Collections.Concurrent.ConcurrentDictionary<string, bool>> Slims = [];

    /// <summary>Whether a place is of the very level the look is taken from.</summary>
    private static bool Home(RealPlace p, LevelTheme theme) => string.Equals(p.Level, theme.Key, StringComparison.OrdinalIgnoreCase) || p.Level.Length > 0 && theme.Key.EndsWith(":" + p.Level, StringComparison.OrdinalIgnoreCase);

    /// <summary>Every place about as near the look as the nearest is as likely; further off, less and less.</summary>
    private static double Weight(double apart, double nearest) => Math.Exp(-Math.Pow(Math.Max(0, apart - nearest - 3) / 9, 2));

    /// <summary>How many of Spyro the Dragon's looks a place goes with: one that goes with any is dealt less to each, so it
    /// does not turn up in level after level.</summary>
    private static double Common(RealPlace p, SceneryLibrary library) => Commons.GetValue(library, _ => new()).GetOrAdd(p.Id, _ => Math.Pow(1 + LevelThemes.All.Count(t => Apart(p, library, t) < 17), 0.8));
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneryLibrary, System.Collections.Concurrent.ConcurrentDictionary<string, double>> Commons = [];

    /// <summary>The furthest a place's ground and rock may be from the look's (<see cref="Apart"/>).</summary>
    private const double Most = 34;

    private static bool Leads(RealPlace p)
    {
        for (int a = 0; a < p.Openings.Count; a++) for (int b = 0; b < p.Openings.Count; b++) if (a != b && p.Through[a][b]) return true;
        return false;
    }

    private static ColorRgba Middle(ThemeTexture t)
    {
        var paint = t.Ramp is { Count: > 0 } ramp ? ramp[ramp.Count / 2] : t.Tint ?? new ColorRgba(t.Shade, t.Shade, t.Shade);
        return TextureCoherence.Drawn(t.Average ?? new(128, 128, 128), paint);
    }

    /// <summary>How far a place's colours are from a look's: its natural ground from the look's ground, its rock from the look's
    /// rock (both count little: they take the level's textures), what is built in it from the nearest the look has.</summary>
    internal static double Apart(RealPlace p, SceneryLibrary library, LevelTheme theme)
    {
        (double L, double A, double B)[] Of(params SurfaceRole[] roles) => [.. roles.Where(theme.Textures.ContainsKey).Select(r => TextureCoherence.Lab(Middle(theme.Textures[r])))];
        var ground = Of(SurfaceRole.Ground, SurfaceRole.GroundAlt); var rock = Of(SurfaceRole.Cliff, SurfaceRole.Rock, SurfaceRole.CliffTop);
        var any = Of(SurfaceRole.Ground, SurfaceRole.Cliff, SurfaceRole.Rock, SurfaceRole.Path, SurfaceRole.Paving, SurfaceRole.Brick, SurfaceRole.Wood);
        double sum = 0, weights = 0;
        foreach (var f in p.Faces)
        {
            if (f.Picture < 0) continue;
            var role = p.Roles.GetValueOrDefault(f.Picture);
            var lab = TextureCoherence.Lab(TextureCoherence.Drawn(library.Pictures[f.Picture].Average, TextureCoherence.Mean(f.Paint)));
            var with = role is TextureRole.Ground or TextureRole.Edge ? ground : role == TextureRole.Rock ? rock : any;
            // (How light it is counts half: the places' light is brought to the level's.)
            double near = with.Min(t => Math.Sqrt(0.25 * (t.L - lab.L) * (t.L - lab.L) + (t.A - lab.A) * (t.A - lab.A) + (t.B - lab.B) * (t.B - lab.B)));
            // (Its natural ground and rock take the level's own textures: Native. What is built in it decides.)
            double weight = SceneryCutter.Area(f.Corners) * (role is TextureRole.Ground or TextureRole.Rock ? 0.2 : role == TextureRole.Edge ? 1.5 : 1);
            sum += weight * near; weights += weight;
        }
        return weights <= 0 ? 0 : sum / weights;
    }

    /// <summary>A face's picture as minus one less a surface role: the level's own texture for the role, painted to look as the face
    /// did. That many less again: painted as the level paints it, with only the face's own light and shadow kept.</summary>
    internal const int AsLevel = 100;

    /// <summary>The places with their natural ground and rock in the level's own textures, so the ground and the hills run on through
    /// a place's openings and the level is one land, with the games' buildings in it; each face keeps its light and shadow.</summary>
    public static PlaceDeal Native(PlaceDeal deal, LevelTheme theme, SceneryLibrary? library = null) => new([.. deal.Places.Select(p =>
    {
        p = PlaceMouth.Patched(p);
        // (A room under a roof keeps all its own: its floor is no meadow and its walls no hillside.)
        if (p.Kind == PlaceKind.Hall) return p;
        var to = new Dictionary<int, (SurfaceRole Job, double Light)>();
        double Slopes(List<SceneryFace> of) { double all = 0, sloped = 0; foreach (var f in of) { double area = SceneryCutter.Area(f.Corners), up = Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)); all += area; if (up is > 0.14 and < 0.96) sloped += area; } return sloped / Math.Max(1, all); }
        (double L, double A, double B) Seen(int picture, List<SceneryFace> of) => TextureCoherence.Lab(TextureCoherence.Drawn(p.Averages[picture], TextureCoherence.Mean([.. of.SelectMany(f => f.Paint)])));
        // (A place that is closed but for its gateways meets the level's ground only there: a court's tan earth or pale sand stays as it is
        // where the level's own ground is of another colour. Only ground near it in colour, or lying open to it, runs on.)
        bool closed = p.Openings.Sum(o => o.Width) < 0.3 * p.Rim.Select((r, k) => { var n = p.Rim[(k + 1) % p.Rim.Length].At; return Math.Sqrt((r.At.X - n.X) * (r.At.X - n.X) + (r.At.Y - n.Y) * (r.At.Y - n.Y)); }).Sum();
        foreach (int picture in p.Pictures)
        {
            var role = p.Roles.GetValueOrDefault(picture);
            if (role is not (TextureRole.Ground or TextureRole.Rock) || !p.Averages.TryGetValue(picture, out var average)) continue;
            var job = role == TextureRole.Ground ? SurfaceRole.Ground : SurfaceRole.Cliff;
            if (!theme.Textures.TryGetValue(job, out var own) || !TextureRoles.For(job, true).Contains(TextureRoles.RoleOf(own)) && TextureRoles.RoleOf(own) != TextureRole.Unknown) continue;
            var faces = p.Faces.Where(f => f.Picture == picture).ToList();
            // (Plaster laid as rock, a doorway of the ground's stone: built things keep their own picture.)
            double all = 0, built = 0;
            foreach (var f in faces) { double area = SceneryCutter.Area(f.Corners); all += area; if (role == TextureRole.Rock ? Built(f.Corners) || Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) < 0.02 : SceneryCutter.Up(f.Corners, f.FrontReversed) < 0.4) built += area; }
            if (built > (role == TextureRole.Rock ? 0.3 : 0.4) * all || role == TextureRole.Rock && Slopes(faces) < 0.35) continue;
            if (closed && role == TextureRole.Ground)
            {
                var (its, land) = (Seen(picture, faces), TextureCoherence.Lab(Middle(own)));
                // (Night-blue grass or violet snow in a green or tan land, or the other way round, belongs to another world: it runs on.)
                bool cold = its.B < -Cold && land.B > 0 || land.B < -Cold && its.B > 0;
                if (!cold && Math.Sqrt(0.25 * (its.L - land.L) * (its.L - land.L) + (its.A - land.A) * (its.A - land.A) + (its.B - land.B) * (its.B - land.B)) > OtherGround) continue;
            }
            to[picture] = (job, Math.Max(12, faces.SelectMany(f => f.Paint).Average(Bright)));
        }
        if (to.Count == 0) return p;
        // What lies flat among the ground and was of its colour (a flower's square, another of its grasses) goes with it.
        var grounds = to.Where(t => t.Value.Job == SurfaceRole.Ground).Select(t => Seen(t.Key, [.. p.Faces.Where(f => f.Picture == t.Key)])).ToList();
        foreach (int picture in p.Pictures)
        {
            if (grounds.Count == 0 || to.ContainsKey(picture) || p.Roles.GetValueOrDefault(picture) is TextureRole.Path or TextureRole.Wood or TextureRole.Roof or TextureRole.Liquid or TextureRole.Edge || !p.Averages.ContainsKey(picture)) continue;
            var faces = p.Faces.Where(f => f.Picture == picture).ToList(); double all = faces.Sum(f => SceneryCutter.Area(f.Corners)), flat = faces.Where(f => SceneryCutter.Up(f.Corners, f.FrontReversed) > 0.8).Sum(f => SceneryCutter.Area(f.Corners));
            // (A path's grassy edge is of two things: it stays with the path.)
            if (flat < 0.8 * all || p.Thumbs.TryGetValue(picture, out var thumb) && Mixed(thumb) > 7) continue;
            var its = Seen(picture, faces); double apart = grounds.Min(g => Math.Sqrt(0.25 * (g.L - its.L) * (g.L - its.L) + (g.A - its.A) * (g.A - its.A) + (g.B - its.B) * (g.B - its.B)));
            if (apart < 16) to[picture] = (SurfaceRole.Ground, Math.Max(12, faces.SelectMany(f => f.Paint).Average(Bright)));
        }
        return p.With([.. p.Faces.Select(f =>
        {
            // (A plinth or an arch of the ground's stone is built: it stays.)
            if (!to.TryGetValue(f.Picture, out var as_) || as_.Job == SurfaceRole.Ground && SceneryCutter.Up(f.Corners, f.FrontReversed) < 0.4) return f;
            return f with { Picture = -1 - AsLevel - (int)as_.Job, Paint = [.. f.Paint.Select(c => Bright(c) / as_.Light).Select(u => PlaceBlend.Shade(128 * Math.Clamp(Math.Pow(u, 0.8), 0.5, 1.5))).Select(v => new ColorRgba(v, v, v))] };
        })]);
    })]);

    /// <summary>How far a closed place's ground is from the level's for it to stay its own (lightness counts half).</summary>
    private const double OtherGround = 16;
    /// <summary>How blue ground is (Lab b under zero) that is of a cold land.</summary>
    private const double Cold = 8;

    /// <summary>How far the colours in a small picture lie from its mean, brightness left out.</summary>
    private static double Mixed(byte[] thumb)
    {
        var all = new List<(double L, double A, double B)>();
        for (int k = 0; k + 2 < thumb.Length; k += 3) all.Add(TextureCoherence.Lab(new ColorRgba(thumb[k], thumb[k + 1], thumb[k + 2])));
        if (all.Count == 0) return 0;
        double a = all.Average(c => c.A), b = all.Average(c => c.B); return all.Average(c => Math.Sqrt((c.A - a) * (c.A - a) + (c.B - b) * (c.B - b)));
    }

    /// <summary>A wall's face: four corners, its sides upright and its top and foot level.</summary>
    private static bool Built(Vector3f[] c)
    {
        if (c.Length != 4) return false;
        int upright = 0, level = 0;
        for (int k = 0; k < 4; k++)
        {
            var (a, b) = (c[k], c[(k + 1) % 4]); double flat = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)), rise = Math.Abs(a.Z - b.Z);
            if (flat < 5 && rise > 12) upright++; else if (rise < 5 && flat > 12) level++;
        }
        return upright == 2 && level == 2;
    }

    private static double Bright(ColorRgba c) => 0.3 * c.R + 0.59 * c.G + 0.11 * c.B;

    /// <summary>The corner colours under which a texture looks as wanted.</summary>
    public static ColorRgba[] Shades(ColorRgba[] drawn, ColorRgba? texture)
    {
        var t = texture ?? new ColorRgba(128, 128, 128);
        return [.. drawn.Select(c => new ColorRgba(PlaceBlend.Shade(c.R * 128.0 / Math.Max((byte)10, t.R)), PlaceBlend.Shade(c.G * 128.0 / Math.Max((byte)10, t.G)), PlaceBlend.Shade(c.B * 128.0 / Math.Max((byte)10, t.B))))];
    }
}
