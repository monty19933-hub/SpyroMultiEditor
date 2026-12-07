// Product identity (Spyro Editor / Spyro Multi-Editor) without a disc, an app window or the network: each product's
// names, folders, bundle id and repository; the build's assembly attribute; the SPYRO_EDITOR_* overrides; versions
// that belong to one product; the guard that keeps each app out of the other's projects; and copying a Spyro Editor
// project in (ProjectCopyIn) between temporary folders: what is copied and left out, refusals that never clobber,
// a copy that fails or races a change leaving nothing, and the source never written, moved or locked.
using System.Text.Json;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Product;
using Spyro.Editor.Core.Updates;

int checks = 0;
void Check(bool ok, string what)
{
    checks++;
    if (!ok) throw new InvalidOperationException("Product identity: " + what);
}
void Throws<T>(Action action, string what) where T : Exception
{
    try { action(); }
    catch (T) { checks++; return; }
    throw new InvalidOperationException("Product identity: did not refuse: " + what);
}
async Task ThrowsAsync<T>(Func<Task> action, string what, Action<T>? inspect = null) where T : Exception
{
    try { await action(); }
    catch (T e) { inspect?.Invoke(e); checks++; return; }
    throw new InvalidOperationException("Product identity: did not refuse: " + what);
}

ProductIdentity editor = ProductIdentity.SpyroEditor, multi = ProductIdentity.MultiEditor;
// Nothing this test runs may write a log into the real ~/Library/Logs.
string scratch = Directory.CreateTempSubdirectory("spyro-product-identity-").FullName;
string scratchLogs = Directory.CreateDirectory(Path.Combine(scratch, "test-logs")).FullName;
Environment.SetEnvironmentVariable("SPYRO_EDITOR_DIAGNOSTICS_DIR", scratchLogs);

// ---- the two products' identities ----
Check(editor.Id == "SpyroEditor" && editor.DisplayName == "Spyro Editor" && !editor.IsBeta && editor.FolderName == "Spyro Editor" &&
      editor.UnixFolderName == "spyro-editor" && editor.PackagePrefix == "SpyroEditor" && editor.MacAppBundleName == "Spyro Editor.app" &&
      editor.MacBundleIdentifier == "local.spyro.editor" && editor.WindowsLauncherName == "Launch Spyro Editor.bat" &&
      editor.GitHubOwner == "monty19933-hub" && editor.GitHubRepository == "Spyro1Editor" && editor.FirstReleaseMajor == 1 &&
      editor.HasLegacyBetaChannel && !editor.OffersCopyFromSpyroEditor && editor.TitleSuffix == "",
    "Spyro Editor keeps every name it had");
Check(multi.Id == "MultiEditor" && multi.DisplayName == "Spyro Multi-Editor" && !multi.IsBeta && multi.FolderName == "Spyro Multi-Editor" &&
      multi.UnixFolderName == "spyro-multi-editor" && multi.PackagePrefix == "SpyroMultiEditor" && multi.MacAppBundleName == "Spyro Multi-Editor.app" &&
      multi.MacBundleIdentifier == "local.spyro.multieditor" && multi.WindowsLauncherName == "Launch Spyro Multi-Editor.bat" &&
      multi.GitHubOwner == "monty19933-hub" && multi.GitHubRepository == "SpyroMultiEditor" && multi.FirstReleaseMajor == 0 &&
      !multi.HasLegacyBetaChannel && multi.OffersCopyFromSpyroEditor,
    "Spyro Multi-Editor has names of its own");
Check(multi.WindowTitle("Spyro Multi-Editor 1.0") == "Spyro Multi-Editor 1.0" && editor.WindowTitle("Spyro Editor 2.5") == "Spyro Editor 2.5",
    "neither title says beta (the Multi-Editor is out of beta from 1.0); Spyro Editor's title is unchanged");
