using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

internal static class CinematicActorSight
{
    internal const int MeshObstruction = 2;

    /// <summary>Check the active objects' hit volumes along the sightline. Terrain tracing omits these.
    /// Add a margin for the visible mesh around the collision volume, such as a ram's horns.</summary>
    internal static void Emit(NativeCaveAssembler.Block c, string entry, uint activeList, bool sequel = false,
        uint sineTable = 0, ReadOnlySpan<byte> meshBounds = default)
    {
        // a0 eye, a1 focus, a2 hatch actor. Project in units of 16 world coordinates.
        // An object behind the subject is outside the shot; an object around the eye can still block it.
        const int shift = 4, fraction = 12;
        const int dx = 0, dy = 4, dz = 8, length = 12;
        const int margin = 160 >> shift;
        int size = meshBounds.IsEmpty ? 24 : 48;
        c.Label(entry).Addiu("sp", "sp", -size);
        for (int i = 0; i < 12; i += 4)
        {
            c.Lw("t0", i, "a1").Lw("t1", i, "a0").Nop();
            c.Subu("t0", "t0", "t1").Sra("t0", "t0", shift).Sw("t0", i, "sp");
        }

        c.Lw("t0", dx, "sp").Lw("t1", dy, "sp").Nop();
        c.Mult("t0", "t0").Mflo("t2").Mult("t1", "t1").Mflo("t3").Addu("t2", "t2", "t3");
        // The admitted camera distances keep length below this bound; the shift for the
        // projection fraction must never wrap even if the caller's eye is stale.
        c.Beqz("t2", "ActorSightClear").Srl("t3", "t2", 20).Bnez("t3", "ActorSightClear").Sw("t2", length, "sp");
        const int activeSlots = 256;
        c.La("t6", activeList).Addiu("t7", "t6", activeSlots * 4);

        c.Label("ActorSightNext").Beq("t6", "t7", "ActorSightClear").Nop();
        c.Lw("v1", 0, "t6").Addiu("t6", "t6", 4).Beqz("v1", "ActorSightClear").Srl("t0", "v1", 23);
        c.Li("t1", 0x100).Bne("t0", "t1", "ActorSightNext").Andi("t0", "v1", 3);
        c.Bnez("t0", "ActorSightNext").Nop().Beq("v1", "a2", "ActorSightNext").Lw("a1", 8, "v1");
        c.Lbu("t0", 0x48, "v1").Lbu("t1", sequel ? 0x4C : 0x4A, "v1").Sltiu("t0", "t0", 0x80);
        c.Beqz("t0", "ActorSightNext").Srl("t2", "a1", 23).Beqz("t1", "ActorSightNext").Li("t3", 0x100);
        c.Bne("t2", "t3", "ActorSightNext").Andi("t2", "a1", 1).Bnez("t2", "ActorSightNext").Nop();
        if (sequel)
        {
            // Both sequels use type 3 for a capsule, with signed lower and upper
            // centres in the same units as the radius. Other shapes have different fields.
            c.Lbu("t3", 5, "a1").Li("t0", 3).Bne("t3", "t0", "ActorSightNext").Nop();
        }
        if (!meshBounds.IsEmpty) c.B("ActorMeshFind").Nop().Label("ActorSightCapsule");
        c.Lhu("a3", 6, "a1").Lw("t0", 0x0C, "v1").Beqz("a3", "ActorSightNext").Lw("t1", 0, "a0");
        c.Lw("t8", 0x10, "v1").Lw("t9", 4, "a0").Subu("t0", "t0", "t1").Sra("t0", "t0", shift);
        c.Subu("t1", "t8", "t9").Sra("t1", "t1", shift);
        c.Lw("t4", dx, "sp").Lw("t5", dy, "sp").Lw("t2", length, "sp");
        c.Mult("t4", "t0").Mflo("t8").Mult("t5", "t1").Mflo("t9").Addu("t8", "t8", "t9");
        c.Sra("t9", "t8", 31).Bnez("t9", "ActorSightProject").Move("t9", "zero");
        c.Sltu("t3", "t8", "t2").Beqz("t3", "ActorSightNext").Nop();
        c.Sll("t8", "t8", fraction).Divu("t8", "t2").Mflo("t9");
        c.Label("ActorSightProject").Mult("t4", "t9").Mflo("t4").Mult("t5", "t9").Mflo("t5");
        c.Sra("t4", "t4", fraction).Sra("t5", "t5", fraction).Subu("t0", "t0", "t4").Subu("t1", "t1", "t5");
        c.Mult("t0", "t0").Mflo("t2").Mult("t1", "t1").Mflo("t3").Addu("t2", "t2", "t3");
        c.Srl("t3", "a3", shift).Addiu("t3", "t3", margin).Mult("t3", "t3").Mflo("t3");
        c.Sltu("t2", "t2", "t3").Beqz("t2", "ActorSightNext").Lw("t0", dz, "sp");
        c.Lw("t1", 0x14, "v1").Lw("t4", 8, "a0").Mult("t0", "t9").Mflo("t0");
        c.Subu("t1", "t1", "t4").Sra("t1", "t1", shift).Sra("t0", "t0", fraction).Subu("t0", "t0", "t1");
        if (sequel)
        {
            c.Lh("t1", 8, "a1").Lh("t2", 10, "a1").Nop();
            c.Sra("t1", "t1", shift).Sra("t2", "t2", shift);
            c.Subu("t0", "t0", "t1").Srl("t3", "a3", shift).Addiu("t3", "t3", margin).Addu("t0", "t0", "t3");
            c.Subu("t1", "t2", "t1").Sll("t3", "t3", 1).Addu("t1", "t1", "t3");
        }
        else
            c.Lhu("t1", 0, "a1").Addiu("t0", "t0", margin).Srl("t1", "t1", shift).Addiu("t1", "t1", margin * 2);
        c.Sltu("t0", "t0", "t1").Beqz("t0", "ActorSightNext").Nop();
        c.B("ActorSightReturn").Li("v0", 1);
        c.Label("ActorSightClear").Move("v0", "zero");
        c.Label("ActorSightReturn").Jr("ra").Addiu("sp", "sp", size);
        if (!meshBounds.IsEmpty) EmitMesh(c, sineTable, shift, fraction);
    }

