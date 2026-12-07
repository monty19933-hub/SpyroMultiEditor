using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

public static partial class NativeSwimming
{
    internal const int BreathLife = 12, BreathRise = 13, BreathInitialLife = 14, BreathSwayAxis = 15;
    internal const int BreathMouthReach = 544, BreathMouthHeight = 64, BreathPacketWords = 22;

    private static void EmitBreathChance(Asm a)
    {
        a.L("breath_chance");
        a.Li(T0, ModeDive); a.Bne(S1, T0, "fx_nospawn");
        a.Lw(T1, S0, WantOffset); a.Li(T0, NativeSwimAnimations.UnderIdle); a.Beq(T1, T0, "breath_roll");
        a.Bne(T1, Zero, "fx_nospawn");
        a.Lw(T1, S0, UnderThrustOffset); a.Bne(T1, Zero, "fx_nospawn");
        a.Lw(T1, S0, TimerOffset); a.I(11, T1, T0, PlungeFrames + DriftToIdle);
        a.Bne(T0, Zero, "fx_nospawn");
        a.L("breath_roll");
        // The donor's idle-swim update makes two 1-in-32 checks per rendered gameplay step.
        a.Part.Emit(UniversalMips.EncodeJ(3, Random)); a.Nop();
        a.I(12, V0, T0, 31); a.Beq(T0, Zero, "breath_exhale");
        a.I(12, V0, T0, 31 << 5); a.Bne(T0, Zero, "fx_nospawn");
        a.L("breath_exhale");
        a.Jal("bubble");
    }

    private static void EmitAdvanceBreath(Asm a)
    {
        const int S4 = 20;
        a.Lbu(T0, S2, BreathLife); a.Beq(T0, Zero, "fx_bb_next");
        a.I(9, T0, T0, -1);
        a.Lw(T1, S2, 8); a.Lbu(T2, S2, BreathRise); a.Addu(T1, T1, T2);
        a.Slt(T3, T1, S4); a.Beq(T3, Zero, "breath_pop");
        a.Sw(T1, S2, 8); a.I(40, S2, T0, BreathLife);
        // It picks up speed as it rises. The same phase makes it drift sideways across its path.
        a.I(12, T0, T1, 7); a.Bne(T1, Zero, "breath_sway");
        a.I(11, T2, T1, 36); a.Beq(T1, Zero, "breath_sway");
        a.I(9, T2, T2, 4); a.I(40, S2, T2, BreathRise);
        a.L("breath_sway");
        a.Lbu(T2, S2, BreathSwayAxis); a.Addu(T2, T2, S2);
        a.I(12, T0, T3, 8); a.Li(T4, -4); a.Beq(T3, Zero, "breath_move");
        a.Li(T4, 4);
        a.L("breath_move");
        a.Lw(T1, T2, 0); a.Addu(T1, T1, T4); a.Sw(T1, T2, 0);
        a.J("fx_bb_next");
        a.L("breath_pop");
        a.I(40, S2, Zero, BreathLife);
    }

