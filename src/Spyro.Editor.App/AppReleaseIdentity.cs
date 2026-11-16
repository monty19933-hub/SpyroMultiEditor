using System.Reflection;
using Spyro.Editor.Core.Product;
using Spyro.Editor.Core.Updates;

namespace Spyro.Editor.App;

internal static class AppReleaseIdentity
{
    private static readonly Lazy<EditorBetaReleaseVersion> PublicVersion = new(ReadPublicVersion);

    public static EditorBetaReleaseVersion BetaVersion => PublicVersion.Value;
    public static EditorStableReleaseVersion? StableVersion { get; } = ReadStableVersion();
    public static bool IsStable => StableVersion != null;
    public static string DisplayName => StableVersion?.DisplayName ?? BetaVersion.DisplayName;
    /// <summary>Spyro Editor or Spyro Multi-Editor (<see cref="ProductIdentity"/>).</summary>
    public static ProductIdentity Product => ProductIdentity.Current;
    /// <summary>The window title of a release: "Spyro Editor 2.5", "Spyro Multi-Editor 0.1 (beta)".</summary>
    public static string WindowTitle => Product.WindowTitle(DisplayName);
    private static EditorStableReleaseVersion? ReadStableVersion()
    {
        var metadata=typeof(AppReleaseIdentity).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();
        // The App and the Core it runs with must be the same product (a mixed build would name one app and keep the
        // other's folders).
        ProductIdentity appProduct=ProductIdentity.FromMetadataValues([.. metadata.Where(a=>a.Key==ProductIdentity.MetadataKey).Select(a=>a.Value??"")],"application assembly");
        if(!ReferenceEquals(appProduct,ProductIdentity.BuiltAs))throw new InvalidOperationException($"The application was built as {appProduct.DisplayName} but its Spyro.Editor.Core as {ProductIdentity.BuiltAs.DisplayName}.");
        var channel=metadata.Where(a=>a.Key==EditorStableAssemblyReleaseIdentityReader.ChannelMetadataKey).ToArray();
        var stable=metadata.Where(a=>a.Key==EditorStableAssemblyReleaseIdentityReader.PublicReleaseMetadataKey).ToArray();
        var schema=metadata.Where(a=>a.Key==EditorStableAssemblyReleaseIdentityReader.ReleaseManifestSchemaMetadataKey).ToArray();
        if(channel.Length==0&&stable.Length==0&&schema.Length==0)
        {
            if(!appProduct.HasLegacyBetaChannel)throw new InvalidOperationException($"{appProduct.DisplayName} has no beta channel: its assembly must carry stable release metadata.");
            return null;
        }
        if(channel.Length!=1||channel[0].Value!="stable"||stable.Length!=1||!EditorStableReleaseVersion.TryParse(stable[0].Value,out var version,appProduct)||schema.Length!=1||schema[0].Value!="3")throw new InvalidOperationException("Invalid stable-channel assembly metadata.");
        string info=typeof(AppReleaseIdentity).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion??"";
        if(!EditorSemanticVersion.TryParse(info,out var build)||build.IsPrerelease||build.Major!=version.Major||build.Minor!=version.Minor||build.Patch!=version.Patch)throw new InvalidOperationException("Stable internal identity must match without beta/prerelease identifiers.");
        return version;
    }
    public static string InternalVersion => typeof(AppReleaseIdentity).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
        .InformationalVersion ?? "unknown";
    public static string DiagnosticVersion => $"{DisplayName} ({InternalVersion})";

    private static EditorBetaReleaseVersion ReadPublicVersion()
    {
        AssemblyMetadataAttribute[] metadata = typeof(AppReleaseIdentity).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .ToArray();
        string[] legacyValues = metadata
            .Where(attribute => string.Equals(
                attribute.Key,
                EditorAssemblyReleaseIdentityReader.BetaReleaseMetadataKey,
                StringComparison.Ordinal))
            .Select(attribute => attribute.Value ?? "")
            .ToArray();
        if (legacyValues.Length != 1 ||
            !int.TryParse(legacyValues[0], out int legacyMajor) ||
            legacyMajor <= 0 ||
            !string.Equals(
                legacyValues[0],
                legacyMajor.ToString(System.Globalization.CultureInfo.InvariantCulture),
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The app assembly is missing a valid {EditorAssemblyReleaseIdentityReader.BetaReleaseMetadataKey} value.");
        }

        string[] publicValues = metadata
            .Where(attribute => string.Equals(
                attribute.Key,
                EditorAssemblyReleaseIdentityReader.PublicReleaseMetadataKey,
                StringComparison.Ordinal))
            .Select(attribute => attribute.Value ?? "")
            .ToArray();
        EditorBetaReleaseVersion version;
        if (publicValues.Length == 0)
        {
            version = new EditorBetaReleaseVersion(legacyMajor);
        }
        else if (publicValues.Length != 1 ||
                 !EditorBetaReleaseVersion.TryParse(publicValues[0], out version) ||
                 !string.Equals(publicValues[0], version.CanonicalVersion, StringComparison.Ordinal) ||
                 version.Major != legacyMajor)
        {
            throw new InvalidOperationException(
                $"The app assembly has invalid or mismatched {EditorAssemblyReleaseIdentityReader.PublicReleaseMetadataKey} metadata.");
        }

        string[] schemaValues = metadata
            .Where(attribute => string.Equals(
                attribute.Key,
                EditorAssemblyReleaseIdentityReader.ReleaseManifestSchemaMetadataKey,
                StringComparison.Ordinal))
            .Select(attribute => attribute.Value ?? "")
            .ToArray();
        int expectedSchema = version.IsIncremental ? 2 : 1;
        if (schemaValues.Length > 0 &&
            (schemaValues.Length != 1 ||
             !int.TryParse(schemaValues[0], out int schema) ||
             !string.Equals(
                 schemaValues[0],
                 schema.ToString(System.Globalization.CultureInfo.InvariantCulture),
                 StringComparison.Ordinal) ||
             schema != expectedSchema))
        {
            throw new InvalidOperationException(
                $"The app assembly has invalid or mismatched {EditorAssemblyReleaseIdentityReader.ReleaseManifestSchemaMetadataKey} metadata.");
        }
        return version;
    }
}
