using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

public static partial class NativeSwimming
{
    internal const int CameraBedClearance = 320, CameraSurfaceClearance = 64;

    private const int CameraWaterReach = WaterOverFloor;

    private static void EmitSwimCameraFloor(Asm a)
    {
        const int Point = 0x10, Sample = 0x18, ReturnAddress = 0x1C;

        // The eye can be far behind Spyro. For a different height, check a water column
        // between them before treating the slope at the eye as part of the same pool.
        a.L("swim_camera_floor");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, ReturnAddress);
        a.Sw(A0, Sp, Point); a.Sw(A1, Sp, Point + 4);
        a.Jal("swim_camera_point"); a.Beq(V0, Zero, "swim_camera_floor_return");
        a.Lw(T0, S0, FloorOffset); a.Subu(T1, V0, T0);
        a.I(9, T1, T1, 8); a.I(11, T1, T1, 17); a.Bne(T1, Zero, "swim_camera_floor_return");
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

    private static void EmitCameraClearance(Asm a, bool trackDiveFloor)
    {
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
