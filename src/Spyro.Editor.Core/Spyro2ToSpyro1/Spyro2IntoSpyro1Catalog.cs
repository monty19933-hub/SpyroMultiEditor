using System.Buffers.Binary;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>A Spyro 2 kind that does not come into Spyro the Dragon levels, and why, in words for the owner.</summary>
public sealed record Spyro2IntoSpyro1Refused(string Name, IReadOnlyList<int> Spyro2Classes, string Reason);

/// <summary>Add Object's list of Spyro 2: Ripto's Rage! objects for Spyro the Dragon levels: one catalogue entry per
/// <see cref="Spyro2IntoSpyro1.Kinds"/> kind (the ordinary retail-row entry shape: placing its variant makes a placement
/// with the kind's source key and donor row, which Create BIN imports once the Spyro 2 disc is attached to the source
/// library, <see cref="Spyro2IntoSpyro1.Attach"/>), the kinds that do not come (<see cref="Refused"/>) and the levels a
/// kind cannot go into (<see cref="Refusal"/>). Whether one fits a particular level (memory, texture room) is the
/// ordinary dry run's answer (UniversalMobyCatalogBuilder.DryRun), in its own words.</summary>
public static class Spyro2IntoSpyro1Catalog
{
    public const string SubCategory = "Spyro 2: Ripto's Rage!";

    /// <summary>The catalogue category a kind is listed under (the App's own categories).</summary>
    public static string Category(Spyro2IntoSpyro1Category c) => c switch
    {
        Spyro2IntoSpyro1Category.Gem => "Collectibles",
        Spyro2IntoSpyro1Category.Container => "Interactive",
        Spyro2IntoSpyro1Category.Fodder => "NPCs",
        Spyro2IntoSpyro1Category.Enemy => "Enemies",
        _ => "Props",
    };

    /// <summary>One entry per kind Add Object offers (<see cref="Spyro2IntoSpyro1Kind.Offered"/>). Without the disc every entry carries <see cref="Spyro2IntoSpyro1.NoDisc"/> as its
    /// restriction. With a library the Spyro 2 disc is attached to, sizes are the converted model's and the donor's
    /// code; without, estimates.</summary>
    public static IReadOnlyList<UniversalMobyCatalogEntry> Entries(bool spyro2DiscAvailable, UniversalSourceLibrary? library = null)
    {
        List<UniversalMobyCatalogEntry> entries = [];
        string? restriction = spyro2DiscAvailable ? null : Spyro2IntoSpyro1.NoDisc;
        foreach (var kind in Spyro2IntoSpyro1.Kinds.Where(k => k.Offered))
        {
            int cls = kind.DonorClass, model = 4096, behaviour = 4096, props = 16;
            if (library != null && Spyro2IntoSpyro1.DiscOf(library) != null && spyro2DiscAvailable)
            {
                try
                {
                    var (_, data, overlay) = library.Get(kind.SourceKey);
                    cls = BinaryPrimitives.ReadUInt16LittleEndian(data.Row(kind.DonorRow).AsSpan(0x36));
                    model = data.Package(cls).Length;
                    props = data.CaptureRow(kind.SourceKey, kind.DonorRow).Properties.Length;
                    behaviour = UniversalBehaviorBundleBuilder.BuildPrunedUpdate(overlay, [cls], "e").Bytes;
                }
                catch (Exception e) when (e is InvalidDataException or IOException) { restriction = e.Message; }
            }
            var variant = new UniversalMobyVariant(cls, kind.SourceKey, kind.DonorRow, props, model, behaviour, true, false, true) { RestrictionReason = restriction };
            entries.Add(new(cls, kind.Name, Category(kind.Category), SubCategory, [variant], variant, [kind.SourceKey], restriction, kind.Behaviour)
            { Id = Spyro2IntoSpyro1.KeyPrefix + kind.Id });
            restriction = spyro2DiscAvailable ? null : Spyro2IntoSpyro1.NoDisc;
        }
        return entries;
    }

    /// <summary>Why a kind cannot go into a level (null: it can, as far as the level's kind goes; memory and texture room
    /// are the dry run's). The Spyro 2 kinds take the behaviour of Spyro the Dragon's ground objects, which flight levels
    /// lack.</summary>
    public static string? Refusal(LevelDefinition destination, Spyro2IntoSpyro1Kind kind)
    {
        if (destination.Key.EndsWith("flight", StringComparison.OrdinalIgnoreCase))
            return $"{kind.Name} behaves as one of Spyro the Dragon's ground objects; {destination.DisplayName} is a flight level, where Spyro only flies. Spyro 2 objects have been tried in ground levels only: place it in a ground level.";
        return null;
    }

    /// <summary>Spyro 2 kinds that do not come in, with the reason in words.</summary>
    public static IReadOnlyList<Spyro2IntoSpyro1Refused> Refused { get; } =
    [
        new("Orbs and orb givers", [113, 129],
            "Orbs belong to Spyro 2's challenges and its orb count (scripted per level); the owner chose to leave them for later. Spyro the Dragon has no orbs to count them in."),
        new("Talismans", [],
            "Talismans come with a Spyro 2 level's ending (its own story code), not as an object; left for later with the orbs."),
        new("Zoe and the characters' talking, trading and guiding", [272, 648, 334, 554, 578],
            "Spyro 2's characters talk, trade and guide through Spyro 2's story code (their lines, Moneybags' prices, Zoe's checkpoints and saves), which Spyro the Dragon does not have. Hunter, Elora and Moneybags come in as decoration only; Zoe does not (a fairy that does not save would mislead), nor the other characters yet."),
        new("Portals, the exit vortex and level doors", [426, 459],
            "A Spyro 2 doorway leads to a Spyro 2 level; in Spyro the Dragon use its own portals and vortexes (Level Links)."),
        new("Fish and other water creatures", [95, 415],
            "They live in swimming water, and Spyro the Dragon levels never swim (the owner's rule)."),
        new("Speedway targets, star pads, switches and puzzle pieces", [571, 1026, 1034],
            "They work together with other objects of their Spyro 2 level (a race, a puzzle, a challenge) that do not come with them."),
        new("Bosses (Crush, Gulp, Ripto)", [],
            "A boss is its arena's whole fight (phases, the arena's own effects and the level's ending)."),
    ];
}
