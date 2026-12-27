using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>A program of the editor's added after a level's own code (at its copy buffer, which moves past it) that takes the level's
/// update over, as Spyro's look and Sparx's treasure finder do. It keeps what the game finds through the update binding: the sign
/// marker 12 bytes before it, and the save map's head at it (<see cref="NativeMobySaveMap.Head"/>).</summary>
public static class NativeLevelProgram
{
    /// <summary>The level's code with the program after it: the new overlay, what the update binding is to point at and the new copy
    /// buffer. <paramref name="code"/> gets the program's address (8-aligned) and returns its bytes and entry.</summary>
    public static (byte[] Overlay, uint Update, uint CopyBuffer) Lay(byte[] overlay, uint update, uint copy, Func<uint, (byte[] Bytes, uint Entry)> code)
    {
        if (update < UniversalOverlay.Base || update >= copy || copy - UniversalOverlay.Base > overlay.Length)
            throw new InvalidDataException("The level's own code is not laid out as Create BIN makes it.");
        int oldUpdate = checked((int)(update - UniversalOverlay.Base));
        bool signs = oldUpdate >= 12 && BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(oldUpdate - 12)) == UniversalSpecialBehaviors.SignHookMarker;
        // The code: 8-aligned, after the sign marker when the level's update carries one, and after the map's head when the
        // level's rows are saved through a map.
        uint? leaf = NativeMobySaveMap.Leaf(overlay, update);
        uint prefix = (copy + 7) & ~7u, start = signs ? prefix + 16 : prefix, at = leaf == null ? start : start + NativeMobySaveMap.HeadBytes;
        var (program, entry) = code(at);
        uint newCopy = (uint)((at + program.Length + 15) & ~15);
        byte[] bytes = new byte[UniversalLevelData.Align(checked((int)(newCopy - UniversalOverlay.Base)), 0x800)];
        overlay.AsSpan(0, checked((int)(copy - UniversalOverlay.Base))).CopyTo(bytes);
        if (signs) overlay.AsSpan(oldUpdate - 12, 12).CopyTo(bytes.AsSpan(checked((int)(start - 12 - UniversalOverlay.Base))));
        program.CopyTo(bytes, checked((int)(at - UniversalOverlay.Base)));
        if (leaf is { } mapLeaf) NativeMobySaveMap.Head(start, entry, mapLeaf).CopyTo(bytes, checked((int)(start - UniversalOverlay.Base)));
        return (bytes, leaf == null ? entry : start, newCopy);
    }
}
