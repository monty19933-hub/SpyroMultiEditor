using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What bringing objects from other levels into a level cost and carried.</summary>
public sealed record Spyro2ImportReport(
    Spyro2Level Level, int Objects, IReadOnlyList<string> CodeFrom, IReadOnlyList<int> CodeClasses, IReadOnlyList<int> SpawnClasses,
    IReadOnlyList<int> Models, int TextureHalfwords, int Palettes, int Sounds, int SoundBytes, int OverlayGrowth, int ModelBytes, int DataBytes,
    int MemoryGrowth, int Gems, IReadOnlyList<string> Warnings)
{
    /// <summary>The code copied, per source level (for checks).</summary>
    public Spyro2CodeBundleResult? Code { get; init; }
}

/// <summary>A Spyro 2 level's own pieces read from the release: entry, overlay, objects, models, sounds.</summary>
internal sealed class Spyro2SourceLevel
{
    public required Spyro2Level Level { get; init; }
    public required byte[] Entry { get; init; }
    public required byte[] OverlayBytes { get; init; }
    public required Spyro2Overlay Overlay { get; init; }
    public required Spyro2LogicFile Logic { get; init; }
    public required byte[] LogicBytes { get; init; }
    public required List<byte[]> Records { get; init; }
    public required List<(int Slot, int Class, int EntryOffset)> Registrations { get; init; }
    public required Spyro2SoundTable Sounds { get; init; }

    public static Spyro2SourceLevel From(Spyro2Level level, byte[] entry, byte[] overlay)
    {
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var file = Spyro2LogicFile.Parse(logic, level.Name);
        var (at, _) = file.Block(Spyro2LogicFile.ObjectBlock);
        var records = Enumerable.Range(0, file.ObjectCount).Select(i => logic.AsSpan(at + 8 + i * Spyro2Object.RecordBytes, Spyro2Object.RecordBytes).ToArray()).ToList();
        var regs = Spyro2Models.Registered(entry);
        return new()
        {
            Level = level, Entry = entry, OverlayBytes = overlay, Overlay = Spyro2Overlay.Parse(level, overlay), Logic = file, LogicBytes = logic,
            Records = records, Registrations = regs,
            Sounds = Spyro2SoundTable.Read(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), entry.AsSpan(subs[0].Offset, subs[0].Size).ToArray(), level.Name),
        };
    }

    public int ModelEnd => Registrations.Where(r => r.Slot > 0 && r.Class == 0).Select(r => r.EntryOffset).DefaultIfEmpty(0).First();

    /// <summary>The registered model of a class: (entry offset, bytes) or null.</summary>
    public (int Offset, byte[] Bytes)? Model(int cls)
    {
        int end = ModelEnd;
        foreach (var r in Registrations)
        {
            if (r.Slot == 0) continue;
            if (r.Class == 0) break;
            if (r.Class != cls) continue;
            int next = Registrations.Where(x => x.EntryOffset > r.EntryOffset).Select(x => x.EntryOffset).DefaultIfEmpty(end).Min();
            return (r.EntryOffset, Entry.AsSpan(r.EntryOffset, next - r.EntryOffset).ToArray());
        }
        return null;
    }

    public bool Registers(int cls) => Registrations.Any(r => r.Slot > 0 && r.Class == cls) && Model(cls) is not null;
}