Check(ProductIdentity.All.Count == 2 && ProductIdentity.All.Select(p => p.FolderName).Distinct().Count() == 2 &&
      ProductIdentity.All.Select(p => p.MacBundleIdentifier).Distinct().Count() == 2 && ProductIdentity.All.Select(p => p.GitHubRepository).Distinct().Count() == 2 &&
      ProductIdentity.All.Select(p => p.PackagePrefix).Distinct().Count() == 2,
    "no folder, bundle id, repository or package name is shared");

// ---- the build's attribute ----
Check(ReferenceEquals(ProductIdentity.BuiltAs, editor) && ReferenceEquals(ProductIdentity.Current, editor) &&
      ReferenceEquals(ProductIdentity.FromAssembly(typeof(ProductIdentity).Assembly), editor),
    "this (default) build of Spyro.Editor.Core is Spyro Editor");
Check(ReferenceEquals(ProductIdentity.FromAssembly(typeof(Program).Assembly), editor), "an assembly without the attribute is Spyro Editor");
Check(ReferenceEquals(ProductIdentity.FromMetadataValues([], "test"), editor) && ReferenceEquals(ProductIdentity.FromMetadataValues(["MultiEditor"], "test"), multi) &&
      ReferenceEquals(ProductIdentity.FromMetadataValues(["SpyroEditor"], "test"), editor), "the attribute's values name the products");
Throws<InvalidDataException>(() => ProductIdentity.FromMetadataValues(["Multi-Editor"], "test"), "an unknown product name");
Throws<InvalidDataException>(() => ProductIdentity.FromMetadataValues(["MultiEditor", "MultiEditor"], "test"), "two product attributes");
Throws<ArgumentException>(() => ProductIdentity.FromId("spyroeditor"), "a product id in the wrong case");
using (ProductIdentity.UseForTesting(multi))
    Check(ReferenceEquals(ProductIdentity.Current, multi) && ReferenceEquals(ProductIdentity.BuiltAs, editor), "a test can stand in for the Multi-Editor; what was built stays known");
Check(ReferenceEquals(ProductIdentity.Current, editor), "and the stand-in ends with its scope");

