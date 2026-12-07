using System.Reflection;

namespace Spyro.Editor.Core.Product;

/// <summary>
/// Which app this build is. One codebase makes two apps: <b>Spyro Editor</b> (the stable Spyro the Dragon editor, the
/// default) and <b>Spyro Multi-Editor</b> (the three-game editor, built with <c>-p:SpyroProduct=MultiEditor</c>).
/// Everything that names the app, where it keeps its settings, logs and projects, its Mac bundle and Windows launcher,
/// and the GitHub repository its updater reads comes from here, so the two install side by side and never share state
/// (and the Multi-Editor can never change a project into something Spyro Editor cannot read).
/// <para>The build writes the choice into Spyro.Editor.Core and Spyro.Editor.App as
/// <c>[AssemblyMetadata("SpyroEditorProduct", "SpyroEditor" | "MultiEditor")]</c> (Directory.Build.props). An assembly
/// without that attribute (every build before the switch existed) is Spyro Editor.</para>
/// <para>The <c>SPYRO_EDITOR_*</c> folder overrides (SPYRO_EDITOR_DATA_ROOT, SPYRO_EDITOR_PROJECTS_ROOT,
/// SPYRO_EDITOR_DIAGNOSTICS_DIR, SPYRO_EDITOR_WORKSPACE) keep their names and win over these defaults in both apps.</para>
/// </summary>
public sealed class ProductIdentity
{
    /// <summary>The assembly metadata key the build writes the product into.</summary>
    public const string MetadataKey = "SpyroEditorProduct";

    public static readonly ProductIdentity SpyroEditor = new(
        id: "SpyroEditor",
        displayName: "Spyro Editor",
        isBeta: false,
        folderName: "Spyro Editor",
        unixFolderName: "spyro-editor",
        packagePrefix: "SpyroEditor",
        macAppBundleName: "Spyro Editor.app",
        macBundleIdentifier: "local.spyro.editor",
        windowsLauncherName: "Launch Spyro Editor.bat",
        gitHubOwner: "monty19933-hub",
        gitHubRepository: "Spyro1Editor",
        firstReleaseMajor: 1,
        hasLegacyBetaChannel: true);

    public static readonly ProductIdentity MultiEditor = new(
        id: "MultiEditor",
        displayName: "Spyro Multi-Editor",
        // A beta from 0.1; out of beta from 1.0.
        isBeta: false,
        folderName: "Spyro Multi-Editor",
        unixFolderName: "spyro-multi-editor",
        packagePrefix: "SpyroMultiEditor",
        macAppBundleName: "Spyro Multi-Editor.app",
        macBundleIdentifier: "local.spyro.multieditor",
        windowsLauncherName: "Launch Spyro Multi-Editor.bat",
        gitHubOwner: "monty19933-hub",
        gitHubRepository: "SpyroMultiEditor",
        firstReleaseMajor: 0,
        hasLegacyBetaChannel: false);

    public static IReadOnlyList<ProductIdentity> All { get; } = [SpyroEditor, MultiEditor];

    private static readonly ProductIdentity Built = FromAssembly(typeof(ProductIdentity).Assembly);
    private static ProductIdentity? _testingOverride;

    private ProductIdentity(
        string id,
        string displayName,
        bool isBeta,
        string folderName,
        string unixFolderName,
        string packagePrefix,
        string macAppBundleName,
        string macBundleIdentifier,
        string windowsLauncherName,
        string gitHubOwner,
        string gitHubRepository,
        int firstReleaseMajor,
        bool hasLegacyBetaChannel)
    {
        Id = id;
        DisplayName = displayName;
        IsBeta = isBeta;
        FolderName = folderName;
        UnixFolderName = unixFolderName;
        PackagePrefix = packagePrefix;
        MacAppBundleName = macAppBundleName;
        MacBundleIdentifier = macBundleIdentifier;
        WindowsLauncherName = windowsLauncherName;
        GitHubOwner = gitHubOwner;
        GitHubRepository = gitHubRepository;
        FirstReleaseMajor = firstReleaseMajor;
        HasLegacyBetaChannel = hasLegacyBetaChannel;
    }

    /// <summary>The value of the <see cref="MetadataKey"/> attribute and of the SpyroProduct MSBuild property.</summary>
    public string Id { get; }
    /// <summary>The app's name; its releases are "<c>{DisplayName} X.Y</c>".</summary>
    public string DisplayName { get; }
    /// <summary>A beta app says so in its window title.</summary>
    public bool IsBeta { get; }
    /// <summary>The folder name under Application Support, Logs, Documents and %LOCALAPPDATA%.</summary>
    public string FolderName { get; }
    /// <summary>The folder name under $XDG_DATA_HOME.</summary>
    public string UnixFolderName { get; }
    /// <summary>Release packages are "<c>{PackagePrefix}-VX.Y-{rid}.zip</c>"; also the updater's User-Agent product.</summary>
    public string PackagePrefix { get; }
    public string MacAppBundleName { get; }
    public string MacBundleIdentifier { get; }
    public string WindowsLauncherName { get; }
    public string GitHubOwner { get; }
    /// <summary>The only repository whose releases this app's updater reads.</summary>
    public string GitHubRepository { get; }
    /// <summary>The lowest major version a release may have: Spyro Editor's releases start at 1.0, the Multi-Editor
    /// beta's at 0.1.</summary>
    public int FirstReleaseMajor { get; }
    /// <summary>Spyro Editor Beta V2–V6 (prereleases on Spyro1Editor) are Spyro Editor's history only.</summary>
    public bool HasLegacyBetaChannel { get; }

