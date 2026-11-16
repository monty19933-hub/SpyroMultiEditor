using Spyro.Editor.Core.Spyro2;

/// <summary>Study: a level's data entry size after each stage of Create BIN (look, ground and objects, brought objects,
/// colours), with its sub-files.</summary>
internal static class SizeProbe
{
    public static int Run(string image, string editsPath, int levelIndex)
    {
        var disc = new Spyro2Disc(image);
        var level = Spyro2Levels.All[levelIndex];
        var edits = Spyro2LookWriter.Find(Spyro2Edits.Read(editsPath), level)!;
        string Subs(byte[] e) => string.Join(" ", Spyro2LevelData.Subfile(e, level.Name).Take(4).Select(s => $"{s.Offset:X}+{s.Size:X}"));
        byte[] release = Spyro2Levels.ReadEntry(disc, level);
        Console.WriteLine($"release      {release.Length,9:N0}  {Subs(release)}");
        byte[] look = Spyro2LookWriter.Entry(disc, level, edits);
        Console.WriteLine($"look         {look.Length,9:N0}  {Subs(look)}");
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, look);
        var w = Spyro2LevelWriter.Apply(level, look, edits, room);
        Console.WriteLine($"ground+objs  {w.Entry.Length,9:N0}  {Subs(w.Entry)}");
        var i = Spyro2ObjectImport.Write(disc, w, edits);
        Console.WriteLine($"brought      {i.Entry.Length,9:N0}  {Subs(i.Entry)}");
        return 0;
    }
}