// ---- folders: each product's own, and the SPYRO_EDITOR_* overrides win for both ----
string[] overrides = ["SPYRO_EDITOR_DATA_ROOT", "SPYRO_EDITOR_PROJECTS_ROOT", "SPYRO_EDITOR_DIAGNOSTICS_DIR"];
Dictionary<string, string?> before = overrides.ToDictionary(n => n, Environment.GetEnvironmentVariable);
string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
if (string.IsNullOrWhiteSpace(documents)) documents = Path.Combine(home, "Documents");
try
{
    foreach (string name in overrides) Environment.SetEnvironmentVariable(name, null);
    // Paths only: CreateDefault and DefaultLogDirectory create nothing.
    foreach (ProductIdentity product in ProductIdentity.All)
    {
        EditorUserDataLayout layout = EditorUserDataLayout.CreateDefault(product: product);
        string logs = EditorDiagnostics.DefaultLogDirectory(product);
        if (OperatingSystem.IsMacOS())
        {
            Check(layout.RootPath == Path.Combine(home, "Library", "Application Support", product.FolderName) &&
                  layout.ProjectsPath == Path.Combine(documents, product.FolderName, "Projects") &&
                  logs == Path.Combine(home, "Library", "Logs", product.FolderName),
                $"{product}: ~/Library/Application Support/{product.FolderName}, ~/Library/Logs/{product.FolderName}, Documents/{product.FolderName}/Projects");
        }
        else if (OperatingSystem.IsWindows())
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            Check(layout.RootPath == Path.Combine(local, product.FolderName) && logs == Path.Combine(local, product.FolderName, "Logs") &&
                  layout.ProjectsPath == Path.Combine(documents, product.FolderName, "Projects"), $"{product}: %LOCALAPPDATA%\\{product.FolderName}");
        }
        Check(layout.AllowProjectsFallback && layout.SettingsPath == Path.Combine(layout.RootPath, "Settings") && layout.UpdatesPath == Path.Combine(layout.RootPath, "Updates"),
            $"{product}: settings and updates inside its own data folder");
        Check(product.FallbackLogDirectory() == Path.Combine(Path.GetTempPath(), product.PackagePrefix, "Logs"), $"{product}: its own fallback log folder");
    }
    Check(EditorUserDataLayout.CreateDefault().RootPath == EditorUserDataLayout.CreateDefault(product: editor).RootPath &&
          EditorDiagnostics.DefaultLogDirectory() == editor.DefaultLogDirectory(), "the default build keeps Spyro Editor's folders");
    using (ProductIdentity.UseForTesting(multi))
        Check(EditorUserDataLayout.CreateDefault().ProjectsPath == Path.Combine(documents, "Spyro Multi-Editor", "Projects") &&
              EditorDiagnostics.DefaultLogDirectory() == multi.DefaultLogDirectory(), "the Multi-Editor's defaults are its own");

    string data = Path.Combine(scratch, "data"), projects = Path.Combine(scratch, "projects"), diagnostics = Path.Combine(scratch, "logs");
    Environment.SetEnvironmentVariable("SPYRO_EDITOR_DATA_ROOT", data);
    Environment.SetEnvironmentVariable("SPYRO_EDITOR_PROJECTS_ROOT", projects);
    Environment.SetEnvironmentVariable("SPYRO_EDITOR_DIAGNOSTICS_DIR", diagnostics);
    foreach (ProductIdentity product in ProductIdentity.All)
    {
        EditorUserDataLayout layout = EditorUserDataLayout.CreateDefault(product: product);
        Check(layout.RootPath == data && layout.ProjectsPath == projects && EditorDiagnostics.DefaultLogDirectory(product) == diagnostics,
            $"{product}: SPYRO_EDITOR_DATA_ROOT, SPYRO_EDITOR_PROJECTS_ROOT and SPYRO_EDITOR_DIAGNOSTICS_DIR still win");
    }
    Environment.SetEnvironmentVariable("SPYRO_EDITOR_PROJECTS_ROOT", null);
    Check(EditorUserDataLayout.CreateDefault(product: multi).ProjectsPath == Path.Combine(data, "Projects"), "a data root alone keeps its projects inside it");
}
finally
{
    foreach (var (name, value) in before) Environment.SetEnvironmentVariable(name, value);
    Environment.SetEnvironmentVariable("SPYRO_EDITOR_DIAGNOSTICS_DIR", scratchLogs);
}

// ---- versions belong to one product ----
Check(EditorStableReleaseVersion.TryParse("0.1", out var zeroOne, multi) && zeroOne.DisplayName == "Spyro Multi-Editor 0.1" &&
      zeroOne.PackageStem == "SpyroMultiEditor-V0.1" && zeroOne.ReleaseTag == "v0.1" && ReferenceEquals(zeroOne.Product, multi), "Multi-Editor 0.1");
Check(!EditorStableReleaseVersion.TryParse("0.1", out _) && !EditorStableReleaseVersion.TryParse("0.1", out _, editor), "Spyro Editor still has no 0.x");
foreach (string v in new[] { "0.0", "0.1.0", "00.1", "0.01", "1", "0.1-beta" })
    Check(!EditorStableReleaseVersion.TryParse(v, out _, multi), "noncanonical Multi-Editor version " + v);
Check(EditorStableReleaseVersion.TryParse("2.5", out var twoFive) && twoFive.DisplayName == "Spyro Editor 2.5" && twoFive.PackageStem == "SpyroEditor-V2.5", "Spyro Editor 2.5 is named as before");
Check(EditorStableReleaseVersion.TryParse("0.2", out var zeroTwo, multi) && EditorStableReleaseVersion.TryParse("1.0", out var oneZero, multi) &&
      zeroOne.CompareTo(zeroTwo) < 0 && zeroTwo.CompareTo(oneZero) < 0, "0.1 < 0.2 < 1.0");
