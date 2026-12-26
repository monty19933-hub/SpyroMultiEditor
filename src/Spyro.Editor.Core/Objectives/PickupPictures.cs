using System.Numerics;
using System.Runtime.CompilerServices;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The pictures a Spyro the Dragon game keeps in its texture memory for the other games' collectibles: Spyro 2's
/// own orb counter (the turning orb, the big digits and ORBS, drawn from the player's Spyro 2 disc by
/// <see cref="Spyro2OrbPictures"/>) and the inventory's icons (the same orb, and Year of the Dragon's egg from its disc).
/// <para>They lie in the 32 rows under the game's two screens (texture memory 0-511 across, 480-511 down), which the game
/// neither shows nor draws in nor loads anything into. Each level load brings them in from the end of the disc's last level
/// file (<see cref="WadEntry"/>), since a film may have run over that strip meanwhile.</para></summary>
public static class PickupPictures
{
    /// <summary>The WAD entry whose end holds the pictures: the last one in the game's directory in memory. No code reads
    /// that entry's length, and nothing after it is found through the directory.</summary>
    public const int WadEntry = 101;
    /// <summary>The strip in texture memory.</summary>
    public const int StripX = 0, StripY = 480, Bytes = HudPictureSheet.Bytes;
    /// <summary>The turning orb: every second of the counter's 64 turn steps, five to a page.</summary>
    public const int OrbTurns = 32, OrbsPerPage = 5;
    /// <summary>The word ORBS as one picture (its first <see cref="OrbWordWidth"/> columns read ORB).</summary>
    public const int WordWidth = 48, OrbWordWidth = 36;
    /// <summary>The inventory's small orb and its turns, and the egg's two sizes. The screen's pixels are 5/8 as wide as they
    /// are high, so the pictures are that much wider than they look.</summary>
    public const int SmallOrbWidth = 22, SmallOrbHeight = 14, SmallOrbTurns = 8, EggWidth = 34, EggHeight = 28, SmallEggWidth = 17, SmallEggHeight = 14;
    /// <summary>The comets of an orb's pickup (Spyro 2's own lights): a quarter of the star at a comet's head, its middle at
    /// the lower right, and the glow across its tail, the same in every column.</summary>
    public const int StarWidth = 32, StarHeight = 14, GlowWidth = 4, GlowHeight = 16;
    /// <summary>The egg rocks: so many pictures, each this much further round (of 360).</summary>
    public const int EggSteps = 4, SmallEggSteps = 2;
    private const double EggStep = 11, EggFirst = 215;
    // The last two orbs share page 6 with the eggs; page 7 has the digits above, the word and the small orbs below them (the
    // comets' lights to the right of both), and
    // the colour rows of these four kinds under those. The orbs' colour rows are the strip's last row.
    internal const int EggPage = 6, SidePage = 7, EggColumn = 100, SmallEggColumn = EggColumn + EggSteps * EggWidth, SideRow = Spyro2OrbPictures.DigitHeight,
        WordColumn = SmallOrbTurns * SmallOrbWidth, StarColumn = WordColumn + WordWidth, GlowColumn = 10 * Spyro2OrbPictures.DigitWidth;
    // The lights' colour rows lie before the other four, in the free end of page 6's row.
    private const int StarKind = -2, GlowKind = -1;
    private const int OrbColours = 31, SideColours = 30;

    /// <summary>Where a picture lies: the console's texture page word and its corner on the page with its colours' address
    /// (as a drawing packet has them).</summary>
    public readonly record struct Place(int Page, int U, int V, int Clut)
    {
        public uint Corner => (uint)(Clut << 16 | V << 8 | U);
    }

