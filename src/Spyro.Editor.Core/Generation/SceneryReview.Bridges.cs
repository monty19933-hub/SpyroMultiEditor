namespace Spyro.Editor.Core.Generation;

/// <summary>The bridges of the three games' levels that were looked at one by one (2026-11-30, cut by
/// <see cref="SceneryCutter.Bridges"/> from the user's own discs, drawn from both sides at 360 pixels) and found whole: a
/// deck to walk from end to end, nothing across it. Named as <see cref="SceneryReview.Buildings"/> are (game, level, the
/// foot of the bridge: its deck's middle; the face count). Left out on purpose: covered walkways (Dark Hollow, Twilight
/// Harbor), a gatehouse over its bridge (Doctor Shemp), decks walled at their ends (Metalhead), parts of plazas (Cliff Town's
/// tiled slab), an ice walkway with a frame (Wizard Peak), decks with a pool or a wall hung under them (Spooky Swamp),
/// lava strips and land. Spyro 2's levels gave no bridge to the cut (their rope bridges and decks are welded into the
/// land or are objects).</summary>
internal static partial class SceneryReview
{
    internal static readonly (SceneryGame Game, string Level, int X, int Y, int Faces)[] Bridges =
    [
        (S1, "clifftown", 9004, 3680, 28), // s1:clifftown:r1 the stone hump bridge with its parapet
        (S1, "mistybog", 10435, 7660, 9), // s1:mistybog:r0 the plank boardwalk
        (S3, "Spooky Swamp", 1448, 3163, 16), // s3:12:r0 a plank boardwalk with its kerb
        (S3, "Spooky Swamp", 4507, 4107, 18), // s3:12:r3 a plank boardwalk with its kerb
    ];
}
