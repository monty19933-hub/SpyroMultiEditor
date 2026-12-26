using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Year of the Dragon (USA Rev 1): the sinking death in a level without sinking of its own
/// (<see cref="SinkProgram"/>; measured in Charmed Ridge, whose deadly sinking ground is Spyro 2's at other addresses).
/// <list type="bullet">
/// <item>The level's hooks are words of its code overlay's header (0x800743B0 + 0x1C.. 0x30, stored plain, before the
/// code the game checks): 0x800743DC the enter hook (the setter 0x8004BF1C calls it with the state), 0x800743CC speeds,
/// 0x800743D0 moves, 0x800743D8 one call (0x80043AE0 with 0x800704D4), 0x800743E0 checks. The program's wrappers take
/// their places in the header and go on to the level's own functions for every other state.</item>
/// <item>The program lies in one whole sector added at the overlay's end (as the editor's other programs: past the
/// overlay's end word, unscrambled, outside the checked code).</item>
/// <item>Piece 30 (7,516 bytes, the same in every level that carries it) is brought from Charmed Ridge into the main
/// area's model list slot 0, before its end word, when the level has the memory (the models after it, the registrations
/// that name them and the model file's first word move by as much).</item>
/// <item>A level whose enter hook has its own case for state 30 sinks Spyro itself (Charmed Ridge, Enchanted Towers,
/// Midnight Mountain...): nothing is added there (<see cref="Native"/>).</item>
/// </list></summary>
public static class YearOfTheDragonSinkDeath
{
    public static readonly SinkGame Game = new("Year of the Dragon",
        State: 0x80070450, StateTime: 0x8007045C, Medium: 0x80070458, Moving: 0x80070454, Fall: 0x8007054C, Health: 0x80070688, SoundHandle: 0x80070694, SoundId: 0x80070698,
        Sinking: 0x800705BC, Jumped: 0x800705BE, CameraHold: 0x8006E604, Pad: 0x8006E61C, Frames: 0x8006C728, SpyroPos: 0x80070408,
        Speed1: 0x80070488, Speed2: 0x80070494, Floor: 0x80070430, AnimTable: 0x8006C638, ParticleSpawn: 0x800743C4, Sounds: 0x8006C734,
        ZeroVector: 0x8004F18C, CopyVector: 0x8004F19C, Step1: 0x80041C44, Step2: 0x80042A68, FindFloor: 0x8001A36C, PlaySound: 0x8003BB74, Die: 0x800498E4, SetState: 0x8004BF1C)
    {
        AlsoCleared = [0x8007064C, 0x80070658],
        Extra = (0x80043AE0, 0x800704D4),
        ParticleTable = 0x80070240, ParticleNext = 0x8006C6F4, SprayKind = 46,
    };

    /// <summary>The level the splash's spray sprite comes from where a level has none of its own (Sunny Villa: its kind 46,
    /// a 32 x 32 4-bit picture at x 432, row 352 of the level's half of texture memory, its 16 colours at x 448, row 286).</summary>
    public const int SpraySource = 1;
    internal static readonly (int X, int Y, int ClutX, int ClutY) SprayAt = (432, 352, 448, 286);

