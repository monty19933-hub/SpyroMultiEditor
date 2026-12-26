using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The other games' collectibles on the pages of Spyro 2's Guidebook and Year of the Dragon's Atlas: each kind's
/// counter picture from its own game with the count beside it. The pictures are drawn from the player's discs and lie in an
/// empty corner of the pages' own picture sheets, so they come and go with the book.</summary>
internal static class GuidebookIcons
{
    /// <summary>A picture's room on the page and on the sheet (31 of its 32 columns are drawn), the row's height, and how far
    /// apart the two kinds' pictures are.</summary>
    internal const int Slot = 32, Width = 31, Height = 18, NumberX = 35;
    /// <summary>The block on the sheet: both pictures side by side and their shared colours in the row below.</summary>
    internal const int BlockWords = 16, BlockRows = Height + 1;
    private const int PacketBytes = 40, OrbTurn = 200;

    /// <summary>Where the block lies in texture memory.</summary>
    internal readonly record struct Place(int X, int Y)
    {
        private int U => X % 64 * 4;
        internal uint Corner => (uint)(Y + Height << 6 | X / 16) << 16 | (uint)(Y % 256 << 8 | U);
        internal uint Right => (uint)(Y / 256 << 4 | X / 64) << 16 | (uint)(Y % 256 << 8 | U + Width);
    }

    /// <summary>The block's bytes: the dragon, then the other kind, with their colours (null: that kind's place stays empty).</summary>
    internal static byte[] Block(HudPicture? dragon, HudPicture? other)
    {
        var sheet = new HudPictureSheet();
        // Against the slot's right edge, so both stand as far from their counts.
        var pictures = new[] { dragon, other }.Select((p, i) => (Picture: p, Slot: i)).Where(p => p.Picture != null)
            .Select(p => (p.Picture!, 0, p.Slot * Slot + Width - p.Picture!.Width, Height - p.Picture.Height)).ToArray();
        if (pictures.Length > 0) sheet.Put(0, Height, pictures);
        byte[] all = sheet.ToArray(), block = new byte[BlockWords * BlockRows * 2];
        for (int row = 0; row < BlockRows; row++)
            all.AsSpan(row * HudPictureSheet.WordsPerRow * 2, BlockWords * 2).CopyTo(block.AsSpan(row * BlockWords * 2));
        return block;
    }

    /// <summary>Puts the block on a sheet (<paramref name="stride"/> bytes a row) where nothing is.</summary>
    internal static void Stamp(byte[] sheet, int at, int stride, byte[] block)
    {
        for (int row = 0; row < BlockRows; row++)
        {
            var to = sheet.AsSpan(at + row * stride, BlockWords * 2);
            if (to.IndexOfAnyExcept((byte)0) >= 0) throw new InvalidDataException("The book's picture sheet is not empty where the collectibles' pictures go.");
            block.AsSpan(row * BlockWords * 2, BlockWords * 2).CopyTo(to);
        }
    }

    /// <summary>Spyro the Dragon's own dragon counter picture.</summary>
    internal static HudPicture? Dragon(UniversalSourceLibrary? spyro1) => DragonRescueCounter.Picture(spyro1, 25, Height);
    /// <summary>Year of the Dragon's egg.</summary>
    internal static HudPicture? Egg(YearOfTheDragonDisc? yotd) =>
        yotd == null ? null : PickupPictures.EggPicture(YearOfTheDragonModels.LostFleet(yotd), 0, 22, Height);
    /// <summary>Spyro 2's orb, turned as its own Guidebook shows it.</summary>
    internal static HudPicture? Orb(Spyro2Disc? spyro2) =>
        spyro2 == null ? null : Spyro2OrbPictures.Orb(Spyro2OrbPictures.Read(spyro2), OrbTurn).Shrunk(29, Height);

