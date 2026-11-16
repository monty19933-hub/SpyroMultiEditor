using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

// Swimming in Spyro the Dragon for levels made for Spyro 2 or Year of the Dragon (NativeSwimming).
//   (no arguments)                       source-free checks
//   --source USA.bin                     the controller added to every ground level of the original game (read only)
//   --survey YOTD.bin                    each Year of the Dragon level's swimmable water (collision triangles, flat area)
//   --build YOTD.bin USA.bin workspace level target out.bin [--off]
//                                        manual disc mode: import the level into the target's place and make a game
//                                        that starts there (--off: the same level as a Spyro the Dragon level, whose
//                                        water costs a life)
if (args.Length == 0) return SourceFree.Run();
if (args.Length >= 2 && args[0] == "--source") return Source.Run(args[1]);
if (args.Length == 2 && args[0] == "--survey") { Disc.Survey(args[1]); return 0; }
if (args.Length == 3 && args[0] == "--where")
{
    // --where image.bin levelId: the controller's entry and data addresses in a built game (for the emulator scripts)
    var exe = UniversalDiscImage.Read(args[1]).Exe;
    uint entry = UniversalExeBindings.Read(exe, int.Parse(args[2]))[UniversalExeBindings.UpdateGlobal].Value;
    var (code, at, data) = NativeSwimming.ControllerCode(entry, UniversalOverlay.Base);
    Console.WriteLine($"entry 0x{at:X8} data 0x{data:X8} code {code.Length} bytes");
    return 0;
}
if (args.Length == 4 && args[0] == "--compare")
{
    // --compare on.bin off.bin levelId: what swimming changes in a game (the same level made with and without it)
    var on = UniversalDiscImage.Read(args[1]); var off = UniversalDiscImage.Read(args[2]);
    int level = int.Parse(args[3]);
    var words = Enumerable.Range(0, on.Exe.Length / 4).Where(k => BitConverter.ToUInt32(on.Exe, 4 * k) != BitConverter.ToUInt32(off.Exe, 4 * k))
        .Select(k => 0x8000F800u + 4 * (uint)k).ToList();
    var b = UniversalExeBindings.Read(off.Exe, level);
    var allowed = new[] { b[UniversalExeBindings.UpdateGlobal], b[UniversalExeBindings.CopyBufferGlobal] }.SelectMany(x => new[] { x.LuiAddress, x.AddiuAddress }).ToHashSet();
    var entries = Enumerable.Range(0, 256).Where(e => !on.EntryBytes(e).AsSpan().SequenceEqual(off.EntryBytes(e))).ToList();
    Console.WriteLine($"executable words that differ: {string.Join(" ", words.Select(w => $"0x{w:X8}"))} (level {level}'s update and copy-buffer bindings: {words.All(allowed.Contains)})");
    Console.WriteLine($"WAD entries that differ: {string.Join(" ", entries)}");
    bool ok = words.All(allowed.Contains) && words.Count > 0 && entries.Count == 2 && entries[1] == entries[0] + 1;
    Console.WriteLine(ok ? "SWIM_COMPARE_OK" : "SWIM_COMPARE_DIFFERS");
    return ok ? 0 : 1;
}
if (args.Length >= 6 && args[0] == "--depths") return await Disc.Depths(args[1], args[2], args[3], args[4], args[5..]);
if (args.Length is 7 or 8 && args[0] == "--build") return await Disc.Build(args[1], args[2], args[3], args[4], args[5], args[6], args.Length == 8 && args[7] == "--off");
Console.WriteLine("usage: (no arguments) | --survey YOTD.bin | --build YOTD.bin USA.bin workspace level target out.bin [--off]");
return 2;
