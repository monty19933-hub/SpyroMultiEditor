using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Spyro 2's own orb counter when an orb is picked up in Year of the Dragon: the same pictures, places and slide as
/// in Spyro the Dragon (<see cref="PickupPictures"/>, <see cref="PickupSprites"/>), which are Spyro 2's (its code at
/// 0x80052F80, USA).
/// <para>The pictures lie in texture memory under this game's two screens (rows 480-511 of the left half), which it neither
/// shows, draws in nor loads anything into. They are an entry of the disc's level file the release leaves empty
/// (<see cref="PicturesEntry"/>), read once a level: when the level's object maker makes its first object as the level loads
/// (Sparx, or a gem an enemy left behind), or in play if the load made nothing. The drawing buffer not in use holds them on
/// the way.</para></summary>
internal static class YearOfTheDragonOrbHud
{
    private const uint Magic = 0x3248554F; // OUH2
    internal const uint AddPrimitive = 0x8004E77C, Cursor = 0x8006C744;
    internal const uint DrawEnvironment = 0x8006C6E0, FirstEnvironment = 0x8006FCDC, SecondEnvironment = 0x8006FD50;
    /// <summary>In a drawing environment: where the buffer its packets go into starts.</summary>
    internal const int DrawingBuffer = 0x70;
    /// <summary>The game's own disc and picture routines: a read that waits (sector of the WAD, buffer, bytes, offset in it),
    /// whether the drive is busy, a rectangle into texture memory, and the wait for it.</summary>
    internal const uint ReadDisc = 0x8005059C, DiscBusy = 0x8005041C, LoadImage = 0x8005A510, DrawSync = 0x8005A2FC;
    internal const uint WadSector = 0x8006E550, WadDirectory = 0x8006D9B8;
    /// <summary>The empty place among the release's loading pictures (rows 70-95 of its table).</summary>
    internal const int PicturesEntry = 87;
    private const int Hook = YearOfTheDragonFlyIn.FrameHookOffset, SpawnHook = YearOfTheDragonNewWorld.SpawnWord;
    internal const int StorageBytes = YearOfTheDragonObjectiveCode.Sector;
    /// <summary>What a level with the counter must still leave free below the drawing buffers.</summary>
    internal const int SpareBytes = 0x80;
    private const int HeaderWords = 3;
    // The state's words: the age in updates (0: not shown), the count, the area, the last drawing environment, the orb's
    // turn (a byte), and whether this level's pictures are in.
    private const int Count = 4, Area = 8, LastEnvironment = 12, Yaw = 16, Loaded = 20;
    internal const int PacketRoom = 5 * PickupSprites.PacketBytes;

    internal static bool Supports(byte[] executable) =>
        executable.Matches(AddPrimitive, 0x3C038007) && executable.Matches(AddPrimitive + 4, 0x2463C718)
        && executable.Matches(ReadDisc, 0x27BDFFD0) && executable.Matches(ReadDisc + 4, 0xAFB1001C)
        && executable.Matches(DiscBusy, 0x3C028007) && executable.Matches(LoadImage, 0x27BDFFE0)
        && executable.Matches(DrawSync, 0x3C028007)
        && executable.Matches(0x800553B4, 0x0040F809)
        && executable.Matches(0x8001E688, 0x8C42C6E0) && executable.Matches(0x8001E690, 0x2463FCDC)
        && executable.Matches(0x8001E69C, 0x24630074);

    private static bool Matches(this byte[] executable, uint address, uint word)
    {
        int offset = 0x800 + (int)(address - 0x80010000);
        return executable.Length >= offset + 4 && U32(executable, offset) == word;
    }