    private static Place At(int page, int u, int row, int colourWord, int colourRow) =>
        new(StripY >> 8 << 4 | page, u, (StripY & 255) + row, StripY + colourRow << 6 | colourWord >> 4);
    private static Place Side(int page, int u, int row, int kind) => At(page, u, row, SideWord(kind), SideColours);
    private static int SideWord(int kind) => SidePage * HudPictureSheet.PageWidth / 4 + HudPictureSheet.PaletteWords * kind;
    public static Place Orb(int turn) => At(turn / OrbsPerPage, turn % OrbsPerPage * Spyro2OrbPictures.OrbWidth, 0, HudPictureSheet.PaletteWords * turn, OrbColours);
    public static Place Digit(int digit) => Side(SidePage, digit * Spyro2OrbPictures.DigitWidth, 0, 0);
    public static Place Word => Side(SidePage, WordColumn, SideRow, 1);
    public static Place SmallOrb(int turn) => Side(SidePage, turn * SmallOrbWidth, SideRow, 2);
    public static Place Star => Side(SidePage, StarColumn, SideRow, StarKind);
    public static Place Glow => Side(SidePage, GlowColumn, 0, GlowKind);
    public static Place Egg(int step) => Side(EggPage, EggColumn + step * EggWidth, 0, 3);
    public static Place SmallEgg(int step) => Side(EggPage, SmallEggColumn, step * SmallEggHeight, 3);

    /// <summary>The strip for a game whose inventory column holds these marks (null: none of the other games'
    /// collectibles), drawn once per disc.</summary>
    public static byte[]? ForGame(UniversalSourceLibrary sources, YearOfTheDragonDisc? yotd, IEnumerable<int> columnMarks)
    {
        var marks = columnMarks.Where(ObjectiveCollectibles.IsColumnMark).ToHashSet();
        if (marks.Count == 0) return null;
        object orbs = marks.Contains(ObjectiveCollectibles.OrbColumnColour)
            ? Spyro2IntoSpyro1.DiscOf(sources) ?? throw new InvalidDataException("This game has Spyro 2 orbs. Choose your Spyro 2 disc, then Create BIN again.") : None;
        object eggs = marks.Contains(ObjectiveCollectibles.EggColumnColour)
            ? yotd ?? YotdIntoSpyro1.DiscOf(sources) ?? throw new InvalidDataException("This game has Year of the Dragon eggs. Choose your Year of the Dragon disc, then Create BIN again.") : None;
        return Drawn.GetValue(orbs, _ => []).GetValue(eggs, _ => Build(
            orbs is Spyro2Disc spyro2 ? Spyro2OrbPictures.Read(spyro2) : null, eggs is YearOfTheDragonDisc disc ? YearOfTheDragonModels.LostFleet(disc) : null));
    }

    /// <summary>The strip for Year of the Dragon: Spyro 2's orbs alone, drawn once per disc.</summary>
    internal static byte[] ForOrbs(Spyro2Disc disc) => Drawn.GetValue(disc, _ => []).GetValue(None, _ => Build(Spyro2OrbPictures.Read(disc), null));

    private static readonly object None = new();
    private static readonly ConditionalWeakTable<object, ConditionalWeakTable<object, byte[]>> Drawn = [];

    /// <summary>The WAD entry with the strip at its end, from the entry as it is on the player's own disc.</summary>
    public static byte[] Append(Func<int, byte[]> current, Func<int, byte[]> original, byte[] strip)
    {
        const int sector = 0x800;
        byte[] entry = current(WadEntry);
        int own = original(WadEntry).Length;
        if (strip.Length != Bytes || entry.Length < own) throw new InvalidDataException("The game's last level file is not the one its disc has.");
        // An image made earlier may hold a strip already: this game's own takes its place.
        byte[] result = new byte[(own + sector - 1) / sector * sector + strip.Length];
        entry.AsSpan(0, own).CopyTo(result);
        strip.CopyTo(result, result.Length - strip.Length);
        return result;
    }

