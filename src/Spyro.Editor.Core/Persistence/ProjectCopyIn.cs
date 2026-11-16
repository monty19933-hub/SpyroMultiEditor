using System.Text.Json;
using Spyro.Editor.Core.Product;

namespace Spyro.Editor.Core.Persistence;

/// <summary>
/// ☰ › Copy a Spyro Editor Project In… (Spyro Multi-Editor): makes a new project in this app's own projects folder
/// from one of Spyro Editor's (<c>Documents/Spyro Editor/Projects/&lt;name&gt;</c>). The beta keeps projects of its
/// own so that it can never change a project into something Spyro Editor cannot read; copying is the one way work
/// crosses over.
/// <para>The source is only read: nothing in it is written, moved, renamed or locked (files are opened for reading
/// while sharing read, write and delete, so Spyro Editor can go on using the project), and no file is made beside it.
/// The copy is made in a hidden folder in the projects folder and renamed into place only once it is whole and the
/// source did not change meanwhile, so a copy that fails or is refused leaves nothing behind. A name whose project
/// folder already exists is refused: a copy never replaces or merges into a project.</para>
/// <para>Left out: the app's own files in the project (<c>support</c>, <c>_local/.app</c>: this app puts its own there
/// when it opens the copy), the compiled stages Create BIN rebuilds from the work (<c>_local/authored-native</c>,
/// <c>_local/authored-aggregate</c>), the games already made (<c>output</c>: hundreds of MB each; copied only when
/// asked), Finder's <c>.DS_Store</c> files and links.</para>
/// </summary>
public static class ProjectCopyIn
{
    public const string ManifestFileName = "spyro-project.json";
    private const string StagingPrefix = ".copying-";

    /// <summary>A project found in Spyro Editor's projects folder.</summary>
    public sealed record SourceProject(
        string RootPath,
        string FolderName,
        string DisplayName,
        DateTimeOffset? LastOpenedAtUtc,
        string LastEditorVersion,
        bool Readable);

    /// <param name="LeftOut">What was not copied, in words ("the games it made (2 files)").</param>
    public sealed record Result(
        string ProjectRoot,
        string ProjectId,
        string DisplayName,
        int FilesCopied,
        long BytesCopied,
        IReadOnlyList<string> LeftOut);

    /// <summary>Spyro Editor's own projects folder (Documents/Spyro Editor/Projects), where copies come from.</summary>
    public static string SpyroEditorProjectsRoot() => ProductIdentity.SpyroEditor.DefaultProjectsRoot();

