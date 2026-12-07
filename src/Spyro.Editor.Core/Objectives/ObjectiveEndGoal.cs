using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Objectives;

/// <summary>What the doorway to Gnasty's Loot (the game's end gate, in Gnasty's World) asks for.</summary>
public enum ObjectiveGoalKind
{
    /// <summary>The game's own rule, for whatever the game holds: every dragon, every egg (the egg thieves' and Year of the
    /// Dragon's), every orb and 12,000 treasure. The editor's exports already write it; nothing more is changed.</summary>
    Everything,
    /// <summary>A whole-game total: dragons rescued + eggs + orbs (and dragonfly eggs) collected, at least <see cref="ObjectiveEndGoal.Value"/>.</summary>
    Total,
    /// <summary>The game's completion percentage (the inventory's, which counts every kind the game holds) at least
    /// <see cref="ObjectiveEndGoal.Value"/>.</summary>
    Percent,
}

/// <summary>The project's end goal (objective-goal.json in the project folder; no file = <see cref="Everything"/>).</summary>
public sealed record ObjectiveEndGoal(ObjectiveGoalKind Kind, int Value)
{
    public static ObjectiveEndGoal Everything { get; } = new(ObjectiveGoalKind.Everything, 0);
    public static ObjectiveEndGoal Total(int count) => new(ObjectiveGoalKind.Total, count);
    public static ObjectiveEndGoal Percent(int percent) => new(ObjectiveGoalKind.Percent, percent);

    public const string FileName = "objective-goal.json";
    public const int SchemaVersion = 1, MaxTotal = 999, MaxPercent = 120;

    /// <summary>Null when the goal can be written, otherwise why not.</summary>
    public string? Refusal() => Kind switch
    {
        ObjectiveGoalKind.Total when Value is < 1 or > MaxTotal => $"A whole-game total is 1 to {MaxTotal}.",
        ObjectiveGoalKind.Percent when Value is < 1 or > MaxPercent => $"A percentage is 1 to {MaxPercent}.",
        _ => null,
    };

    /// <summary>In words, for the editor and the Create BIN line.</summary>
    public string Describe() => Kind switch
    {
        ObjectiveGoalKind.Total => $"the doorway to Gnasty's Loot opens with {Value} dragons, eggs and orbs found in all",
        ObjectiveGoalKind.Percent => $"the doorway to Gnasty's Loot opens at {Value}% complete",
        _ => "the doorway to Gnasty's Loot asks for every dragon, egg and orb and 12,000 treasure",
    };

    public static string PathFor(string projectRoot) => Path.Combine(projectRoot, FileName);

    public static ObjectiveEndGoal Load(string projectRoot)
    {
        string path = PathFor(projectRoot);
        if (!File.Exists(path)) return Everything;
        var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? throw new InvalidDataException($"{FileName} is not a settings object.");
        string kind = root["goal"]?.GetValue<string>() ?? throw new InvalidDataException($"{FileName} has no goal.");
        int value = root["value"]?.GetValue<int>() ?? 0;
        var goal = kind switch
        {
            "everything" => Everything,
            "total" => Total(value),
            "percent" => Percent(value),
            _ => throw new InvalidDataException($"{FileName} names an unknown goal \"{kind}\"."),
        };
        return goal.Refusal() is { } why ? throw new InvalidDataException($"{FileName}: {why}") : goal;
    }

    /// <summary>Saves the goal; <see cref="Everything"/> removes the file (a project that never chose is unchanged).</summary>
    public static void Save(string projectRoot, ObjectiveEndGoal goal)
    {
        if (goal.Refusal() is { } why) throw new ArgumentException(why, nameof(goal));
        string path = PathFor(projectRoot);
        if (goal.Kind == ObjectiveGoalKind.Everything) { if (File.Exists(path)) File.Delete(path); return; }
        var root = new JsonObject { ["schemaVersion"] = SchemaVersion, ["goal"] = goal.Kind == ObjectiveGoalKind.Total ? "total" : "percent", ["value"] = goal.Value };
        string temp = path + ".tmp";
        File.WriteAllText(temp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, overwrite: true);
    }
}

