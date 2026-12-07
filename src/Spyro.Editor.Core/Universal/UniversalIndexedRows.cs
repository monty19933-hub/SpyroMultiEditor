using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Spyro.Editor.Core.Universal;

/// <summary>A signed physical-row index owned by an authenticated placed source row.</summary>
public sealed record UniversalSourceRowIndex(int Offset, int SourceRow, int SourceClass);

/// <summary>The unique active import owning an indexed source row, before physical allocation.</summary>
public sealed record UniversalImportedRowIndex(int Offset, int PlacementIndex, int SourceRow, int SourceClass);

/// <summary>Source-scoped actor indices are integers, never scene pointer fixups or save IDs.</summary>
public static class UniversalIndexedRows
{
    public const string GnorcDataSha256 = "0f4ad8c1644a823022ac03718f3b46167a9545b202a4ef4b47d1de085c4a0d7e";
    public const string GnorcOverlaySha256 = "1d6f62cc80f515c73efc50b9c8435a36cb51b5e2bcea8823005ce05ed856fad9";
    private static bool IsGnorcIndexedClass(int c) => c is 0x0C7 or 0x0C9 or 0x0CA or 0x0CF;

    /// <summary>Enrolls only original placed Gnorc Cove reciprocal actor indices. Its spawned constructor
    /// separately writes -1; no placed template is manufactured from that inactive sentinel.</summary>
    public static UniversalRowTemplate Capture(UniversalLevelData data, UniversalOverlay overlay, UniversalRowTemplate template)
    {
        UniversalAlpineArmResources.RequireSourceFamilyEnrollment(data,overlay,template);
        if(UniversalAlpineArmInstaller.Applies(template))return UniversalAlpineArmResources.CaptureSource(data,overlay,template);
        template = UniversalDreamWeaversCannonRows.Capture(data, overlay, template);
        template = UniversalLockedChestRows.Capture(data, template);
        template = UniversalBeastMistyBoarPlacement.Capture(data,overlay,template);
        template = UniversalHauntedWizardPlacement.Capture(data, overlay, template);
        template = UniversalHauntedSuperflameFairy.Capture(data,overlay,template);
        var rescue = UniversalLoftyWhirlwindGroups.Capture(data, overlay, template);
        template = rescue.Template with { SourcePrerequisiteRows = rescue.Prerequisites };
        template = UniversalGreenDruidLinkedRows.Capture(data,overlay,template);
        template = UniversalGreenDruidWorldRows.Capture(data,overlay,template);
        template = UniversalHighCavesWorldRows.Capture(data,overlay,template);
        template = UniversalHighCavesTornadoPlacement.Capture(data, overlay, template);
        template = UniversalDarkPassageLanternGroups.Capture(data,overlay,template);
        if (template.ClassId == 0x12C) return UniversalWhirlwindIndexedRows.Capture(data, overlay, template);
        if (UniversalBalloonistRows.IsBalloonist(template.ClassId)) return UniversalBalloonistRows.Capture(data, template);
        template = UniversalMagicDruidOriginalRows.IsSupported(template) ? UniversalMagicDruidOriginalRows.CaptureSource(data,overlay,template) : UniversalMagicDruidChainResources.IsChain(template) ? UniversalMagicDruidChainResources.CaptureSource(data,overlay,template) : UniversalMagicPairCertificate.IsPair(template) ? UniversalMagicPairCertificate.CaptureSource(data,overlay,template) : UniversalMagicCraftersDruidIndexedRows.Capture(data, overlay, template);
        if (!string.Equals(template.SourceLevelKey, "gnorccove", StringComparison.OrdinalIgnoreCase) || !IsGnorcIndexedClass(template.ClassId))
            return template;
        // Bind the complete source, including incoming branches, tables and every later
        // producer/consumer, rather than treating one coincidentally matching load as proof.
        if (Convert.ToHexStringLower(SHA256.HashData(data.Bytes)) != GnorcDataSha256 ||
            Convert.ToHexStringLower(SHA256.HashData(overlay.Bytes)) != GnorcOverlaySha256 ||
            overlay.Update != 0x8007B528 || overlay.Init != 0x80085664 || overlay.CopyBuffer != 0x80088668)
            throw new InvalidDataException("Gnorc Cove indexed-row ownership requires the authenticated original source data and overlay.");
        int indexOffset = template.ClassId is 0x0C7 or 0x0C9 ? 0 : 0x10;
        var original = data.CaptureRow(template.SourceLevelKey, template.SourceRowIndex);
        if (!template.Row.SequenceEqual(original.Row) || !template.Properties.SequenceEqual(original.Properties) ||
            !template.InternalPointers.SequenceEqual(original.InternalPointers) ||
            !template.ExternalRowPointers.SequenceEqual(original.ExternalRowPointers) ||
            template.DroppedExternalPointers != original.DroppedExternalPointers || template.Properties.Length < indexOffset + 4 ||
            template.InternalPointers.Any(p => p.Offset == indexOffset) || template.ExternalRowPointers.Any(p => p.Offset == indexOffset))
            throw new InvalidDataException("Gnorc Cove indexed-row template differs from its authenticated placed source owner.");
        var sw = UniversalDispatchAnalysis.FindUpdateSwitch(overlay);
        var trace = UniversalDispatchAnalysis.Trace(overlay, sw.TreeStart, template.ClassId, sw.Seeds, sw.ClassRegister);
        var update = UniversalDispatchAnalysis.Closure(overlay, sw.Function, [trace.Stop], new HashSet<uint> { sw.TreeStart }).Instructions;
        var init = UniversalSpecializer.Specialize(overlay, overlay.Init, 4, [template.ClassId]).Instructions;
        if (template.ClassId == 0x0CF)
        {
            RequirePacket(overlay, update, 0x80081738, overlay.Expect(0x80081738, new(60, 0xA80A7DF2255AC4E5UL)));
            RequirePacket(overlay, update, 0x800819FC, overlay.Expect(0x800819FC, new(72, 0xE4D5422A5CE0D463UL)));
            RequirePacket(overlay, init, 0x80085C04, overlay.Expect(0x80085C04, new(64, 0xB0231C2164E9F4E5UL)));
        }
        else if (template.ClassId == 0x0CA)
        {
            RequirePacket(overlay, update, 0x800810AC, overlay.Expect(0x800810AC, new(72, 0x113EE7DCB7FD50D2UL)));
            RequirePacket(overlay, init, 0x80085B84, overlay.Expect(0x80085B84, new(60, 0x631386E499EBE063UL)));
        }
        else if (template.ClassId == 0x0C9)
        {
            RequirePacket(overlay, update, 0x80080DDC, overlay.Expect(0x80080DDC, new(88, 0x69D07C0107DAA5B6UL)));
            RequirePacket(overlay, update, 0x80080EC4, overlay.Expect(0x80080EC4, new(48, 0x878A202924FF5703UL)));
            RequirePacket(overlay, update, 0x80080F08, overlay.Expect(0x80080F08, new(48, 0x056776066597C2F7UL)));
            RequirePacket(overlay, update, 0x80080F40, overlay.Expect(0x80080F40, new(44, 0xCA6A664E00BE8D38UL)));
            RequirePacket(overlay, update, 0x80080F78, overlay.Expect(0x80080F78, new(44, 0xABD9DB2BDF7076FAUL)));
            RequirePacket(overlay, update, 0x80080FAC, overlay.Expect(0x80080FAC, new(44, 0x4DDD8B8D2224AF01UL)));
        }
        else
        {
            RequirePacket(overlay, update, 0x8007FEC8, overlay.Expect(0x8007FEC8, new(56, 0x9A0481EBE1C90AE9UL)));
            RequirePacket(overlay, update, 0x8007FFB8, overlay.Expect(0x8007FFB8, new(100, 0x6139D0B852276988UL)));
            RequirePacket(overlay, update, 0x80080058, overlay.Expect(0x80080058, new(44, 0xED43C25BD6E536EDUL)));
            RequirePacket(overlay, update, 0x800800D0, overlay.Expect(0x800800D0, new(92, 0x3123887E10543947UL)));
        }
        // The only later producers in the reciprocal target handlers clear both
        // owned sides to -1. Other +10 stores address spawned coordinates/particles.
        int propertiesRegister = template.ClassId switch { 0x0C7 => 16, 0x0C9 => 17, _ => 22 };
        uint[] clearStores = template.ClassId switch
        {
            0x0C7 => [0x8007FEFC, 0x80080008, 0x80080070],
            0x0C9 => [0x80080E30],
            _ => []
        };
        var indexStores = update.Where(pc => UniversalMips.IsStore(overlay.Word(pc)) &&
                UniversalMips.Rs(overlay.Word(pc)) == propertiesRegister && UniversalMips.SImm(overlay.Word(pc)) == indexOffset).ToArray();
        if (!indexStores.SequenceEqual(clearStores))
            throw new InvalidDataException("Gnorc Cove placed actor index has an unauthenticated update producer.");
        int target = BinaryPrimitives.ReadInt32LittleEndian(template.Properties.AsSpan(indexOffset));
        if (target < 0 || target >= data.Scene().RowCount)
            throw new InvalidDataException("Gnorc Cove placed actor index is outside its authenticated source scene.");
        int targetClass = BinaryPrimitives.ReadUInt16LittleEndian(data.Row(target).AsSpan(0x36));
        return template with { SourceRowIndices = [new(indexOffset, target, targetClass)], ImportedRowIndices = [] };
    }

