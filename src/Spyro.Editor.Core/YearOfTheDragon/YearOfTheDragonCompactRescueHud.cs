using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Shared presentation for voiced rescues in levels that have room for only the compact scene.</summary>
internal static class YearOfTheDragonCompactRescueHud
{
    private const uint Magic = 0x44485352; // RSHD
    private const int Header = 0x800, ModelBytes = 0x21EF0, ReservedBytes = ModelBytes + Header;
    private const int SharedLength = 0x22800, Payload = Header + ModelBytes;
    private const uint Address = YearOfTheDragonMemory.MemoryEnd - Header;
    internal const uint Draw = Address + 4;
    private const uint Cursor = 0x8006C744, DrawSync = 0x8005A2FC, DrawDigit = 0x8002E994, AddPrimitive = 0x8004E77C;

    internal static byte[]? WithHud(byte[] executable, byte[] shared, string? title, byte[]? art)
    {
        if (title == null || art == null || !DragonRescueCounter.ValidArt(art) || art.Length > 63 * 8) return null;
        return WithPayload(executable, shared, Program(title, art));
    }

    /// <summary>Where the dragons' stand-off (<see cref="YearOfTheDragonStandOff"/>) goes in the reserved space: its end, after
    /// whatever else is there.</summary>
    internal static uint StandOffAddress => Address + Header - (uint)YearOfTheDragonStandOff.Bytes;

    /// <summary>The shared entry (as this class left it, or the release's) with the dragons' stand-off too (null: no room, or
    /// not the release's).</summary>
    internal static byte[]? WithStandOff(byte[] executable, byte[] shared)
    {
        byte[]? result = shared.Length == SharedLength ? WithPayload(executable, shared, []) : (byte[])shared.Clone();
        if (result is null || result.Length != SharedLength + Header) return null;
        int at = Payload + (int)(StandOffAddress - Address);
        if (result.AsSpan(at, YearOfTheDragonStandOff.Bytes).IndexOfAnyExcept((byte)0) >= 0) return null;
        YearOfTheDragonStandOff.Write(result, at, StandOffAddress);
        return result;
    }

    private static byte[]? WithPayload(byte[] executable, byte[] shared, uint[] words)
    {
        if (shared.Length != SharedLength || U32(shared, 0) != ReservedBytes || U32(shared, 4) != Header
            || U32(shared, Header + 0x34) != ModelBytes || shared.AsSpan(Payload).IndexOfAnyExcept((byte)0) >= 0)
            return null;
        bool Matches(uint at, uint word) => 0x800 + (int)(at - 0x80010000) is var offset
            && executable.Length >= offset + 4 && U32(executable, offset) == word;
        if (!Matches(0x8002D090, 0x0C014167) || !Matches(0x8002D0B8, 0x00862023)
            || !Matches(0x8002D0BC, 0x0C013A13) || !Matches(0x8002D0D8, 0x0C00AD84)
            || !Matches(DrawSync, 0x3C028007) || !Matches(YearOfTheDragonFlyIn.DrawCentred, 0x27BDFFD0)
            || !Matches(DrawDigit, 0x3C188007) || !Matches(DrawDigit + 4, 0x2718C744)
            || !Matches(AddPrimitive, 0x3C038007) || !Matches(AddPrimitive + 4, 0x2463C718)) return null;

        if (words.Length * 4 > Header) return null;
        // The release loader reads the whole entry into staging RAM at 0x801AE800, then copies
        // the payload after the first sector to the resident model area. It already copies and
        // reserves the last 0x800 bytes beyond the models. Include those bytes on disc so they
        // reach RAM deterministically. One extra disc sector fits in staging without overlap.
        byte[] result = new byte[SharedLength + Header];
        shared.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(Payload + 4 * i), words[i]);
        return result;
    }

    private static uint U32(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));

    internal static uint[] Program(string title, byte[] art)
    {
        const int frame = 48;
        var asm = new NativeCaveAssembler();
        var c = asm.Code("CompactRescueHud");
        var d = asm.Data("CompactRescueHudData");
        c.Word(Magic).Label("CompactHudDraw");
        c.Lw("t0", 0, "a0").Lw("t1", DragonRescueVoiceRuntime.Ride, "a0").Lw("t2", DragonRescueVoiceRuntime.Exit, "a0");
        c.Beqz("t0", "CompactHudOut").Lw("t3", DragonRescueVoiceRuntime.SceneTick, "a0");
        c.Bnez("t1", "CompactHudOut").Addiu("t4", "t2", -DragonRescueCounter.FirstTick);
        c.Sltiu("t4", "t4", DragonRescueCounter.EndTick - DragonRescueCounter.FirstTick);
        c.Bnez("t4", "CompactHudShow").Sltiu("t3", "t3", DragonRescueDialogue.VoiceStartTick);
        c.La("t5", "RescueCounterState").Beqz("t3", "CompactHudOut").Sw("zero", 0, "t5");

        c.Label("CompactHudShow").Addiu("sp", "sp", -frame).Sw("ra", 44, "sp");
        c.Sw("t0", 20, "sp").Sw("a1", 24, "sp").Sw("t2", 28, "sp").Sw("t4", 32, "sp");
        // This packet buffer and the projected icon share one resident copy between draw arenas.
        // Finish the previous display list before changing either for the next one.
        c.Jal(DrawSync).Move("a0", "zero");
        c.LuiHi("t0", Cursor).LoLoad(0x23, "t1", "t0", Cursor).La("t2", "CompactHudPackets");
        c.Sw("t1", 36, "sp").LoLoad(0x2B, "t2", "t0", Cursor);
        c.Lw("t4", 32, "sp").Lw("a0", 20, "sp").Bnez("t4", "CompactHudCount").Lw("a1", 24, "sp");
        c.La("a0", "CompactHudTitle").Li("a1", 256).Li("a2", DragonRescueCaption.Vertical).Li("a3", 6);
        c.Jal(YearOfTheDragonFlyIn.DrawCentred).Sw("zero", 16, "sp").B("CompactHudRestore").Nop();
        c.Label("CompactHudCount").Jal("RescueCounterDraw").Lw("a2", 28, "sp");

        c.Label("CompactHudRestore").Lw("t1", 36, "sp").LuiHi("t0", Cursor).LoLoad(0x2B, "t1", "t0", Cursor);
        c.Lw("ra", 44, "sp").Addiu("sp", "sp", frame);
        c.Label("CompactHudOut").Jr("ra").Nop();

        DragonRescueCounter.Emit(c, d, new(DrawDigit, 6, AddPrimitive, Cursor, 0, SeparateBuffers: false),
            art, sharedPackets: true);
        int titleBytes = 20 * title.Count(ch => ch != ' ') + 12;
        d.Label("CompactHudTitle").Bytes(Encoding.ASCII.GetBytes(title + "\0"));
        d.Label("CompactHudPackets").Bytes(new byte[Math.Max(titleBytes, DragonRescueCounter.DigitPacketBytes)]);
        c.Address = Address;
        d.Address = c.Address + (uint)c.Length;
        var labels = asm.Blocks.SelectMany(block => block.Labels.Select(pair =>
            (pair.Key, Address: block.Address + 4 * (uint)pair.Value))).ToDictionary(pair => pair.Key, pair => pair.Address);
        return [.. c.Encode(labels), .. d.Encode(labels)];
    }
}
