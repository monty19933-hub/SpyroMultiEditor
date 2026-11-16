using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Universal;

/// <summary>--source USA.bin: the controller added to every ground level of the original game (read only): the level's
/// update and copy-buffer bindings are the only executable words that change, the level's own code is untouched, the
/// controller sits where its copy buffer was and goes on to the level's own update, the memory check refuses in the owner's
/// words, a level with signs keeps its marker before the new update, and the controller's code moves with its place.</summary>
static class Source
{
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new InvalidOperationException(what); }

    public static int Run(string usa)
    {
        var disc = UniversalDiscImage.Read(usa);
        byte[] original = disc.Exe.ToArray();
        int installed = 0, refused = 0;
        for (int i = 0; i < 35; i++)
        {
            int levelId = (i / 6 + 1) * 10 + i % 6, entry = 10 + 2 * i;
            if (levelId % 10 == 5) continue;                                    // flight levels never swim
            byte[] exe = original.ToArray();
            byte[] overlay = disc.EntryBytes(entry - 1), data = disc.EntryBytes(entry);
            var before = UniversalExeBindings.Read(exe, levelId);
            var ov = new UniversalOverlay(overlay, before);
            NativeSwimmingInstall result;
            try { result = NativeSwimming.Install(exe, levelId, overlay, data, $"level {levelId}"); }
            catch (InvalidDataException e)
            {
                Check(e.Message.Contains("no room for swimming") && e.Message.Contains("Take some objects out"), $"level {levelId} is refused in plain words: {e.Message}");
                Check(exe.AsSpan().SequenceEqual(original), $"a refused level {levelId} leaves the executable alone");
                refused++;
                continue;
            }
            installed++;
            var after = UniversalExeBindings.Read(exe, levelId);
            Check(after[UniversalExeBindings.UpdateGlobal].Value == result.Controller, $"level {levelId}'s update is the controller's entry");
            Check(after[UniversalExeBindings.CopyBufferGlobal].Value == result.CopyBuffer && result.CopyBuffer > ov.CopyBuffer, $"level {levelId}'s copy buffer moved past the code");
            foreach (var (global, binding) in before)
                if (global != UniversalExeBindings.UpdateGlobal && global != UniversalExeBindings.CopyBufferGlobal)
                    Check(after[global].Value == binding.Value, $"level {levelId}'s other bindings stay");
            var changed = Enumerable.Range(0, exe.Length / 4).Where(k => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(4 * k)) != BinaryPrimitives.ReadUInt32LittleEndian(original.AsSpan(4 * k)))
                .Select(k => UniversalExeBindings.ExeBase + 4 * (uint)k).ToHashSet();
            var bindingWords = new[] { before[UniversalExeBindings.UpdateGlobal], before[UniversalExeBindings.CopyBufferGlobal] }.SelectMany(b => new[] { b.LuiAddress, b.AddiuAddress }).ToHashSet();
            Check(changed.IsSubsetOf(bindingWords) && changed.Count >= 2, $"level {levelId}: only its two bindings' words change in the executable");
            int keep = checked((int)(ov.CopyBuffer - UniversalOverlay.Base));
            Check(result.Overlay.AsSpan(0, keep).SequenceEqual(overlay.AsSpan(0, keep)), $"level {levelId}'s own code is untouched");
            var (code, entryAt, _) = NativeSwimming.ControllerCode(result.Controller, ov.Update);
            Check(entryAt == result.Controller && result.Overlay.AsSpan(checked((int)(result.Controller - UniversalOverlay.Base)), code.Length).SequenceEqual(code),
                $"level {levelId}: the controller sits after the level's code and goes on to its update");
            Check(result.Controller - ov.CopyBuffer < 16 && result.Overlay.Length % 0x800 == 0 && result.BytesLeft >= 0, $"level {levelId}: placed at once, whole sectors, within memory");
        }
        Check(installed >= 20, $"most ground levels take it ({installed} did, {refused} have no room)");
        Console.WriteLine($"installed in {installed} ground levels, {refused} without room");

        // A level whose update carries the sign marker keeps it in front of the controller's entry.
        {
            int levelId = 10, entry = 10;
            byte[] exe = original.ToArray();
            byte[] overlay = disc.EntryBytes(entry - 1);
            var ov = new UniversalOverlay(overlay, UniversalExeBindings.Read(exe, levelId));
            int at = checked((int)(ov.Update - UniversalOverlay.Base));
            byte[] signed = overlay.ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(signed.AsSpan(at - 12), UniversalSpecialBehaviors.SignHookMarker);
            BinaryPrimitives.WriteUInt32LittleEndian(signed.AsSpan(at - 8), UniversalMips.EncodeJ(2, ov.Update - 0x40));
            BinaryPrimitives.WriteUInt32LittleEndian(signed.AsSpan(at - 4), 0);
            var result = NativeSwimming.Install(exe, levelId, signed, disc.EntryBytes(entry), "Artisans");
            int e = checked((int)(result.Controller - UniversalOverlay.Base));
            Check(result.Overlay.AsSpan(e - 12, 12).SequenceEqual(signed.AsSpan(at - 12, 12)), "the sign marker and its jump stand before the new update");
        }
        Console.WriteLine($"SWIM_SOURCE_OK checks={checks}");
        return 0;
    }
}