/// <summary>Brings objects from other Spyro 2 levels into a level (USA). Everything an object of class C from level A
/// needs in level B travels with it:
/// <list type="bullet">
/// <item><b>its behaviour</b> — B's own when B's object update has a case for C (gems, the vases and baskets of most
/// levels, Zoe, Sparx, butterflies: classes every level shares are compiled into each), otherwise A's, copied into B's
/// program (<see cref="Spyro2CodeBundle"/>); likewise for the objects it makes (a vase's pieces, a creature's shots:
/// their set-up from A's spawn function when B has none for them) and the classes it turns into;</item>
/// <item><b>its model</b> (and those of what it makes) when B registers none for that class: appended to B's models
/// (sub-file 2) with a registration (64 slots, the last ending the list);</item>
/// <item><b>its pictures</b>: every texture field of a brought model is re-aimed at a copy of its texels and palette in
/// space B's texture memory leaves empty and unread (an equal palette already in B is shared);</item>
/// <item><b>its sounds</b>: each of the model's sound slots gets a new descriptor in B's sound table with the sample
/// appended to B's sample bank (within what sound memory holds);</item>
/// <item><b>its settings</b> (own data, block 9 of A's sub-file 3, with whatever its pointers lead to) and its record,
/// added after B's placed objects and copies, as copies are.</item>
/// </list>
/// Refusals (<see cref="InvalidDataException"/>) say in plain words what does not fit or cannot travel.</summary>
public static class Spyro2ObjectImport
{
    public const int Registrations = Spyro2Models.Registrations;
    private const int PersistCollected = 125;

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static void W32(Span<byte> b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b[at..], v);
    private static int Class(byte[] r) => BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36));
    private static string Name(int cls) => Spyro2Classes.Find(cls).Name;

    /// <summary>Why object <paramref name="sourceIndex"/> of <paramref name="source"/> cannot be brought into
    /// <paramref name="destination"/> on its own (null: it can). Checks everything but the room the destination's
    /// other edits leave.</summary>
    public static string? Refusal(Spyro2Disc disc, Spyro2Level destination, Spyro2Level source, int sourceIndex)
    {
        var edits = new Spyro2LevelEdits { Level = destination.Index, LevelName = destination.Name, Imported = new() };
        var data = Spyro2LevelData.Read(disc, source);
        if (sourceIndex < 0 || sourceIndex >= data.Objects.Count) return $"{source.Name} has no object {sourceIndex}.";
        var o = data.Objects[sourceIndex];
        edits.Imported.Add(source, sourceIndex, o.Position, o.Heading);
        try { _ = Spyro2Export.Preview(disc, destination, edits); return null; }
        catch (InvalidDataException e) { return e.Message; }
    }

    /// <summary>The level's write result with its brought objects added (the writer's result unchanged when there are
    /// none): the new data entry, the level's new overlay, the gems they add and the memory they use.</summary>
    public static Spyro2LevelWriteResult Write(Spyro2Disc disc, Spyro2LevelWriteResult result, Spyro2LevelEdits edits)
    {
        if (edits.Imported is not { IsEmpty: false } imports) return result;
        var level = result.Level;
        byte[] overlay = Spyro2Levels.ReadOverlay(disc, level);
        var (entry, newOverlay, report) = Apply(level, result.Entry, overlay, imports,
            l => Spyro2SourceLevel.From(l, Spyro2Levels.ReadEntry(disc, l), Spyro2Levels.ReadOverlay(disc, l)),
            disc.Executable(), result.MemoryRoom - result.MemoryGrowth);
        return result with
        {
            Entry = entry, Overlay = newOverlay, Imported = report, Gems = result.Gems + report.Gems,
            MemoryGrowth = result.MemoryGrowth + report.MemoryGrowth,
        };
    }

    /// <summary>Brings the level's imported objects into its data entry (already holding the level's other edits) and its
    /// overlay. <paramref name="sources"/> gives each source level's release entry and overlay.
    /// <paramref name="objectsBefore"/>: the objects the entry already numbers (placed and copies);
    /// <paramref name="memoryRoom"/>: bytes the level may still grow by in memory.</summary>
    internal static (byte[] Entry, byte[] Overlay, Spyro2ImportReport Report) Apply(Spyro2Level level, byte[] entry, byte[] overlay,
        Spyro2ImportEdits imports, Func<Spyro2Level, Spyro2SourceLevel> sources, byte[] executable, int memoryRoom)
    {
        string dest = level.Name;
        if (imports.IsEmpty) return (entry, overlay, Empty(level));
        if (imports.Objects.GroupBy(o => o.Id).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidDataException($"{dest} lists brought object {twice.Key} twice.");
        var b = Spyro2SourceLevel.From(level, entry, overlay);
        var bOverlay = b.Overlay;
        List<string> warnings = [];

        // Plan: whose code, whose models, whose spawn set-ups.
        Dictionary<int, Spyro2SourceLevel> code = [], models = [];
        // Classes whose code comes from the source while the destination registers a different model for them: the
        // source's model replaces it (the copied code steps the source model's animations).
        HashSet<int> replaced = [];
        Dictionary<int, Spyro2SourceLevel> spawnSetups = [];
        List<(Spyro2ImportedObject Edit, Spyro2SourceLevel From, byte[] Record)> objects = [];
        Dictionary<int, Spyro2SourceLevel> loaded = [];
        Spyro2SourceLevel Load(int index)
        {
            if (index is < 0 or >= Spyro2Levels.Count) throw new InvalidDataException($"An object brought into {dest} comes from level {index}, which the game does not have.");
            if (!loaded.TryGetValue(index, out var s)) loaded[index] = s = sources(Spyro2Levels.All[index]);
            return s;
        }
        void NeedModel(Spyro2SourceLevel a, int cls)
        {
            if (cls <= 0 || b.Registers(cls) || models.ContainsKey(cls)) return;
            if (a.Registers(cls)) models[cls] = a;
        }
        void NeedCode(Spyro2SourceLevel a, int cls, string why)
        {
            if (bOverlay.Update.Handles(cls)) { NeedModel(a, cls); return; }
            if (code.TryGetValue(cls, out var other))
            {
                if (other.Level.Index != a.Level.Index)
                    throw new InvalidDataException($"{why} can't be brought into {dest}: {Name(cls)} would need the behaviour of both {other.Level.Name} and {a.Level.Name}, and a level can run only one. Bring objects of this kind from one level only.");
                return;
            }
            if (!a.Overlay.Update.Handles(cls))
                throw new InvalidDataException($"{why} can't be brought into {dest}: {a.Level.Name} has no behaviour for {Name(cls)} (class {cls}) either.");
            var c = Spyro2CodeReach.Analyse(a.Overlay, cls, withSpawn: false);
            if (c.Problems.Count > 0) throw new InvalidDataException($"{why} can't be brought into {dest}: {Name(cls)}'s behaviour in {a.Level.Name} can't be moved ({c.Problems[0]}).");
            if (Spyro2ObjectNeeds.Missing(a, b, cls) is { } needs)
                throw new InvalidDataException($"{why} can't be brought into {dest}: {needs} that {dest} doesn't have, and the game would stop. If it is already in {dest}, take it out.");
            code[cls] = a;
            if (b.Registers(cls) && a.Registers(cls) && !b.Model(cls)!.Value.Bytes.AsSpan().SequenceEqual(a.Model(cls)!.Value.Bytes))
            {
                models[cls] = a;
                replaced.Add(cls);
            }
            else NeedModel(a, cls);
            foreach (int s in c.Spawns) NeedSpawned(a, s, why);
            foreach (int y in c.BecomesClasses) NeedCode(a, y, why);
            foreach (int m in c.ModelReads) NeedModel(a, m);
            foreach (int k in c.ParticleKinds.Where(k => !bOverlay.ParticleKinds.Contains(k)))
                warnings.Add($"{Name(cls)} from {a.Level.Name} uses an effect {dest} does not have (particle kind {k}): it will not show.");
        }
        void NeedSpawned(Spyro2SourceLevel a, int cls, string why)
        {
            if (cls <= 0) return;
            // Made by the copied code but given no behaviour by the source level either (the power-up gate's unused class
            // 14, its glow): it does in this level what it does there (its model comes when this level has none).
            if (!bOverlay.Update.Handles(cls) && !a.Overlay.Update.Handles(cls)) NeedModel(a, cls);
            else NeedCode(a, cls, why);
            if (!bOverlay.Spawn.Handles(cls) && a.Overlay.Spawn.Handles(cls) && !spawnSetups.ContainsKey(cls))
            {
                var c = Spyro2CodeReach.Analyse(a.Overlay, cls, withSpawn: true);
                if (c.Problems.Count > 0) throw new InvalidDataException($"{why} can't be brought into {dest}: how {a.Level.Name} sets up {Name(cls)} can't be moved ({c.Problems[0]}).");
                spawnSetups[cls] = a;
                foreach (int s in c.Spawns.Where(s => s != cls)) NeedSpawned(a, s, why);
            }
        }
        foreach (var edit in imports.Objects)
        {
            var a = Load(edit.SourceLevel);
            if (a.Level.Index == level.TemplateIndex) throw new InvalidDataException($"An object brought into {dest} comes from {dest} itself: use Add a Copy for that.");
            if (edit.SourceIndex < 0 || edit.SourceIndex >= a.Records.Count) throw new InvalidDataException($"An object brought into {dest} is object {edit.SourceIndex} of {a.Level.Name}, which places only {a.Records.Count}.");
            byte[] record = a.Records[edit.SourceIndex];
            int cls = Class(record);
            string what = $"The {Name(cls)} from {a.Level.Name}";
            NeedCode(a, cls, what);
            // A power-up gate makes the glow object its record's +0x50 names when it lights.
            if (cls == Powers.Spyro2Powers.GateClass && record[0x50] != 0xFF) NeedSpawned(a, record[0x50], what);
            objects.Add((edit, a, record));
        }
        // A spawn set-up copied from a level whose update code for that class is the destination's own still works: the
        // set-up only prepares the record. Code sources by level.
        var codeSources = code.Values.Concat(spawnSetups.Values).DistinctBy(s => s.Level.Index).Select(s => new Spyro2CodeSource(s.Overlay,
            code.Where(kv => kv.Value.Level.Index == s.Level.Index).Select(kv => kv.Key).ToHashSet(),
            spawnSetups.Where(kv => kv.Value.Level.Index == s.Level.Index).Select(kv => kv.Key).ToHashSet())).ToList();
        var bundle = Spyro2CodeBundle.Build(bOverlay, overlay, codeSources);

        // Entry: sub-files 0 (texture memory, sample bank), 1 (sound table), 2 (models), 3 (objects).
        var subs = Spyro2LevelData.Subfile(entry, dest);
        byte[] sub0 = entry.AsSpan(subs[0].Offset, subs[0].Size).ToArray();
        byte[] sub1 = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        byte[] sub2 = entry.AsSpan(subs[2].Offset, subs[2].Size).ToArray();
        byte[] sub3 = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        int sub1Kept = Spyro2Memory.Kept(sub1), sub2Kept = Spyro2Memory.Kept(sub2);

        // Texture memory: what B's terrain and models read.
        byte[] vram = sub0.AsSpan(0, Spyro2LevelData.VramBytes).ToArray();
        var space = new Spyro2TextureSpace(vram) { ScreenPicturesLast = true };
        foreach (var t in Spyro2LevelData.Parse(level, entry).Textures) space.MarkTerrain(t);
        space.MarkHeaderPictures(sub3);
        space.MarkScreenPictures(level.Index, sub1);
        foreach (var r in b.Registrations.Where(r => r.Slot > 0 && r.Class != 0))
            if (b.Model(r.Class) is { } m) space.MarkModel(m.Bytes);
        space.KeepUnknown();
        int halfwords = 0, palettes = 0;

        // Sounds: B's table and bank grow.
        var bSounds = b.Sounds;
        List<byte[]> newDescriptors = [];
        // New samples go after the whole bank as stored (the release's bank is never trimmed).
        var bank = new List<byte>(sub0.AsSpan(Spyro2SoundTable.BankOffset).ToArray());
        if (bSounds.BankUsed > bank.Count) throw new InvalidDataException($"{dest}'s sample bank is not laid out as the game's.");
        Dictionary<(int, int), int> soundMap = [];
        int soundBytes = 0;
        int AddSound(Spyro2SourceLevel a, int id, string what)
        {
            if (soundMap.TryGetValue((a.Level.Index, id), out int have)) return have;
            byte[] sample = a.Sounds.Sample(id);
            byte[] d = a.Sounds.Descriptor(id);
            int index = bSounds.Count + newDescriptors.Count;
            if (index >= 255) throw new InvalidDataException($"{dest} has no room left for more sounds: the game numbers a level's sounds in one byte (255).");
            if (bank.Count + sample.Length > Spyro2SoundTable.MaxBankBytes)
                throw new InvalidDataException($"{what} can't be brought into {dest}: {dest} has no sound memory left for its sounds: they need {sample.Length:N0} more bytes and {dest} leaves {Math.Max(0, Spyro2SoundTable.MaxBankBytes - bank.Count):N0}.");
            W32(d, 0, bank.Count);
            bank.AddRange(sample);
            while (bank.Count % 16 != 0) bank.Add(0);
            soundBytes += sample.Length;
            newDescriptors.Add(d);
            soundMap[(a.Level.Index, id)] = index;
            return index;
        }

        static byte[] TextureMemory(Spyro2SourceLevel a) => a.Entry.AsSpan(Spyro2LevelData.Subfile(a.Entry, a.Level.Name)[0].Offset, Spyro2LevelData.VramBytes).ToArray();
        // A model's pictures and palettes copied into free texture memory and its fields pointed there. Spare ones (what an
        // icon flickers through) give up where there is no room (false) instead of refusing the object.
        bool Place(byte[] bytes, List<Spyro2TextureField> fields, byte[] avram, string what, bool spare)
        {
            if (spare && fields.Any(f => f.PageX < 0 || f.Depth != 16 && f.ClutX < 0)) return false;
            foreach (var group in Clusters(fields))
            {
                var (px, py, depth) = (group[0].PageX, group[0].PageY, group[0].Depth);
                if (px < 0) throw new InvalidDataException($"{what} can't be brought into {dest}: its pictures lie in the half of texture memory the game shares, which the editor does not copy.");
                int div = group[0].TexelsPerHalfword;
                int umin = group.Min(f => (int)f.U.Min()) / div * div, umax = group.Max(f => (int)f.U.Max());
                int vmin = group.Min(f => (int)f.V.Min()), vmax = group.Max(f => (int)f.V.Max());
                int sx = px + umin / div, sy = py + vmin, w = umax / div - umin / div + 1, h = vmax - vmin + 1;
                (int X, int Y) spot;
                if (Same(space, avram, sx, sy, w, h)) spot = (sx, sy);
                else
                {
                    int span = depth switch { 4 => 64, 8 => 128, _ => 256 };
                    var found = space.Find(w, h, span, 1);
                    if (found is null && spare) return false;
                    if (found is null)
                        throw new InvalidDataException($"{what} can't be brought into {dest}: {dest}'s texture memory has no room left for its pictures ({w} x {h} needed). Bring fewer kinds of objects, or ones that look simpler.");
                    spot = found.Value;
                    space.Copy(avram, sx, sy, spot.X, spot.Y, w, h);
                    halfwords += w * h;
                }
                int newPageX = spot.X / 64 * 64, newPageY = spot.Y / 256 * 256;
                int du = (spot.X - newPageX) * div - umin, dv = spot.Y - newPageY - vmin;
                foreach (var f in group)
                {
                    int page = (f.Page & 0xE0) | ((newPageX + 512) / 64 & 15) | (newPageY / 256 << 4);
                    bytes[f.Offset + 6] = (byte)page;
                    int[] uOff = [0, 4, 8, 10], vOff = [1, 5, 9, 11];
                    for (int k = 0; k < 4; k++)
                    {
                        int u = f.U[k] + du, v = f.V[k] + dv;
                        if (u is < 0 or > 255 || v is < 0 or > 255) throw new InvalidDataException($"{what} can't be brought into {dest}: its pictures could not be placed in {dest}'s texture memory.");
                        bytes[f.Offset + uOff[k]] = (byte)u;
                        bytes[f.Offset + vOff[k]] = (byte)v;
                    }
                }
            }
            // Palettes.
            foreach (var group in fields.Where(f => f.Depth != 16).GroupBy(f => f.Clut))
            {
                var f0 = group.First();
                if (f0.ClutX < 0) throw new InvalidDataException($"{what} can't be brought into {dest}: its colours lie in the half of texture memory the game shares, which the editor does not copy.");
                // The palette with its stack of faded rows (Spyro2TextureSpace.PaletteRows), all of it.
                (int X, int Y) spot;
                int rows = Math.Min(Spyro2TextureSpace.PaletteRows, Spyro2TextureSpace.Side - f0.ClutY);
                if (Same(space, avram, f0.ClutX, f0.ClutY, f0.ClutWidth, rows)) spot = (f0.ClutX, f0.ClutY);
                else if (space.FindPalette(avram, f0.ClutX, f0.ClutY, f0.ClutWidth) is { } shared) spot = shared;
                else
                {
                    var found = space.Find(f0.ClutWidth, Spyro2TextureSpace.PaletteRows, 512, 16);
                    if (found is null && spare) return false;
                    if (found is null) throw new InvalidDataException($"{what} can't be brought into {dest}: {dest}'s texture memory has no room left for its colours.");
                    spot = found.Value;
                    space.Copy(avram, f0.ClutX, f0.ClutY, spot.X, spot.Y, f0.ClutWidth, rows);
                    palettes++;
                }
                int clut = ((spot.X + 512) / 16 & 0x3F) | (spot.Y << 6);
                foreach (var f in group) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(f.Offset + 2), (ushort)clut);
            }
            return true;
        }

        // Models.
        var regs = b.Registrations.ToList();
        int endSlot = regs.FindIndex(r => r.Slot > 0 && r.Class == 0);
        if (endSlot < 0) throw new InvalidDataException($"{dest}'s model list is not laid out as the game's.");
        var addedModels = new List<(int Class, byte[] Bytes)>();
        foreach (var (cls, a) in models.OrderBy(kv => kv.Key))
        {
            var (_, bytes) = a.Model(cls)!.Value;
            bytes = (byte[])bytes.Clone();
            string what = $"The {Name(cls)} from {a.Level.Name}";
            Place(bytes, Spyro2ModelFaces.FaceFields(bytes), TextureMemory(a), what, spare: false);
            // Sounds.
            var (soundAt, soundCount) = Spyro2ModelFaces.SoundSlots(bytes);
            for (int k = 0; k < soundCount; k++)
                if (bytes[soundAt + k] != 0xFF) bytes[soundAt + k] = (byte)AddSound(a, bytes[soundAt + k], what);
            addedModels.Add((cls, bytes));
        }
        // Pictures that change as it plays, once every model has its own: without room for them it keeps the one it has.
        foreach (var (cls, bytes) in addedModels)
        {
            var swaps = Spyro2ModelFaces.SwapFields(bytes);
            if (swaps.Count == 0) continue;
            var a = models[cls];
            var before = (space.Save(), halfwords, palettes);
            if (Place(bytes, [.. swaps.Select(w => Spyro2ModelFaces.Field(bytes, w.At))], TextureMemory(a), $"The {Name(cls)} from {a.Level.Name}", spare: true)) continue;
            space.Restore(before.Item1);
            (halfwords, palettes) = (before.halfwords, before.palettes);
            foreach (var (at, face) in swaps) bytes.AsSpan(face, 12).CopyTo(bytes.AsSpan(at));
        }
        Spyro2Models.CheckModelRoom(dest, endSlot - 1, addedModels.Count(m => !replaced.Contains(m.Class)));

        // Sub-file 2: models appended after the last one, then a non-zero word so the kept data ends after them.
        int modelEnd = b.ModelEnd - subs[2].Offset;
        if (modelEnd <= 0 || modelEnd > sub2Kept + 4) throw new InvalidDataException($"{dest}'s model list is not laid out as the game's.");
        var newSub2 = new List<byte>(sub2.AsSpan(0, modelEnd).ToArray());
        List<(int Class, int Offset)> placedModels = [];
        foreach (var (cls, bytes) in addedModels)
        {
            while (newSub2.Count % 4 != 0) newSub2.Add(0);
            placedModels.Add((cls, newSub2.Count));
            newSub2.AddRange(bytes);
        }
        while (newSub2.Count % 4 != 0) newSub2.Add(0);
        if (addedModels.Count > 0) newSub2.AddRange(BitConverter.GetBytes(0xFFFFFFFFu));
        int newModelEnd = newSub2.Count;
        if (addedModels.Count == 0) newSub2 = [.. sub2.AsSpan(0, sub2Kept).ToArray()];
        int modelBytes = newSub2.Count - sub2Kept;

        // Sub-file 1: the sound table's new descriptors.
        byte[] newSub1;
        if (newDescriptors.Count > 0)
        {
            int at = bSounds.TableAt;
            var list = new List<byte>(sub1.AsSpan(0, sub1Kept).ToArray());
            foreach (var d in newDescriptors) list.AddRange(d);
            newSub1 = [.. list];
            W32(newSub1, at, I32(newSub1, at) + 20 * newDescriptors.Count);
            W32(newSub1, at + 0x104, bSounds.Count + newDescriptors.Count);
        }
        else newSub1 = sub1.AsSpan(0, sub1Kept).ToArray();

        // Sub-file 0.
        byte[] newSub0 = [.. vram, .. sub0.AsSpan(vram.Length, Spyro2SoundTable.BankOffset - vram.Length), .. bank];

        // Sub-file 3: the records and their own data.
        int objectsBefore = Spyro2LogicFile.Parse(sub3, dest).ObjectCount;
        var foreign = new List<(byte[] Record, byte[]? Data, int Start, List<(int Word, int Target)> Inner)>();
        int gems = 0;
        int index = objectsBefore;
        foreach (var (edit, a, source) in objects)
        {
            byte[] r = (byte[])source.Clone();
            int cls = Class(r);
            string what = $"The {Name(cls)} from {a.Level.Name}";
            var (x, y, z) = Spyro2LevelWriter.World(edit.Position, what);
            W32(r, 0x0C, x); W32(r, 0x10, y); W32(r, 0x14, z);
            r[0x46] = (byte)Spyro2Edits.CheckHeading(edit.Heading);
            if (r[0x48] == Spyro2LevelWriter.RemovedState) r[0x48] = 0;
            // +0x43 names one of the source level's groups of objects kept active together (block 10's lists, read by the
            // active-list builder 0x80040FE8); the group means nothing in this level, so the object joins none.
            r[0x43] = 0xFF;
            if (edit.GemValue is { } v)
            {
                if (!Spyro2Classes.IsGemHolder(cls)) throw new InvalidDataException($"{what} is not a gem and holds no gems, so it has no gem value.");
                r[0x50] = (byte)Spyro2Edits.CheckGemValue(v);
            }
            if (r[0x3B] == PersistCollected && index > Spyro2LevelWriter.MaxGemObjectIndex)
                throw new InvalidDataException($"{what} cannot be added: {dest} already numbers its objects up to {index - 1}, and the game remembers collected gems and gem holders only among a level's first {Spyro2LevelWriter.MaxGemObjectIndex + 1} objects.");
            // A power-up gate is never defeated (it records nothing), so it may sit past the first 256; nor is a free orb
            // given its orb (Spyro2Rewards: the orb's bit remembers it).
            if (index >= 256 && !(cls is Powers.Spyro2Powers.GateClass or OrbGiver && edit.OwnWords is not null))
                throw new InvalidDataException($"{what} cannot be added: it would be object {index}, and the game keeps track of defeated objects only among a level's first 256.");
            gems += Spyro2LevelWriter.GemsOf(r);
            byte[]? settings = OwnData(a, source, what, dest, out var inner, out int start);
            if (settings is not null && Links(a, edit.SourceIndex, settings, start, inner) is { Count: > 0 } links)
                throw new InvalidDataException($"{what} can't be brought into {dest}: it works together with " +
                    string.Join(" and ", links.Select(l => $"object {l} of {a.Level.Name} ({Name(Class(a.Records[l]))})")) + ", which does not come with it, so in " + dest + " it would act on another object.");
            if (settings is not null) MoveCoordinates(settings, inner, (I32(source, 0x0C), I32(source, 0x10), I32(source, 0x14)), (x, y, z));
            // Own data words the edit sets (a power-up gate's power, time and enemies).
            if (edit.OwnWords is { Count: > 0 } words)
                foreach (var (word, value) in words)
                {
                    if (settings is null || word < 0 || start + 4 * word + 4 > settings.Length) throw new InvalidDataException($"{what} has no setting {word} to change.");
                    W32(settings, start + 4 * word, value);
                }
            if (DetachBugLinks(settings, start, cls, a.Level.TemplateIndex, level.TemplateIndex, objectsBefore))
                warnings.Add($"{what} travels alone. It cannot alert its Crystal Glacier neighbours from {dest}.");
            if (cls == OrbGiver && settings is not null && settings.Length >= start + 20)
            {
                int orb = BinaryPrimitives.ReadInt16LittleEndian(settings.AsSpan(start + 18));
                int mask = executable.Length > OrbMaskOffset + level.TemplateIndex ? executable[OrbMaskOffset + level.TemplateIndex] : 0;
                int count = System.Numerics.BitOperations.PopCount((uint)mask);
                if (orb is < 0 or > 7 || (mask >> orb & 1) == 0)
                    throw new InvalidDataException($"{what} can't be brought into {dest}: it is orb {orb + 1} of {a.Level.Name}, and {dest} has " +
                        (count == 0 ? "no orbs" : $"{count} orb{(count == 1 ? "" : "s")}") + "; the game counts each level's orbs against its own number of them (64 in all), so an orb with another number would never let the level be finished.");
                warnings.Add($"The orb brought into {dest} from {a.Level.Name} counts as {dest}'s orb {orb + 1}: whichever of the two Spyro gets first counts; the other then gives nothing more.");
            }
            foreign.Add((r, settings, start, inner));
            index++;
        }
        byte[] newSub3 = AppendObjects(sub3, foreign, dest);
        int dataBytes = foreign.Sum(f => (f.Data?.Length ?? 0) + Spyro2Object.RecordBytes);

        // Entry: sub-files laid out in order, each from a 2,048-byte boundary.
        int Align(int n) => (n + 2047) / 2048 * 2048;
        int o0 = subs[0].Offset, o1 = o0 + Align(newSub0.Length), o2 = o1 + Align(newSub1.Length), o3 = o2 + Align(newSub2.Count);
        byte[] result = new byte[o3 + newSub3.Length];
        entry.AsSpan(0, o0).CopyTo(result);
        newSub0.CopyTo(result, o0);
        newSub1.CopyTo(result, o1);
        newSub2.ToArray().CopyTo(result, o2);
        newSub3.CopyTo(result, o3);
        int[] offs = [o0, o1, o2, o3], sizes = [Align(newSub0.Length), Align(newSub1.Length), Align(newSub2.Count), newSub3.Length];
        for (int k = 0; k < 4; k++) { W32(result, 8 * k, offs[k]); W32(result, 8 * k + 4, sizes[k]); }
        // Registrations: existing ones move with sub-file 2; the new ones go before the end slot.
        int shift = o2 - subs[2].Offset;
        var finalRegs = new List<(int Class, int Offset)>();
        foreach (var r in regs.Take(endSlot))
            finalRegs.Add((r.Class, replaced.Contains(r.Class) && r.Slot > 0 ? o2 + placedModels.First(m => m.Class == r.Class).Offset : r.EntryOffset + shift));
        foreach (var (cls, off) in placedModels.Where(m => !replaced.Contains(m.Class))) finalRegs.Add((cls, o2 + off));
        finalRegs.Add((0, o2 + (addedModels.Count > 0 ? newModelEnd : modelEnd)));
        for (int i = 0; i < Registrations; i++)
        {
            W32(result, Spyro2Models.RegistrationOffsets + 4 * i, i < finalRegs.Count ? finalRegs[i].Offset : 0);
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(Spyro2Models.RegistrationClasses + 2 * i), (ushort)(i < finalRegs.Count ? finalRegs[i].Class : 0));
        }

        // Memory: the overlay, sub-files 1 and 2 as kept, and sub-file 3 as the game uses it.
        int growth = (bundle.Overlay.Length - overlay.Length) + (Spyro2Memory.Kept(newSub1) - sub1Kept) + (Spyro2Memory.Kept(newSub2.ToArray()) - sub2Kept)
            + (Spyro2LogicFile.Parse(newSub3, dest).MemoryBytes(demo: true) - Spyro2LogicFile.Parse(sub3, dest).MemoryBytes(demo: true));
        if (growth > memoryRoom - Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException($"{dest} has no memory left for the objects brought from other levels: they need {growth:N0} more bytes and the level leaves {Math.Max(0, memoryRoom - Spyro2LevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Bring fewer objects or fewer kinds of objects.");

        var report = new Spyro2ImportReport(level, objects.Count, [.. bundle.Sources.Select(s => s.Level.Name)], [.. code.Keys.Order()], [.. spawnSetups.Keys.Order()],
            [.. models.Keys.Order()], halfwords, palettes, newDescriptors.Count, soundBytes, bundle.Overlay.Length - overlay.Length, modelBytes, dataBytes, growth, gems, warnings.Distinct().ToList())
        { Code = bundle };
        return (result, bundle.Overlay, report);
    }

    /// <summary>The model's texture fields in groups that read overlapping texels of the same page and depth (each
    /// group is copied as one block, so separate pictures on a page need no room between them).</summary>
    internal static List<List<Spyro2TextureField>> Clusters(List<Spyro2TextureField> fields)
    {
        List<List<Spyro2TextureField>> result = [];
        foreach (var page in fields.GroupBy(f => (f.PageX, f.PageY, f.Depth)))
        {
            var list = page.ToList();
            var rects = list.Select(f => (X0: f.U.Min() / f.TexelsPerHalfword, Y0: (int)f.V.Min(), X1: f.U.Max() / f.TexelsPerHalfword, Y1: (int)f.V.Max())).ToList();
            int[] parent = [.. Enumerable.Range(0, list.Count)];
            int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                {
                    var (a, b) = (rects[i], rects[j]);
                    if (a.X0 <= b.X1 + 1 && b.X0 <= a.X1 + 1 && a.Y0 <= b.Y1 + 1 && b.Y0 <= a.Y1 + 1) parent[Root(i)] = Root(j);
                }
            // Merging can make groups whose boxes overlap: repeat on the groups' boxes until none do.
            bool changed = true;
            while (changed)
            {
                changed = false;
                var boxes = Enumerable.Range(0, list.Count).GroupBy(Root).ToDictionary(g => g.Key, g => (X0: g.Min(i => rects[i].X0), Y0: g.Min(i => rects[i].Y0), X1: g.Max(i => rects[i].X1), Y1: g.Max(i => rects[i].Y1)));
                var keys = boxes.Keys.ToList();
                for (int i = 0; i < keys.Count && !changed; i++)
                    for (int j = i + 1; j < keys.Count && !changed; j++)
                    {
                        var (a, b) = (boxes[keys[i]], boxes[keys[j]]);
                        if (a.X0 <= b.X1 + 1 && b.X0 <= a.X1 + 1 && a.Y0 <= b.Y1 + 1 && b.Y0 <= a.Y1 + 1) { parent[Root(keys[i])] = Root(keys[j]); changed = true; }
                    }
            }
            result.AddRange(Enumerable.Range(0, list.Count).GroupBy(Root).Select(g => g.Select(i => list[i]).ToList()));
        }
        return result;
    }

    private static Spyro2ImportReport Empty(Spyro2Level level) => new(level, 0, [], [], [], [], 0, 0, 0, 0, 0, 0, 0, 0, 0, []);

    internal static bool Same(Spyro2TextureSpace space, byte[] source, int x, int y, int w, int h)
    {
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
                if (space.Texel(x + i, y + j) != BinaryPrimitives.ReadUInt16LittleEndian(source.AsSpan(((y + j) * Spyro2TextureSpace.Side + x + i) * 2))) return false;
        return true;
    }

    public const uint ObjectArray = 0x80066F14;
    /// <summary>Class 113: an orb giver (its settings' halfword +18 = the orb's number in the level; the executable keeps
    /// each level's orbs as a bit mask in a byte table at 0x800648D4, 64 orbs in all).</summary>
    public const int OrbGiver = 113;
    public const int OrbMaskOffset = 0x550D4;
    /// <summary>How close (world units, x and y) an object named in another's settings must stand to count as its partner.</summary>
    public const int LinkReach = 512;

    /// <summary>Objects of the source level an object works together with: numbers in the first eight words of its
    /// settings (not pointers) naming another object of its level that stands near it (within 8,192 world units: a
    /// Scorch boar names the pen it starts in and Hunter), when its class's code reads the object array (0x80066F14) and
    /// so can find an object by its number.</summary>
    internal static List<int> Links(Spyro2SourceLevel a, int index, byte[] settings, int start, List<(int Word, int Target)> inner)
    {
        List<int> links = [];
        byte[] record = a.Records[index];
        int cls = Class(record);
        if (!a.Overlay.Update.Handles(cls)) return links;
        var code = Spyro2CodeReach.Analyse(a.Overlay, cls, withSpawn: false);
        if (!code.Pairs.Any(p => p.Uses.Any(u => u.Address == ObjectArray))) return links;
        var pointers = inner.Select(p => p.Word).ToHashSet();
        var (x, y) = (I32(record, 0x0C), I32(record, 0x10));
        for (int k = start; k < Math.Min(settings.Length, start + 32); k += 4)
        {
            if (pointers.Contains(k)) continue;
            int v = I32(settings, k);
            if (v <= 0 || v >= a.Records.Count || v == index || links.Contains(v)) continue;
            byte[] other = a.Records[v];
            if (Math.Abs(I32(other, 0x0C) - x) < LinkReach && Math.Abs(I32(other, 0x10) - y) < LinkReach) links.Add(v);
        }
        return links;
    }

    // Crystal Glacier's green bug checks adjacent bugs for an alert. The loop
    // at 0x80078C78 (US) reads up to two indices at +0x30, skipping the lookup
    // entirely for a zero count at +0x38. Object numbers are local to the map.
    // Run after edited words, before appending a guest to either import path.
    internal static bool DetachBugLinks(byte[]? settings, int start, int cls, int source, int destination, int objects)
    {
        if (cls != 80 || source != 11) return false;
        if (settings == null || start < 0 || start > settings.Length - 0x3C)
            throw new InvalidDataException("The Crystal Glacier green bug is missing its neighbour settings.");
        int count = I32(settings, start + 0x38);
        if (source != destination)
        {
            settings.AsSpan(start + 0x30, 12).Clear();
            return count != 0;
        }
        if (count is < 0 or > 2)
            throw new InvalidDataException($"The Crystal Glacier green bug has an invalid neighbour count ({count}).");
        for (int i = 0; i < count; i++)
        {
            int index = I32(settings, start + 0x30 + 4 * i);
            if (index < 0 || index >= objects)
                throw new InvalidDataException($"The Crystal Glacier green bug refers to missing neighbour {index}.");
        }
        return false;
    }

    /// <summary>Move home and path positions using the same bounds as scatter. A copied creature
    /// can also carry object indices and counters, including Crystal Glacier's green bug links
    /// at +0x30, +0x34 and +0x38. Those words must stay valid when the creature moves.</summary>
    internal static int MoveCoordinates(byte[] settings, List<(int Word, int Target)> inner, (int X, int Y, int Z) from, (int X, int Y, int Z) to)
    {
        var pointers = inner.Select(p => p.Word).ToHashSet();
        var places = Spyro2ScatterPlaces.Find(settings, 0, settings.Length, pointers.Contains, from);
        foreach (int k in places)
        {
            int x = I32(settings, k), y = I32(settings, k + 4), z = I32(settings, k + 8);
            W32(settings, k, x + to.X - from.X); W32(settings, k + 4, y + to.Y - from.Y); W32(settings, k + 8, z + to.Z - from.Z);
        }
        return places.Count;
    }

    /// <summary>Horizontal reach in world units. Height uses <see cref="Spyro2ScatterPlaces.ReachUp"/>.</summary>
    public const int CoordinateReach = Spyro2ScatterPlaces.Reach;

    /// <summary>The bytes of settings an object of <paramref name="a"/> takes along (refused like <see cref="OwnData"/>).</summary>
    internal static int Settings(Spyro2SourceLevel a, byte[] record, string what) => OwnData(a, record, what, "another level", out _, out _)?.Length ?? 0;

    /// <summary>The objects of its own level object <paramref name="index"/> works together with (see <see cref="Links"/>).</summary>
    internal static List<int> LinkedObjects(Spyro2SourceLevel a, int index)
    {
        var settings = OwnData(a, a.Records[index], "", "", out var inner, out int start);
        return settings is null ? [] : Links(a, index, settings, start, inner);
    }

    /// <summary>The own data a foreign object takes along: its block 9 settings from the source level and everything its
    /// pointers lead to there (each region up to the next object's settings, or the whole rest of block 9 when the
    /// object's settings are not a fixed record), as one block; <paramref name="inner"/> lists the block's pointer words
    /// and where they point (offsets in the block). Null when the record points at no settings of its own.</summary>
    internal static byte[]? OwnData(Spyro2SourceLevel a, byte[] record, string what, string dest, out List<(int Word, int Target)> inner, out int start)
    {
        inner = []; start = 0;
        var logic = a.LogicBytes;
        var (ownAt, ownLength) = a.Logic.Block(Spyro2LogicFile.OwnDataBlock);
        int ownEnd = ownAt + ownLength;
        int own = I32(record, 0);
        if (own <= ownAt || own >= ownEnd)
        {
            if (own == 0) return null;
            throw new InvalidDataException($"{what} can't be brought into {dest}: its settings are kept in a part of {a.Level.Name}'s object file the editor does not move.");
        }
        var fixups = a.Logic.Fixups.ToHashSet();
        var starts = a.Records.Select(r => I32(r, 0)).Where(o => o > ownAt && o < ownEnd)
            .Concat(a.Logic.Fixups.Where(f => f > ownAt && f < ownEnd).Select(f => I32(logic, f)).Where(t => t > ownAt && t < ownEnd))
            .Append(ownEnd).Distinct().Order().ToList();
        int Next(int at) => starts.First(s => s > at);
        int cls = Class(record);
        int end = FixedRecord(a, cls, own, ownAt, ownEnd) ?? ownEnd;
        List<(int Start, int End)> regions = [(own, end)];
        for (int k = 0; k < regions.Count; k++)
        {
            var (s, e) = regions[k];
            foreach (int f in a.Logic.Fixups.Where(f => f >= s && f < e))
            {
                int t = I32(logic, f);
                if (regions.Any(r => t >= r.Start && t < r.End)) continue;
                if (t <= ownAt || t >= ownEnd)
                    throw new InvalidDataException($"{what} can't be brought into {dest}: its settings point into a part of {a.Level.Name}'s object file the editor does not move.");
                regions.Add((t, Next(t)));
                if (regions.Count > 64) throw new InvalidDataException($"{what} can't be brought into {dest}: its settings are woven through too many other objects' in {a.Level.Name}.");
            }
        }
        // Merge into one block in source order (overlaps joined).
        regions = [.. regions.OrderBy(r => r.Start)];
        List<(int Start, int End)> merged = [];
        foreach (var r in regions)
            if (merged.Count > 0 && r.Start <= merged[^1].End) merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, r.End));
            else merged.Add(r);
        // The region holding the record's own start first.
        merged = [.. merged.OrderBy(r => r.Start <= own && own < r.End ? 0 : 1).ThenBy(r => r.Start)];
        var block = new List<byte>();
        List<(int Start, int End, int At)> placed = [];
        foreach (var (s, e) in merged)
        {
            placed.Add((s, e, block.Count + (own >= s && own < e ? 0 : 0)));
            block.AddRange(logic.AsSpan(s, e - s).ToArray());
            while (block.Count % 4 != 0) block.Add(0);
        }
        int Where(int t)
        {
            foreach (var (s, e, at) in placed) if (t >= s && t < e) return at + (t - s);
            throw new InvalidDataException($"{what} can't be brought into {dest}: its settings are not laid out as the editor expects.");
        }
        start = Where(own);
        foreach (var (s, e, _) in placed)
            foreach (int f in a.Logic.Fixups.Where(f => f >= s && f < e))
                inner.Add((Where(f), Where(I32(logic, f))));
        return [.. block];
    }

    /// <summary>The end of a fixed own-data record (the writer's rule: at least three objects of the class, the same room
    /// up to the next object's data and pointers at the same places, 8 bytes in or more), or null.</summary>
    private static int? FixedRecord(Spyro2SourceLevel a, int cls, int own, int ownAt, int ownEnd)
    {
        var logic = a.LogicBytes;
        var starts = a.Records.Select(r => I32(r, 0)).Where(o => o > ownAt && o < ownEnd).Append(ownEnd).Distinct().Order().ToList();
        int Next(int at) => starts.First(o => o > at);
        var mine = a.Records.Where(r => Class(r) == cls).Select(r => I32(r, 0)).Where(o => o > ownAt && o < ownEnd).Distinct().Order().ToList();
        if (mine.Count < 3) return null;
        var sizes = mine.Select(o => Next(o) - o).ToList();
        int size = sizes.GroupBy(x => x).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).First().Key;
        var fix = a.Logic.Fixups;
        var patterns = mine.Select(o => string.Join(",", fix.Where(f => f >= o && f < o + size).Select(f => f - o).Order())).Distinct().ToList();
        if (sizes.Min() != size || patterns.Count != 1) return null;
        var pattern = fix.Where(f => f >= mine[0] && f < mine[0] + size).Select(f => f - mine[0]).ToList();
        if (!pattern.All(p => p >= 8)) return null;
        bool woven = size < 12 && mine.Any(o => fix.Contains(Next(o)));
        if (woven) return null;
        return own + size;
    }

    /// <summary>Sub-file 3 with records appended after its objects (block 8 grows by 0x58 per record, so its spare room,
    /// the game's dynamic slots, keeps its size) and their own data at the end of block 9, with fix-ups for each record's
    /// +0x00 and the data's pointers. Every stored offset after block 8 moves with the growth (as the writer's copies).</summary>
    /// <remarks><paramref name="places"/>: the number each record gets; one below the level's count is that of an object taken out,
    /// whose record it takes over (null: all are appended).</remarks>
    internal static byte[] AppendObjects(byte[] sub3, List<(byte[] Record, byte[]? Data, int Start, List<(int Word, int Target)> Inner)> foreign, string dest, IReadOnlyList<int>? places = null)
    {
        if (foreign.Count == 0) return sub3;
        var file = Spyro2LogicFile.Parse(sub3, dest);
        int count = file.ObjectCount;
        var (objectsAt, _) = file.Block(Spyro2LogicFile.ObjectBlock);
        var (ownAt, ownLength) = file.Block(Spyro2LogicFile.OwnDataBlock);
        int ownEnd = ownAt + ownLength;
        int Place(int k) => places is null ? count + k : places[k];
        int appended = Enumerable.Range(0, foreign.Count).Count(k => Place(k) >= count);
        int delta8 = appended * Spyro2Object.RecordBytes;
        int[] dataAt = new int[foreign.Count];
        int grow9 = 0;
        for (int k = 0; k < foreign.Count; k++)
            if (foreign[k].Data is { } d) { dataAt[k] = ownEnd + delta8 + grow9; grow9 += (d.Length + 3) & ~3; }
        int Relocate(int offset) => offset >= ownEnd ? offset + delta8 + grow9 : offset >= ownAt ? offset + delta8 : offset;

        byte[] old8 = file.Blocks[Spyro2LogicFile.ObjectBlock];
        byte[] block8 = new byte[old8.Length + delta8];
        old8.AsSpan(0, 8 + count * Spyro2Object.RecordBytes).CopyTo(block8);
        W32(block8, 0, block8.Length);
        W32(block8, 4, count + appended);
        for (int k = 0; k < foreign.Count; k++) foreign[k].Record.CopyTo(block8, 8 + Place(k) * Spyro2Object.RecordBytes);
        byte[] block9 = new byte[ownLength + grow9];
        file.Blocks[Spyro2LogicFile.OwnDataBlock].CopyTo(block9, 0);
        W32(block9, 0, block9.Length);
        for (int k = 0; k < foreign.Count; k++)
            if (foreign[k].Data is { } d) d.CopyTo(block9, dataAt[k] - delta8 - ownAt);
        var blocks = file.Blocks.Select(x => (byte[])x.Clone()).ToList();
        blocks[Spyro2LogicFile.ObjectBlock] = block8;
        blocks[Spyro2LogicFile.OwnDataBlock] = block9;
        int[] blockAt = new int[blocks.Count];
        for (int k = 0, at = Spyro2LogicFile.HeaderBytes; k < blocks.Count; at += blocks[k].Length, k++) blockAt[k] = at;
        void Put(int offset, int value)
        {
            int k = Array.FindLastIndex(blockAt, a => a <= offset);
            W32(blocks[k], offset - blockAt[k], value);
        }
        List<int> fixups = new(file.Fixups.Count + 2 * foreign.Count);
        // (A record taken over loses its old one's own data.)
        HashSet<int> over = [.. Enumerable.Range(0, foreign.Count).Where(k => Place(k) < count).Select(k => objectsAt + 8 + Place(k) * Spyro2Object.RecordBytes)];
        foreach (int f in file.Fixups)
        {
            if (over.Contains(f)) continue;
            int moved = Relocate(f);
            Put(moved, Relocate(I32(sub3, f)));
            fixups.Add(moved);
        }
        for (int k = 0; k < foreign.Count; k++)
        {
            int recordAt = objectsAt + 8 + Place(k) * Spyro2Object.RecordBytes;
            if (foreign[k].Data is null) { Put(recordAt, 0); continue; }
            Put(recordAt, dataAt[k] + foreign[k].Start);
            fixups.Add(recordAt);
            foreach (var (word, target) in foreign[k].Inner)
            {
                Put(dataAt[k] + word, dataAt[k] + target);
                fixups.Add(dataAt[k] + word);
            }
        }
        return file.With(file.Header, blocks, fixups).Build();
    }
}
