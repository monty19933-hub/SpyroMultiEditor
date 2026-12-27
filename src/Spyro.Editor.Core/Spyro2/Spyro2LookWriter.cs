using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Writes the Look and Game tabs' Spyro 2 edits for <see cref="Spyro2Export"/>:
/// <list type="bullet">
/// <item>names and songs into the executable (<see cref="Spyro2Names"/>, <see cref="Spyro2Music"/>; with the fall
/// heights of levels given a new ground, <see cref="Spyro2FallHeights"/>), written back
/// over SCUS_944.25's own sectors (same size, Mode 2 Form 1 with fresh EDC/ECC, only sectors that change);</item>
/// <item>a level's sky into its data entry (<see cref="Spyro2Sky.Replace"/>), before its object edits are written, so the
/// memory check of those sees the sky's size; a sky that leaves the level without the memory it needs is refused.</item>
/// </list>
/// With no look edits nothing changes.</summary>
public static class Spyro2LookWriter
{
    public const int ExecutableLba = 24;

    /// <summary>The level's edits to write, or null when nothing of the level changes. With game-wide edits (Spyro's
    /// colours) every level is written: its own edits (or none) with the game's linked in.</summary>
    public static Spyro2LevelEdits? Find(Spyro2Edits edits, Spyro2Level level)
    {
        var own = edits.Find(level.Index);
        if (edits.WholeGame is not { HasColours: true } game) return own;
        // Colours the editor cannot read are refused once, by Check and Build (OtherEntries), not once per level.
        try { _ = Spyro2SpyroColours.Colours(game); }
        catch (InvalidDataException) { return own; }
        // Every part of the level's own edits comes along (ground and objects from other levels too): only the look gains the
        // game's colours.
        return new Spyro2LevelEdits
        {
            Level = level.Index, LevelName = own?.LevelName ?? level.Name, Objects = own?.Objects ?? [], Added = own?.Added ?? [], Start = own?.Start,
            Terrain = own?.Terrain, Imported = own?.Imported, NewGround = own?.NewGround, FromSpyro1 = own?.FromSpyro1,
            Look = (own?.Look ?? new Spyro2LookEdits()).WithGame(game),
        };
    }

    /// <summary>The other WAD entries the edits change (the cutscenes' Spyro colours), by entry number.</summary>
    public static IReadOnlyDictionary<int, byte[]> OtherEntries(Spyro2Disc disc, Spyro2Edits edits)
    {
        Dictionary<int, byte[]> result = [];
        var colours = Spyro2SpyroColours.Colours(edits.WholeGame);
        if (colours.Count == 0) return result;
        byte[] originals = Spyro2SpyroColours.ReleasePalettes(disc);
        foreach (int index in Spyro2SpyroColours.FilmEntries)
        {
            byte[] entry = disc.WadEntry(index), recoloured = Spyro2SpyroColours.Apply(entry, originals, colours, $"the film in WAD entry {index}", copies: true);
            if (!ReferenceEquals(recoloured, entry)) result[index] = recoloured;
        }
        return result;
    }