    /// <summary>What the app offers that only makes sense in it: copying a Spyro Editor project into the beta.</summary>
    public bool OffersCopyFromSpyroEditor => !ReferenceEquals(this, SpyroEditor);

    /// <summary>" (beta)" for a beta app, nothing otherwise.</summary>
    public string TitleSuffix => IsBeta ? " (beta)" : "";

    /// <summary>The window title for a release, e.g. "Spyro Multi-Editor 1.0" (a beta app's ends " (beta)").</summary>
    public string WindowTitle(string releaseDisplayName) =>
        (string.IsNullOrWhiteSpace(releaseDisplayName) ? DisplayName : releaseDisplayName.Trim()) + TitleSuffix;

    /// <summary>The product this process was built as (or the one a test put in its place).</summary>
    public static ProductIdentity Current => _testingOverride ?? Built;

    /// <summary>The product Spyro.Editor.Core was built as, whatever a test put in its place.</summary>
    public static ProductIdentity BuiltAs => Built;

    /// <summary>The product the build wrote into <paramref name="assembly"/>; Spyro Editor when it wrote none.</summary>
    public static ProductIdentity FromAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        string[] values = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Where(attribute => string.Equals(attribute.Key, MetadataKey, StringComparison.Ordinal))
            .Select(attribute => attribute.Value ?? "")
            .ToArray();
        return FromMetadataValues(values, assembly.GetName().Name ?? "assembly");
    }

    /// <summary>The product named by the <see cref="MetadataKey"/> values read from an assembly: none means Spyro
    /// Editor; more than one, or an unknown name, is refused.</summary>
    public static ProductIdentity FromMetadataValues(IReadOnlyList<string> values, string source)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
            return SpyroEditor;
        if (values.Count != 1 || !TryFromId(values[0], out ProductIdentity product))
            throw new InvalidDataException($"The {source} has invalid {MetadataKey} metadata: {string.Join(", ", values)}.");
        return product;
    }

    public static bool TryFromId(string? id, out ProductIdentity product)
    {
        product = All.FirstOrDefault(candidate => string.Equals(candidate.Id, id, StringComparison.Ordinal))!;
        return product != null;
    }

    public static ProductIdentity FromId(string id) =>
        TryFromId(id, out ProductIdentity product)
            ? product
            : throw new ArgumentException($"Unknown Spyro product '{id}'. Expected SpyroEditor or MultiEditor.", nameof(id));

    // ---------------------------------------------------------------- folders (paths only; nothing is created)

    /// <summary>Settings, update downloads and backups: ~/Library/Application Support/{FolderName} on a Mac,
    /// %LOCALAPPDATA%\{FolderName} on Windows, $XDG_DATA_HOME/{UnixFolderName} elsewhere.</summary>
    public string DefaultDataRoot()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS())
            return Path.Combine(home, "Library", "Application Support", FolderName);
        if (OperatingSystem.IsWindows())
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(local))
                local = Path.Combine(home, "AppData", "Local");
            return Path.Combine(local, FolderName);
        }
        string xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? "";
        if (string.IsNullOrWhiteSpace(xdg))
            xdg = Path.Combine(home, ".local", "share");
        return Path.Combine(xdg, UnixFolderName);
    }

    /// <summary>Projects: Documents/{FolderName}/Projects.</summary>
    public string DefaultProjectsRoot()
    {
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documents))
            documents = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");
        return Path.Combine(documents, FolderName, "Projects");
    }

    /// <summary>Logs: ~/Library/Logs/{FolderName} on a Mac, %LOCALAPPDATA%\{FolderName}\Logs elsewhere.</summary>
    public string DefaultLogDirectory()
    {
        if (OperatingSystem.IsMacOS())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Logs", FolderName);
        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localData))
            localData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        return Path.Combine(localData, FolderName, "Logs");
    }

    /// <summary>Where logs go when the usual folder cannot be written.</summary>
    public string FallbackLogDirectory() => Path.Combine(Path.GetTempPath(), PackagePrefix, "Logs");

    /// <summary>The other app's default folders (projects and settings) that this app must never open as its own
    /// project, compared by name only (nothing on disk is touched, so no privacy prompt).</summary>
    public string? OtherProductOwning(string path)
    {
        string candidate;
        try
        {
            candidate = Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
        foreach (ProductIdentity other in All)
        {
            if (ReferenceEquals(other, this))
                continue;
            if (IsSameOrInside(candidate, other.DefaultProjectsRoot()) || IsSameOrInside(candidate, other.DefaultDataRoot()))
                return other.DisplayName;
        }
        return null;
    }

    public override string ToString() => DisplayName;

    internal static IDisposable UseForTesting(ProductIdentity product)
    {
        ArgumentNullException.ThrowIfNull(product);
        ProductIdentity? before = _testingOverride;
        _testingOverride = product;
        return new Restore(before);
    }

    private static bool IsSameOrInside(string candidate, string parent)
    {
        StringComparison comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        static string WithSeparator(string value)
        {
            string trimmed = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
            return Path.EndsInDirectorySeparator(trimmed) ? trimmed : trimmed + Path.DirectorySeparatorChar;
        }
        return WithSeparator(candidate).StartsWith(WithSeparator(parent), comparison);
    }

    private sealed class Restore(ProductIdentity? before) : IDisposable
    {
        private bool _done;
        public void Dispose()
        {
            if (_done)
                return;
            _done = true;
            _testingOverride = before;
        }
    }
}
