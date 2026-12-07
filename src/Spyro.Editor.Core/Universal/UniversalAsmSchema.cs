using System.Security.Cryptography;
using System.Text.Json;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Universal;

/// <summary>Assembly schemas kept without the games' code. A schema item copied from a level's own routine names where
/// it came from (its Orig or SourcePc address) instead of carrying the word: the word is read from that level's overlay,
/// which the editor reads from the user's disc. A schema that only checks a built part keeps its hash
/// (<see cref="Hash(UniversalAsmPart)"/>).</summary>
internal static class UniversalAsmSchema
{
    private const string MagicOverlaySha256 = "98e135e18876ea094ca9484b33cfb38438e2b99b72ee4d6d66e907722c744a1d";
    private const string MagicOwnerSha256 = "5b3a08e6e35563dd697d6017c38d294aa21c66fcaa0011ac3c5babea46f6db4c";
    private const ulong MagicOwnerHash = 0x990F0EBF84334F84UL;

    private sealed record Item(uint? Word, UniversalFix Fix, uint? Orig, string? Label, uint? SourcePc = null,
        bool ClassReadOwned = false, string? From = null);
    private sealed record Owner(IReadOnlyList<Item> Items, IReadOnlyDictionary<string, IReadOnlyList<uint>> Tables,
        bool LenientTables = false);

    private static void Require(bool ok, string why)
    { if (!ok) throw new InvalidDataException("Magic owner schema: " + why); }

    /// <summary>The five parts of the Magic Crafters druid pair's owner (source wrappers, native replay, the copied
    /// source update, its init replay and the owned native wrappers), with every copied word read from Magic Crafters'
    /// own overlay <paramref name="source"/> and the owned wrappers built for the usual 1,024-byte cache.</summary>
    internal static UniversalAsmPart[] MagicPairOwner(UniversalOverlay source)
    {
        Require(Convert.ToHexStringLower(SHA256.HashData(source.Bytes)) == MagicOverlaySha256,
            "Magic Crafters' own unchanged overlay is needed (read from your Spyro the Dragon disc)");
        using var input = typeof(UniversalAsmSchema).Assembly.GetManifestResourceStream("Spyro.Editor.Core.Universal.MagicPairAssemblyOwner.json")
            ?? throw new InvalidDataException("Missing authenticated Magic owner schema");
        using var buffer = new MemoryStream(); input.CopyTo(buffer); var bytes = buffer.ToArray();
        Require(Convert.ToHexStringLower(SHA256.HashData(bytes)) == MagicOwnerSha256, "complete immutable owner schema changed");
        var owners = JsonSerializer.Deserialize<Owner[]>(bytes) ?? throw new InvalidDataException("Invalid Magic owner schema");
        Require(owners.Length == 5 && owners[4].Items.Count == 0, "common behavior packet cardinality changed");
        var parts = new UniversalAsmPart[owners.Length];
        for (int p = 0; p < owners.Length; p++)
        {
            var part = parts[p] = new UniversalAsmPart { LenientTables = owners[p].LenientTables };
            foreach (var item in owners[p].Items)
            {
                uint? word = item.From switch
                {
                    null => item.Word,
                    "Orig" when item.Word == null && item.Orig is uint at => source.Word(at),
                    "SourcePc" when item.Word == null && item.SourcePc is uint pc => source.Word(pc),
                    _ => throw new InvalidDataException("Magic owner schema: an item names no source word")
                };
                part.Items.Add(new(word, item.Fix, item.Orig, item.Label, item.SourcePc, item.ClassReadOwned));
            }
            foreach (var table in owners[p].Tables) part.Tables.Add(table.Key, table.Value);
        }
        parts[4] = UniversalMagicPairCollisionShadow.BuildOwnedWrappers(UniversalMagicPairCollisionShadow.ShadowBytes);
        Require(Hash(parts) == MagicOwnerHash, "complete source/init/replay/argument/label/incoming/table schema changed");
        return parts;
    }

    /// <summary>FNV-1a 64 over every item (word, fix, origin, label, producer, class-read flag) and every table of
    /// <paramref name="part"/>, tables in key order.</summary>
    internal static ulong Hash(UniversalAsmPart part)
    {
        ulong h = 14695981039346656037UL;
        Add(ref h, part);
        return h;
    }

    /// <summary>As <see cref="Hash(UniversalAsmPart)"/> over several parts in order, with each part's lenient-table flag.</summary>
    internal static ulong Hash(IReadOnlyList<UniversalAsmPart> parts)
    {
        ulong h = 14695981039346656037UL;
        Add(ref h, (uint)parts.Count);
        foreach (var part in parts) { Add(ref h, part.LenientTables ? 1u : 0u); Add(ref h, part); }
        return h;
    }

    private static void Add(ref ulong h, UniversalAsmPart part)
    {
        Add(ref h, (uint)part.Items.Count);
        foreach (var item in part.Items)
        {
            Add(ref h, item.Word); Add(ref h, (uint)item.Fix.Kind); Add(ref h, item.Fix.Orig); Add(ref h, item.Fix.Label);
            Add(ref h, item.Orig); Add(ref h, item.Label); Add(ref h, item.SourcePc); Add(ref h, item.ClassReadOwned ? 1u : 0u);
        }
        Add(ref h, (uint)part.Tables.Count);
        foreach (var table in part.Tables.OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            Add(ref h, table.Key); Add(ref h, (uint)table.Value.Count);
            foreach (uint value in table.Value) Add(ref h, value);
        }
    }

    private static void Add(ref ulong h, uint value)
    {
        for (int k = 0; k < 32; k += 8) { h ^= (byte)(value >> k); h *= 1099511628211UL; }
    }

    private static void Add(ref ulong h, uint? value)
    {
        Add(ref h, value.HasValue ? 1u : 0u); Add(ref h, value ?? 0);
    }

    private static void Add(ref ulong h, string? text)
    {
        if (text == null) { Add(ref h, uint.MaxValue); return; }
        Add(ref h, (uint)text.Length);
        foreach (char c in text) Add(ref h, (uint)c);
    }
}
