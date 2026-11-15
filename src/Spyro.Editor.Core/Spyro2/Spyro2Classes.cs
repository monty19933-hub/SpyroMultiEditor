using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What a Spyro 2 object class is, for colouring and labelling its marker.</summary>
public enum Spyro2ClassCategory { Gem, Orb, Talisman, Container, Fodder, Enemy, Npc, Portal, Other }

/// <summary>A named Spyro 2 object class: its id (the object record's +0x36), name, category and the evidence for the
/// name (what was measured or seen).</summary>
public sealed record Spyro2Class(int Id, string Name, Spyro2ClassCategory Category, string Evidence)
{
    /// <summary>False for a class the catalog does not name ("Object 0xNNN").</summary>
    public bool Known => Evidence.Length > 0;
}

/// <summary>Names for Spyro 2: Ripto's Rage! (USA) object classes, by evidence. Classes the catalog does not name are
/// "Object 0xNNN" in <see cref="Spyro2ClassCategory.Other"/>.</summary>
public static class Spyro2Classes
{
    private const Spyro2ClassCategory Gem = Spyro2ClassCategory.Gem, Container = Spyro2ClassCategory.Container;

    /// <summary>Evidence for the gem classes: every level's in-game total is 400 gems (10,000 in the 25 levels that
    /// have gems); in the 21 ground levels the object records' gem values (+0x50) of these classes add up to exactly 400.</summary>
    public const string GemTotalsEvidence = "gem values at +0x50 of these classes add up to the game's 400 in all 21 ground levels with gems";

    private static readonly Spyro2Class[] Catalog =
    [
        new(1, "Gem", Gem, "loose gem: +0x50 is its value (1, 2, 5, 10, 25); " + GemTotalsEvidence),
        new(128, "Gem holder 0x080", Container, "+0x50 holds a gem value; " + GemTotalsEvidence),
        new(200, "Gem holder 0x0C8", Container, "+0x50 holds a gem value; " + GemTotalsEvidence),
        new(201, "Gem holder 0x0C9", Container, "+0x50 holds a gem value; " + GemTotalsEvidence),
        new(207, "Gem holder 0x0CF", Container, "+0x50 holds a gem value (255: none); " + GemTotalsEvidence),
        new(208, "Gem holder 0x0D0", Container, "+0x50 holds a gem value (255: none); " + GemTotalsEvidence),
        new(209, "Gem holder 0x0D1", Container, "+0x50 holds a gem value; " + GemTotalsEvidence),
        new(680, "Gem holder 0x2A8", Container, "+0x50 holds a gem value (Winter Tundra only); " + GemTotalsEvidence),
    ];

    private static readonly Dictionary<int, Spyro2Class> ById = Catalog.ToDictionary(c => c.Id);
    private static readonly HashSet<int> GemHolders = [1, 128, 200, 201, 207, 208, 209, 680];

    /// <summary>The named classes.</summary>
    public static IReadOnlyList<Spyro2Class> All => Catalog;

    /// <summary>The class's entry ("Object 0xNNN", <see cref="Spyro2ClassCategory.Other"/>, no evidence, when unnamed).</summary>
    public static Spyro2Class Find(int id) => ById.TryGetValue(id, out var c) ? c : new(id, $"Object 0x{id:X3}", Spyro2ClassCategory.Other, "");

    /// <summary>True for a class whose +0x50 byte is a gem value (a loose gem or a gem holder).</summary>
    public static bool IsGemHolder(int id) => GemHolders.Contains(id);

    /// <summary>A gem value's colour name (1 red, 2 green, 5 blue, 10 gold, 25 pink), null for other values.</summary>
    public static string? GemColour(int value) => value switch { 1 => "red", 2 => "green", 5 => "blue", 10 => "gold", 25 => "pink", _ => null };

    /// <summary>An object's marker label: its class name, a gem's colour and value, a holder's gems.</summary>
    public static string Label(Spyro2Object o)
    {
        var c = Find(o.Class);
        if (o.Class == 1 && GemColour(o.Byte50) is { } colour) return $"{char.ToUpperInvariant(colour[0])}{colour[1..]} gem ({o.Byte50})";
        return o.Gems > 0 ? $"{c.Name} ({o.Gems} gems)" : c.Name;
    }

    /// <summary>A marker colour per category (a gem in its own colour).</summary>
    public static ColorRgba Colour(Spyro2Object o)
    {
        if (o.Class == 1)
            return o.Byte50 switch
            {
                1 => new(220, 40, 40), 2 => new(40, 200, 60), 5 => new(60, 110, 240), 10 => new(240, 200, 40), 25 => new(230, 90, 220), _ => new(200, 200, 200),
            };
        return Find(o.Class).Category switch
        {
            Spyro2ClassCategory.Gem => new(240, 200, 40),
            Spyro2ClassCategory.Orb => new(250, 140, 30),
            Spyro2ClassCategory.Talisman => new(250, 230, 120),
            Spyro2ClassCategory.Container => new(170, 120, 70),
            Spyro2ClassCategory.Fodder => new(130, 220, 230),
            Spyro2ClassCategory.Enemy => new(230, 60, 60),
            Spyro2ClassCategory.Npc => new(90, 160, 250),
            Spyro2ClassCategory.Portal => new(180, 110, 250),
            _ => new(160, 160, 160),
        };
    }
}
