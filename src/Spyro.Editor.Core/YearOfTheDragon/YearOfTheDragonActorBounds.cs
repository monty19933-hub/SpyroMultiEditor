using System.Buffers.Binary;
using System.Numerics;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Three height bands approximate a moving model's silhouette in its own axes.
/// The native camera reads these only for actors with a much wider mesh than their hit volume.</summary>
internal static class YearOfTheDragonActorBounds
{
    internal const int Bands = 3, BoxBytes = 6, AnimationBytes = Bands * BoxBytes, HeaderBytes = 4, UnitShift = 6;

    internal static byte[] Build(YearOfTheDragonAreaData area, uint[] shift, int available, int speaker)
    {
        if (available < 2 * HeaderBytes + AnimationBytes) return [];
        var objects = area.Objects.Select(o => o.Class).ToHashSet();
        var models = YearOfTheDragonModels.FromBlock(area.ModelBlock, area.Vram, shift);
        List<(int Class, double Reach, byte[] Bounds)> candidates = [];
        foreach (var model in area.Models)
        {
            if (!model.Animated || model.Class == speaker || !objects.Contains(model.Class)
                || model.Length < 0x18 || model.Count * AnimationBytes + 2 * HeaderBytes > available)
                continue;
            var raw = area.ModelBlock.AsSpan(model.Offset, model.Length);
            int hit = BinaryPrimitives.ReadInt32LittleEndian(raw[0x14..]);
            if (hit <= 0 || hit > raw.Length - 12 || raw[hit + 5] != 3) continue;
            int radius = BinaryPrimitives.ReadUInt16LittleEndian(raw[(hit + 6)..]);
            if (radius == 0) continue;
            try
            {
                var animations = models.Animated(model.Offset);
                double reachSquared = animations.SelectMany(a => a.Frames).SelectMany(pose => pose)
                    .Select(p => (double)p.X * p.X + (double)p.Y * p.Y).DefaultIfEmpty().Max();
                if (reachSquared <= 4.0 * radius * radius) continue;
                var bounds = new byte[HeaderBytes + animations.Count * AnimationBytes];
                BinaryPrimitives.WriteUInt16LittleEndian(bounds, (ushort)model.Class);
                bounds[2] = (byte)animations.Count;
                bool complete = true;
                for (int i = 0; i < animations.Count && complete; i++)
                    complete = WriteBands(animations[i], bounds.AsSpan(HeaderBytes + i * AnimationBytes, AnimationBytes));
                if (complete) candidates.Add((model.Class, reachSquared / ((double)radius * radius), bounds));
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException)
            {
                // A model that the preview cannot decode still uses its in-game hit volume.
            }
        }
        List<byte> result = [];
        foreach (var candidate in candidates.OrderByDescending(c => c.Reach).ThenBy(c => c.Class))
            if (candidate.Bounds.Length <= available - result.Count - HeaderBytes) result.AddRange(candidate.Bounds);
        if (result.Count == 0) return [];
        result.AddRange([0xFF, 0xFF, 0, 0]);
        return [.. result];
    }

    internal static bool ValidTable(ReadOnlySpan<byte> table)
    {
        int at = 0;
        while (at <= table.Length - HeaderBytes)
        {
            int cls = BinaryPrimitives.ReadUInt16LittleEndian(table[at..]);
            int animations = table[at + 2];
            if (cls == 0xFFFF)
                return at > 0 && at + HeaderBytes == table.Length && animations == 0;
            if (animations is < 1 or > 64) return false;
            at += HeaderBytes + animations * AnimationBytes;
        }
        return false;
    }

    internal static bool WriteBands(YotdAnimation animation, Span<byte> bytes)
    {
        if (bytes.Length != AnimationBytes || animation.Frames.Count == 0) return false;
        int count = animation.Frames[0].Length;
        if (animation.Frames.Any(frame => frame.Length != count)) return false;
        var faces = animation.Faces.Where(face => face.Vertices.Length is 3 or 4 &&
            face.Vertices.All(v => v >= 0 && v < count)).Select(face => face.Vertices).ToArray();
        if (faces.Length == 0) return false;
        int[] drawn = [.. faces.SelectMany(f => f).Distinct()];
        float bottom = animation.Frames.Min(frame => -drawn.Max(i => frame[i].Z));
        float top = animation.Frames.Max(frame => -drawn.Min(i => frame[i].Z));
        Span<Vector3> polygon = stackalloc Vector3[4];
        Span<Vector3> above = stackalloc Vector3[6];
        Span<Vector3> slice = stackalloc Vector3[8];
        for (int band = 0; band < Bands; band++)
        {
            float lo = bottom + (top - bottom) * band / Bands;
            float hi = bottom + (top - bottom) * (band + 1) / Bands;
            var min = new Vector3(float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity);
            foreach (var pose in animation.Frames)
                foreach (var face in faces)
                {
                    for (int i = 0; i < face.Length; i++)
                    {
                        var p = pose[face[i]];
                        polygon[i] = new Vector3(p.X, p.Y, -p.Z);
                    }
                    int n = Clip(polygon[..face.Length], above, lo, keepAbove: true);
                    n = Clip(above[..n], slice, hi, keepAbove: false);
                    foreach (var point in slice[..n])
                    {
                        min = Vector3.Min(min, point);
                        max = Vector3.Max(max, point);
                    }
                }
            // Round out and leave half a cell around the renderer's interpolated and far-detail poses.
            for (int axis = 0; axis < 3; axis++)
            {
                if (!float.IsFinite(min[axis])) return false;
                int lower = (int)MathF.Floor((min[axis] - 32) / (1 << UnitShift));
                int upper = (int)MathF.Ceiling((max[axis] + 32) / (1 << UnitShift));
                if (lower < sbyte.MinValue || upper > sbyte.MaxValue) return false;
                bytes[band * BoxBytes + 2 * axis] = unchecked((byte)lower);
                bytes[band * BoxBytes + 2 * axis + 1] = unchecked((byte)upper);
            }
        }
        return true;
    }

    private static int Clip(ReadOnlySpan<Vector3> face, Span<Vector3> slice, float height, bool keepAbove)
    {
        int count = 0;
        for (int i = 0; i < face.Length; i++)
        {
            var a = face[i];
            var b = face[(i + 1) % face.Length];
            bool first = keepAbove ? a.Z >= height : a.Z <= height;
            bool second = keepAbove ? b.Z >= height : b.Z <= height;
            if (first) slice[count++] = a;
            if (first != second) slice[count++] = Vector3.Lerp(a, b, (height - a.Z) / (b.Z - a.Z));
        }
        return count;
    }
}