/// <summary>Writes the project's end goal into a finished game: the doorway to Gnasty's Loot's test (Gnasty's World's
/// overlay, 18 words at 0x80081874; USA). The game's own test asks, in turn, for 12,000 treasure (0x80075860), 80 dragons
/// (0x80075750) and 12 eggs (0x80075810), and with every one opens the doorway (0x800818BC: flag 2/252 set) and remembers
/// it; failing one, it branches to 0x8008351C. The editor's exports already set those numbers for the game's own dragons
/// and eggs (<see cref="NativeDragonTotals"/>, <see cref="NativeEggTotals"/>) and, with orbs or dragonfly eggs in the
/// game, ask for every one of them too (<see cref="UniversalEggUnlocks.PortalGate"/>). A goal of
/// <see cref="ObjectiveGoalKind.Total"/> or <see cref="ObjectiveGoalKind.Percent"/> replaces that test:
/// <list type="bullet">
/// <item>Total N: dragons + eggs (+ the column's orbs or dragonfly eggs, counted by
/// <see cref="UniversalEggProgress.CountAddress"/>) &gt;= N;</item>
/// <item>Percent P: the completion percentage (0x8002BB20, the inventory's, which the exports make count every kind the
/// game holds) &gt;= P.</item>
/// </list>
/// A doorway already opened stays open (the game keeps that flag in the save).</summary>
public static class ObjectiveEndGoals
{
    public const uint GateAddress = 0x80081874, Refuse = 0x8008351C, Percentage = 0x8002BB20;
    public const int GateWords = 18, GnastysWorldIndex = 30;
    /// <summary>Words round the test (Gnasty's World, USA): the branch before it (already open) and the opening after it.</summary>
    private const uint Before = 0x1440072B, After0 = 0x240500FC, After1 = 0x0C00ACE4;

