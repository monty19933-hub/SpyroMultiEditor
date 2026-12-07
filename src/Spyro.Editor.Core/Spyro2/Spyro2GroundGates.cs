using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Moneybags' gates that are pieces of his level's own ground (measured on the USA disc, 2026-11-22): what he sells
/// is the price his own data names (word 0, byte 1 &amp; 0x7F: the row of the price table at 0x80064670; the payment code
/// 0x8003A6C0 compares it with the gems in hand and lowers them). Six of his twelve prices open a piece of ground: Glimmer's
/// bridge, Summer Forest's wall before Aquaria Towers' doorway, Aquaria Towers' submarine past the metal sharks, Autumn
/// Plains' bridge to the little castle, Crystal Glacier's bridge and Magma Cone's elevator. A new ground has none of those
/// pieces (what lay behind them is open), so Moneybags would take the gems for nothing: on a new ground he is taken out
/// (parked out of the way, as the objects that move pieces of the old ground are). The others (swimming, climbing, the
/// headbash, the portals to Zephyr and the speedways) give something that stays on a new ground and are kept.</summary>
public static class Spyro2GroundGates
{
    /// <summary>Moneybags' classes: Summer Forest's, Autumn Plains' and Winter Tundra's (119), Glimmer's (544), Aquaria
    /// Towers' (329), Crystal Glacier's (174), Magma Cone's (254).</summary>
    public static readonly IReadOnlySet<int> MoneybagsClasses = new HashSet<int> { 119, 544, 329, 174, 254 };

    /// <summary>A gate of ground Moneybags sells: his price row, the level (index), the gate in words, the progression
    /// map's cost id (Logic/Data/spyro2.logic.json) and what lies behind it.</summary>
    public sealed record Gate(int Price, int Level, string Name, string Cost, string Behind, int Gems, string Piece);

    public static readonly IReadOnlyList<Gate> OfGround =
    [
        new(0, 11, "Crystal Glacier's bridge", "crystalglacier.moneybags.bridge", "the far side of the chasm", 200, "bridge"),
        new(1, 5, "the shark-proof submarine", "aquariatowers.moneybags.sub", "the towers past the metal sharks", 100, "shark tunnel"),
        new(2, 17, "Magma Cone's elevator", "magmacone.moneybags.elevator", "the volcano", 200, "elevator"),
        new(3, 1, "Glimmer's bridge", "glimmer.moneybags.bridge", "Glimmer past the bridge (the Gemcutters, the way out)", 100, "bridge"),
        new(7, 0, "the wall before Aquaria Towers' doorway", "summerforest.moneybags.wall", "Aquaria Towers' doorway", 400, "wall"),
        new(11, 9, "the bridge to the little castle", "autumnplains.moneybags.castle", "Shady Oasis' doorway", 400, "bridge"),
    ];

    /// <summary>The gate of ground a price row opens, or null.</summary>
    public static Gate? OfPrice(int price) => OfGround.FirstOrDefault(g => g.Price == price);

    /// <summary>The price row a Moneybags sells (his own data's first word, byte 1 &amp; 0x7F), or null for anyone else.</summary>
    public static int? PriceOf(Spyro2Object o, ReadOnlySpan<byte> logic)
    {
        if (!MoneybagsClasses.Contains(o.Class)) return null;
        long at = o.PropertiesOffset;
        if (at <= 0 || at + 4 > logic.Length) return null;
        return (int)((BinaryPrimitives.ReadUInt32LittleEndian(logic[(int)at..]) >> 8) & 0x7F);
    }

    /// <summary>The level's Moneybags who sell a gate of its ground (taken out on a new ground), with the gate.</summary>
    public static IReadOnlyList<(Spyro2Object Seller, Gate Gate)> Sellers(Spyro2LevelData data, ReadOnlySpan<byte> logic)
    {
        List<(Spyro2Object, Gate)> found = [];
        foreach (var o in data.Objects)
            if (!o.Removed && PriceOf(o, logic) is int price && OfPrice(price) is { } gate && gate.Level == data.Level.TemplateIndex) found.Add((o, gate));
        return found;
    }

    /// <summary>The words a new ground's report says for a Moneybags taken out.</summary>
    public static string Note(Gate gate) =>
        $"Moneybags, who sells {gate.Name} for {gate.Gems:N0} gems, was taken out: the new ground has no such {gate.Piece}, so he would take the gems for nothing ({gate.Behind} is open).";
}