    /// <summary>The routine Rows(a0 the level or -1 for the whole game, a1 the row's middle, a2 its top, a3 not 0: a1 is its
    /// left edge): for each kind the level has, its picture and "found/placed". <paramref name="places"/>: the sheet's block
    /// on a level's page and on the whole game's; <paramref name="number"/> draws the count (found at <see cref="Found"/> of
    /// the stack, placed at <see cref="Placed"/>, s1 the picture's left edge, s2 the row's top; may use t0-t9, a0-a3, v0, v1
    /// and the stack's word 16). With <paramref name="small"/>, a3 <see cref="Small"/> asks for pictures of two thirds the size
    /// (<see cref="Size"/> of the stack is not 0 then).</summary>
    internal static void Emit(NativeCaveAssembler.Block c, uint cursor, uint link, int step, (Place Level, Place Whole) places,
        Action<NativeCaveAssembler.Block> number, bool small = false)
    {
        int frame = small ? 56 : 48;
        c.Label("Rows").Addiu("sp", "sp", -frame).Sw("ra", 44, "sp").Sw("s0", 40, "sp").Sw("s1", 36, "sp").Sw("s2", 32, "sp").Sw("s3", 28, "sp");
        if (small) c.Andi("t0", "a3", Small).Sw("t0", Size, "sp").Andi("a3", "a3", Small - 1);
        c.Move("s0", "a0").Move("s1", "a1").Bnez("a3", "RowsDraw").Move("s2", "a2");
        for (int kind = 0; kind < 2; kind++)
        {
            c.Move("a0", "s0").Jal("Count").Li("a1", kind).Beqz("v1", $"RowsHalf{kind}").Nop().Addiu("s1", "s1", -step / 2);
            c.Label($"RowsHalf{kind}");
        }
        c.Label("RowsDraw").Move("s3", "zero");
        c.Label("RowsKind").Move("a0", "s0").Jal("Count").Move("a1", "s3").Beqz("v1", "RowsNext").Sw("v1", Placed, "sp");
        // The book's page turn walks the frame's drawing commands: it knows plain textured quads (40 bytes), so each picture is
        // one. A frame without room for it keeps the count.
        c.La("t0", cursor).Lw("t1", 0, "t0").Lw("t2", 4, "t0").Sw("v0", Found, "sp").Addiu("t3", "t1", PacketBytes);
        c.Sltu("t2", "t2", "t3").Bnez("t2", "RowsNumber").Lui("t4", 0x0900).Beqz("t1", "RowsNumber").Nop();
        c.Sw("t3", 0, "t0").Sw("t4", 0, "t1").Lui("t4", 0x2D00).Sw("t4", 4, "t1");
        c.Sll("t4", "s2", 16).Addu("t4", "t4", "s1").Sw("t4", 8, "t1");
        if (small)
        {
            c.Lw("t0", Size, "sp").Li("t7", Width).Beqz("t0", "RowsSize").Lui("t6", Height);
            c.Li("t7", SmallWidth).Lui("t6", SmallHeight);
            c.Label("RowsSize").Addu("t5", "t4", "t7").Sw("t5", 16, "t1");
        }
        else c.Addiu("t5", "t4", Width).Sw("t5", 16, "t1").Lui("t6", Height);
        c.Addu("t4", "t4", "t6").Sw("t4", 24, "t1").Addu("t5", "t5", "t6").Sw("t5", 32, "t1");
        void Texture(Place place)
        {
            PickupSprites.Const(c, "t4", place.Corner);
            PickupSprites.Const(c, "t5", place.Right);
        }
        Texture(places.Level);
        if (places.Whole != places.Level)
        {
            c.Slt("t6", "s0", "zero").Beqz("t6", "RowsPlace").Nop();
            Texture(places.Whole);
            c.Label("RowsPlace");
        }
        c.Sll("t6", "s3", 5).Addu("t4", "t4", "t6").Addu("t5", "t5", "t6").Sw("t4", 12, "t1").Sw("t5", 20, "t1");
        c.Addiu("t4", "t4", Height << 8).Addiu("t5", "t5", Height << 8).Sw("t4", 28, "t1").Sw("t5", 36, "t1");
        c.Jal(link).Move("a0", "t1");
        c.Label("RowsNumber");
        number(c);
        c.Addiu("s1", "s1", step);
        c.Label("RowsNext").Addiu("s3", "s3", 1).Slti("t0", "s3", 2).Bnez("t0", "RowsKind").Nop();
        c.Lw("ra", 44, "sp").Lw("s0", 40, "sp").Lw("s1", 36, "sp").Lw("s2", 32, "sp").Lw("s3", 28, "sp").Jr("ra").Addiu("sp", "sp", frame);
    }

    internal const int Found = 20, Placed = 24, Size = 48;
    /// <summary>Rows' a3 for the small pictures, and their size and the count's place beside them.</summary>
    internal const int Small = 2, SmallWidth = Width * 2 / 3 + 1, SmallHeight = Height * 2 / 3, SmallNumberX = 25;
}