    internal static (byte[] Overlay, uint Flash) AddToOverlay(byte[] overlay, uint previousFlash)
    {
        uint at = YearOfTheDragonObjectiveCode.OverlayBase + (uint)overlay.Length;
        var (words, labels) = Program(at, U32(overlay, Hook), U32(overlay, SpawnHook), previousFlash);
        byte[] result = new byte[overlay.Length + StorageBytes];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(Hook), labels["Frame"]);
        if (U32(overlay, SpawnHook) != 0) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(SpawnHook), labels["Spawn"]);
        return (result, labels["Flash"]);
    }

    internal static byte[] Strip(byte[] overlay, out bool carried)
    {
        carried = false;
        if (overlay.Length < YearOfTheDragonObjectiveCode.Sector + StorageBytes) return overlay;
        int start = overlay.Length - StorageBytes;
        carried = U32(overlay, start) == Magic
            && U32(overlay, Hook) == YearOfTheDragonObjectiveCode.OverlayBase + (uint)start + 4 * HeaderWords;
        if (!carried) return overlay;
        byte[] original = overlay.AsSpan(0, start).ToArray();
        overlay.AsSpan(start + 4, 4).CopyTo(original.AsSpan(Hook));
        overlay.AsSpan(start + 8, 4).CopyTo(original.AsSpan(SpawnHook));
        return original;
    }

    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(uint at, uint previousFrame, uint previousSpawn, uint previousFlash)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("OrbCounter");
        var data = asm.Data("OrbCounterData");
        c.Word(Magic).Word(previousFrame).Word(previousSpawn);
        EmitFrame(c, previousFrame);
        PickupSprites.EmitSprites(c, Cursor, AddPrimitive);
        EmitTrigger(c, previousFlash);
        EmitSpawn(c, previousSpawn);
        EmitPictures(c);
        data.Label("State").Word(0).Word(0).Word(0).Word(0).Word(0).Word(0);
        data.Label("Slides").Bytes([.. Spyro2OrbLook.HudSlideIn, .. Spyro2OrbLook.HudSlideOut]);
        data.Label("Packets0").Bytes(new byte[PacketRoom]);
        data.Label("Packets1").Bytes(new byte[PacketRoom]);
        c.Address = at;
        data.Address = at + (uint)c.Length;
        var labels = asm.Blocks.SelectMany(block => block.Labels.Select(pair =>
            (pair.Key, Address: block.Address + 4 * (uint)pair.Value))).ToDictionary(pair => pair.Key, pair => pair.Address);
        if (c.Length + data.Length > StorageBytes) throw new InvalidOperationException("The orb counter exceeds its reserved overlay space by " + (c.Length + data.Length - StorageBytes) + " bytes.");
        return ([.. c.Encode(labels), .. data.Encode(labels)], labels);
    }

    private static void EmitFrame(NativeCaveAssembler.Block c, uint previousFrame)
    {
        const int frame = 48, previousCursor = 24;
        c.Label("Frame").Addiu("sp", "sp", -frame).Sw("ra", 44, "sp").Sw("s0", 40, "sp").Sw("s1", 36, "sp").Sw("s2", 32, "sp");
        if (previousFrame != 0) c.Jal(previousFrame).Nop();
        c.La("s2", "State").La("t0", YearOfTheDragonFlyIn.LoadPhase).Lw("t1", 0, "t0").Li("t2", -1).Bne("t1", "t2", "Hide").Nop();
        c.La("t0", YearOfTheDragonFlyIn.Paused).Lw("t1", 0, "t0");
        c.La("t0", YearOfTheDragonRescueCamera.FixedFlag).Lbu("t2", 0, "t0").Nop().Or("t1", "t1", "t2").Bnez("t1", "Wait").Nop();
        c.Lw("t1", Loaded, "s2").Lw("s1", 0, "s2").Bnez("t1", "Loaded").Nop();
        // The load made nothing, so the pictures are not in yet: wait for the drive, then bring them in.
        c.Jal(DiscBusy).Nop().Bnez("v0", "FrameOut").Nop().Jal("Pictures").Nop();
        c.B("FrameOut").Nop();
        c.Label("Loaded").Beqz("s1", "FrameOut").La("t0", YearOfTheDragonFlyIn.SubAreaWord);
        c.Lw("t1", 0, "t0").Lw("t2", Area, "s2").Sltiu("t3", "s1", Spyro2OrbLook.HudDuration);
        c.Bne("t1", "t2", "Hide").Nop().Beqz("t3", "Hide").Addiu("t1", "s1", 1).Sw("t1", 0, "s2");

        // The update runs before the renderer swaps arenas. Keep the counter's packets in a buffer of
        // its own that the next world draw cannot overwrite while the GPU is reading it.
        c.La("t0", Cursor).Lw("t1", 0, "t0").LuiHi("t2", DrawEnvironment).LoLoad(0x23, "t2", "t2", DrawEnvironment);
        c.Lw("t3", LastEnvironment, "s2").Beqz("t1", "FrameOut").Sw("t1", previousCursor, "sp");
        c.Beq("t2", "t3", "FrameOut").Nop().La("t4", FirstEnvironment).La("t5", "Packets0");
        c.Beq("t2", "t4", "UsePackets").Addiu("t4", "t4", (int)(SecondEnvironment - FirstEnvironment));
        c.Bne("t2", "t4", "FrameOut").Nop().La("t5", "Packets1");
        c.Label("UsePackets").Sw("t2", LastEnvironment, "s2").Sw("t5", 0, "t0");

        // s0: the orb's middle, s1: the count. It is still one behind when the counter comes in, as in Spyro 2.
        c.Sltiu("t0", "s1", Spyro2OrbLook.HudSlideIn.Length).Li("s0", Spyro2OrbPictures.MiddleY);
        c.Bnez("t0", "Slide").Addiu("t1", "s1", Spyro2OrbLook.HudSlideIn.Length - Spyro2OrbLook.HudSlideOutAt);
        c.Sltiu("t0", "s1", Spyro2OrbLook.HudSlideOutAt).Bnez("t0", "Draw").Move("t2", "t1").B("SlideAt").Nop();
        c.Label("Slide").Move("t2", "s1");
        c.Label("SlideAt").La("t0", "Slides").Addu("t0", "t0", "t2").Lbu("t1", 0, "t0").Li("s0", Spyro2OrbLook.HudHiddenY).Subu("s0", "s0", "t1");
        c.Label("Draw").Lw("t0", Count, "s2").Sltiu("t1", "s1", Spyro2OrbLook.HudIncrementAt).Subu("s1", "t0", "t1");
        c.Sll("s0", "s0", 16).Addiu("s0", "s0", Spyro2OrbPictures.MiddleX);
        PickupSprites.EmitCounter(c, "State", Yaw);
        c.Lw("t1", previousCursor, "sp").La("t0", Cursor).B("FrameOut").Sw("t1", 0, "t0");
        // Nothing is drawn now: either buffer may be used next.
        c.Label("Hide").Sw("zero", 0, "s2");
        c.Label("Wait").Sw("zero", LastEnvironment, "s2");
        c.Label("FrameOut").Lw("ra", 44, "sp").Lw("s0", 40, "sp").Lw("s1", 36, "sp").Lw("s2", 32, "sp");
        c.Jr("ra").Addiu("sp", "sp", frame);
    }

    private static void EmitTrigger(NativeCaveAssembler.Block c, uint previousFlash)
    {
        // t0 names the kind and t1 names the objective block's Count routine. Forward the original particle arguments.
        c.Label("Flash").Beqz("t0", "Pass").Nop();
        c.Lbu("t2", Spyro2OrbLook.StateOffset, "a2").Li("t3", Spyro2OrbLook.FlashState + YearOfTheDragonObjectiveCode.GlowFrames);
        c.Bne("t2", "t3", "Pass").Nop();
        c.Addiu("sp", "sp", -40).Sw("ra", 36, "sp").Sw("a0", 16, "sp").Sw("a1", 20, "sp").Sw("a2", 24, "sp").Sw("a3", 28, "sp");
        c.Li("a0", -1).YJalr("t1").Li("a1", 1);
        c.La("t2", "State").La("t3", YearOfTheDragonFlyIn.SubAreaWord).Lw("t3", 0, "t3");
        // Start at the donor's opening angle only when a new HUD orb appears.
        c.Lw("t0", 0, "t2").Lw("t1", Area, "t2");
        c.Beqz("t0", "StartTurn").Li("t4", Spyro2OrbLook.HudOpeningYaw);
        c.Beq("t3", "t1", "RestartCounter").Nop();
        c.Label("StartTurn").Sb("t4", Yaw, "t2");
        c.Label("RestartCounter").Li("t4", 1);
        c.Sw("t4", 0, "t2").Sw("v0", Count, "t2").Sw("t3", Area, "t2");
        c.Lw("a0", 16, "sp").Lw("a1", 20, "sp").Lw("a2", 24, "sp").Lw("a3", 28, "sp");
        c.Lw("ra", 36, "sp").Li("t0", 1).Addiu("sp", "sp", 40);
        c.Label("Pass");
        if (previousFlash != 0) c.J(previousFlash).Nop();
        else
        {
            c.La("t0", YearOfTheDragonObjectiveCode.ParticleHook).Lw("t9", 0, "t0").Nop().Beqz("t9", "NoParticles").Nop();
            c.Jr("t9").Nop();
            c.Label("NoParticles").Jr("ra").Nop();
        }
    }

    /// <summary>The level's object maker (header word 4) goes through here. The level load calls it with the drive idle, before
    /// the music, for Sparx and any gem left behind; its caller sees the maker alone.</summary>
    private static void EmitSpawn(NativeCaveAssembler.Block c, uint previousSpawn)
    {
        c.Label("Spawn").LuiHi("t0", "State", Loaded).LoLoad(0x23, "t1", "t0", "State", Loaded).Nop().Bnez("t1", "Make").Nop();
        c.Addiu("sp", "sp", -40).Sw("ra", 36, "sp").Sw("a0", 16, "sp").Sw("a1", 20, "sp").Sw("a2", 24, "sp");
        c.Jal("Pictures").Sw("a3", 28, "sp");
        c.Lw("a0", 16, "sp").Lw("a1", 20, "sp").Lw("a2", 24, "sp").Lw("a3", 28, "sp").Lw("ra", 36, "sp").Addiu("sp", "sp", 40);
        c.Label("Make");
        if (previousSpawn != 0) c.J(previousSpawn).Nop();
        else c.Jr("ra").Move("v0", "zero");
    }

    /// <summary>The pictures from the disc into texture memory, through the drawing buffer the game is not drawing from:
    /// at least 112 KB in every level, and written afresh before it is next shown.</summary>
    private static void EmitPictures(NativeCaveAssembler.Block c)
    {
        const uint row = WadDirectory + 8 * PicturesEntry;
        const int frame = 40, rectangle = 16, bytes = 2 * HudPictureSheet.WordsPerRow * HudPictureSheet.Height;
        c.Label("Pictures").Addiu("sp", "sp", -frame).Sw("ra", 36, "sp").Sw("s0", 32, "sp").Li("t1", 1);
        c.LuiHi("t0", "State", Loaded).LoLoad(0x2B, "t1", "t0", "State", Loaded);
        c.LuiHi("t0", DrawEnvironment).LoLoad(0x23, "t0", "t0", DrawEnvironment).La("t1", FirstEnvironment);
        c.Bne("t0", "t1", "Free").Nop().Addiu("t1", "t1", (int)(SecondEnvironment - FirstEnvironment));
        c.Label("Free").Lw("s0", DrawingBuffer, "t1").Jal(DrawSync).Move("a0", "zero");
        c.LuiHi("a0", WadSector).LoLoad(0x23, "a0", "a0", WadSector).LuiHi("a3", row).LoLoad(0x23, "a3", "a3", row);
        c.Move("a1", "s0").Jal(ReadDisc).Li("a2", bytes);
        c.Lui("t0", PickupPictures.StripY).Sw("t0", rectangle, "sp").Lui("t0", HudPictureSheet.Height).Ori("t0", "t0", HudPictureSheet.WordsPerRow).Sw("t0", rectangle + 4, "sp");
        c.Move("a1", "s0").Jal(LoadImage).Addiu("a0", "sp", rectangle);
        c.Jal(DrawSync).Move("a0", "zero").Lw("ra", 36, "sp").Lw("s0", 32, "sp").Jr("ra").Addiu("sp", "sp", frame);
        if (PickupPictures.StripX != 0) throw new InvalidOperationException("The pictures' strip moved.");
    }

    private static uint U32(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
}