    /// <summary>The level's data with the water's spray sprite (from Sunny Villa's data, <paramref name="source"/>) in texture
    /// memory nothing reads (every area's textures, models and own pictures kept), and the sprite's two entry words for the
    /// splash (<see cref="SinkProgram"/>; the level's own spray, when it has one, is used first at run time); unchanged with
    /// no words when there is no room.</summary>
    public static (byte[] Entry, (uint UvPalette, uint UvPage)? Words) WithSpray(YearOfTheDragonLevel level, byte[] entry, byte[] source)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        var from = YearOfTheDragonAreaData.Subfiles(source, YearOfTheDragonLevels.All[SpraySource].Name);
        if (subs[0].Size < YearOfTheDragonAreaData.VramBytes || from[0].Size < YearOfTheDragonAreaData.VramBytes) return (entry, null);
        byte[] vram = entry.AsSpan(subs[0].Offset, YearOfTheDragonAreaData.VramBytes).ToArray();
        var space = new Spyro2TextureSpace(vram) { ScreenPicturesLast = true };
        YearOfTheDragonForeignWriter.ReserveRuntimePictures(space);
        try
        {
            foreach (var a in YearOfTheDragonAreas.Read(level, entry))
            {
                var d = YearOfTheDragonAreaData.Parse(a, entry);
                foreach (var t in d.Textures) space.MarkTerrain(t);
                foreach (var m in d.Models.Where(m => m.Slot > 0 && m.Class != 0 && m.Length > 4))
                {
                    byte[] model = d.ModelBlock.AsSpan(m.Offset, m.Length).ToArray();
                    try { space.MarkModel(model); Spyro2PaletteStacks.MarkModel(space, model); }
                    catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException) { return (entry, null); }
                }
                if (YearOfTheDragonForeignWriter.AreaPicture(entry, subs, a) is { } pic) space.Mark(pic.X, pic.Y, pic.X + pic.W - 1, pic.Y + pic.H - 1);
                foreach (var (x, y, w, h) in YearOfTheDragonForeignWriter.SpritePictures(entry, subs, a)) space.Mark(x, y, x + w - 1, y + h - 1);
            }
        }
        catch (InvalidDataException) { return (entry, null); }
        space.KeepUnknown();
        if (space.Find(8, 32, 64, 8) is not { } at) return (entry, null);
        space.Mark(at.X, at.Y, at.X + 7, at.Y + 31);
        if (space.Find(16, 1, 512, 16) is not { } clut) return (entry, null);
        byte[] result = (byte[])entry.Clone();
        void Copy(int sx, int sy, int dx, int dy, int w) =>
            source.AsSpan(from[0].Offset + (sy * 512 + sx) * 2, w * 2).CopyTo(result.AsSpan(subs[0].Offset + (dy * 512 + dx) * 2));
        for (int r = 0; r < 32; r++) Copy(SprayAt.X, SprayAt.Y + r, at.X, at.Y + r, 8);
        Copy(SprayAt.ClutX, SprayAt.ClutY, clut.X, clut.Y, 16);
        return (result, SinkProgram.SprayWords(at, clut));
    }

    /// <summary>The spray's sprite as Sunny Villa's data (<paramref name="source"/>) holds it.</summary>
    public static (ushort[] Pixels, ushort[] Clut)? SpraySprite(byte[] source)
    {
        var from = YearOfTheDragonAreaData.Subfiles(source, YearOfTheDragonLevels.All[SpraySource].Name);
        return from[0].Size < YearOfTheDragonAreaData.VramBytes ? null : SinkProgram.Sprite(source.AsSpan(from[0].Offset, YearOfTheDragonAreaData.VramBytes), SprayAt);
    }

    public const uint OverlayBase = YearOfTheDragonForeignWriter.OverlayBase;
    public const int Sector = 2048;
    /// <summary>The level Spyro's sinking piece comes from (Charmed Ridge).</summary>
    public const int PieceSource = 22;
    /// <summary>The hooks' places in the overlay's header and the handler each takes on state 30.</summary>
    public static readonly IReadOnlyList<(int Offset, SinkProgram.Handler Handler)> HeaderHooks =
    [
        (0x2C, SinkProgram.Handler.Enter), (0x1C, SinkProgram.Handler.Still), (0x20, SinkProgram.Handler.Sink),
        (0x28, SinkProgram.Handler.Extra), (0x30, SinkProgram.Handler.Death),
    ];

    private static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    /// <summary>Whether the level sinks Spyro with its own code: its enter hook's state switch (the state less K, under N,
    /// through a jump table in the overlay) sends state 30 elsewhere than most states. False when the hook or its switch is
    /// not where the editor looks (the program then gives the level its sinking).</summary>
    public static bool Native(byte[] release)
    {
        if (release.Length < 0x40) return false;
        uint enter = U32(release, 0x2C);
        if (enter < OverlayBase || enter >= OverlayBase + (uint)release.Length) return false;
        uint Word(uint a)
        {
            int at = (int)(a - OverlayBase);
            uint w = U32(release, at);
            return at >= YearOfTheDragonForeignWriter.XorStart ? w ^ U32(release, 4) : w;
        }
        bool Inside(uint a) => a >= OverlayBase && a + 4 <= OverlayBase + (uint)release.Length;
        for (uint a = enter + 4; a < enter + 0x100 && Inside(a + 0x30); a += 4)
        {
            uint x = Word(a);
            if (x >> 26 != 11 || ((x >> 16) & 31) != 2) continue;
            uint p = Word(a - 4);
            int k = p >> 26 == 9 && ((p >> 16) & 31) == ((x >> 21) & 31) ? -(short)(p & 0xFFFF) : 0;
            int n = (int)(x & 0xFFFF);
            uint? hi = null, table = null;
            for (uint b = a + 4; b < a + 40; b += 4)
            {
                uint y = Word(b);
                if (y >> 26 == 15 && ((y >> 16) & 31) == 1) hi = (y & 0xFFFF) << 16;
                else if (y >> 26 == 35 && ((y >> 21) & 31) == 1 && hi is { } h) { table = (uint)(h + (short)(y & 0xFFFF)); break; }
            }
            if (table is not { } t || 30 - k < 0 || 30 - k >= n || !Inside(t) || !Inside(t + 4u * (uint)(n - 1))) return false;
            var entries = Enumerable.Range(0, n).Select(i => Word(t + 4 * (uint)i)).ToList();
            uint common = entries.GroupBy(e => e).OrderByDescending(g => g.Count()).First().Key;
            return entries[30 - k] != common;
        }
        return false;
    }

    /// <summary>Whether the level sinks Spyro with its own code: its enter hook's case for state 30 (<see cref="Native(byte[])"/>),
    /// or it carries Spyro's sinking piece and is made with sinking ground (Midnight Mountain, Honey Speedway: their enter
    /// hooks are laid out otherwise).</summary>
    public static bool Native(byte[] release, byte[] entry, YearOfTheDragonLevel level)
    {
        if (Native(release)) return true;
        try { return Carries(entry, level.Name) && YearOfTheDragonTerrainCompiler.Terrain(level, entry).Kinds.Any(k => k.Type == 0); }
        catch (InvalidDataException) { return false; }
    }

    /// <summary>Whether a level's new ground needs the sinking death: it brought deadly sinking ground (Spyro the Dragon's
    /// liquids) into a level without sinking of its own.</summary>
    public static bool Wanted(YotdNewGround? ground) => ground?.Kinds is { } kinds && kinds.Any(k => k.Length >= 2 && k[0] == 0 && k[1] != 0);

    /// <summary>The level's code with the program in a sector added at its end and the five hooks of its header sent to the
    /// wrappers (unchanged when it carries the program already).</summary>
    public static byte[] AddToOverlay(byte[] overlay, string name, bool piece, (uint, uint)? spray = null)
    {
        if (SinkProgram.Find(overlay) >= 0) return overlay;
        if (overlay.Length % Sector != 0 || overlay.Length < 0x40) throw new InvalidDataException($"{name}'s code is not a whole number of sectors.");
        var wraps = HeaderHooks.Select(h => new SinkProgram.Wrap(h.Handler, U32(overlay, h.Offset))).ToList();
        foreach (var w in wraps)
            if (w.Hook != 0 && (w.Hook < OverlayBase || w.Hook >= OverlayBase + (uint)overlay.Length))
                throw new InvalidDataException($"{name}'s code does not name its state hooks where the editor expects.");
        uint at = OverlayBase + (uint)overlay.Length;
        var (words, labels) = SinkProgram.Assemble(Game, at, wraps, piece, spray);
        byte[] result = new byte[overlay.Length + (4 * words.Length + Sector - 1) / Sector * Sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        for (int k = 0; k < wraps.Count; k++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(HeaderHooks[k].Offset), labels["W" + k]);
        return result;
    }

    /// <summary>Piece 30 as a level's main area stores it ([30][length][data]; null: not there).</summary>
    public static byte[]? PieceOf(byte[] entry, string name)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, name);
        var regs = YearOfTheDragonAreaData.Registered(entry, YearOfTheDragonAreaData.RegistrationOffsets, YearOfTheDragonAreaData.RegistrationClasses);
        if (regs.Count == 0 || regs[0].Class != 0) return null;
        return SinkProgram.Piece(entry, regs[0].Offset, subs[2].Offset + subs[2].Size, SinkProgram.SinkState);
    }

    /// <summary>Whether the level's main area carries piece 30.</summary>
    public static bool Carries(byte[] entry, string name)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, name);
        var regs = YearOfTheDragonAreaData.Registered(entry, YearOfTheDragonAreaData.RegistrationOffsets, YearOfTheDragonAreaData.RegistrationClasses);
        return regs.Count > 0 && SinkProgram.Pieces(entry, regs[0].Offset, subs[2].Offset + subs[2].Size).Pieces.Any(p => p.Id == SinkProgram.SinkState);
    }

    /// <summary>The level's data with piece 30 (from <paramref name="source"/>, Charmed Ridge's data) in its main area's model
    /// list slot 0 before the end word; null when it carries it already or a list is not laid out as the game's.</summary>
    public static byte[]? WithSinkPiece(byte[] entry, byte[] source, string name)
    {
        var piece = PieceOf(source, YearOfTheDragonLevels.All[PieceSource].Name);
        if (piece is null) return null;
        var subs = YearOfTheDragonAreaData.Subfiles(entry, name);
        var regs = YearOfTheDragonAreaData.Registered(entry, YearOfTheDragonAreaData.RegistrationOffsets, YearOfTheDragonAreaData.RegistrationClasses);
        var (o2, s2) = subs[2];
        if (regs.Count == 0 || regs[0].Class != 0 || regs[0].Offset < o2 + 4 || regs[0].Offset >= o2 + s2) return null;
        var (pieces, end) = SinkProgram.Pieces(entry, regs[0].Offset, o2 + s2);
        if (end < 0 || pieces.Any(p => p.Id == SinkProgram.SinkState)) return null;
        int endRel = end - o2, n = piece.Length;
        byte[] sub2 = entry.AsSpan(o2, s2).ToArray();
        byte[] newSub2 = [.. sub2.AsSpan(0, endRel), .. piece, .. sub2.AsSpan(endRel)];
        int first = BinaryPrimitives.ReadInt32LittleEndian(sub2);
        if (first > endRel) BinaryPrimitives.WriteInt32LittleEndian(newSub2, first + n);
        byte[] rebuilt = YearOfTheDragonLevelWriter.Relayout(entry, subs, new Dictionary<int, byte[]> { [2] = newSub2 }, name);
        for (int i = 0; i < YearOfTheDragonAreaData.Registrations; i++)
        {
            int at = YearOfTheDragonAreaData.RegistrationOffsets + 4 * i, old = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at));
            if (old > end && old < o2 + s2) BinaryPrimitives.WriteInt32LittleEndian(rebuilt.AsSpan(at), BinaryPrimitives.ReadInt32LittleEndian(rebuilt.AsSpan(at)) + n);
        }
        return rebuilt;
    }

    /// <summary>The level's code and data with Spyro's sinking death (the program, and the piece when the memory allows);
    /// refuses a level left without the memory for the program itself. <paramref name="room"/> works out the memory left
    /// for given code and data.</summary>
    public static (byte[] Overlay, byte[] Entry, bool Piece) Apply(YearOfTheDragonLevel level, byte[] overlay, byte[] entry, byte[] pieceSource, Func<int, byte[], int> room, byte[]? spraySource = null,
        (uint, uint)? placed = null)
    {
        // The splash's spray sprite: the one the new ground placed (YotdNewGround.Spray), else into free texture memory now
        // (no memory taken either way).
        (uint, uint)? spray = placed;
        if (spray is null && spraySource is not null) (entry, spray) = WithSpray(level, entry, spraySource);
        if (WithSinkPiece(entry, pieceSource, level.Name) is { } withPiece)
        {
            byte[] code = AddToOverlay(overlay, level.Name, piece: true, spray);
            if (room(code.Length, withPiece) >= YearOfTheDragonLevelWriter.MemoryMargin) return (code, withPiece, true);
        }
        bool carried = Carries(entry, level.Name);
        byte[] plain = AddToOverlay(overlay, level.Name, piece: carried, spray);
        if (room(plain.Length, entry) < YearOfTheDragonLevelWriter.MemoryMargin)
            throw new InvalidDataException($"{level.Name} has no memory left for Spyro's sinking in its deadly water ({plain.Length - overlay.Length:N0} bytes of code): make its new ground again smaller or simpler, or take something out of {level.Name}.");
        return (plain, entry, carried);
    }
}