    /// <summary>A surviving native actor cannot inherit a replacement placed in a deleted
    /// indexed target slot. Native indices remain physical; only explicit imports relocate.</summary>
    public static void RequireNativeRemoval(string destinationKey, UniversalLevelData destination,
        UniversalLevelData original, UniversalOverlay originalOverlay, IReadOnlySet<int> removed)
    {
        UniversalDarkPassageLanternGroups.RequireNativeRemoval(destinationKey,destination,original,originalOverlay,removed);
        UniversalDreamWeaversCannonRows.RequireNativeRemoval(destinationKey, destination, original, originalOverlay, removed);
        UniversalDarkPassageShapeshifterOwnership.RequireNativeRemoval(destinationKey,destination,original,originalOverlay,removed);
        UniversalBeastMistyBoarPlacement.RequireNativeRemoval(destinationKey,destination,original,originalOverlay,removed);
        UniversalHauntedWizardPlacement.RequireNativeRemoval(destinationKey, destination, original, originalOverlay, removed);
        UniversalGreenDruidLinkedRows.RequireNativeRemoval(destinationKey,destination,original,originalOverlay,removed);
        UniversalGreenDruidWorldRows.RequireNativeRemoval(destinationKey,destination,original,originalOverlay,removed);
        UniversalHighCavesWorldRows.RequireNativeRemoval(destinationKey,destination,original,originalOverlay,removed);
        UniversalHighCavesTornadoPlacement.RequireNativeRemoval(destinationKey, destination, original, originalOverlay, removed);
        UniversalLoftyWhirlwindGroups.RequireNativeRemoval(destinationKey, destination, original, originalOverlay, removed);
        UniversalWhirlwindIndexedRows.RequireNativeRemoval(destinationKey, destination, original, originalOverlay, removed);
        UniversalMagicCraftersDruidIndexedRows.RequireNativeRemoval(destinationKey, destination, original, originalOverlay, removed);
        if (removed.Count == 0 || !string.Equals(destinationKey, "gnorccove", StringComparison.OrdinalIgnoreCase)) return;
        for (int row = 0; row < destination.Scene().RowCount; row++)
        {
            if (removed.Contains(row)) continue;
            int currentClass = BinaryPrimitives.ReadUInt16LittleEndian(destination.Row(row).AsSpan(0x36));
            int originalClass = row < original.Scene().RowCount ? BinaryPrimitives.ReadUInt16LittleEndian(original.Row(row).AsSpan(0x36)) : -1;
            if (!IsGnorcIndexedClass(currentClass) && !IsGnorcIndexedClass(originalClass)) continue;
            if (currentClass != originalClass || !IsGnorcIndexedClass(originalClass))
                throw new InvalidDataException("Native indexed-row removal lacks the original placed actor identity.");
            var witness = Capture(original, originalOverlay, original.CaptureRow(destinationKey, row));
            var current = destination.CaptureRow(destinationKey, row);
            var link = witness.SourceRowIndices.Single();
            if (current.Properties.Length < link.Offset + 4 ||
                BinaryPrimitives.ReadInt32LittleEndian(current.Properties.AsSpan(link.Offset)) != link.SourceRow)
                throw new InvalidDataException("Native indexed-row removal lacks the original source index producer.");
            if (removed.Contains(link.SourceRow))
                throw new InvalidDataException($"Permanent removal of row {link.SourceRow} would leave the surviving indexed actor {destinationKey} row {row}; remove its owned referencing object too. A new actor cannot inherit that index.");
        }
    }

