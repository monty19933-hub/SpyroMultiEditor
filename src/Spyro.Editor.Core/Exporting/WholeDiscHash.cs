using System.Buffers;
using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Spyro.Editor.Core.Exporting;

/// <summary>
/// The SHA-256 of a whole disc image, for the checks that a disc is the unchanged original. The image is read in full
/// once; asked again, it is read again only when the file is another one or has changed since (its length or its times,
/// taken from the open file itself). A game made of new levels asks some two thousand times: reading 660 MB each time was
/// nearly all of Create BIN's work.
/// </summary>
public static class WholeDiscHash
{
    /// <summary>What tells one image file, unchanged, from another: where it is, its length and its times.</summary>
    internal readonly record struct Key(string Path, long Length, long Written, long Created);
    private static readonly ConcurrentDictionary<Key, string> Known = new();
    /// <summary>How many images were read in full so far (tests).</summary>
    internal static int Readings;

    /// <summary>The image's SHA-256 in lower-case hex. The stream is left at its end, as a full reading leaves it.</summary>
    public static string Of(FileStream image)
    {
        var key = KeyOf(image);
        if (!Known.TryGetValue(key, out string? hash))
        {
            image.Position = 0;
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(1 << 20);
            try { for (int n; (n = image.Read(buffer, 0, 1 << 20)) > 0;) sha.AppendData(buffer, 0, n); }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
            hash = Keep(image, key, sha);
        }
        image.Position = image.Length;
        return hash;
    }

    /// <summary><see cref="Of"/>, reading without holding the caller's thread.</summary>
    public static async Task<string> OfAsync(FileStream image, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var key = KeyOf(image);
        if (!Known.TryGetValue(key, out string? hash))
        {
            image.Position = 0;
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(1 << 20);
            try { for (int n; (n = await image.ReadAsync(buffer.AsMemory(0, 1 << 20), token)) > 0;) sha.AppendData(buffer, 0, n); }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
            hash = Keep(image, key, sha);
        }
        image.Position = image.Length;
        return hash;
    }

    private static string Keep(FileStream image, Key before, IncrementalHash sha)
    {
        Interlocked.Increment(ref Readings);
        string hash = Convert.ToHexStringLower(sha.GetHashAndReset());
        // A file that changed while it was read is not remembered.
        if (KeyOf(image) == before) Known[before] = hash;
        return hash;
    }

    internal static Key KeyOf(FileStream image) => new(Path.GetFullPath(image.Name), image.Length,
        File.GetLastWriteTimeUtc(image.SafeFileHandle).Ticks, File.GetCreationTimeUtc(image.SafeFileHandle).Ticks);
}