EditorStableReleaseVersion.TryParse("2.5", out var multiTwoFive, multi);
Check(multiTwoFive != twoFive && !multiTwoFive.Equals(twoFive), "the same numbers in two products are different versions");
Check(EditorStableReleaseVersion.TryParseDisplayName("Spyro Multi-Editor 0.2", out _, multi) && !EditorStableReleaseVersion.TryParseDisplayName("Spyro Multi-Editor 0.2", out _, editor) &&
      !EditorStableReleaseVersion.TryParseDisplayName("Spyro Editor 2.6", out _, multi) && EditorStableReleaseVersion.TryParseDisplayName("Spyro Editor 2.6", out _, editor) &&
      !EditorStableReleaseVersion.TryParseDisplayName("Spyro Editor Beta V6", out _, editor), "each product reads only its own release names");
Throws<ArgumentOutOfRangeException>(() => _ = new EditorStableReleaseVersion(0, 1, product: editor), "Spyro Editor 0.1");
Throws<ArgumentOutOfRangeException>(() => _ = new EditorStableReleaseVersion(0, 0, product: multi), "Multi-Editor 0.0");

// ---- each app keeps out of the other's projects (by name only) ----
string editorProject = Path.Combine(editor.DefaultProjectsRoot(), "default-project");
string multiProject = Path.Combine(multi.DefaultProjectsRoot(), "default-project");
Check(multi.OtherProductOwning(editorProject) == "Spyro Editor" && multi.OtherProductOwning(editor.DefaultDataRoot()) == "Spyro Editor" &&
      multi.OtherProductOwning(multiProject) == null && multi.OtherProductOwning(scratch) == null, "the Multi-Editor knows Spyro Editor's folders");
Check(editor.OtherProductOwning(multiProject) == "Spyro Multi-Editor" && editor.OtherProductOwning(editorProject) == null, "and Spyro Editor the Multi-Editor's");
Check(multi.OtherProductOwning(Path.Combine(Path.GetDirectoryName(editor.DefaultProjectsRoot())!, "Projects-old")) == null, "a folder that only begins the same is not theirs");
string install = Path.Combine(scratch, "install");
Directory.CreateDirectory(Path.Combine(install, "support", "app"));
File.WriteAllText(Path.Combine(install, "support", "spyro-level-catalog.json"), "{}");
File.WriteAllText(Path.Combine(install, "support", "spyro-object-templates.json"), "{}");
string? workspaceBefore = Environment.GetEnvironmentVariable(ReleaseProjectBootstrap.WorkspaceEnvironmentVariable);
try
{
    using (ProductIdentity.UseForTesting(multi))
    {
        Environment.SetEnvironmentVariable(ReleaseProjectBootstrap.WorkspaceEnvironmentVariable, editorProject);
        await ThrowsAsync<InvalidDataException>(() => ReleaseProjectBootstrap.PrepareAsync("Spyro Multi-Editor 0.1 (0.1.0)",
                appBaseDirectory: Path.Combine(install, "support", "app"), userData: new EditorUserDataLayout(Path.Combine(scratch, "guard-data"), Path.Combine(scratch, "guard-projects")),
                explicitInstallRoot: install, forceReleaseMode: true),
            "the Multi-Editor opening a project in Documents/Spyro Editor/Projects",
            e => Check(e.Message.Contains("Spyro Editor keeps the project", StringComparison.Ordinal) && e.Message.Contains("Copy a Spyro Editor Project In", StringComparison.Ordinal),
                "it says whose project it is and how to copy it in: " + e.Message));
        Check(ReleaseProjectBootstrap.Current == null, "and nothing was opened");
    }
}
finally
{
    Environment.SetEnvironmentVariable(ReleaseProjectBootstrap.WorkspaceEnvironmentVariable, workspaceBefore);
}

