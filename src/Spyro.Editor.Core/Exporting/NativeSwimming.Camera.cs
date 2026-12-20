using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

public static partial class NativeSwimming
{
    internal const int CameraBedClearance = 320, CameraSurfaceClearance = 64;

    private const int CameraWaterReach = WaterOverFloor;

    private static void EmitSwimCameraFloor(Asm a, bool swimView)
    {
        const int Point = 0x10, Sample = 0x18, ReturnAddress = 0x1C;

        // The eye can be far behind Spyro. For a different height, check a water column
        // between them before treating the slope at the eye as part of the same pool.
        a.L("swim_camera_floor");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, ReturnAddress);
        a.Sw(A0, Sp, Point); a.Sw(A1, Sp, Point + 4);
        a.Jal("swim_camera_point"); a.Beq(V0, Zero, "swim_camera_floor_return");
        // A headland between two equal-height water columns can hide the
        // swimmer just as completely as a gap between two different pools.
        if (!swimView)
        {
            a.Lw(T0, S0, FloorOffset); a.Subu(T1, V0, T0);
            a.I(9, T1, T1, 8); a.I(11, T1, T1, 17); a.Bne(T1, Zero, "swim_camera_floor_return");
        }
        a.Sw(V0, Sp, Sample);
        a.LwAbs(A0, SpyroX); a.Lw(T0, Sp, Point); a.Addu(A0, A0, T0); a.Sra(A0, A0, 1);
        a.LwAbs(A1, SpyroX + 4); a.Lw(T0, Sp, Point + 4); a.Addu(A1, A1, T0); a.Sra(A1, A1, 1);
        a.Jal("swim_camera_point"); a.Beq(V0, Zero, "swim_camera_floor_return");
        a.Lw(T0, S0, FloorOffset); a.Lw(T1, Sp, Sample); a.Addu(T0, T0, T1); a.Sra(T0, T0, 1);
        a.Subu(T2, V0, T0); a.I(9, T2, T2, DiveFloorStep); a.I(11, T2, T2, 2 * DiveFloorStep + 1);
        a.Move(V0, Zero); a.Beq(T2, Zero, "swim_camera_floor_return");
        a.Move(V0, T1);
        a.L("swim_camera_floor_return");
        a.Lw(Ra, Sp, ReturnAddress);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x20);
    }

    private static void EmitCameraClearance(Asm a, bool trackDiveFloor, bool swimView)
    {
        if (swimView)
        {
            EmitFollowCamera(a);
            return;
        }
        // Keep the previous instructions identical for the installed-controller reader.
        const int Point = 0x10, Attempts = 0x1C, Query = 0x20, ReturnAddress = 0x3C;
        const uint CameraX = CameraZ - 8;

        // Run after the stock player and camera update. The gameplay solver allows the camera to dive
        // through the artificial swim floor, so check the solid pool bed before drawing the view.
        a.L("clear_swim_camera");
        a.Li(T0, ModeDive); a.Bne(S1, T0, "swim_camera_return");
        a.Lw(T0, S0, FloorOffset); a.I(9, T0, T1, WaterOverFloor - UnderwaterTintClearance);
        a.LwAbs(T2, CameraZ); a.Slt(T1, T2, T1); a.Beq(T1, Zero, "swim_camera_return");

        a.I(9, Sp, Sp, -0x40); a.Sw(Ra, Sp, ReturnAddress);
        a.LwAbs(T1, CameraX); a.Sw(T1, Sp, Point);
        a.LwAbs(T1, CameraX + 4); a.Sw(T1, Sp, Point + 4);
        a.I(9, T0, T0, -32); a.Sw(T0, Sp, Point + 8);
        a.Li(T0, 3); a.Sw(T0, Sp, Attempts);
        EmitFloorResultTransfer(a, Query, restore: false);

        a.L("swim_camera_sample");
        a.Lw(A0, Sp, Point); a.Lw(A1, Sp, Point + 4); a.Jal(trackDiveFloor ? "swim_camera_floor" : "inwater");
        a.Beq(V0, Zero, "swim_camera_closer");
        if (trackDiveFloor) { a.I(9, V0, T0, -32); a.Sw(T0, Sp, Point + 8); }
        a.I(9, Sp, A0, Point); a.Part.Emit(UniversalMips.EncodeJ(3, FloorSearch)); a.Li(A1, DeepSearch);
        a.Beq(V0, Zero, "swim_camera_closer");
        a.I(9, V0, T2, CameraBedClearance);
        if (trackDiveFloor)
        {
            a.Lw(T0, Sp, Point + 8); a.I(9, T0, T0, 32 + WaterOverFloor - CameraSurfaceClearance);
        }
        else { a.Lw(T0, S0, FloorOffset); a.I(9, T0, T0, WaterOverFloor - CameraSurfaceClearance); }
        a.Slt(T1, T0, T2); a.Bne(T1, Zero, "swim_camera_closer");

        a.LwAbs(T0, CameraZ); a.Slt(T1, T0, T2); a.Bne(T1, Zero, "swim_camera_apply");
        a.Move(T2, T0); a.J("swim_camera_apply");

        // A bank can leave too little room for the eye. Try twice between the eye and Spyro,
        // then right over his position. If the whole stretch is narrow, look in from above the pool.
        a.L("swim_camera_closer");
        a.Lw(T0, Sp, Attempts); a.Beq(T0, Zero, "swim_camera_above");
        a.I(9, T0, T0, -1); a.Sw(T0, Sp, Attempts);
        for (uint axis = 0; axis < 8; axis += 4)
        {
            a.LwAbs(T1, SpyroX + axis);
            string sample = a.Fresh();
            a.Beq(T0, Zero, sample);
            a.Lw(T2, Sp, Point + (int)axis); a.Addu(T1, T1, T2); a.Sra(T1, T1, 1);
            a.L(sample); a.Sw(T1, Sp, Point + (int)axis);
        }
        a.J("swim_camera_sample");

        a.L("swim_camera_above");
        a.Lw(T0, S0, FloorOffset); a.I(9, T0, T2, WaterOverFloor + CameraOverWater);
        a.L("swim_camera_apply");
        a.Lw(T0, Sp, Point); a.SwAbs(T0, CameraX);
        a.Lw(T0, Sp, Point + 4); a.SwAbs(T0, CameraX + 4);
        a.SwAbs(T2, CameraZ);
        EmitFloorResultTransfer(a, Query, restore: true);
        a.Lw(Ra, Sp, ReturnAddress); a.I(9, Sp, Sp, 0x40);
        a.L("swim_camera_return");
        a.Ret();
    }

    // A shoreline can push the stock camera above an opaque water sheet, or leave
    // it so close that its position gives no useful direction for the next frame.
    // Keep the native orbit while it works. Recover from its yaw, independent of
    // the player's facing and the last (possibly zero-length) eye vector.
    private static void EmitFollowCamera(Asm a)
    {
        const int Point = 0x10, Pass = 0x1C, Query = 0x20, ReturnAddress = 0x3C;
        const uint Eye = CameraZ - 8, Yaw = CameraPitchNow - 4;
        const int Near = 896, Deep = 96;
        a.L("clear_swim_camera");
        a.Beq(S1, Zero, "view_return");
        for (uint axis = 0; axis < 8; axis += 4)
        {
            a.LwAbs(T0, Eye + axis); a.LwAbs(T1, SpyroX + axis); a.Subu(T0, T0, T1);
            a.I(9, T0, T0, Near); a.I(11, T0, T0, 2 * Near);
            a.Beq(T0, Zero, "view_separated");
        }
        a.J("view_recover");
        a.L("view_separated");
        a.Li(T0, ModeDive); a.Bne(S1, T0, "view_return");
        a.Lw(T0, S0, FloorOffset);
        a.I(9, T0, T1, WaterOverFloor - UnderwaterTintClearance);
        a.LwAbs(T2, CameraZ); a.Slt(T1, T2, T1); a.Bne(T1, Zero, "view_check");
        a.I(9, T0, T1, -Deep); a.LwAbs(T2, SpyroZ); a.Slt(T1, T2, T1);
        a.Beq(T1, Zero, "view_return");
        a.L("view_recover");
        a.Li(T4, 1); a.J("view_begin");
        a.L("view_check");
        a.Move(T4, Zero);
        a.L("view_begin");
        a.I(9, Sp, Sp, -0x40); a.Sw(Ra, Sp, ReturnAddress);
        EmitFloorResultTransfer(a, Query, restore: false);
        a.Bne(T4, Zero, "view_orbit");
        a.Sw(Zero, Sp, Pass);
        a.LwAbs(T0, Eye); a.Sw(T0, Sp, Point);
        a.LwAbs(T0, Eye + 4); a.Sw(T0, Sp, Point + 4);
        a.J("view_sample");

        // The camera stores clockwise yaw measured from the negative X direction.
        // 3/8 of the game's unit vector gives a 1536-unit orbit. Retry at half
        // that radius for narrow water. Neither retry places the eye on Spyro.
        a.L("view_orbit");
        a.Li(T0, 1); a.Sw(T0, Sp, Pass);
        for (int axis = 0; axis < 8; axis += 4)
        {
            a.LwAbs(A0, Yaw);
            a.Part.Emit(UniversalMips.EncodeJ(3, axis == 0 ? AngleCos : AngleSin)); a.I(12, A0, A0, 0xFFF);
            a.Sra(T0, V0, 2); a.Sra(T1, V0, 3); a.Addu(T0, T0, T1);
            a.LwAbs(T1, SpyroX + (uint)axis);
            if (axis == 0) a.Addu(T1, T1, T0);
            else a.Subu(T1, T1, T0);
            a.Sw(T1, Sp, Point + axis);
        }
        a.L("view_sample");
        a.Lw(A0, Sp, Point); a.Lw(A1, Sp, Point + 4); a.Jal("swim_camera_floor");
        a.Beq(V0, Zero, "view_retry");
        a.Li(T0, ModeSurface); a.Bne(S1, T0, "view_bed");
        a.I(9, V0, T2, WaterOverFloor + 448); a.J("view_frame");
        a.L("view_bed");
        a.I(9, V0, T0, -32); a.Sw(T0, Sp, Point + 8);
        a.I(9, Sp, A0, Point); a.Part.Emit(UniversalMips.EncodeJ(3, FloorSearch)); a.Li(A1, DeepSearch);
        a.Beq(V0, Zero, "view_retry");
        a.I(9, V0, T2, CameraBedClearance);
        a.Lw(T0, Sp, Point + 8); a.I(9, T0, T0, 32 + WaterOverFloor - CameraSurfaceClearance);
        a.Slt(T1, T0, T2); a.Bne(T1, Zero, "view_retry");
        a.Lw(T1, Sp, Pass); a.Bne(T1, Zero, "view_dive");
        a.LwAbs(T1, CameraZ); a.Slt(T0, T1, T2); a.Beq(T0, Zero, "view_restore");
        a.SwAbs(T2, CameraZ); a.J("view_restore");

        a.L("view_dive");
        // Leave the far side of the swim plane clear even when the stock
        // orbit turns sharply downward as the swimmer passes a shelf.
        a.I(9, T0, T0, -WaterOverFloor + CameraSurfaceClearance - CameraThrough);
        a.LwAbs(T3, SpyroZ); a.I(9, T3, T3, 384);
        a.Slt(T1, T3, T0); a.Bne(T1, Zero, "view_cap"); a.Move(T3, T0);
        a.L("view_cap");
        a.Slt(T1, T3, T2); a.Bne(T1, Zero, "view_frame"); a.Move(T2, T3); a.J("view_frame");

        a.L("view_retry");
        a.Lw(T0, Sp, Pass); a.Beq(T0, Zero, "view_orbit");
        a.Li(T1, 2); a.Beq(T0, T1, "view_bank"); a.Sw(T1, Sp, Pass);
        for (int axis = 0; axis < 8; axis += 4)
        {
            a.LwAbs(T1, SpyroX + (uint)axis); a.Lw(T0, Sp, Point + axis);
            a.Addu(T1, T1, T0); a.Sra(T1, T1, 1); a.Sw(T1, Sp, Point + axis);
        }
        a.J("view_sample");

        // No connected water behind the swimmer. Check the bank from above
        // and look in over its lip until a submerged orbit becomes possible.
        a.L("view_bank");
        a.Lw(T0, S0, FloorOffset); a.I(9, T0, T0, WaterOverFloor + 2048);
        a.Sw(T0, Sp, Point + 8); a.I(9, Sp, A0, Point);
        a.Part.Emit(UniversalMips.EncodeJ(3, FloorSearch)); a.Li(A1, DeepSearch);
        a.Lw(T0, S0, FloorOffset); a.I(9, T0, T2, WaterOverFloor + 384);
        a.I(9, V0, T1, CameraBedClearance); a.Slt(T0, T2, T1);
        a.Beq(T0, Zero, "view_frame"); a.Move(T2, T1);
        a.L("view_frame");
        a.Li(T0, CameraPitchHigh);
        a.LwAbs(T1, SpyroZ); a.Subu(T1, T2, T1);
        a.I(10, T1, T3, 384); a.Beq(T3, Zero, "view_angle"); a.Sra(T0, T1, 1);
        a.L("view_angle");
        a.Lw(T1, Sp, Pass); a.Li(T3, 1);
        a.Beq(T1, T3, "view_pitch"); a.Sll(T0, T0, 1);
        a.L("view_pitch");
        a.I(12, T0, T0, 0xFFF);
        // The render angles are latched before the late pass. Match the
        // rendered pitch to the recovered eye this frame, preserving roll.
        a.SwAbs(T0, CameraPitchNow);
        a.La(T1, Eye + 0x26); a.I(41, T1, T0, 0);
        for (int axis = 0; axis < 8; axis += 4)
        {
            a.Lw(T0, Sp, Point + axis); a.SwAbs(T0, Eye + (uint)axis);
            a.SwAbs(T0, CameraWorkZ - 8 + (uint)axis);
        }
        a.SwAbs(T2, CameraZ); a.SwAbs(T2, CameraWorkZ);
        a.L("view_restore");
        EmitFloorResultTransfer(a, Query, restore: true);
        a.Lw(Ra, Sp, ReturnAddress); a.I(9, Sp, Sp, 0x40);
        a.L("view_return");
        a.Ret();
    }

    private static void EmitFloorResultTransfer(Asm a, int stackOffset, bool restore)
    {
        // FloorSearch writes the contact normal, two collision fields, the floor type and the hit height.
        ReadOnlySpan<int> floorQuery = [0x7368, 0x736C, 0x7370, 0x57E4, 0x5808, (int)(FloorFlag & 0xFFFF), 0x6B88];
        a.I(15, Zero, T3, 0x8007);
        for (int i = 0; i < floorQuery.Length; i++)
        {
            int stack = stackOffset + 4 * i;
            if (restore) { a.Lw(T0, Sp, stack); a.Sw(T0, T3, floorQuery[i]); }
            else { a.Lw(T0, T3, floorQuery[i]); a.Sw(T0, Sp, stack); }
        }
    }
}
