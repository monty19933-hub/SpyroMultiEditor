using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

public static partial class NativeSwimming
{
    /// <summary>Allocate the colour cache for the final terrain and material kinds,
    /// up to the same limit as the renderer. An unfamiliar layout keeps the full cache.</summary>
    internal static int SwimShimmerSlots(byte[] levelData, byte[]? kinds)
    {
        var materials = kinds.AsSpan(0, Math.Min(kinds?.Length ?? 0, Materials));
        if (materials.IndexOfAnyExcept((byte)0) < 0) return 0;
        if (levelData.Length < 80) return MaxShimmer;
        var files = new UniversalLevelData(levelData).Subfiles();
        if (files.Count < 2) return MaxShimmer;
        var (start, length) = files[1];
        if (start < 0 || length < 12 || start > levelData.Length - length) return MaxShimmer;
        var model = levelData.AsSpan(start, length);
        int textureBytes = BinaryPrimitives.ReadInt32LittleEndian(model);
        if (textureBytes < 4 || textureBytes > model.Length - 8) return MaxShimmer;
        var environment = model[textureBytes..];
        int environmentBytes = BinaryPrimitives.ReadInt32LittleEndian(environment);
        int count = BinaryPrimitives.ReadInt32LittleEndian(environment[4..]);
        if (environmentBytes < 8 || environmentBytes > environment.Length || count < 0 || count > (environmentBytes - 8) / 4)
            return MaxShimmer;
        environment = environment[..environmentBytes];
        HashSet<int> colours = [];
        for (int i = 0; i < count; i++)
        {
            int relative = BinaryPrimitives.ReadInt32LittleEndian(environment[(8 + 4 * i)..]);
            if (relative < 0 || relative > environment.Length - 32) return MaxShimmer;
            int at = 4 + relative;
            var sector = environment[at..];
            // The same packed near arrays that the native shimmer pass walks.
            int near = 28 + 4 * (sector[16] + sector[17]) + 8 * sector[18];
            int coloursAt = near + 4 * sector[20];
            int colourCount = sector[21], faceCount = sector[22];
            int faces = coloursAt + 8 * colourCount;
            if (near != 28 + 4 * sector[23] || faces + 16 * faceCount > sector.Length) return MaxShimmer;
            for (int face = 0; face < faceCount; face++)
            {
                var record = sector.Slice(faces + 16 * face, 16);
                int material = record[8] & 127;
                if (record[8] == 255 || material >= materials.Length || materials[material] == 0) continue;
                foreach (byte colour in record[4..8])
                {
                    if (colour >= colourCount) return MaxShimmer;
                    int position = at + coloursAt + 4 * colour;
                    colours.Add(position);
                    colours.Add(position + 4 * colourCount);
                }
                if (colours.Count >= MaxShimmer) return MaxShimmer;
            }
        }
        return colours.Count;
    }
}