    private static void EmitMesh(NativeCaveAssembler.Block c, uint sineTable, int shift, int fraction)
    {
        const int coords = 16, end = coords + 24, bandEnd = end;
        const int stride = YearOfTheDragonActorBounds.AnimationBytes;
        const int header = YearOfTheDragonActorBounds.HeaderBytes, box = YearOfTheDragonActorBounds.BoxBytes;
        const int boxShift = YearOfTheDragonActorBounds.UnitShift;
        // The preview model's yaw is the native moby's heading. Actors rotating about another axis
        // keep the capsule path because this table describes an upright local silhouette.
        c.Label("ActorMeshFind").Lhu("t0", 0x44, "v1").Lhu("t1", 0x36, "v1");
        c.Bnez("t0", "ActorSightCapsule").LuiHi("a3", "ActorMeshBounds");
        c.LoLoad(0x09, "a3", "a3", "ActorMeshBounds").Li("t4", 0xFFFF);
        c.Label("ActorMeshClass").Lhu("t2", 0, "a3").Lbu("t3", 2, "a3");
        c.Beq("t2", "t4", "ActorSightCapsule").Nop();
        c.Beq("t1", "t2", "ActorMeshAnimation").Sll("t0", "t3", 4);
        c.Sll("t2", "t3", 1).Addu("t0", "t0", "t2").Addu("a3", "a3", "t0");
        c.B("ActorMeshClass").Addiu("a3", "a3", header);

        c.Label("ActorMeshAnimation").Lbu("t0", 0x3C, "v1").Lbu("t2", 0x46, "v1");
        c.Sltu("t3", "t0", "t3").Beqz("t3", "ActorSightCapsule").Sll("t2", "t2", 1);
        c.Sll("t3", "t0", 4).Sll("t0", "t0", 1).Addu("t0", "t0", "t3");
        c.Addu("a3", "a3", "t0").Addiu("t8", "a3", header).Addiu("t3", "t8", stride).Sw("t3", bandEnd, "sp");
        c.LuiHi("t3", sineTable).Addu("t3", "t3", "t2");
        c.LoLoad(0x21, "t2", "t3", sineTable + 128).LoLoad(0x21, "t3", "t3", sineTable);
        for (int axis = 0; axis < 3; axis++)
        {
            int at = 4 * axis;
            c.Lw("t0", at, "a0").Lw("t1", 0x0C + at, "v1").Lw("t4", at, "sp");
            c.Subu("t0", "t0", "t1").Sra("t0", "t0", shift).Addu("t4", "t4", "t0");
            c.Sw("t0", coords + 2 * at, "sp").Sw("t4", coords + 2 * at + 4, "sp");
        }
        for (int point = 0; point <= 4; point += 4)
        {
            c.Lw("t0", coords + point, "sp").Lw("t1", coords + 8 + point, "sp");
            c.Mult("t0", "t2").Mflo("t4").Nop().Nop().Mult("t1", "t3").Mflo("t5");
            c.Addu("t4", "t4", "t5").Sra("t4", "t4", 12).Mult("t1", "t2").Mflo("t5");
            c.Sw("t4", coords + point, "sp").Nop().Mult("t0", "t3").Mflo("t4");
            c.Subu("t5", "t5", "t4").Sra("t5", "t5", 12).Sw("t5", coords + 8 + point, "sp");
        }

        // Intersect the finite sightline with each band. Clip a shared Q12 interval on x, y and z.
        // Reverse negative axes first so every division uses an unsigned distance within the segment.
        c.Label("ActorMeshBand").Addiu("v0", "sp", coords).Move("a3", "t8").Move("t4", "zero").Li("t5", 1 << fraction);
        c.Label("ActorMeshAxis").Lw("t0", 0, "v0").Lw("t1", 4, "v0").Lb("t2", 0, "a3").Lb("t3", 1, "a3");
        c.Subu("t1", "t1", "t0").Sll("t2", "t2", boxShift - shift).Sll("t3", "t3", boxShift - shift);
        c.Sra("t9", "t1", 31).Bnez("t9", "ActorMeshReverse").Nop();
        c.Subu("t2", "t2", "t0").B("ActorMeshClip").Subu("t3", "t3", "t0");
        c.Label("ActorMeshReverse").Subu("t1", "zero", "t1").Subu("t9", "t0", "t3");
        c.Subu("t3", "t0", "t2").Move("t2", "t9");
        c.Label("ActorMeshClip").Sra("t0", "t3", 31).Bnez("t0", "ActorMeshMiss").YSlt("t0", "t1", "t2");
        c.Bnez("t0", "ActorMeshMiss").YSlt("t0", "zero", "t2");
        c.Beqz("t0", "ActorMeshFar").Sll("t2", "t2", fraction);
        c.Divu("t2", "t1").Mflo("t2").Sltu("t0", "t4", "t2");
        c.Beqz("t0", "ActorMeshFar").Nop().Move("t4", "t2");
        c.Label("ActorMeshFar").Sltu("t0", "t3", "t1").Beqz("t0", "ActorMeshAxisDone").Sll("t3", "t3", fraction);
        c.Addu("t3", "t3", "t1").Addiu("t3", "t3", -1).Divu("t3", "t1").Mflo("t3");
        c.Sltu("t0", "t3", "t5").Beqz("t0", "ActorMeshAxisDone").Nop().Move("t5", "t3");
        c.Label("ActorMeshAxisDone").Sltu("t0", "t5", "t4").Bnez("t0", "ActorMeshMiss").Addiu("v0", "v0", 8);
        c.Addiu("t9", "sp", end).Bne("v0", "t9", "ActorMeshAxis").Addiu("a3", "a3", 2);
        c.B("ActorSightReturn").Li("v0", MeshObstruction);
        c.Label("ActorMeshMiss").Lw("t0", bandEnd, "sp").Addiu("t8", "t8", box);
        c.Bne("t8", "t0", "ActorMeshBand").Nop().B("ActorSightCapsule").Nop();
    }
}