// ---- copying a Spyro Editor project in ----
string sourceProjects = Path.Combine(scratch, "Spyro Editor", "Projects"), destination = Path.Combine(scratch, "Spyro Multi-Editor", "Projects");
string source = MakeProject(sourceProjects, "default-project", "Default Project");
MakeProject(sourceProjects, "lost-fleet", "Lost Fleet", lastOpened: DateTimeOffset.UtcNow.AddDays(-3));
Directory.CreateDirectory(Path.Combine(sourceProjects, "notes"));
File.WriteAllText(Path.Combine(sourceProjects, "notes", "readme.txt"), "not a project");
Write(source, "stonehill-level-text-edit-plan.json", "{\"name\":\"ROCKY HILL\"}");
Write(source, "_local/settings/source-disc.json", "{\"imagePath\":\"/somewhere/Spyro.bin\"}");
Write(source, "_local/settings/last-level.json", "{\"levelKey\":\"stonehill\"}");
Write(source, "_local/.app/support-ownership.json", "{}");
Write(source, "_local/.app/support-sync.lock", "");
Write(source, "_local/authored-native/stage-1.dat", new string('n', 4096));
Write(source, "_local/authored-materials/grass.png", "png");
Write(source, "support/spyro-level-catalog.json", "{}");
Write(source, "output/Spyro Editor - All Saved Edits.bin", new string('b', 8192));
Write(source, "output/Spyro Editor - All Saved Edits.cue", "FILE");
Write(source, "editor-cache/index.json", "read from the disc");
Write(source, "custom-skyboxes/dusk/sky.json", "{\"sky\":1}");
Write(source, ".DS_Store", "finder");
Directory.CreateDirectory(Path.Combine(source, "empty-folder"));
File.WriteAllText(Path.Combine(scratch, "outside.txt"), "outside the project");
File.CreateSymbolicLink(Path.Combine(source, "linked.txt"), Path.Combine(scratch, "outside.txt"));
string[] sourceBefore = Listing(sourceProjects);

var found = ProjectCopyIn.FindProjects(sourceProjects);
Check(found.Count == 2 && found[0].FolderName == "default-project" && found[0].DisplayName == "Default Project" && found[1].DisplayName == "Lost Fleet" && found.All(p => p.Readable),
    "it finds the two projects (most recent first) and not a folder without a manifest");
Check(ProjectCopyIn.FindProjects(Path.Combine(scratch, "nowhere")).Count == 0, "a missing projects folder has none");
Check(ProjectCopyIn.SuggestName(found[0], destination) == "Default Project", "with nothing in the way the copy keeps its name");
Directory.CreateDirectory(Path.Combine(destination, "default-project"));
File.WriteAllText(Path.Combine(destination, "default-project", "spyro-project.json"), "{\"schemaVersion\":1,\"projectId\":\"default-project\",\"displayName\":\"Default Project\"}");
string[] destinationBefore = Listing(destination);
Check(ProjectCopyIn.SuggestName(found[0], destination) == "Default Project (from Spyro Editor)", "beside the Multi-Editor's own default project it is offered as \"(from Spyro Editor)\"");

foreach (string clobber in new[] { "Default Project", "default project", "DEFAULT-PROJECT", "Default  Project!" })
{
    Check(ProjectCopyIn.RefusalFor(source, destination, clobber)?.Contains("already in", StringComparison.Ordinal) == true, "refuses the name of an existing project: " + clobber);
    await ThrowsAsync<InvalidOperationException>(() => ProjectCopyIn.CopyAsync(source, destination, clobber, "test"), "copying over an existing project: " + clobber);
}
Check(ProjectCopyIn.RefusalFor(source, destination, "  ") != null, "refuses an empty name");
Check(ProjectCopyIn.RefusalFor(Path.Combine(sourceProjects, "notes"), destination, "Notes")?.Contains("not a Spyro Editor project", StringComparison.Ordinal) == true, "refuses a folder that is not a project");
Check(ProjectCopyIn.RefusalFor(Path.Combine(destination, "default-project"), destination, "Again")?.Contains("own projects folder", StringComparison.Ordinal) == true, "refuses a project already in the Multi-Editor's folder");
Check(ProjectCopyIn.RefusalFor(source, Path.Combine(source, "inner"), "Inside") != null, "refuses copying a project into itself");
Check(Listing(destination).SequenceEqual(destinationBefore) && Listing(sourceProjects).SequenceEqual(sourceBefore), "refusals change nothing on either side");