    private static void EmitBreathSpawn(Asm a)
    {
        const int Reach = 0x10, Yaw = 0x14, Query = 0x18;
        a.L("bubble");
        a.I(9, Sp, Sp, -0x40); a.Sw(S2, Sp, 0x38); a.Sw(Ra, Sp, 0x3C);
        a.I(9, S0, S2, BubblesOffset); a.Li(T1, Bubbles);
        a.L("breath_find");
        a.Lbu(T0, S2, BreathLife); a.Beq(T0, Zero, "breath_mouth");
        a.I(9, S2, S2, BubbleBytes); a.I(9, T1, T1, -1); a.Bne(T1, Zero, "breath_find");
        a.J("breath_return");

        a.L("breath_mouth");
        a.Lw(A0, S0, PitchFineOffset);
        a.Part.Emit(UniversalMips.EncodeJ(3, AngleSin)); a.I(12, A0, A0, 0xFFF);
        a.Li(T0, BreathMouthReach); a.R(T0, V0, Zero, 0, 0x18); a.R(Zero, Zero, T0, 0, 0x12);
        a.Sra(T0, T0, 12); a.I(9, T0, T0, BreathMouthHeight);
        a.LwAbs(T1, SpyroZ); a.Addu(T0, T0, T1); a.Sw(T0, S2, 8);
        a.Lw(T1, S0, FloorOffset); a.I(9, T1, T1, WaterOverFloor - 24);
        a.Slt(T2, T0, T1); a.Beq(T2, Zero, "breath_return");

        a.Lw(A0, S0, PitchFineOffset);
        a.Part.Emit(UniversalMips.EncodeJ(3, AngleCos)); a.I(12, A0, A0, 0xFFF);
        a.Li(T0, BreathMouthReach); a.R(T0, V0, Zero, 0, 0x18); a.R(Zero, Zero, T0, 0, 0x12);
        a.Sra(T0, T0, 12); a.Sw(T0, Sp, Reach);
        a.LbuAbs(T1, SpyroYaw); a.Sll(T1, T1, 4); a.Sw(T1, Sp, Yaw);
        for (int axis = 0; axis < 8; axis += 4)
        {
            a.Lw(A0, Sp, Yaw);
            a.Part.Emit(UniversalMips.EncodeJ(3, axis == 0 ? AngleCos : AngleSin)); a.Nop();
            a.Lw(T0, Sp, Reach); a.R(T0, V0, Zero, 0, 0x18); a.R(Zero, Zero, T0, 0, 0x12);
            a.Sra(T0, T0, 12); a.LwAbs(T1, SpyroX + (uint)axis); a.Addu(T0, T0, T1); a.Sw(T0, S2, axis);
        }

        // The head can reach past a shore while Spyro is still in the pool. Keep the game's floor query
        // results around this extra sample so the subsequent stock particle update sees its own contact state.
        EmitFloorResultTransfer(a, Query, restore: false);
        a.Lw(A0, S2, 0); a.Lw(A1, S2, 4); a.Jal("inwater");
        EmitFloorResultTransfer(a, Query, restore: true);
        a.Beq(V0, Zero, "breath_return");

        a.Part.Emit(UniversalMips.EncodeJ(3, Random)); a.Nop();
        a.R(Zero, V0, T0, 2, 2); a.I(12, T0, T0, 31); a.I(9, T0, T0, 64);
        a.I(40, S2, T0, BreathLife); a.I(40, S2, T0, BreathInitialLife);
        a.I(12, V0, T0, 3); a.Sll(T0, T0, 2); a.I(9, T0, T0, 16); a.I(40, S2, T0, BreathRise);
        a.Lw(T0, Sp, Yaw); a.I(9, T0, T0, 512); a.I(14, T0, T0, 1024);
        a.I(12, T0, T0, 1024); a.R(Zero, T0, T0, 8, 2); a.I(40, S2, T0, BreathSwayAxis);
        a.L("breath_return");
        a.Lw(Ra, Sp, 0x3C); a.Lw(S2, Sp, 0x38);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x40);
    }

    private static void EmitBubbleDrawBinding(Asm a)
    {
        a.LwAbs(T0, NativeSwimBubbleDepth.CurrentLevel);
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T1, 0), new(UniversalFixKind.LabelAddrHi, Label: "draw_swim_bubbles"));
        a.Part.Emit(UniversalMips.EncodeI(9, T1, T1, 0), new(UniversalFixKind.LabelAddrLo, Label: "draw_swim_bubbles"));
        a.SwAbs(T0, NativeSwimBubbleDepth.OwnerLevel); a.SwAbs(T1, NativeSwimBubbleDepth.Callback);
    }

    private static void EmitBubbleDraw(Asm a, bool breathBubbles)
    {
        const int S3 = 19;
        a.L("draw_swim_bubbles");
        a.I(9, Sp, Sp, -0x48); a.Sw(Ra, Sp, 0x40);
        for (int r = 0; r < 6; r++) a.Sw(S0 + r, Sp, 0x28 + 4 * r);
        a.Part.Emit(UniversalMips.EncodeI(15, 0, S0, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, S0, S0, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.Lw(S1, S0, ModeOffset); a.Beq(S1, Zero, "draw_swim_done");
        a.I(9, S0, S2, BubblesOffset); a.Li(S3, Bubbles);
        a.L("draw_rise");
        if (breathBubbles) a.Lbu(T0, S2, BreathLife); else a.Lw(T0, S2, 12);
        a.Beq(T0, Zero, "draw_rise_next");
        EmitRisingBubble(a, depthBubbles: true, breathBubbles);
        a.L("draw_rise_next");
        a.I(9, S2, S2, BubbleBytes); a.I(9, S3, S3, -1); a.Bne(S3, Zero, "draw_rise");
        a.Jal("draw_sparx_bubble");
        a.L("draw_swim_done");
        for (int r = 0; r < 6; r++) a.I(35, Sp, S0 + r, 0x28 + 4 * r);
        a.Lw(Ra, Sp, 0x40);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x48);
        EmitBubbleDepthPacket(a);
        if (breathBubbles)
        {
            a.Data("breath_rim");
            foreach (var (x, y, rgb) in BreathRim)
            {
                a.Part.Emit((byte)x | (uint)(byte)y << 8);
                a.Part.Emit(rgb);
            }
        }
    }

    private static void EmitRisingBubble(Asm a, bool depthBubbles, bool breathBubbles = false)
    {
        const int S5 = 21;
        string next = depthBubbles ? "draw_rise_next" : "fx_bb_next";
        // where it is on the screen (the game's projection: x, y and depth)
        a.Move(A1, S2); a.Part.Emit(UniversalMips.EncodeJ(3, Project)); a.I(9, Sp, A0, 0x10);
        a.Lw(T0, Sp, 0x10); a.Lw(T1, Sp, 0x14); a.Lw(T2, Sp, 0x18);
        a.I(10, T2, T3, 200); a.Bne(T3, Zero, next);
        a.I(10, T0, T3, breathBubbles ? 8 : 4); a.Bne(T3, Zero, next); a.I(10, T0, T3, ScreenWidth - 8); a.Beq(T3, Zero, next);
        a.I(10, T1, T3, 4); a.Bne(T3, Zero, next); a.I(10, T1, T3, ScreenHeight - 8); a.Beq(T3, Zero, next);
        // its size by its depth: 1 to 4 pixels
        a.Li(S5, 1);
        a.I(10, T2, T3, 5000); a.Beq(T3, Zero, "fx_bb_sized"); a.Li(S5, 2);
        a.I(10, T2, T3, 2600); a.Beq(T3, Zero, "fx_bb_sized"); a.Li(S5, 3);
        a.I(10, T2, T3, 1300); a.Beq(T3, Zero, "fx_bb_sized"); a.Li(S5, 4);
        a.L("fx_bb_sized");
        a.Sll(T1, T1, 16); a.Or(T1, T1, T0); a.Sw(T1, Sp, 0x1C);                                     // y << 16 | x

        if (breathBubbles)
            EmitBreathRing(a, next);
        else if (depthBubbles)
        {
            a.Move(A1, T2); a.Li(A0, 8); a.Jal("bubble_depth_packet");
            a.Beq(A0, Zero, next);
            a.Li(T0, unchecked((int)TexturePage(1))); a.Sw(T0, A0, 4);
            a.Li(T0, (int)(0x62000000u | Colour(BubbleColour))); a.Sw(T0, A0, 8);
            a.Lw(T1, Sp, 0x1C); a.Sw(T1, A0, 12);
            a.Sll(T0, S5, 16); a.Or(T0, T0, S5); a.I(9, T0, T0, 1); a.Sw(T0, A0, 16);
            a.Li(T0, (int)(0x6A000000u | Colour(GlintColour))); a.Sw(T0, A0, 20);
            a.Sw(T1, A0, 24);
            a.Li(T0, unchecked((int)TexturePage(0))); a.Sw(T0, A0, 28);
        }
        else
        {
            EmitPacket(a, 4);
            a.Li(T0, (int)(0x62000000u | Colour(BubbleColour))); a.Sw(T0, A0, 4);
            a.Lw(T1, Sp, 0x1C); a.Sw(T1, A0, 8);
            a.Sll(T0, S5, 16); a.Or(T0, T0, S5); a.I(9, T0, T0, 1); a.Sw(T0, A0, 12);                    // (size + 1) x size
            EmitPacket(a, 3);
            a.Li(T0, (int)(0x6A000000u | Colour(GlintColour))); a.Sw(T0, A0, 4);
            a.Lw(T1, Sp, 0x1C); a.Sw(T1, A0, 8);
        }
    }

    // A translucent outline with a brighter upper rim; the water remains visible through the middle.
    private static readonly (int X, int Y, uint Colour)[] BreathRim =
    [
        (0, -4, 0x78664B), (3, -3, 0x594634), (4, 0, 0x423421), (3, 3, 0x2E2417),
        (0, 4, 0x31271B), (-3, 3, 0x4A3728), (-4, 0, 0x6B563B), (-3, -3, 0x8C785C),
        (0, -4, 0x78664B)
    ];

    private static void EmitBreathRing(Asm a, string next)
    {
        const int A2 = A0 + 2, S5 = 21, T7 = 15, T8 = 24, T9 = 25;
        // Grow from a point, then shrink just before its lifetime expires.
        a.I(11, S5, T3, 2); a.Bne(T3, Zero, "breath_size");
        a.Lbu(T3, S2, BreathLife); a.Lbu(T4, S2, BreathInitialLife); a.Subu(T4, T4, T3);
        a.I(11, T3, T3, 8); a.I(11, T4, T4, 8); a.Or(T3, T3, T4); a.Subu(S5, S5, T3);
        a.L("breath_size");

        a.Move(A1, T2); a.Li(A0, BreathPacketWords); a.Jal("bubble_depth_packet");
        a.Beq(A0, Zero, next);
        a.Li(T0, unchecked((int)TexturePage(1))); a.Sw(T0, A0, 4);
        a.Lw(A2, Sp, 0x1C); a.I(9, A0, A1, 8);
        a.I(9, S5, T5, 1); a.Sra(T5, T5, 1); a.Addu(T5, T5, S5);
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T7, 0), new(UniversalFixKind.LabelAddrHi, Label: "breath_rim"));
        a.Part.Emit(UniversalMips.EncodeI(9, T7, T7, 0), new(UniversalFixKind.LabelAddrLo, Label: "breath_rim"));
        a.Li(T8, BreathRim.Length); a.Li(T9, unchecked((int)ShadedPolyline));
        a.L("breath_vertex");
        a.Lw(T0, T7, 4); a.Or(T0, T0, T9); a.Sw(T0, A1, 0); a.Move(T9, Zero);
        a.I(32, T7, T0, 0); a.I(32, T7, T1, 1);
        a.R(T0, T5, Zero, 0, 0x18); a.R(Zero, Zero, T0, 0, 0x12);
        a.I(9, T0, T0, 2); a.Sra(T0, T0, 2);
        a.R(T1, S5, Zero, 0, 0x18); a.R(Zero, Zero, T1, 0, 0x12);
        a.I(9, T1, T1, 2); a.Sra(T1, T1, 2); a.Sll(T1, T1, 16);
        a.Addu(T0, T0, T1); a.Addu(T0, T0, A2); a.Sw(T0, A1, 4);
        a.I(9, A1, A1, 8); a.I(9, T7, T7, 8); a.I(9, T8, T8, -1); a.Bne(T8, Zero, "breath_vertex");
        a.Li(T0, unchecked((int)PolylineEnd)); a.Sw(T0, A1, 0);
        a.Li(T0, unchecked((int)TexturePage(0))); a.Sw(T0, A1, 4);
    }

    /// <summary>Append a GPU packet to the same depth bucket list and guarded packet area as a stock scene particle.
    /// A0 is the total word count and A1 is the projected world depth. Returns the packet in A0, or zero if it cannot fit.</summary>
    private static void EmitBubbleDepthPacket(Asm a)
    {
        a.L("bubble_depth_packet");
        a.R(Zero, A1, A1, NativeSwimBubbleDepth.DepthShift, 2);
        a.I(11, A1, T0, 3); a.Bne(T0, Zero, "bubble_packet_full");
        a.I(11, A1, T0, NativeSwimBubbleDepth.Buckets); a.Beq(T0, Zero, "bubble_packet_full");
        a.LwAbs(T0, NativeSwimBubbleDepth.DrawCursor); a.Beq(T0, Zero, "bubble_packet_full");
        a.LwAbs(T1, NativeSwimBubbleDepth.DrawEnd);
        a.LwAbs(T2, NativeSwimBubbleDepth.DepthBuckets); a.Beq(T2, Zero, "bubble_packet_full");
        a.Sll(A0 + 2, A0, 2); a.Addu(V0, T0, A0 + 2);
        a.I(9, T1, T1, -NativeSwimBubbleDepth.PacketReserve);
        a.R(T1, V0, T3, 0, 0x2B); a.Bne(T3, Zero, "bubble_packet_full"); // sltu

        a.Sll(A1, A1, 3); a.Addu(T2, T2, A1);
        a.Lw(T3, T2, 0); a.Sw(T0, T2, 0);
        a.Beq(T3, Zero, "bubble_packet_first");
        // Preserve the previous packet's word count in its upper tag byte.
        a.I(41, T3, T0, 0); a.R(Zero, T0, T4, 16, 2); a.I(40, T3, T4, 2);
        a.J("bubble_packet_linked");
        a.L("bubble_packet_first"); a.Sw(T0, T2, 4);
        a.L("bubble_packet_linked");
        a.I(9, A0, T1, -1); a.Sll(T1, T1, 24); a.Sw(T1, T0, 0);
        a.SwAbs(V0, NativeSwimBubbleDepth.DrawCursor);
        a.Move(A0, T0); a.Ret();
        a.L("bubble_packet_full");
        a.Move(A0, Zero); a.Ret();
    }
}