    private static void RequirePacket(UniversalOverlay overlay, IReadOnlySet<uint> owned, uint start, uint[] words)
    {
        for (int i = 0; i < words.Length; i++)
        {
            uint pc = start + (uint)i * 4;
            if (!owned.Contains(pc) || overlay.Word(pc) != words[i])
                throw new InvalidDataException($"Gnorc Cove indexed-row source witness is unowned or changed at 0x{pc:X8}.");
        }
    }

    /// <summary>Resolves explicit imported row identity; a native destination row with the same
    /// integer is never an owner. Missing, retired and repeated copies are refused.</summary>
    public static UniversalRowTemplate Resolve(UniversalRowTemplate template, IReadOnlyList<UniversalRowTemplate> activeTemplates)
    {
        if(UniversalAlpineArmInstaller.Applies(template))UniversalAlpineArmResources.RequireGroup(template,activeTemplates);
        else if(UniversalGreenDruidLinkedRows.Applies(template))UniversalGreenDruidLinkedRows.RequirePrerequisites(template,activeTemplates);
        else if(UniversalGreenDruidWorldRows.Applies(template))UniversalGreenDruidWorldRows.RequirePrerequisites(template,activeTemplates);
        else if(UniversalHighCavesWorldRows.Applies(template))UniversalHighCavesWorldRows.RequirePrerequisites(template,activeTemplates);
        else if(UniversalHighCavesTornadoPlacement.Applies(template))UniversalHighCavesTornadoPlacement.RequirePrerequisites(template,activeTemplates);
        else if(UniversalMagicDruidOriginalRows.IsSecondPair(template))UniversalMagicDruidOriginalRows.RequirePair(template,activeTemplates);
        else if(UniversalMagicDruidChainResources.IsChain(template))UniversalMagicDruidChainResources.RequireGroup(template,activeTemplates);
        else if(UniversalMagicPairCertificate.IsPair(template))UniversalMagicPairCertificate.RequirePrerequisites(template,activeTemplates);
        else if(string.Equals(template.SourceLevelKey,"darkpassage",StringComparison.OrdinalIgnoreCase)&&template.ClassId==0x7A)UniversalDarkPassageLanternGroups.RequirePrerequisites(template,activeTemplates);
        else UniversalLoftyWhirlwindGroups.RequirePrerequisites(template, template.SourcePrerequisiteRows, activeTemplates);
        List<UniversalImportedRowIndex> resolved = [];
        foreach (var link in template.SourceRowIndices)
        {
            var owners = Enumerable.Range(0, activeTemplates.Count).Where(i =>
                string.Equals(activeTemplates[i].SourceLevelKey, template.SourceLevelKey, StringComparison.OrdinalIgnoreCase) &&
                activeTemplates[i].SourceRowIndex == link.SourceRow && SameGroup(template, activeTemplates[i])).ToArray();
            if (owners.Length != 1)
                throw new InvalidDataException($"{template.SourceLevelKey} row {template.SourceRowIndex}: indexed target row {link.SourceRow} must be imported exactly once (found {owners.Length}); source integers cannot select native destination rows.");
            if (activeTemplates[owners[0]].ClassId != link.SourceClass)
                throw new InvalidDataException("An indexed import target no longer owns its authenticated source class.");
            resolved.Add(new(link.Offset, owners[0], link.SourceRow, link.SourceClass));
        }
        return template with { ImportedRowIndices = resolved };
    }