// A copy that fails part-way leaves nothing (and the source as it was).
await ThrowsAsync<IOException>(() => ProjectCopyIn.CopyAsync(source, destination, "Broken", "test",
    faultForTesting: path => { if (path.StartsWith("editor-cache", StringComparison.Ordinal)) throw new IOException("The disk refused."); }), "a failing copy");
Check(Listing(destination).SequenceEqual(destinationBefore) && Listing(sourceProjects).SequenceEqual(sourceBefore), "a copy that fails leaves nothing and changes nothing");

// The project changing while it is read (Spyro Editor saving): refused, nothing left.
string racing = Path.Combine(source, "stonehill-level-text-edit-plan.json");
string racingText = File.ReadAllText(racing);
DateTime racingTime = File.GetLastWriteTimeUtc(racing);
await ThrowsAsync<IOException>(() => ProjectCopyIn.CopyAsync(source, destination, "Racing", "test",
    faultForTesting: path => { if (path == "editor-cache/index.json") { File.WriteAllText(racing, racingText + " "); } }), "a project that changes while copied",
    e => Check(e.Message.Contains("changed while it was being copied", StringComparison.Ordinal), "it says the project changed: " + e.Message));
Check(Listing(destination).SequenceEqual(destinationBefore), "a raced copy leaves nothing");
File.WriteAllText(racing, racingText); File.SetLastWriteTimeUtc(racing, racingTime);
Check(Listing(sourceProjects).SequenceEqual(sourceBefore), "(the test put the source back as it was)");

// The copy.
var progress = new List<string>();
ProjectCopyIn.Result result = await ProjectCopyIn.CopyAsync(source, destination, "Default Project (from Spyro Editor)", "Spyro Multi-Editor 0.1 (0.1.0)",
    progress: new Progress<string>(progress.Add));
string copy = Path.Combine(destination, "default-project-from-spyro-editor");
Check(result.ProjectRoot == copy && result.ProjectId == "default-project-from-spyro-editor" && result.DisplayName == "Default Project (from Spyro Editor)" && Directory.Exists(copy),
    "the copy is a new project folder named after the copy");
foreach (string kept in new[] { "stonehill-level-text-edit-plan.json", "_local/settings/source-disc.json", "_local/settings/last-level.json", "_local/authored-materials/grass.png",
             "editor-cache/index.json", "custom-skyboxes/dusk/sky.json" })
    Check(File.Exists(Path.Combine(copy, kept)) && File.ReadAllText(Path.Combine(copy, kept)) == File.ReadAllText(Path.Combine(source, kept)) &&
          File.GetLastWriteTimeUtc(Path.Combine(copy, kept)) == File.GetLastWriteTimeUtc(Path.Combine(source, kept)), "copied whole, with its date: " + kept);
Check(Directory.Exists(Path.Combine(copy, "empty-folder")) && Directory.Exists(Path.Combine(copy, "output")) && !Directory.EnumerateFileSystemEntries(Path.Combine(copy, "output")).Any(),
    "empty folders come; the output folder comes empty");
foreach (string left in new[] { "support", "_local/.app", "_local/authored-native", ".DS_Store", "linked.txt" })
    Check(!Path.Exists(Path.Combine(copy, left)), "left out: " + left);
Check(result.FilesCopied == 7 && result.LeftOut.Count == 4 && result.LeftOut[0].StartsWith("the games it made (2 files", StringComparison.Ordinal) &&
      result.LeftOut[1].Contains("3 files", StringComparison.Ordinal) && result.LeftOut[2].Contains("1 file", StringComparison.Ordinal) && result.LeftOut[3] == "1 link",
    "it says what was left out: " + string.Join("; ", result.LeftOut) + $" ({result.FilesCopied} files copied)");
