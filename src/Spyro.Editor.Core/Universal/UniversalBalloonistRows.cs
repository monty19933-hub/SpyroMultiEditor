using System.Buffers.Binary;

namespace Spyro.Editor.Core.Universal;

/// <summary>Every homeworld's balloonist (classes 0xBB-0xC0, Artisans' to Gnasty's World's) names his balloon (class
/// 0x1A0) by row number in his only property word; when the player chooses to travel, that row is the balloon that flies.
/// Copied together, the word follows the balloon to its new row (UniversalIndexedRows); without the balloon the
/// balloonist would fly some other object, and a level without any balloon cannot be landed in (the arriving balloon is
/// drawn with the landing level's own balloon: NativeBalloonTravel.BalloonRefusal).</summary>
public static class UniversalBalloonistRows
{
    public const int BalloonistClass = 0xBB, LastBalloonistClass = 0xC0, BalloonClass = 0x1A0;

    /// <summary>True for the six balloonists' classes.</summary>
    public static bool IsBalloonist(int classId) => classId is >= BalloonistClass and <= LastBalloonistClass;

    public static UniversalRowTemplate Capture(UniversalLevelData data, UniversalRowTemplate template)
    {
        if (!IsBalloonist(template.ClassId) || template.SourceRowIndices.Count > 0) return template;
        if (template.Properties.Length < 4 || template.InternalPointers.Any(p => p.Offset == 0) || template.ExternalRowPointers.Any(p => p.Offset == 0))
            throw new InvalidDataException("A balloonist's balloon is not where the game keeps it.");
        int row = BinaryPrimitives.ReadInt32LittleEndian(template.Properties);
        if (row < 0 || row >= data.Scene().RowCount || BinaryPrimitives.ReadUInt16LittleEndian(data.Row(row).AsSpan(0x36)) != BalloonClass)
            throw new InvalidDataException("A balloonist's balloon is not where the game keeps it.");
        return template with { SourceRowIndices = [new(0, row, BalloonClass)] };
    }
}
