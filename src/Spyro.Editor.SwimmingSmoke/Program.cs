using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

// Swimming in Spyro the Dragon for levels made for Spyro 2 or Year of the Dragon (NativeSwimming).
//   (no arguments)                       source-free checks
//   --source USA.bin [SPYRO2.bin]         the controller on the original game and optional donor sound checks (read only)
//   --survey YOTD.bin                    each Year of the Dragon level's swimmable water (collision triangles, flat area)
//   --build YOTD.bin USA.bin workspace level target out.bin [--off]
//                                        manual disc mode: import the level into the target's place and make a game
//                                        that starts there (--off: the same level as a Spyro the Dragon level, whose
//                                        water costs a life)
if (args.Length == 0) return SourceFree.Run();
if (args.Length is 2 or 3 && args[0] == "--source") return Source.Run(args[1], args.Length == 3 ? args[2] : null);
if (args.Length == 2 && args[0] == "--survey") { Disc.Survey(args[1]); return 0; }
if (args.Length == 3 && args[0] == "--where")
{
    // --where image.bin levelId: the controller's entry and data addresses in a built game (for the emulator scripts)
    var image = UniversalDiscImage.Read(args[1]);
    int id = int.Parse(args[2]), index = id == 65 ? 35 : (id / 10 - 1) * 6 + id % 10;
    // Past the save map's head a level whose rows are saved through a map keeps in front of the controller.
    byte[] overlay = image.EntryBytes(9 + 2 * index);
    if (NativeSwimming.InstalledController(image.Exe, id, overlay) is not { } controller)
    {
        Console.Error.WriteLine($"No recognized swim controller in level {id}.");
        return 1;
    }
    var bindings = UniversalExeBindings.Read(image.Exe, id);
    uint entry = NativeMobySaveMap.Behind(overlay, bindings[UniversalExeBindings.UpdateGlobal].Value);
    Console.WriteLine($"entry 0x{entry:X8} data 0x{controller.Mode:X8} code {controller.Mode - entry} bytes");
    return 0;
}
if (args.Length == 1 && args[0] == "--offsets")
{
    // --offsets: where the controller's data lies past its entry (a place's controller, a world level's, the liquids' light alone)
    foreach (var (name, parts) in new[] { ("place", NativeSwimming.ControllerParts(0x80080000, 0x80010000, 0x80010004)),
        ("world", NativeSwimming.ControllerParts(0x80080000, 0x80010000, NativeSwimming.RuntimeChain)),
        ("liquids", NativeSwimming.LiquidLightParts(0x80080000, 0x80010000, 0x80010004)), ("liquids-world", NativeSwimming.LiquidLightParts(0x80080000, 0x80010000, NativeSwimming.RuntimeChain)) })
        Console.WriteLine($"{name}: data +0x{parts.Data - parts.Entry:X} late +0x{parts.Late - parts.Entry:X} code {parts.Code.Length} bytes");
    Console.WriteLine($"data bytes {NativeSwimming.DataBytes}, shimmer {NativeSwimming.ShimmerBytes}, room {NativeSwimming.RoomNeeded}, liquids room {NativeSwimming.LiquidRoomNeeded}");
    return 0;
}
if (args.Length == 3 && args[0] == "--detect")
{
    // --detect image.bin levelId: why the swim controller is (not) found in a built game
    var image = UniversalDiscImage.Read(args[1]);
    int id = int.Parse(args[2]), index = id == 65 ? 35 : (id / 10 - 1) * 6 + id % 10;
    var overlay = image.EntryBytes(9 + 2 * index);
    var bound = UniversalExeBindings.Read(image.Exe, id);
    uint entry = NativeMobySaveMap.Behind(overlay, bound[UniversalExeBindings.UpdateGlobal].Value);
    long at = entry - UniversalOverlay.Base;
    Console.WriteLine($"update {bound[UniversalExeBindings.UpdateGlobal].Value:X8} entry {entry:X8} overlay {overlay.Length}");
    var (code, _, data) = NativeSwimming.ControllerCode(entry, 0x80010000);
    var (late, _, _, lateAt) = NativeSwimming.ControllerParts(entry, 0x80010000, bound[UniversalExeBindings.ParticleUpdateGlobal].Value);
    int Diff(byte[] c) { for (int i = 0; i < c.Length; i += 4) if (BitConverter.ToUInt32(c, i) != BitConverter.ToUInt32(overlay, (int)at + i)) return i; return -1; }
    Console.WriteLine($"plain {code.Length} first diff {Diff(code)}; late {late.Length} first diff {Diff(late)} late at {lateAt:X8}");
    Console.WriteLine(NativeSwimming.InstalledController(image.Exe, id, overlay) is { } c ? $"found {c.Mode:X8}" : "not found");
    foreach (uint a in new uint[] { bound[UniversalExeBindings.UpdateGlobal].Value, bound[UniversalExeBindings.UpdateGlobal].Value + 16 })
        Console.WriteLine($"{a:X8}: {string.Join(" ", Enumerable.Range(0, 8).Select(k => BitConverter.ToUInt32(overlay, (int)(a - UniversalOverlay.Base) + 4 * k).ToString("X8")))}");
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
if (args.Length == 5 && args[0] == "--build-scene") return await Disc.BuildScene(args[1], args[2], args[3], args[4]);
Console.WriteLine("usage: (no arguments) | --survey YOTD.bin | --build YOTD.bin USA.bin workspace level target out.bin [--off]");
return 2;