    private static bool SameGroup(UniversalRowTemplate owner, UniversalRowTemplate target) =>
        string.Equals(owner.LinkGroupId ?? "", target.LinkGroupId ?? "", StringComparison.Ordinal);

    internal static void Apply(UniversalRowTemplate template, IReadOnlyList<(byte[] Row, UniversalRowTemplate Template)> rows,
        UniversalRowAllocation allocation, Span<byte> properties)
    {
        if(UniversalAlpineArmInstaller.Applies(template))UniversalAlpineArmResources.RequireGroup(template,rows.Select(r=>r.Template).ToArray());
        else if(UniversalGreenDruidLinkedRows.Applies(template))UniversalGreenDruidLinkedRows.RequirePrerequisites(template,rows.Select(r=>r.Template).ToArray());
        else if(UniversalGreenDruidWorldRows.Applies(template))UniversalGreenDruidWorldRows.RequirePrerequisites(template,rows.Select(r=>r.Template).ToArray());
        else if(UniversalHighCavesWorldRows.Applies(template))UniversalHighCavesWorldRows.RequirePrerequisites(template,rows.Select(r=>r.Template).ToArray());
        else if(UniversalHighCavesTornadoPlacement.Applies(template))UniversalHighCavesTornadoPlacement.RequirePrerequisites(template,rows.Select(r=>r.Template).ToArray());
        else if(UniversalMagicDruidOriginalRows.IsSecondPair(template))UniversalMagicDruidOriginalRows.RequirePair(template,rows.Select(r=>r.Template).ToArray());
        else if(UniversalMagicDruidChainResources.IsChain(template))UniversalMagicDruidChainResources.RequireGroup(template,rows.Select(r=>r.Template).ToArray());
        else if(UniversalMagicPairCertificate.IsPair(template))UniversalMagicPairCertificate.RequirePrerequisites(template,rows.Select(r=>r.Template).ToArray());
        else if(string.Equals(template.SourceLevelKey,"darkpassage",StringComparison.OrdinalIgnoreCase)&&template.ClassId==0x7A)UniversalDarkPassageLanternGroups.RequirePrerequisites(template,rows.Select(r=>r.Template).ToArray());
        else UniversalLoftyWhirlwindGroups.RequirePrerequisites(template, template.SourcePrerequisiteRows, rows.Select(r => r.Template).ToArray());
        if (template.ImportedRowIndices.Count != template.SourceRowIndices.Count ||
            template.SourceRowIndices.Select(p => p.Offset).Distinct().Count() != template.SourceRowIndices.Count ||
            template.ImportedRowIndices.Select(p => p.Offset).Distinct().Count() != template.ImportedRowIndices.Count ||
            allocation.NewRows.Count != rows.Count || allocation.NewRows.Distinct().Count() != rows.Count ||
            allocation.NewRows.Any(r => r < 0 || r >= allocation.FinalRowCount))
            throw new InvalidDataException("Indexed row links lack a complete unique physical allocation.");
        foreach (var link in template.ImportedRowIndices)
        {
            if (link.Offset < 0 || link.Offset + 4 > template.Properties.Length || link.Offset % 4 != 0 ||
                link.PlacementIndex < 0 || link.PlacementIndex >= rows.Count ||
                !template.SourceRowIndices.Contains(new(link.Offset, link.SourceRow, link.SourceClass)) ||
                template.InternalPointers.Any(p => p.Offset == link.Offset) || template.ImportedRowPointers.Any(p => p.Offset == link.Offset) ||
                BinaryPrimitives.ReadInt32LittleEndian(template.Properties.AsSpan(link.Offset)) != link.SourceRow)
                throw new InvalidDataException("An indexed row link escaped its authenticated property/source ownership.");
            var target = rows[link.PlacementIndex].Template;
            if (!string.Equals(target.SourceLevelKey, template.SourceLevelKey, StringComparison.OrdinalIgnoreCase) ||
                target.SourceRowIndex != link.SourceRow || target.ClassId != link.SourceClass || !SameGroup(template, target) ||
                rows.Count(p => string.Equals(p.Template.SourceLevelKey, template.SourceLevelKey, StringComparison.OrdinalIgnoreCase) &&
                    p.Template.SourceRowIndex == link.SourceRow && SameGroup(template, p.Template)) != 1)
                throw new InvalidDataException("An indexed target changed or became ambiguous after physical allocation.");
            BinaryPrimitives.WriteInt32LittleEndian(properties[link.Offset..], allocation.NewRows[link.PlacementIndex]);
        }
    }
}
