namespace Spyro.Editor.Core.Exporting;

/// <summary>The working copy a Create BIN writes into: a copy of the user's disc image that the editor can write. A disc
/// image kept read-only (copied from a CD, or protected by its owner) gives File.Copy's copy the same mode on macOS and
/// Linux, so the copy is made writable (the source is only read and keeps its own mode); a read-only copy left by an
/// earlier try is replaced.</summary>
public static class DiscImageCopy
{
    public static void WritableCopy(string source, string destination)
    {
        ExportArtifactTransaction.RequireSourceSeparation(source, null, destination);
        if (File.Exists(destination)) new FileInfo(destination).IsReadOnly = false;
        File.Copy(source, destination, overwrite: true);
        new FileInfo(destination).IsReadOnly = false;
    }
}
