namespace Spyro.Editor.Core.Exporting;

/// <summary>Something Create BIN refused that the editor can put right by itself: the status bar's Fix It For Me. A
/// refusal carries its repair with it (<see cref="Refusal"/>) and still reads like any other: its message says what to do
/// by hand.</summary>
public abstract record ExportRepair
{
    /// <summary>The new world needs its way in standing in <paramref name="HomeworldKey"/> (none is placed, or it stands in
    /// another homeworld): the editor places one there on open ground (<see cref="WorldEntranceSpots"/>).</summary>
    public sealed record PlaceWorldEntrance(string HomeworldKey) : ExportRepair;

    /// <summary>The new world's homeworld has more objects than it has save rows for (<paramref name="Room"/>): the
    /// editor gives back the rows of deleted objects and takes out loose gems, the least valuable first
    /// (<see cref="Editing.SceneDocument.FitSaveRows"/>).</summary>
    public sealed record FitHomeworldObjects(int Room) : ExportRepair;

    /// <summary>The new world is reached by balloon only and its homeworld has no balloonist to fly Spyro back: the editor
    /// stands one, with his balloon, on open floor near where Spyro arrives (<see cref="Editing.WorldAccess.BalloonistSpot"/>).</summary>
    public sealed record PlaceWorldBalloonist : ExportRepair;

    /// <summary>A level the editor built in <paramref name="LevelKey"/>'s place (a homeworld a balloon lands in, or any
    /// level with a balloonist) has no balloon, or a balloonist without his: the editor places each such balloonist again,
    /// his balloon with him, where he stood, and stands the place's own balloonist with his balloon near where Spyro
    /// arrives in a homeworld that has none (<see cref="NativeBalloonTravel.BalloonRefusal"/>).</summary>
    public sealed record PlaceBalloon(string LevelKey) : ExportRepair;

    /// <summary>The new world is reached by balloon only but its homeworld still has a doorway back out to the game (made
    /// when a world was entered through a doorway): the editor takes it out with its frame, keeping the level as it was in the project's backups.</summary>
    public sealed record RemoveWorldWayBack : ExportRepair;

    /// <summary>Saved changes to the game's own levels that the game cannot take (<paramref name="Details"/> names each):
    /// the editor makes the game without them; they stay in the project.</summary>
    public sealed record LeaveOutSkippedChanges(IReadOnlyList<string> Details) : ExportRepair;

    /// <summary>A level Random Game made in level <paramref name="LevelId"/>'s place does not fit a PlayStation's 2 MB
    /// (<see cref="NativeExtendedRam.PlayStationRefusal"/>): the editor makes that place again the same way under Random
    /// Game's rule that each level it makes fits 2 MB (smaller, with fewer kinds of object), or gives the place back the
    /// game's own level when none fits.</summary>
    public sealed record RemakeRandomPlace(int LevelId) : ExportRepair;

    /// <summary>Objects added to <paramref name="LevelKey"/> (their placement ids, <paramref name="PlacementIds"/>) that
    /// find no room in the level's texture memory (<see cref="Universal.UniversalTextureRoomRefusal"/>): the editor leaves
    /// that kind of added object out of the game (it stays in the project, where Left Out of the Game puts it back).
    /// <paramref name="Name"/> is the object's name in words.</summary>
    public sealed record LeaveOutAdded(string LevelKey, IReadOnlyList<string> PlacementIds, string Name) : ExportRepair;

    private const string Key = "SpyroEditor.ExportRepair";

    /// <summary>The refusal to throw: an <see cref="InvalidDataException"/> like Create BIN's others, with its repair.</summary>
    public static InvalidDataException Refusal(string message, ExportRepair repair)
    {
        var refusal = new InvalidDataException(message);
        refusal.Data[Key] = repair;
        return refusal;
    }

    /// <summary>The repair of <paramref name="failure"/> or of what caused it (null: nothing the editor can do itself).</summary>
    public static ExportRepair? Find(Exception? failure)
    {
        for (var e = failure; e != null; e = e.InnerException)
        {
            if (e.Data[Key] is ExportRepair repair) return repair;
            if (e is AggregateException many)
                foreach (var inner in many.InnerExceptions)
                    if (Find(inner) is { } found) return found;
        }
        return null;
    }
}