    /// <summary>The level's data entry with its look edits written (its sky); the release's entry when it has none.</summary>
    public static byte[] Entry(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits? edits)
    {
        var colours = Spyro2SpyroColours.Colours(edits?.Look?.Game);
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        if (colours.Count > 0) entry = Spyro2SpyroColours.Apply(entry, Spyro2SpyroColours.ReleasePalettes(disc), colours, level.Name);
        // A sky of another game (Spyro2OtherSkies).
        if (edits?.Look?.OtherSky is { } other) return Spyro2OtherSkies.Entry(disc, level, entry, other);
        if (edits?.Look?.SkyFrom is not { } from) return entry;
        if (from is < 0 or >= Spyro2Levels.Count) throw new InvalidDataException($"{level.Name} is given the sky of level {from}, which Spyro 2 does not have.");
        if (from == level.TemplateIndex) return entry;
        var source = Spyro2Levels.All[from];
        var sky = Spyro2Sky.Read(disc, source);
        byte[] result = Spyro2Sky.Replace(level, entry, sky.Block);
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, result);
        if (room < Spyro2LevelWriter.MemoryMargin)
        {
            int own = Spyro2Sky.Read(level, entry).Bytes;
            int before = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, entry);
            throw new InvalidDataException($"{level.Name} has no memory for {Possessive(source.Name)} sky: it is {sky.Bytes - own:N0} bytes larger than {Possessive(level.Name)} own and the level leaves only {Math.Max(0, before - Spyro2LevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Choose a smaller sky (Shady Oasis's, Mystic Marsh's and Aquaria Towers' are the smallest).");
        }
        return result;
    }

    /// <summary>"Glimmer's", "Fracture Hills'".</summary>
    public static string Possessive(string name) => name.EndsWith('s') ? name + "'" : name + "'s";

    /// <summary>The executable with the edits' names and songs, and the fall heights of levels with a new ground
    /// (<see cref="Spyro2FallHeights"/>); the release's when there are none. Songs from Spyro the Dragon are planned after
    /// the end of an image of <paramref name="imageSectors"/> sectors (<see cref="Spyro2SongsFromSpyro1"/>).</summary>
    public static byte[] Executable(byte[] exe, Spyro2Edits edits, int imageSectors = Spyro2SongsFromSpyro1.ReleaseImageSectors, IReadOnlyCollection<Spyro2ObjectivePlaced>? objectives = null, Func<byte[], byte[]>? last = null)
    {
        // The dragons and eggs' trampolines (Spyro2Objectives) first: they check the release's words where they hook in.
        if (objectives is { Count: > 0 }) exe = Spyro2ObjectiveExe.Patch(exe, objectives);
        var looks = Spyro2Levels.All.Select(l => edits.Levels.FirstOrDefault(e => e.Level == l.Index)?.Look).ToList();
        byte[] result = Spyro2Names.Write(exe, [.. Spyro2LookEditing.GameNames(edits)]);
        result = Spyro2Music.Write(result, [.. looks.Select(l => l?.Spyro1Song == null ? l?.Song : null)]);
        result = Spyro2FallHeights.Write(result, edits);
        result = Spyro2Homeworlds.Executable(result, edits);
        result = Spyro2TalkGround.SafeLanding(result, edits);
        var (plan, problem) = Spyro2SongsFromSpyro1.Plan(edits, imageSectors);
        if (problem != null) throw new InvalidDataException(problem);
        result = plan == null ? result : Spyro2SongsFromSpyro1.WriteTable(result, plan);
        // The extra homeworld last: its places take their sources' entries as written above (Spyro2NewWorld).
        return last == null ? result : last(result);
    }

    /// <summary>The image's length in sectors (new songs go after it).</summary>
    public static int ImageSectors(Spyro2Disc disc) => (int)(new FileInfo(disc.ImagePath).Length / Spyro2Export.RawSector);

    /// <summary>What the executable's edits would be refused with (empty: none).</summary>
    public static IReadOnlyList<string> Check(Spyro2Disc disc, Spyro2Edits edits)
    {
        List<string> problems = [];
        try { _ = Executable(disc.Executable(), edits, ImageSectors(disc)); }
        catch (InvalidDataException e) { problems.Add(e.Message); }
        try { _ = OtherEntries(disc, edits); }
        catch (InvalidDataException e) { problems.Add(e.Message); }
        return problems.Distinct().ToList();
    }

    /// <summary>Writes the edited executable over SCUS_944.25's sectors of the image being built (only sectors that
    /// change); returns how many were written.</summary>
    public static int WriteExecutable(FileStream image, Spyro2Disc disc, Spyro2Edits edits, IReadOnlyCollection<Spyro2ObjectivePlaced>? objectives = null, int? imageSectors = null, Func<byte[], byte[]>? last = null)
    {
        byte[] release = disc.Executable(), exe = Executable(release, edits, imageSectors ?? ImageSectors(disc), objectives, last);
        if (ReferenceEquals(exe, release) || exe.AsSpan().SequenceEqual(release)) return 0;
        const int raw = Spyro2Export.RawSector, user = Spyro2Export.User;
        int written = 0;
        byte[] sector = new byte[raw];
        for (int k = 0; k * user < exe.Length; k++)
        {
            int at = k * user, length = Math.Min(user, exe.Length - at);
            if (exe.AsSpan(at, length).SequenceEqual(release.AsSpan(at, length))) continue;
            image.Position = (long)(ExecutableLba + k) * raw;
            image.ReadExactly(sector);
            if ((sector[18] & 0x20) != 0 || sector[15] != 2) throw new InvalidDataException("The Spyro 2 executable's sectors are not laid out as the release's.");
            if (!sector.AsSpan(Spyro2Export.UserOffset, length).SequenceEqual(release.AsSpan(at, length))) throw new InvalidDataException("The Spyro 2 executable on the image differs from the release.");
            exe.AsSpan(at, length).CopyTo(sector.AsSpan(Spyro2Export.UserOffset));
            UniversalDiscImage.Mode2Form1.Finish(sector);
            image.Position = (long)(ExecutableLba + k) * raw;
            image.Write(sector);
            written++;
        }
        return written;
    }
}