    /// <summary>The 18 words of the doorway's test for <paramref name="goal"/> (not <see cref="ObjectiveGoalKind.Everything"/>);
    /// <paramref name="column"/>: the game counts orbs or dragonfly eggs in the inventory's column.</summary>
    public static byte[] Gate(ObjectiveEndGoal goal, bool column)
    {
        if (goal.Kind == ObjectiveGoalKind.Everything) throw new ArgumentException("The game's own test needs no rewriting.", nameof(goal));
        if (goal.Refusal() is { } why) throw new ArgumentException(why, nameof(goal));
        List<uint> w = [];
        void I(int op, int rs, int rt, int imm) => w.Add(UniversalMips.EncodeI(op, rs, rt, imm));
        void Fail(int rs) { I(5, rs, 0, checked((int)((long)Refuse - (GateAddress + 4 * w.Count + 4)) / 4)); I(9, 0, 4, 2); }   // bne rs,zero,refuse; a0 = 2
        const int V0 = 2, V1 = 3, A0 = 4, T0 = 8, T1 = 9;
        if (goal.Kind == ObjectiveGoalKind.Percent)
        {
            w.Add(UniversalMips.EncodeJ(3, Percentage)); w.Add(0);
            I(10, V0, V0, goal.Value);                                           // slti v0, v0, P
            Fail(V0);
        }
        else
        {
            if (column) { w.Add(UniversalMips.EncodeJ(3, UniversalEggProgress.CountAddress)); I(9, 0, A0, -1); }
            else { w.Add(0x00001021); w.Add(0); }                                // addu v0, zero, zero
            I(15, 0, T0, 0x8007); I(35, T0, V1, 0x5750); I(35, T0, T1, 0x5810);   // dragons, eggs
            w.Add((uint)(V0 << 21 | V1 << 16 | V0 << 11 | 0x21));               // addu v0, v0, v1
            w.Add((uint)(V0 << 21 | T1 << 16 | V0 << 11 | 0x21));               // addu v0, v0, t1
            I(10, V0, V0, goal.Value);                                           // slti v0, v0, N
            Fail(V0);
        }
        while (w.Count < GateWords) w.Add(0);
        byte[] bytes = new byte[4 * GateWords];
        for (int i = 0; i < GateWords; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 * i), w[i]);
        return bytes;
    }

    /// <summary>The goal a Gnasty's World overlay's test is (null: not a doorway test this editor knows).</summary>
    public static ObjectiveEndGoal? Read(ReadOnlySpan<byte> overlay)
    {
        int at = (int)(GateAddress - UniversalOverlay.Base);
        if (!HasDoorway(overlay)) return null;
        var words = overlay.Slice(at, 4 * GateWords);
        uint first = BinaryPrimitives.ReadUInt32LittleEndian(words);
        if (first == 0x3C028007 || first == UniversalMips.EncodeJ(3, UniversalEggProgress.CountAddress) &&
            BinaryPrimitives.ReadUInt32LittleEndian(words[(4 * 4)..]) == 0x8D025860) return ObjectiveEndGoal.Everything;
        foreach (bool column in new[] { false, true })
            foreach (var kind in new[] { ObjectiveGoalKind.Total, ObjectiveGoalKind.Percent })
            {
                int slti = kind == ObjectiveGoalKind.Percent ? 2 : 7;
                uint word = BinaryPrimitives.ReadUInt32LittleEndian(words[(4 * slti)..]);
                if ((word & 0xFFFF0000) != 0x28420000) continue;
                var goal = new ObjectiveEndGoal(kind, (int)(word & 0xFFFF));
                if (goal.Refusal() == null && words.SequenceEqual(Gate(goal, column))) return goal;
            }
        return null;
    }

    /// <summary>Whether the overlay has the doorway to Gnasty's Loot where Gnasty's World has it.</summary>
    public static bool HasDoorway(ReadOnlySpan<byte> overlay)
    {
        int at = (int)(GateAddress - UniversalOverlay.Base);
        if (at < 8 || at + 4 * GateWords + 8 > overlay.Length) return false;
        return BinaryPrimitives.ReadUInt32LittleEndian(overlay[(at - 8)..]) == Before &&
            BinaryPrimitives.ReadUInt32LittleEndian(overlay[(at + 4 * GateWords)..]) == After0 &&
            BinaryPrimitives.ReadUInt32LittleEndian(overlay[(at + 4 * GateWords + 4)..]) == After1;
    }

    /// <summary>Gnasty's World's overlay with the goal's test, or null when it already has it (or the goal is
    /// <see cref="ObjectiveGoalKind.Everything"/>, which the exports write). Refused when the overlay has no doorway this
    /// editor knows (a level rebuilt in Gnasty's World's place).</summary>
    public static byte[]? Apply(byte[] overlay, ObjectiveEndGoal goal, bool column)
    {
        if (goal.Kind == ObjectiveGoalKind.Everything) return null;
        if (Read(overlay) is not { } now)
            throw new InvalidDataException("Gnasty's World has no doorway to Gnasty's Loot this editor knows (was it rebuilt?), so the end goal cannot be set.");
        byte[] gate = Gate(goal, column);
        int at = (int)(GateAddress - UniversalOverlay.Base);
        if (overlay.AsSpan(at, gate.Length).SequenceEqual(gate)) return null;
        _ = now;
        byte[] result = [.. overlay];
        gate.CopyTo(result, at);
        return result;
    }

    /// <summary>Whether the executable counts orbs or dragonfly eggs in the inventory's column (its counter is written).</summary>
    public static bool ColumnInstalled(ReadOnlySpan<byte> exe, ReadOnlySpan<byte> originalExe)
    {
        int at = (int)(UniversalEggProgress.CountAddress - UniversalExeBindings.ExeBase);
        return !exe.Slice(at, 128).SequenceEqual(originalExe.Slice(at, 128));
    }

    /// <summary>A finished game (<paramref name="input"/>) with the end goal written, as a new image
    /// (<paramref name="output"/>, with its .cue). Everything copies the image unchanged. The last Create BIN step.</summary>
    public static void ApplyToImage(string input, string output, ObjectiveEndGoal goal)
    {
        if (string.Equals(Path.GetFullPath(input), Path.GetFullPath(output), StringComparison.Ordinal))
            throw new InvalidOperationException("The end goal is written into a new image, never over its source.");
        if (File.Exists(output)) throw new IOException("Choose a new output file.");
        if (goal.Refusal() is { } why) throw new InvalidDataException(why);
        var image = UniversalDiscImage.Read(input);
        int entry = NativeEggTotals.OverlayEntry(GnastysWorldIndex);
        byte[] overlay = image.EntryBytes(entry);
        bool column = ObjectiveTotals.ReadColumn(image.Exe).Total > 0;
        byte[]? changed = Apply(overlay, goal, column);
        string staging = output + ".pending-" + Guid.NewGuid().ToString("N");
        try
        {
            if (changed == null) File.Copy(input, staging);
            else
            {
                byte[] wad = image.RebuildWad(new Dictionary<int, byte[]> { [entry] = changed });
                image.WriteImage(staging, wad, image.Exe);
                if (!UniversalDiscImage.Read(staging).EntryBytes(entry).AsSpan().SequenceEqual(changed))
                    throw new InvalidDataException("Readback of Gnasty's World does not match the written end goal.");
            }
            File.Move(staging, output);
        }
        finally { if (File.Exists(staging)) File.Delete(staging); }
    }
}
