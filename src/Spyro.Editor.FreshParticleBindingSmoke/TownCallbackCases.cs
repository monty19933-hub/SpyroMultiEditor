using System.Buffers.Binary;
using System.Text.Json;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Universal;

/// <summary><c>--town-callbacks &lt;USA.bin&gt; &lt;workspace&gt; &lt;report&gt;</c>: a game with a New Level and an object
/// from another level added to Town Square. The object brings code that runs before Town Square's own, so Town Square's
/// saved changes give it update, start and memory callbacks of its own; the new level starts up through Town Square's
/// initializer. 2026-12-10 (the 1.0.1 tutorial film): Create BIN stopped with "No class switch was found in the level
/// update function" and Fix It For Me left the new level out. Now the new level is built on its own callbacks and Town
/// Square keeps its own, each in its half of the shared initializer.</summary>
internal static class TownCallbackCases
{
    internal static async Task Run(string usa, string workspace, string report)
    {
        int checks = 0;
        void Check(bool ok, string why) { if (!ok) throw new Exception("FAILED: " + why); checks++; }
        void Refuse(Action action, string words, string why)
        {
            try { action(); }
            catch (InvalidDataException e) when (e.Message.Contains(words, StringComparison.Ordinal)) { checks++; return; }
            throw new Exception("FAILED (not refused): " + why);
        }
        var catalog = LevelCatalog.Load(workspace);
        var lib = new UniversalSourceLibrary(usa, catalog);
        var town = lib.Get("townsquare");
        var original = UniversalExeBindings.Read(lib.Disc.Exe, 13);
        uint[] own = [UniversalExeBindings.CopyBufferGlobal, UniversalExeBindings.InitGlobal, UniversalExeBindings.UpdateGlobal];
        int I(byte[] row, int at) => BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(at));
        int returnRow = Enumerable.Range(0, town.Data.Scene().RowCount).First(r => BinaryPrimitives.ReadUInt16LittleEndian(town.Data.Row(r).AsSpan(0x36)) == 9);
        var at = town.Data.Row(returnRow);
        // Stone Hill's class 0x0AD (row 26) is not one of Town Square's: its code comes along and wraps Town Square's.
        const string sourceKey = "stonehill"; const int sourceRow = 26;
        Check(BinaryPrimitives.ReadUInt16LittleEndian(lib.Get(sourceKey).Data.Row(sourceRow).AsSpan(0x36)) == 0x0AD &&
              Enumerable.Range(0, town.Data.Scene().RowCount).All(r => BinaryPrimitives.ReadUInt16LittleEndian(town.Data.Row(r).AsSpan(0x36)) != 0x0AD),
            "the added object's kind is not one of Town Square's own");
        string work = Directory.CreateTempSubdirectory("spyro-fresh-town-callbacks-").FullName;
        try
        {
            string staged = Path.Combine(work, "retail-stage.bin");
            UniversalMobyExport.Apply(lib, usa, staged, catalog,
                new Dictionary<string, IReadOnlyList<UniversalMobyPlacement>> { ["townsquare"] = [new UniversalMobyPlacement(sourceKey, sourceRow, I(at, 0x0C) + 400, I(at, 0x10), I(at, 0x14))] },
                deferSpecialHooks: true);
            var stagedImage = UniversalDiscImage.Read(staged);
            var townStaged = UniversalExeBindings.Read(stagedImage.Exe, 13);
            Check(own.All(g => townStaged[g].Value != original[g].Value), "Town Square's saved changes give it update, start and memory callbacks of its own");
            Check(original.Keys.Where(g => !own.Contains(g)).All(g => townStaged[g].Value == original[g].Value), "and leave its six other callbacks as they were");

            // The new level holds a gem (one of Town Square's own kinds: the new level is built on Town Square's code).
            var meadow = StarterLevel.Create("Town Callbacks", catalog);
            int gemRow = Enumerable.Range(0, town.Data.Scene().RowCount).First(r => BinaryPrimitives.ReadUInt16LittleEndian(town.Data.Row(r).AsSpan(0x36)) is >= 0x53 and <= 0x57);
            var placed = new UniversalMobyPlacement("townsquare", gemRow, (int)MathF.Round((meadow.Spawn.X + 40) * 16), (int)MathF.Round(meadow.Spawn.Y * 16), (int)MathF.Round((meadow.Spawn.Z + 4) * 16), EditorId: "town-callbacks-new-level");
            string built = Path.Combine(work, "built.bin");
            await NativeAuthoredProjectExporter.ExportAsync(lib, catalog, [new(meadow, [placed])], null, built, work, 65, stagedRetailImage: staged);
            Check(File.Exists(built), "Create BIN makes the game the first time (it stopped: no class switch was found in the level update function)");
            var game = UniversalDiscImage.Read(built);
            bool split = NativePortalRouteFreshBinding.TryRead(game.Exe, 65, out var fresh);
            split &= NativePortalRouteFreshBinding.TryRead(game.Exe, 13, out var townFinal);
            Check(split, "the new level and Town Square each have their half of the shared initializer");
            Check(own.All(g => townFinal[g].Value == townStaged[g].Value), "Town Square keeps its own update, start and memory callbacks (its added object's code still runs)");
            Check(original.Keys.Where(g => !own.Contains(g)).All(g => townFinal[g].Value == original[g].Value && fresh[g].Value == original[g].Value),
                "both keep the six shared callbacks");
            var newOverlay = new UniversalOverlay(game.EntryBytes(79), fresh);
            Console.WriteLine($"new level: update {fresh[UniversalExeBindings.UpdateGlobal].Value:X8} start {fresh[UniversalExeBindings.InitGlobal].Value:X8} memory {fresh[UniversalExeBindings.CopyBufferGlobal].Value:X8}; " +
                $"Town Square: update {townFinal[UniversalExeBindings.UpdateGlobal].Value:X8} start {townFinal[UniversalExeBindings.InitGlobal].Value:X8} memory {townFinal[UniversalExeBindings.CopyBufferGlobal].Value:X8}");
            Check(fresh[UniversalExeBindings.UpdateGlobal].Value == original[UniversalExeBindings.UpdateGlobal].Value && fresh[UniversalExeBindings.InitGlobal].Value == original[UniversalExeBindings.InitGlobal].Value,
                "the new level runs the update and start code it was built on, not Town Square's added objects' wrapper");
            Check(UniversalDispatchAnalysis.FindUpdateSwitch(newOverlay) is not null, "the new level's update has its class switch");
            Check(new UniversalLevelData(game.EntryBytes(80)).Scene().RowCount == 1, "the new level holds its object");
            Check(game.EntryBytes(town.Level.SourceWadEntry - 1).AsSpan().SequenceEqual(stagedImage.EntryBytes(town.Level.SourceWadEntry - 1)) &&
                  game.EntryBytes(town.Level.SourceWadEntry).AsSpan().SequenceEqual(stagedImage.EntryBytes(town.Level.SourceWadEntry)),
                "Town Square's code and level are the saved changes' own");

            // Taking and giving back on their own: nothing to take from an unchanged Town Square, and a start callback the
            // shared initializer cannot reach is refused in plain words.
            byte[] alias = lib.Disc.Exe.ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(alias.AsSpan((int)(UniversalExeBindings.LevelInitJumpTable + 65 * 4 - UniversalExeBindings.ExeBase)), NativePortalRouteFreshBinding.Address);
            byte[] before = alias.ToArray();
            Check(NativePortalRouteFreshBinding.TakeTownCallbacks(lib.Disc.Exe, alias) == null && alias.AsSpan().SequenceEqual(before), "an unchanged Town Square has nothing to take");
            byte[] far = stagedImage.Exe.ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(far.AsSpan((int)(UniversalExeBindings.LevelInitJumpTable + 65 * 4 - UniversalExeBindings.ExeBase)), NativePortalRouteFreshBinding.Address);
            UniversalExeBindings.Patch(far, UniversalExeBindings.Read(far, 13)[UniversalExeBindings.InitGlobal], 0x8009F000);
            var taken = NativePortalRouteFreshBinding.TakeTownCallbacks(lib.Disc.Exe, far);
            Check(taken is { Init: 0x8009F000 } && own.All(g => UniversalExeBindings.Read(far, 65)[g].Value == original[g].Value), "Town Square's own are taken and the shared ones put back");
            Refuse(() => NativePortalRouteFreshBinding.GiveTownCallbacks(lib.Disc.Exe, far, taken!, new UniversalOverlay(town.Overlay.Bytes.ToArray(), UniversalExeBindings.Read(far, 65)), null),
                "Town Square's added objects start up from code", "a start callback out of the initializer's reach");
        }
        finally { Directory.Delete(work, recursive: true); }
        File.WriteAllText(report, JsonSerializer.Serialize(new { Checks = checks, Marker = "FRESH_TOWN_CALLBACKS_OK" }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("FRESH_TOWN_CALLBACKS_OK checks=" + checks);
    }
}