    /// <summary>The strip's bytes, drawn from the player's discs (each null when the game has none of its collectibles).</summary>
    public static byte[] Build(Spyro2OrbPictures.Source? orbs, YearOfTheDragonModels? eggs)
    {
        var sheet = new HudPictureSheet();
        void Put(int kind, params (HudPicture Picture, Place Place)[] pictures) => sheet.Put(kind < 0, SideWord(kind), SideColours,
            [.. pictures.Select(p => (p.Picture, p.Place.Page & 15, p.Place.U, p.Place.V - (StripY & 255)))]);
        if (orbs != null)
        {
            for (int turn = 0; turn < OrbTurns; turn++)
            {
                var place = Orb(turn);
                sheet.Put(HudPictureSheet.PaletteWords * turn, OrbColours, (OrbAt(orbs, turn, OrbTurns), place.Page & 15, place.U, 0));
            }
            Put(0, [.. Enumerable.Range(0, 10).Select(d => (Spyro2OrbPictures.Digit(orbs, d), Digit(d)))]);
            Put(1, (WordPicture(orbs), Word));
            Put(2, [.. Enumerable.Range(0, SmallOrbTurns).Select(t => (OrbAt(orbs, t, SmallOrbTurns).Shrunk(SmallOrbWidth, SmallOrbHeight), SmallOrb(t)))]);
            Put(StarKind, (Spyro2OrbPictures.Star(orbs, StarWidth, StarHeight), Star));
            Put(GlowKind, (Spyro2OrbPictures.Glow(orbs, GlowWidth, GlowHeight), Glow));
        }
        if (eggs != null)
            Put(3, [.. Enumerable.Range(0, EggSteps).Select(s => (EggPicture(eggs, s, EggWidth, EggHeight), Egg(s))),
                .. Enumerable.Range(0, SmallEggSteps).Select(s => (EggPicture(eggs, 2 * s, SmallEggWidth, SmallEggHeight), SmallEgg(s)))]);
        return sheet.ToArray();
    }

    private static HudPicture OrbAt(Spyro2OrbPictures.Source source, int turn, int turns) => Spyro2OrbPictures.Orb(source, 256 / turns * turn);

    /// <summary>The four letters where the counter puts them, side by side.</summary>
    internal static HudPicture WordPicture(Spyro2OrbPictures.Source source)
    {
        int[] pixels = [.. Enumerable.Repeat(-1, WordWidth * Spyro2OrbPictures.LetterHeight)];
        for (int l = 0; l < Spyro2OrbPictures.LetterX.Length; l++)
        {
            var letter = Spyro2OrbPictures.Letter(source, l);
            int left = Spyro2OrbPictures.LetterX[l] - Spyro2OrbPictures.LetterX[0];
            for (int y = 0; y < letter.Height; y++)
                for (int x = 0; x < letter.Width; x++)
                    if (letter[x, y] >= 0) pixels[y * WordWidth + left + x] = letter[x, y];
        }
        return new(WordWidth, Spyro2OrbPictures.LetterHeight, pixels);
    }

    /// <summary>Year of the Dragon's egg (its own model and pictures), a little turned at each step.</summary>
    internal static HudPicture EggPicture(YearOfTheDragonModels level, int step, int width, int height)
    {
        const int size = Spyro2ModelPictures.Size;
        var animation = level.Animated(ObjectiveCollectibles.EggYotdSet)[0];
        double turn = (EggFirst + EggStep * step) * Math.PI / 180;
        var (c, s) = ((float)Math.Cos(turn), (float)Math.Sin(turn));
        // Model units: x forward, y right, z down; the drawing's: x forward, y left, z up.
        Vector3[] points = [.. animation.Frames[0].Select(p => new Vector3((p.X * c - p.Y * s) / 16f, -(p.X * s + p.Y * c) / 16f, -p.Z / 16f))];
        var drawn = Spyro2ModelPictures.Draw((t, u, v) => Spyro2ModelPictures.Texel(level.Vram, t, u, v), points,
            [.. animation.Faces.Select(f => new Spyro2ModelPictures.PictureFace(f.Vertices, f.Colours, f.Texture, false, f.TwoSided))]);
        if (drawn == null) throw new InvalidDataException("The Year of the Dragon disc's egg draws nothing.");
        // Cut to the egg itself, then to its size on the screen.
        bool Solid(int x, int y) => drawn[y * size + x].A >= 200;
        int left = size, right = 0, top = size, bottom = 0;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                if (Solid(x, y)) (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x + 1), Math.Min(top, y), Math.Max(bottom, y + 1));
        int[] pixels = new int[(right - left) * (bottom - top)];
        for (int y = top; y < bottom; y++)
            for (int x = left; x < right; x++)
            {
                var p = drawn[y * size + x];
                pixels[(y - top) * (right - left) + x - left] = Solid(x, y) ? p.R >> 3 | p.G >> 3 << 5 | p.B >> 3 << 10 : -1;
            }
        return new HudPicture(right - left, bottom - top, pixels).Shrunk(width, height);
    }
}