    /// <summary>The projects in <paramref name="projectsRoot"/> (folders holding a project manifest), most recently
    /// opened first. Read only; a missing folder has none.</summary>
    public static IReadOnlyList<SourceProject> FindProjects(string projectsRoot)
    {
        List<SourceProject> found = [];
        DirectoryInfo root = new(Path.GetFullPath(projectsRoot));
        if (!root.Exists)
            return found;
        foreach (DirectoryInfo folder in root.EnumerateDirectories())
        {
            if (folder.Name.StartsWith('.') || IsLink(folder))
                continue;
            string manifestPath = Path.Combine(folder.FullName, ManifestFileName);
            if (!File.Exists(manifestPath))
                continue;
            EditorProjectManifest? manifest = TryReadManifest(manifestPath);
            found.Add(new SourceProject(
                folder.FullName,
                folder.Name,
                string.IsNullOrWhiteSpace(manifest?.DisplayName) ? folder.Name : manifest.DisplayName.Trim(),
                manifest?.LastOpenedAtUtc is { } opened && opened != default ? opened : null,
                manifest?.LastEditorVersion ?? "",
                manifest != null));
        }
        return [.. found.OrderByDescending(p => p.LastOpenedAtUtc ?? DateTimeOffset.MinValue).ThenBy(p => p.FolderName, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>A name for the copy whose folder is free in <paramref name="destinationProjectsRoot"/>: the project's
    /// own name, else "&lt;name&gt; (from Spyro Editor)", then numbered.</summary>
    public static string SuggestName(SourceProject source, string destinationProjectsRoot)
    {
        string name = string.IsNullOrWhiteSpace(source.DisplayName) ? source.FolderName : source.DisplayName;
        if (IsFree(name, destinationProjectsRoot))
            return name;
        string from = $"{name} (from Spyro Editor)";
        if (IsFree(from, destinationProjectsRoot))
            return from;
        for (int n = 2; ; n++)
            if (IsFree($"{from} {n}", destinationProjectsRoot))
                return $"{from} {n}";
    }

    /// <summary>The project folder a copy named <paramref name="name"/> would get: the name in lower case with every
    /// run of other characters made one dash ("Default Project (from Spyro Editor)" is
    /// default-project-from-spyro-editor), so names that differ only in case or punctuation are the same project.</summary>
    public static string DestinationFor(string name, string destinationProjectsRoot) =>
        Path.Combine(Path.GetFullPath(destinationProjectsRoot), ProjectIdFor(name));

    /// <summary>The project id (and folder name) of a copy named <paramref name="name"/>.</summary>
    public static string ProjectIdFor(string name)
    {
        System.Text.StringBuilder slug = new();
        bool separator = false;
        foreach (char character in (name ?? "").Trim().Normalize(System.Text.NormalizationForm.FormKC).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                if (separator && slug.Length > 0)
                    slug.Append('-');
                slug.Append(character);
                separator = false;
            }
            else
            {
                separator = slug.Length > 0;
            }
        }
        return EditorUserDataLayout.NormalizeProjectId(slug.Length == 0 ? "project" : slug.ToString());
    }

    /// <summary>Why a copy cannot be made, in words; null when it can.</summary>
    public static string? RefusalFor(string sourceRoot, string destinationProjectsRoot, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Give the copy a name.";
        string source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceRoot));
        string destinationRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destinationProjectsRoot));
        if (!Directory.Exists(source) || IsLink(new DirectoryInfo(source)))
            return $"The project folder was not found: {source}";
        string manifestPath = Path.Combine(source, ManifestFileName);
        if (!File.Exists(manifestPath))
            return $"That folder is not a Spyro Editor project (it has no {ManifestFileName}): {source}";
        EditorProjectManifest? manifest = TryReadManifest(manifestPath);
        if (manifest == null)
            return $"That project's {ManifestFileName} cannot be read, so it is not copied: {source}";
        if (manifest.SchemaVersion > EditorUserDataLayout.CurrentProjectSchemaVersion)
            return $"That project was made by a newer editor (project schema {manifest.SchemaVersion}); this one reads schema {EditorUserDataLayout.CurrentProjectSchemaVersion}.";
        if (IsSameOrInside(source, destinationRoot) || IsSameOrInside(destinationRoot, source))
            return $"That project is in this app's own projects folder ({destinationRoot}); choose one of Spyro Editor's.";
        string destination = DestinationFor(name, destinationRoot);
        if (Directory.Exists(destination) || File.Exists(destination))
            return $"A project named \"{Path.GetFileName(destination)}\" is already in {destinationRoot}. Choose another name: a copy never replaces a project.";
        return null;
    }

    /// <summary>Copies the project at <paramref name="sourceRoot"/> into <paramref name="destinationProjectsRoot"/>
    /// under <paramref name="name"/> (see the class summary). Refusals throw <see cref="InvalidOperationException"/>
    /// with the reason; nothing is left behind by a copy that fails.</summary>
    /// <param name="copiedBy">The app making the copy, for the copy's manifest ("Spyro Multi-Editor 0.1").</param>
    /// <param name="faultForTesting">Called with each file's relative path before it is copied.</param>
    public static async Task<Result> CopyAsync(
        string sourceRoot,
        string destinationProjectsRoot,
        string name,
        string copiedBy,
        bool includeGames = false,
        IProgress<string>? progress = null,
        Action<string>? faultForTesting = null,
        CancellationToken cancellationToken = default)
    {
        string? refusal = RefusalFor(sourceRoot, destinationProjectsRoot, name);
        if (refusal != null)
            throw new InvalidOperationException(refusal);
        string source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceRoot));
        string destinationRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destinationProjectsRoot));
        string destination = DestinationFor(name, destinationRoot);
        string projectId = Path.GetFileName(destination);
        string displayName = name.Trim();

        Plan plan = Inventory(source, includeGames);
        Directory.CreateDirectory(destinationRoot);
        string staging = Path.Combine(destinationRoot, $"{StagingPrefix}{projectId}-{Guid.NewGuid():N}");
        long bytes = 0;
        try
        {
            Directory.CreateDirectory(staging);
            int done = 0;
            foreach (SourceFile file in plan.Files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                faultForTesting?.Invoke(file.RelativePath);
                string to = Path.Combine(staging, file.RelativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                await using (FileStream input = new(file.FullPath, new FileStreamOptions
                {
                    Mode = FileMode.Open,
                    Access = FileAccess.Read,
                    Share = FileShare.ReadWrite | FileShare.Delete,
                    Options = FileOptions.SequentialScan | FileOptions.Asynchronous
                }))
                await using (FileStream output = new(to, FileMode.CreateNew, FileAccess.Write, FileShare.None, 128 * 1024, useAsync: true))
                {
                    await input.CopyToAsync(output, 128 * 1024, cancellationToken);
                    bytes += output.Length;
                }
                File.SetLastWriteTimeUtc(to, file.LastWriteUtc);
                done++;
                if (done % 50 == 0 || done == plan.Files.Count)
                    progress?.Report($"Copied {done} of {plan.Files.Count} files ({bytes / 1_048_576d:0.0} MB)…");
            }
            foreach (string folder in plan.EmptyFolders)
                Directory.CreateDirectory(Path.Combine(staging, folder));
            Directory.CreateDirectory(Path.Combine(staging, "output"));
            Directory.CreateDirectory(Path.Combine(staging, "_local"));

            // The project changed while it was read (Spyro Editor saving it, say): the copy could be half old, half new.
            Plan after = Inventory(source, includeGames);
            if (!plan.SameAs(after))
                throw new IOException("The Spyro Editor project changed while it was being copied (is Spyro Editor open with it?). Nothing was copied: close Spyro Editor, then copy it again.");

            await RewriteManifestAsync(Path.Combine(staging, ManifestFileName), projectId, displayName, source, copiedBy, cancellationToken);
            if (Directory.Exists(destination) || File.Exists(destination))
                throw new InvalidOperationException($"A project named \"{projectId}\" appeared in {destinationRoot} while copying; nothing was replaced.");
            Directory.Move(staging, destination);
        }
        catch
        {
            TryDelete(staging);
            throw;
        }
        return new Result(destination, projectId, displayName, plan.Files.Count, bytes, plan.LeftOutInWords());
    }

    // ---------------------------------------------------------------- what is copied

    private sealed record SourceFile(string RelativePath, string FullPath, long Length, DateTime LastWriteUtc);

    private sealed class Plan
    {
        public List<SourceFile> Files { get; } = [];
        public List<string> EmptyFolders { get; } = [];
        public int Games, AppFiles, Stages, Links;

        public bool SameAs(Plan other) =>
            Files.Count == other.Files.Count &&
            Files.Zip(other.Files).All(pair =>
                string.Equals(pair.First.RelativePath, pair.Second.RelativePath, StringComparison.Ordinal) &&
                pair.First.Length == pair.Second.Length &&
                pair.First.LastWriteUtc == pair.Second.LastWriteUtc);

        public IReadOnlyList<string> LeftOutInWords()
        {
            List<string> words = [];
            static string Files(int n) => n == 1 ? "1 file" : $"{n} files";
            if (Games > 0) words.Add($"the games it made ({Files(Games)} in its output folder; they stay where they are)");
            if (AppFiles > 0) words.Add($"Spyro Editor's own files in the project ({Files(AppFiles)}; this app puts its own there)");
            if (Stages > 0) words.Add($"the compiled stages Create BIN rebuilds ({Files(Stages)})");
            if (Links > 0) words.Add(Links == 1 ? "1 link" : $"{Links} links");
            return words;
        }
    }

    private static readonly string[] AppFolders = ["support", "_local/.app"];
    private static readonly string[] StageFolders = ["_local/authored-native", "_local/authored-aggregate"];
    private const string GamesFolder = "output";

    private static Plan Inventory(string sourceRoot, bool includeGames)
    {
        Plan plan = new();
        void Walk(DirectoryInfo directory, string relative)
        {
            bool any = false;
            foreach (FileSystemInfo entry in directory.EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal))
            {
                any = true;
                string path = relative.Length == 0 ? entry.Name : relative + "/" + entry.Name;
                if (IsLink(entry))
                {
                    plan.Links++;
                    continue;
                }
                if (entry is DirectoryInfo folder)
                {
                    if (Matches(path, AppFolders)) { plan.AppFiles += CountFiles(folder); continue; }
                    if (Matches(path, StageFolders)) { plan.Stages += CountFiles(folder); continue; }
                    if (!includeGames && string.Equals(path, GamesFolder, StringComparison.OrdinalIgnoreCase)) { plan.Games += CountFiles(folder); continue; }
                    Walk(folder, path);
                    continue;
                }
                if (string.Equals(entry.Name, ".DS_Store", StringComparison.OrdinalIgnoreCase))
                    continue;
                FileInfo file = (FileInfo)entry;
                plan.Files.Add(new SourceFile(path, file.FullName, file.Length, file.LastWriteTimeUtc));
            }
            if (!any && relative.Length > 0)
                plan.EmptyFolders.Add(relative);
        }
        Walk(new DirectoryInfo(sourceRoot), "");
        return plan;
    }

    private static bool Matches(string relativePath, string[] folders) =>
        folders.Any(f => string.Equals(relativePath, f, StringComparison.OrdinalIgnoreCase));

    private static int CountFiles(DirectoryInfo folder)
    {
        try
        {
            return folder.EnumerateFiles("*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = true
            }).Count();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static async Task RewriteManifestAsync(string path, string projectId, string displayName, string sourceRoot, string copiedBy, CancellationToken cancellationToken)
    {
        EditorProjectManifest manifest = TryReadManifest(path)
            ?? throw new InvalidDataException($"The copied {ManifestFileName} cannot be read.");
        string from = $"Copied by {(string.IsNullOrWhiteSpace(copiedBy) ? ProductIdentity.Current.DisplayName : copiedBy.Trim())} " +
                      $"on {DateTimeOffset.UtcNow:yyyy-MM-dd} from the Spyro Editor project {sourceRoot}" +
                      (string.IsNullOrWhiteSpace(manifest.LastEditorVersion) ? "" : $" (last opened by {manifest.LastEditorVersion})");
        await EditorUserDataLayout.WriteJsonAtomicallyAsync(path, manifest with
        {
            ProjectId = projectId,
            DisplayName = displayName,
            MigratedFrom = from
        }, cancellationToken);
    }

    private static EditorProjectManifest? TryReadManifest(string path)
    {
        try
        {
            string text;
            using (FileStream input = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader reader = new(input))
                text = reader.ReadToEnd();
            return JsonSerializer.Deserialize<EditorProjectManifest>(text, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static bool IsFree(string name, string destinationProjectsRoot)
    {
        string destination = DestinationFor(name, destinationProjectsRoot);
        return !Directory.Exists(destination) && !File.Exists(destination);
    }

    private static bool IsLink(FileSystemInfo entry) =>
        (entry.Attributes & FileAttributes.ReparsePoint) != 0 || !string.IsNullOrEmpty(entry.LinkTarget);

    private static bool IsSameOrInside(string candidate, string parent)
    {
        StringComparison comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        string c = Path.TrimEndingDirectorySeparator(candidate) + Path.DirectorySeparatorChar;
        string p = Path.TrimEndingDirectorySeparator(parent) + Path.DirectorySeparatorChar;
        return c.StartsWith(p, comparison);
    }

    private static void TryDelete(string staging)
    {
        try
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
