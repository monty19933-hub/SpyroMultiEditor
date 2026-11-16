using Spyro.Editor.Core.Product;
using Spyro.Editor.Core.Updates;

// "stable:<version>" is Spyro Editor's; "stable:<product>:<version>" names the product (stable:MultiEditor:0.1).
if(args.Length==3&&args[1].StartsWith("stable:",StringComparison.Ordinal))
{
    try
    {
        string[] parts=args[1][7..].Split(':');
        ProductIdentity product=parts.Length==2?ProductIdentity.FromId(parts[0]):ProductIdentity.SpyroEditor;
        if(parts.Length>2||!EditorStableReleaseVersion.TryParse(parts[^1],out var expected,product))throw new InvalidDataException("Invalid stable version.");
        await using var file=File.OpenRead(args[0]);var identity=EditorStableAssemblyReleaseIdentityReader.Read(file,args[0]);
        if(identity.AssemblyName!=EditorStableAssemblyReleaseIdentityReader.ExpectedAssemblyName||!ReferenceEquals(identity.Product,product)||identity.PublicVersion!=expected||identity.ReleaseManifestSchema!=3||identity.InternalVersion!=args[2])throw new InvalidDataException($"Stable release assembly identity mismatch: the assembly is {identity.PublicVersion.DisplayName} ({identity.InternalVersion}); expected {expected.DisplayName} ({args[2]}).");
        Console.WriteLine($"Verified stable assembly identity: {identity.PublicVersion.DisplayName}; product {identity.Product.Id}; schema3; {identity.InternalVersion}; {args[0]}");return 0;
    }
    catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException){Console.Error.WriteLine(e.Message);return 1;}
}

if (args.Length != 3 ||
    !EditorBetaReleaseVersion.TryParse(args[1], out EditorBetaReleaseVersion expectedVersion) ||
    string.IsNullOrWhiteSpace(args[2]))
{
    Console.Error.WriteLine("Usage: Spyro.Editor.ReleaseIdentityTool <Spyro.Editor.App.dll> <public-beta-version> <internal-version>");
    return 2;
}

string assemblyPath = Path.GetFullPath(args[0]);
if (!File.Exists(assemblyPath))
{
    Console.Error.WriteLine($"Application assembly not found: {assemblyPath}");
    return 1;
}

try
{
    await using FileStream input = new(assemblyPath, FileMode.Open, FileAccess.Read, FileShare.Read);
    EditorAssemblyReleaseIdentity identity = EditorAssemblyReleaseIdentityReader.Read(input, assemblyPath);
    if (!string.Equals(identity.AssemblyName, EditorAssemblyReleaseIdentityReader.ExpectedAssemblyName, StringComparison.Ordinal) ||
        identity.PublicBetaVersion != expectedVersion.Major ||
        identity.PublicVersion != expectedVersion ||
        !identity.HasExplicitPublicVersion ||
        !identity.HasExplicitReleaseManifestSchema ||
        identity.ReleaseManifestSchema != (expectedVersion.IsIncremental ? 2 : 1) ||
        !string.Equals(identity.InternalVersion, args[2], StringComparison.Ordinal))
    {
        Console.Error.WriteLine(
            $"Release identity mismatch: assembly={identity.AssemblyName}, publicBeta={identity.PublicBetaVersion}, publicVersion={identity.PublicVersion.CanonicalVersion}, manifestSchema={identity.ReleaseManifestSchema}, internalVersion={identity.InternalVersion}; " +
            $"expected assembly={EditorAssemblyReleaseIdentityReader.ExpectedAssemblyName}, publicBeta={expectedVersion.Major}, publicVersion={expectedVersion.CanonicalVersion}, manifestSchema={(expectedVersion.IsIncremental ? 2 : 1)}, internalVersion={args[2]}.");
        return 1;
    }

    Console.WriteLine(
        $"Verified assembly identity: {identity.AssemblyName}; {identity.PublicVersion.DisplayName}; legacy beta {identity.PublicBetaVersion}; manifest schema {identity.ReleaseManifestSchema}; {identity.InternalVersion}; {assemblyPath}");
    return 0;
}
catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Release identity verification failed: {exception.Message}");
    return 1;
}
