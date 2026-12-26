using System.Text.Json;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Where the player wants the games Create BIN makes: the project's own output folder (as always), a folder
/// beside the editor, or one they chose.</summary>
public enum CreatedGamesPlace { Project, BesideEditor, Folder }

/// <summary>The choice as kept in the settings (<see cref="Folder"/> only with <see cref="CreatedGamesPlace.Folder"/>).
/// "Beside the editor" is kept as such, not as a path: a newer editor in another folder then uses its own.</summary>
public sealed record CreatedGamesChoice(CreatedGamesPlace Place = CreatedGamesPlace.Project, string? Folder = null);

/// <summary>☰ › Save Created Games To…: Create BIN makes and checks every game in the project's output folder as before;
/// the finished game (BIN, CUE and its egg map) is then moved to the chosen folder. Nothing that goes wrong there loses
/// the game: it stays in the output folder.</summary>
public static class CreatedGamesFolder
{
    public const string SettingsFile = "created-games-folder.json", BesideName = "Created Games";

    public static CreatedGamesChoice Read(string settingsFolder)
    {
        try
        {
            string path = Path.Combine(settingsFolder, SettingsFile);
            if (!File.Exists(path) || JsonSerializer.Deserialize<Saved>(File.ReadAllText(path)) is not { Version: 1 } saved) return new();
            return saved.Place switch
            {
                "beside-editor" => new(CreatedGamesPlace.BesideEditor),
                "folder" when !string.IsNullOrWhiteSpace(saved.Folder) && Path.IsPathFullyQualified(saved.Folder) => new(CreatedGamesPlace.Folder, saved.Folder),
                _ => new(),
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public static void Save(string settingsFolder, CreatedGamesChoice choice)
    {
        Directory.CreateDirectory(settingsFolder);
        string path = Path.Combine(settingsFolder, SettingsFile), temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(new Saved(1, choice.Place switch
            {
                CreatedGamesPlace.BesideEditor => "beside-editor", CreatedGamesPlace.Folder => "folder", _ => "project",
            }, choice.Place == CreatedGamesPlace.Folder ? choice.Folder : null)));
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private sealed record Saved(int Version, string Place, string? Folder);

    /// <summary>The "Created Games" folder beside the editor that runs from <paramref name="appBaseDirectory"/> (beside the
    /// .app on a Mac, in the editor's own folder on Windows), or why it can't be used.</summary>
    public static (string? Folder, string? Why) BesideEditor(string appBaseDirectory)
    {
        string at = Path.TrimEndingDirectorySeparator(Path.GetFullPath(appBaseDirectory));
        // macOS runs an app opened straight from a download out of a read-only copy with a made-up place.
        if (at.Contains("/AppTranslocation/", StringComparison.Ordinal))
            return (null, "Your Mac is running the editor from a temporary copy, so the editor can't see its own folder. Quit it, move the app to another folder in Finder, and open it from there.");
        for (var d = new DirectoryInfo(at); d?.Parent != null; d = d.Parent)
            if (d.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase)) return (Path.Combine(d.Parent.FullName, BesideName), null);
        string root = ReleaseProjectBootstrap.FindInstallRoot(appBaseDirectory: at);
        return (Path.Combine(root.Length > 0 ? root : at, BesideName), null);
    }

    /// <summary>Whether games can be saved in <paramref name="folder"/> (null), or why not. <paramref name="create"/>: a
    /// missing folder is made (the editor's own); one the player chose is not (its disk may be unplugged).</summary>
    public static string? Refusal(string folder, bool create)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                if (!create) return $"The folder {folder} isn't there.";
                Directory.CreateDirectory(folder);
            }
            string probe = Path.Combine(folder, ".spyro-editor-" + Guid.NewGuid().ToString("N"));
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return $"The editor may not save in {folder}. ({e.Message})"; }
    }

    /// <summary>The finished game <paramref name="cue"/> (with its BIN and egg map) moved into <paramref name="folder"/>, in
    /// place of the last one of that name there; the CUE's new path. A file in <paramref name="keep"/> (the player's own
    /// discs) is never replaced. On any failure the game is back where it was.</summary>
    public static string Put(string cue, string folder, IEnumerable<string?> keep)
    {
        string bin = Path.ChangeExtension(cue, ".bin"), eggs = PocketHunt.PathFor(bin);
        string To(string from) => Path.Combine(folder, Path.GetFileName(from));
        if (string.Equals(Path.GetFullPath(folder), Path.GetFullPath(Path.GetDirectoryName(cue)!), StringComparison.OrdinalIgnoreCase)) return cue;
        foreach (string disc in keep.OfType<string>().Where(File.Exists))
            ExportArtifactTransaction.RequireSourceSeparation(disc, null, To(bin), To(cue), To(eggs));
        string mark = "." + Guid.NewGuid().ToString("N") + ".part";
        List<(string From, string Part)> moved = [];
        // (What a copy to another disk left behind when the editor was closed in the middle of it.)
        foreach (string left in new[] { cue, eggs, bin }.SelectMany(f => Directory.EnumerateFiles(folder, Path.GetFileName(f) + ".*.part")))
            try { File.Delete(left); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        try
        {
            // The BIN is replaced first: when an emulator still has the last one open, nothing has changed yet.
            // The small files first: with the BIN over too, only renames are left.
            foreach (string from in new[] { cue, eggs, bin }.Where(File.Exists))
            {
                string part = To(from) + mark;
                moved.Add((from, part));
                File.Move(from, part);
            }
            foreach (var (from, part) in Enumerable.Reverse(moved)) File.Move(part, To(from), overwrite: true);
            // (An egg map left by the last game there would be of another game.)
            if (!moved.Any(m => m.From == eggs) && File.Exists(To(eggs))) File.Delete(To(eggs));
            return To(cue);
        }
        catch
        {
            foreach (var (from, part) in moved)
                try
                {
                    if (File.Exists(from)) { if (File.Exists(part)) File.Delete(part); }
                    else if (File.Exists(part)) File.Move(part, from);
                    else if (File.Exists(To(from))) File.Move(To(from), from);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>The newest of the games named <paramref name="names"/> (CUE file names) in <paramref name="folders"/>, with
    /// its BIN beside it; null: none.</summary>
    public static string? Newest(IEnumerable<string?> folders, IEnumerable<string> names) =>
        folders.OfType<string>().SelectMany(f => names.Select(n => Path.Combine(f, n)))
            .Where(c => File.Exists(c) && File.Exists(Path.ChangeExtension(c, ".bin")))
            .OrderByDescending(c => File.GetLastWriteTimeUtc(Path.ChangeExtension(c, ".bin"))).FirstOrDefault();
}
