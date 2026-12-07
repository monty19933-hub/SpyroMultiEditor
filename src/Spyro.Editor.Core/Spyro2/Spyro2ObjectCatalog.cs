namespace Spyro.Editor.Core.Spyro2;

/// <summary>One kind of object a Spyro 2 level places, and what bringing it to another level carries: whether every
/// level's program already has its behaviour (<see cref="LevelsWithCode"/> of 29) or it brings <see cref="CodeBytes"/>
/// of its own level's code, the classes it makes or turns into (<see cref="Makes"/>), its model(s), pictures and sounds,
/// its settings, and why it cannot travel at all (<see cref="Refusal"/>, null when it can; whether it fits a particular
/// level is decided when it is added there: memory, texture room, model slots, object numbers).</summary>
public sealed record Spyro2TravelClass(
    Spyro2Level Level, int Class, string Name, Spyro2ClassCategory Category, int Placed, int FirstObject, int LevelsWithCode,
    int CodeBytes, IReadOnlyList<int> Makes, int ModelBytes, int TextureHalfwords, int Sounds, int SettingsBytes, string? Refusal)
{
    public bool CanTravel => Refusal is null;
}

/// <summary>What each Spyro 2 level's objects need to travel (read from the user's disc; nothing written).</summary>
public static class Spyro2ObjectCatalog
{
    /// <summary>Every placed class of every level.</summary>
    public static IReadOnlyList<Spyro2TravelClass> Read(Spyro2Disc disc)
    {
        var levels = Spyro2Levels.Read(disc).Select(l => Spyro2SourceLevel.From(l, Spyro2Levels.ReadEntry(disc, l), Spyro2Levels.ReadOverlay(disc, l))).ToList();
        return [.. levels.SelectMany(l => ForLevel(l, levels))];
    }

    /// <summary>The placed classes of one level.</summary>
    public static IReadOnlyList<Spyro2TravelClass> ForLevel(Spyro2Disc disc, Spyro2Level level)
    {
        var levels = Spyro2Levels.Read(disc).Select(l => Spyro2SourceLevel.From(l, Spyro2Levels.ReadEntry(disc, l), Spyro2Levels.ReadOverlay(disc, l))).ToList();
        return [.. ForLevel(levels[level.TemplateIndex], levels)];
    }

    internal static IEnumerable<Spyro2TravelClass> ForLevel(Spyro2SourceLevel a, IReadOnlyList<Spyro2SourceLevel> all)
    {
        var byClass = a.Records.Select((r, i) => (Record: r, Index: i)).GroupBy(x => BitConverter.ToUInt16(x.Record, 0x36)).OrderBy(g => g.Key);
        foreach (var group in byClass)
        {
            int cls = group.Key;
            var first = group.First();
            var info = Spyro2Classes.Find(cls);
            int withCode = all.Count(l => l.Overlay.Update.Handles(cls));
            string? refusal = null;
            int codeBytes = 0, modelBytes = 0, texture = 0, sounds = 0, settings = 0;
            HashSet<int> makes = [];
            try
            {
                if (!a.Overlay.Update.Handles(cls)) refusal = $"{a.Level.Name}'s program has no behaviour for it (the game handles it elsewhere, so it does not travel as an object)";
                else
                {
                    // Its code and what it makes, within its own level.
                    HashSet<int> seen = [];
                    Queue<int> work = new([cls]);
                    while (work.Count > 0)
                    {
                        int c = work.Dequeue();
                        if (!seen.Add(c) || !a.Overlay.Update.Handles(c)) continue;
                        var code = Spyro2CodeReach.Analyse(a.Overlay, c, withSpawn: c != cls);
                        if (code.Problems.Count > 0) { refusal = $"its behaviour can't be moved: {code.Problems[0]}"; break; }
                        codeBytes += code.Bytes;
                        foreach (int s in code.Spawns.Concat(code.BecomesClasses).Where(s => s > 0)) { if (s != cls) makes.Add(s); work.Enqueue(s); }
                    }
                    foreach (int c in seen.Append(cls).Distinct())
                        if (a.Model(c) is { } m)
                        {
                            modelBytes += m.Bytes.Length;
                            texture += Spyro2ModelFaces.TextureFields(m.Bytes).Select(f => (f.PageX, f.PageY, Box: (f.U.Min() / f.TexelsPerHalfword, f.V.Min(), f.U.Max() / f.TexelsPerHalfword, f.V.Max()))).Distinct()
                                .Sum(f => (f.Box.Item3 - f.Box.Item1 + 1) * (f.Box.Item4 - f.Box.Item2 + 1));
                            var (at, n) = Spyro2ModelFaces.SoundSlots(m.Bytes);
                            sounds += m.Bytes.AsSpan(at, n).ToArray().Count(b => b != 0xFF);
                        }
                    settings = Spyro2ObjectImport.Settings(a, first.Record, $"The {info.Name} from {a.Level.Name}");
                    if (Spyro2ObjectImport.LinkedObjects(a, first.Index) is { Count: > 0 } links)
                        refusal = $"it works together with other objects of {a.Level.Name} (" + string.Join(", ", links.Select(l => $"object {l}, {Spyro2Classes.Find(BitConverter.ToUInt16(a.Records[l], 0x36)).Name}")) + "), which do not come with it";
                }
            }
            catch (InvalidDataException e) { refusal ??= e.Message; }
            yield return new(a.Level, cls, info.Name, info.Category, group.Count(), first.Index, withCode, codeBytes, [.. makes.Order()], modelBytes, texture, sounds, settings, refusal);
        }
    }
}