var manifest = JsonSerializer.Deserialize<EditorProjectManifest>(File.ReadAllText(Path.Combine(copy, "spyro-project.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
Check(manifest.ProjectId == "default-project-from-spyro-editor" && manifest.DisplayName == "Default Project (from Spyro Editor)" &&
      manifest.MigratedFrom.Contains("Copied by Spyro Multi-Editor 0.1", StringComparison.Ordinal) && manifest.MigratedFrom.Contains(source, StringComparison.Ordinal) &&
      manifest.SchemaVersion == 1 && manifest.LastEditorVersion == "Spyro Editor 2.5 (2.5.0)", "the copy's manifest is its own and says where it came from");
Check(progress.Count > 0 && progress[^1].StartsWith("Copied 7 of 7 files", StringComparison.Ordinal), "it reports its progress");
Check(Listing(sourceProjects).SequenceEqual(sourceBefore), "the Spyro Editor project is exactly as it was (every file, size and date; nothing added beside it)");
Check(!Directory.EnumerateDirectories(destination).Any(d => Path.GetFileName(d).StartsWith(".copying-", StringComparison.Ordinal)), "no hidden copy is left in the projects folder");
await ThrowsAsync<InvalidOperationException>(() => ProjectCopyIn.CopyAsync(source, destination, "Default Project (from Spyro Editor)", "test"), "copying again under the same name");
Check(ProjectCopyIn.SuggestName(found[0], destination) == "Default Project (from Spyro Editor) 2", "the next copy is offered a new name");

// The source stays usable while it is being copied: a file held open for writing (as Spyro Editor holds its files) is read.
using (FileStream held = new(Path.Combine(source, "custom-skyboxes", "dusk", "sky.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
{
    ProjectCopyIn.Result second = await ProjectCopyIn.CopyAsync(source, destination, "Held Open", "test", includeGames: true);
    Check(second.ProjectId == "held-open" && File.Exists(Path.Combine(second.ProjectRoot, "custom-skyboxes", "dusk", "sky.json")) &&
          File.Exists(Path.Combine(second.ProjectRoot, "output", "Spyro Editor - All Saved Edits.bin")) && second.LeftOut.All(l => !l.StartsWith("the games", StringComparison.Ordinal)),
        "a file another program holds open is copied, and the games come when asked");
}
// ...and no handle of the copy is left on the source: every file can now be opened exclusively.
foreach (string file in Directory.EnumerateFiles(source, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
    using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None)) { }
checks++;
Check(Listing(sourceProjects).SequenceEqual(sourceBefore), "the source is still unchanged");

Directory.Delete(scratch, recursive: true);
Console.WriteLine($"PRODUCT_IDENTITY_OK checks={checks}");
return 0;

static string MakeProject(string root, string folder, string displayName, DateTimeOffset? lastOpened = null)
{
    string path = Path.Combine(root, folder);
    Directory.CreateDirectory(path);
    var manifest = new EditorProjectManifest(1, folder, displayName, DateTimeOffset.UtcNow.AddDays(-30), lastOpened ?? DateTimeOffset.UtcNow, "Spyro Editor 2.5 (2.5.0)", "");
    File.WriteAllText(Path.Combine(path, "spyro-project.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true }));
    return path;
}

static void Write(string root, string relative, string text)
{
    string path = Path.Combine(root, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, text);
}

/// <summary>Every entry under <paramref name="root"/> with its size and date (links as links), sorted.</summary>
static string[] Listing(string root) =>
    [.. new DirectoryInfo(root).EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
        .Select(e => e.LinkTarget != null ? $"{Path.GetRelativePath(root, e.FullName)} -> {e.LinkTarget}"
            : e is FileInfo f ? $"{Path.GetRelativePath(root, f.FullName)} {f.Length} {f.LastWriteTimeUtc:O}" : Path.GetRelativePath(root, e.FullName) + "/")
        .OrderBy(s => s, StringComparer.Ordinal)];
