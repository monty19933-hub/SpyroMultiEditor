using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Objectives;

/// <summary>Spyro the Dragon applies these frame-specific replacements to the near face table while
/// drawing one object, then restores the original table before drawing the next object.</summary>
internal static class Spyro1HatchTextures
{
    // The largest backup in the original USA levels is Sunny Flight class 0x161, at 964 bytes.
    private const int BackupLimit = 964;
    private const int FrameEntries = 0x24;

    internal readonly record struct Write(int Destination, int Source, int Words);
    internal readonly record struct TextureWrite(int FirstWord, int Source, int Words);

    internal static byte[]? Add(byte[] package, Spyro1Animation animation,
        IReadOnlyList<EggHatchDeparture.FaceTexture>[] textureKeys)
    {
        int header = (int)Word(package, 0x38);
        int data = (int)Word(package, 0x34);
        int near = data + (int)Word(package, header + 0x14);
        int[] offsets = UniversalAssetImport.TextureDescriptorOffsets(package).ToArray();
        int next = 0;
        var descriptors = animation.Faces.Select(face => face.Textured ? offsets[next++] : -1).ToArray();
        var bytes = new MemoryStream();
        bytes.Write(package);
        Span<byte> command = stackalloc byte[4];
        for (int key = 0; key < textureKeys.Length; key++)
        {
            List<(int Destination, byte[] Field, int Start, int Length)> patches = [];
            int backupBytes = 4;
            foreach (var t in textureKeys[key])
            {
                int address = descriptors[t.Face];
                var original = package.AsSpan(address, 12);
                bool a = original[0] != t.U0 || original[1] != t.V0;
                bool b = original[4] != t.U1 || original[5] != t.V1;
                bool c = original[8] != t.U2 || original[9] != t.V2;
                if (!a && !b && !c) continue;

                // Drop unchanged words at either end. Two changed words with a gap fit in
                // one command of the same size as two single-word commands.
                int first = a ? 0 : b ? 4 : 8;
                int length = (c ? 12 : b ? 8 : 4) - first;
                byte[] field = original.ToArray();
                field[0] = t.U0; field[1] = t.V0;
                field[4] = t.U1; field[5] = t.V1;
                field[8] = t.U2; field[9] = t.V2;
                field[10] = t.U2; field[11] = t.V2;
                patches.Add((address - near + first, field, first, length));
                backupBytes += 4 + length;
            }
            if (patches.Count == 0) continue;
            if (backupBytes > BackupLimit) return null;
            int entry = header + FrameEntries + key * 8 + 4;
            int relative = checked((int)(bytes.Length - data) / 4);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.GetBuffer().AsSpan(entry), checked((ushort)relative));
            for (int i = 0; i < patches.Count; i++)
            {
                var (destination, field, first, length) = patches[i];
                uint last = i == patches.Count - 1 ? 0x80000000u : 0u;
                BinaryPrimitives.WriteUInt32LittleEndian(command, last | (uint)(length / 4) << 24 | checked((ushort)destination));
                bytes.Write(command);
                bytes.Write(field.AsSpan(first, length));
            }
        }
        return bytes.Length == package.Length ? package : bytes.ToArray();
    }

    /// <summary>Returns embedded texture fields and their base descriptors. They occupy the same
    /// source rectangle and share its relocation, including any palette or page change.</summary>
    internal static Dictionary<int, List<TextureWrite>> Read(byte[] package, IReadOnlyList<int> descriptors)
    {
        int count = (int)Word(package, 0);
        var bases = descriptors.ToHashSet();
        Dictionary<int, List<TextureWrite>> patches = [];
        for (int animation = 0; animation < count; animation++)
        {
            int header = (int)Word(package, 0x38 + 4 * animation);
            int frames = (ushort)Word(package, header);
            for (int i = 0; i < frames; i++)
                foreach (var (destination, source, words) in Fields(package, animation, i))
                {
                    int descriptor = destination;
                    while (destination - descriptor < 8 && !bases.Contains(descriptor)) descriptor -= 4;
                    int first = (destination - descriptor) / 4;
                    if (first + words > 3 || !bases.Contains(descriptor) ||
                        !InOriginalRegion(package, descriptor, first, source, words))
                        throw new InvalidDataException("The hatchling's animated texture exceeds its source face's texture region.");
                    if (!patches.TryGetValue(descriptor, out var targets)) patches[descriptor] = targets = [];
                    targets.Add(new(first, source, words));
                }
        }
        return patches;
    }

    internal static IEnumerable<Write> Fields(byte[] package, int animation, int key)
    {
        int header = (int)Word(package, 0x38 + 4 * animation);
        int relative = (ushort)Word(package, header + FrameEntries + key * 8 + 4);
        if (relative == 0) yield break;
        int data = (int)Word(package, 0x34);
        int near = data + (int)Word(package, header + 0x14);
        int start = data + 4 * relative;
        for (int offset = start; ; )
        {
            uint command = Word(package, offset);
            int words = (int)(command >> 24) & 0x7F;
            if ((command & 0x00FF0003u) != 0 || words is < 1 or > 3)
                throw new InvalidDataException("The hatchling's animated texture must only replace words within a texture descriptor.");
            int next = offset + 4 + 4 * words;
            if (next - start + 4 > BackupLimit || next > package.Length)
                throw new InvalidDataException("The hatchling's animated texture exceeds the renderer's face backup space.");
            yield return new(near + (ushort)command, offset + 4, words);
            if ((int)command < 0) yield break;
            offset = next;
        }
    }

    private static bool InOriginalRegion(byte[] package, int original, int first, int source, int words)
    {
        var baseField = package.AsSpan(original, 12);
        Span<byte> field = stackalloc byte[12];
        baseField.CopyTo(field);
        package.AsSpan(source, 4 * words).CopyTo(field[(first * 4)..]);
        return baseField.Slice(2, 2).SequenceEqual(field.Slice(2, 2)) &&
            baseField.Slice(6, 2).SequenceEqual(field.Slice(6, 2)) &&
            Within(baseField, field, 0) && Within(baseField, field, 1);

        static bool Within(ReadOnlySpan<byte> original, ReadOnlySpan<byte> field, int coordinate)
        {
            int a = original[coordinate], b = original[coordinate + 4], c = original[coordinate + 8];
            int min = Math.Min(a, Math.Min(b, c)), max = Math.Max(a, Math.Max(b, c));
            for (int i = coordinate; i < field.Length; i += i < 8 ? 4 : 2)
                if (field[i] < min || field[i] > max) return false;
            return true;
        }
    }

    internal static void MoveStream(Span<byte> entry, int shift)
    {
        int offset = BinaryPrimitives.ReadUInt16LittleEndian(entry);
        if (offset != 0)
            BinaryPrimitives.WriteUInt16LittleEndian(entry, checked((ushort)(offset + shift / 4)));
    }

    private static uint Word(ReadOnlySpan<byte> data, int offset) =>
        offset >= 0 && offset <= data.Length - 4 ? BinaryPrimitives.ReadUInt32LittleEndian(data[offset..])
            : throw new InvalidDataException("The hatchling's animated texture lies outside its model.");
}
