using System.Text;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Spyro2;

/// <summary>The audit of today's Random Game (--audit out [record.json…] [--plans seeds] [--generate]): each Random Game
/// record the app wrote (random-game.json / random-game-spyro2.json: what every place got) is plugged into its game's map
/// (each made level replaced by what it holds, reached as its random level is reached) and put through the checker; then
/// it lists what breaks: things that can no longer be got and why, gates the game asked that the new ground no longer
/// asks (or asks of something no longer there), Moneybags who take gems for nothing, scenes that rely on ground that is
/// gone. --plans: Spyro the Dragon's plans from seeds with every place ticked (homeworlds, bosses, Gnasty's Loot too);
/// --generate makes those plans' homeworlds to count their doorways.</summary>
static class LogicAuditLab
{
    public static int Run(string outDir, string[] args)
    {
        Directory.CreateDirectory(outDir);
        var report = new StringBuilder("# Audit of today's Random Game against the progression maps\n\n");
        var summary = new List<string>();
        bool generate = args.Contains("--generate");
        var seeds = new List<long>();
        var files = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is "--generate" or "--s2-plans") continue;
            if (args[i] == "--plans") { while (i + 1 < args.Length && long.TryParse(args[i + 1], out long s)) { seeds.Add(s); i++; } continue; }
            files.Add(args[i]);
        }
        foreach (var path in files)
        {
            var record = RandomGameRecord.FromJson(File.ReadAllText(path)) ?? throw new InvalidDataException(path + " is not a Random Game record.");
            var (map, breaks) = record.Host == "spyro2" ? Spyro2(record) : Spyro1(record);
            Write(report, summary, $"{(record.Host == "spyro2" ? "Spyro 2" : "Spyro the Dragon")} Random Game, seed {record.Seed} ({Path.GetFileName(Path.GetDirectoryName(path))}/{Path.GetFileName(path)}): " +
                $"{record.Made.Count(m => m.Made)} places made anew ({string.Join(", ", record.Made.Where(m => m.Made).Select(m => m.Place))})", map, breaks, outDir, $"{record.Host}-{record.Seed}");
        }
        var homeworldsToo = RandomGameSlots.Ordinary.Concat(RandomGameSlots.SpyroTheDragon.Where(s => s.Role == RandomGameRole.Homeworld && RandomGameSlots.Kept(s) == null).Select(s => s.LevelId)).ToList();
        var every = RandomGameSlots.SpyroTheDragon.Where(s => RandomGameSlots.Kept(s) == null).Select(s => s.LevelId).ToList();
        foreach (var (seed, levels, what) in seeds.SelectMany(s => new[] { (s, homeworldsToo, "the ordinary levels and the homeworlds"), (s, every, "every place that can be made anew (the homeworlds, bosses' levels and Gnasty's Loot too)") }))
        {
            var plan = RandomGamePlanner.Make(new RandomGameOptions { Seed = seed, Levels = levels });
            var made = plan.Levels.Select(l => new RandomGameMade
            {
                LevelId = l.LevelId, Place = l.Slot.Name, Made = true, Treasure = l.Treasure, TreasureWanted = l.Treasure, Dragons = l.Dragons, DragonsWanted = l.Dragons,
                Thieves = l.Thieves, ThievesWanted = l.Thieves, LockedChest = l.LockedChest, LockedChestWanted = l.LockedChest, Exit = l.Slot.Exit,
                Doorways = l.Homeworld ? Doorways(l, generate) : 0,
            }).ToList();
            var record = RandomGameRecord.From(plan.Options, "spyro1", made);
            var (map, breaks) = Spyro1(record);
            Write(report, summary, $"Spyro the Dragon Random Game plan, seed {seed}, {what}: {made.Count} places (" +
                (generate ? "homeworlds generated to count their doorways; everything else as planned" : "as planned: everything placed") + ")", map, breaks, outDir, $"spyro1-plan-{seed}-{levels.Count}");
        }
        if (args.Contains("--s2-plans"))
        {
            // Spyro 2's Random Game gives every ordinary level (and with "Homeworlds too" the three homeworlds) a new ground
            // whose gems Create BIN keeps at 400; what breaks depends on which levels are made, not on the seed.
            var ordinary = Spyro2Levels.All.Where(l => l.Kind == Spyro2LevelKind.Level).Select(l => l.Index).ToList();
            var homes = Spyro2Levels.All.Where(Spyro2Homeworlds.Takes).Select(l => l.Index).ToList();
            foreach (var (levels, what) in new[] { (ordinary, "every ordinary level"), ([.. ordinary, .. homes], "every ordinary level and Homeworlds too") })
            {
                var record = new RandomGameRecord { Host = "spyro2", Seed = 0, Levels = levels, Made = [.. levels.Select(i => new RandomGameMade { LevelId = i, Place = Spyro2Levels.All[i].Name, Made = true, Treasure = 400, TreasureWanted = 400 })] };
                var (map, breaks) = Spyro2(record);
                Write(report, summary, $"Spyro 2 Random Game, any seed, {what}: {levels.Count} new grounds (gems kept at 400 each by Create BIN)", map, breaks, outDir, $"spyro2-plan-{levels.Count}");
            }
        }
        File.WriteAllText(Path.Combine(outDir, "audit.md"), report.ToString() + "\n## Summary\n\n" + string.Join("\n", summary) + "\n");
        Console.WriteLine(string.Join("\n", summary));
        Console.WriteLine($"LOGIC_AUDIT_DONE {Path.Combine(outDir, "audit.md")}");
        return 0;
    }

    private static int Doorways(RandomGameLevel level, bool generate)
    {
        if (!generate) return level.Level.Doorways;
        var catalog = LevelCatalog.Load(Root());
        var result = RandomLevelGenerator.Generate(level.Level, catalog, compile: false);
        Console.WriteLine($"generated {level.Slot.Name} seed {level.Level.Seed}: {result.Doorways.Count} of {level.Level.Doorways} doorways");
        return result.Doorways.Count;
    }

    private static string Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "spyro-level-catalog.json"))) return d.FullName;
        throw new InvalidOperationException("The repository root was not found.");
    }

    private static void Write(StringBuilder report, List<string> summary, string title, LogicMap map, List<string> breaks, string outDir, string name)
    {
        var result = LogicChecker.Check(map);
        report.AppendLine($"## {title}\n");
        report.AppendLine($"**{(result.Finishable ? "Can be finished" : "CANNOT be finished")}**; " + string.Join("; ", result.Goals.Select(g => $"{g.Goal.Name}: {(g.Met ? "yes" : "NO")}")) + "\n");
        if (breaks.Count > 0) { report.AppendLine("What breaks:\n"); foreach (var b in breaks) report.AppendLine("- " + b); report.AppendLine(); }
        var blocks = result.Blocks.Where(b => b.What != "summary").ToList();
        if (blocks.Count > 0) { report.AppendLine("The checker's blocks:\n"); foreach (var b in blocks) report.AppendLine($"- {b.What} {b.Name}: {b.Missing}"); report.AppendLine(); }
        report.AppendLine("<details><summary>The checker's route</summary>\n\n```\n" + result.Report() + "```\n</details>\n");
        File.WriteAllText(Path.Combine(outDir, name + ".logic.json"), map.ToJson());
        summary.Add($"- {title}: **{(result.Finishable ? "finishable" : "NOT finishable")}**; {string.Join(", ", result.Goals.Where(g => !g.Met).Select(g => g.Goal.Name + " not met"))}{(result.Goals.All(g => g.Met) ? "every goal met" : "")}; {breaks.Count} breaks");
    }

    // ---- Spyro the Dragon ----
    private static (LogicMap, List<string>) Spyro1(RandomGameRecord record)
    {
        var map = LogicMap.Load("spyro1");
        List<string> breaks = [];
        int orbs = record.Made.Sum(m => m.Orbs), yotd = record.Made.Sum(m => m.YotdEggs);
        // Gnasty's Loot's doorway asks for every dragon, egg (Year of the Dragon's count as eggs) and orb in the game
        // (ObjectiveEndGoal Everything, the project default) and 12,000 treasure.
        int eggs = 12 + yotd;
        var loot = LogicNeed.All(LogicNeed.Item("dragon", 80), LogicNeed.Item("egg", eggs), new LogicGems(12000, true), orbs > 0 ? LogicNeed.Item("orb", orbs) : LogicNeed.Nothing);
        map = map with { Connections = [.. map.Connections.Select(c => c.Key == "gnastysworld>gnastysloot" ? c with { Needs = loot } : c)],
            Goals = [.. map.Goals.Select(g => g.Id == "hundred" ? g with { Needs = LogicNeed.All(LogicNeed.Item("dragon", 80), LogicNeed.Item("egg", eggs), new LogicGems(12000, true), orbs > 0 ? LogicNeed.Item("orb", orbs) : LogicNeed.Nothing) } : g)] };
        foreach (var m in record.Made.Where(m => m.Made).OrderBy(m => m.LevelId))
        {
            var slot = RandomGameSlots.Find(m.LevelId)!;
            var groups = new List<LogicReachGroup>();
            var gives = new Dictionary<string, int>();
            void Add(string item, int n) { if (n > 0) gives[item] = (gives.TryGetValue(item, out int k) ? k : 0) + n; }
            Add("gem", m.Treasure); Add("dragon", m.Dragons); Add("egg", m.Thieves + m.YotdEggs); Add("orb", m.Orbs);
            groups.Add(new LogicReachGroup("foot", gives) { Kind = "level", Name = $"{slot.Name} (made anew): what Random objects placed on its walk", Evidence = "Random Game record; LevelScatter places on the walked floor (FloorGrid.Walk)" });
            if (m.LockedChest)
            {
                groups.Add(new LogicReachGroup("foot", new Dictionary<string, int> { [$"key.{slot.Key}"] = 1 }) { Kind = "key" });
                groups.Add(new LogicReachGroup("", new Dictionary<string, int> { ["lockedchest"] = 1 }) { Kind = "chest", Needs = LogicNeed.Item($"key.{slot.Key}") });
            }
            if (slot.Role == RandomGameRole.Boss)
            {
                if (slot.LevelId == 63) breaks.Add($"{slot.Name} made anew: Gnasty Gnorc is not in it, so the game's ending (Gnasty beaten, the ending film) can never happen.");
                else
                {
                    groups.Add(new LogicReachGroup("foot", new Dictionary<string, int> { [$"{slot.Key}_beaten"] = 1 }) { Kind = "event", Name = $"{slot.Name}'s place played (its boss is gone: the dragon he guarded is a plain statue)" });
                    breaks.Add($"{slot.Name} made anew: its boss is gone (his dragon stands as a plain statue; no boss scene).");
                }
            }
            if (m.Treasure < m.TreasureWanted) breaks.Add($"{slot.Name}: {m.Treasure:N0} of its {m.TreasureWanted:N0} treasure fitted (the rest carried to another level{(Carried(record, m) is { } to ? ": " + to : "")}).");
            if (m.Dragons < m.DragonsWanted) breaks.Add($"{slot.Name}: {m.Dragons} of its {m.DragonsWanted} dragons placed.");
            if (m.Thieves < m.ThievesWanted) breaks.Add($"{slot.Name}: {m.Thieves} of its {m.ThievesWanted} egg thieves placed (their eggs are lost to the game).");
            if (m.LockedChestWanted && !m.LockedChest) breaks.Add($"{slot.Name}: its locked chest and key did not go in (the game's locked-chest count is one short).");
            if (m.Orbs < m.OrbsWanted || m.YotdEggs < m.YotdEggsWanted) breaks.Add($"{slot.Name}: orbs {m.Orbs} of {m.OrbsWanted}, Year of the Dragon eggs {m.YotdEggs} of {m.YotdEggsWanted} placed (the rest carried on).");
            var reach = new LogicReach(slot.Key, slot.Name, groups);
            var plan = LogicLevelPlan.FromReach(reach);
            if (slot.Role == RandomGameRole.Homeworld)
            {
                int levels = RandomGameSlots.SpyroTheDragon.Count(s => s.LevelId / 10 == slot.LevelId / 10 && s.LevelId != slot.LevelId);
                if (m.Doorways < levels)
                {
                    var lost = RandomGameSlots.SpyroTheDragon.Where(s => s.LevelId / 10 == slot.LevelId / 10 && s.LevelId != slot.LevelId).OrderByDescending(s => s.LevelId).Take(levels - m.Doorways).ToList();
                    plan = plan with { Gates = lost.ToDictionary(s => $"{slot.Key}>{s.Key}", s => LogicNeed.Never($"{slot.Name} made anew has {m.Doorways} doorways for its {levels} levels")) };
                    breaks.Add($"{slot.Name} made anew: {m.Doorways} doorways for its {levels} levels ({string.Join(", ", lost.Select(s => s.Name))} cannot be entered).");
                }
                breaks.Add($"{slot.Name} made anew: its balloonist must be placed (Random objects puts him in as the way out; the balloon ride lands at the new ground's landing, Create BIN's PatchArrival) — not counted by the record.");
            }
            map = map.WithLevel(plan);
        }
        return (map, breaks);
    }

    private static string? Carried(RandomGameRecord record, RandomGameMade from)
    {
        var to = record.Made.Where(m => m.Treasure > m.TreasureWanted || m.Notes.Any(n => n.Contains(from.Place, StringComparison.Ordinal) && n.Contains("more treasure", StringComparison.Ordinal))).Select(m => m.Place).ToList();
        return to.Count > 0 ? string.Join(", ", to) : null;
    }

    // ---- Spyro 2 ----
    private static (LogicMap, List<string>) Spyro2(RandomGameRecord record)
    {
        var map = LogicMap.Load("spyro2");
        List<string> breaks = [];
        foreach (var m in record.Made.Where(m => m.Made).OrderBy(m => m.LevelId))
        {
            var level = Spyro2Levels.All[m.LevelId];
            string key = new([.. level.Name.ToLowerInvariant().Where(char.IsLetter)]);
            bool home = level.Kind == Spyro2LevelKind.Homeworld;
            var old = map.Locations.Where(l => map.Region(l.Region)?.Level == key).ToList();
            var groups = new List<LogicReachGroup>
            {
                new("foot", new Dictionary<string, int> { ["gem"] = m.Treasure }) { Kind = "gems", Name = $"{level.Name} (new ground): {m.Treasure} gems", Evidence = "Random Game record; Spyro2Scatter places on the walk, kept objects moved onto the new floor (KeepStanding)" },
            };
            if (m.Treasure < m.TreasureWanted) breaks.Add($"{level.Name}: {m.Treasure} of its {m.TreasureWanted} gems.");
            foreach (var l in old.Where(l => l.Kind is "orb" or "talisman" or "event"))
            {
                var ground = l.ReliesOn.Where(r => r.StartsWith("ground:", StringComparison.Ordinal) || r.StartsWith("path:", StringComparison.Ordinal)).ToList();
                if (ground.Count > 0)
                {
                    string why = $"its task ({l.Task}) was built round the old ground: {string.Join("; ", ground.Select(g => g[(g.IndexOf(':') + 2)..]))}";
                    groups.Add(new LogicReachGroup("never", l.Gives) { Kind = l.Kind, Name = l.Name, Task = l.Task, Why = why, ReliesOn = l.ReliesOn, Evidence = "audit: KeepStanding moves the giver onto the new ground; the ground the task used is gone" });
                    breaks.Add($"{level.Name}: {l.Kind} \"{l.Name}\" likely cannot be got: {why}.");
                }
                else groups.Add(new LogicReachGroup("", l.Gives) { Kind = l.Kind, Name = l.Name, Task = l.Task, Needs = l.Needs, ReliesOn = l.ReliesOn, Evidence = "audit: objects only, moved onto the new ground (unproven in the game)" });
            }
            // The level's own gates of ground (bridges, the wall, the stuck door, the tunnel) are gone with the old ground; its
            // Moneybags stay standing and still ask (KeepStanding).
            var inner = map.Connections.Where(c => map.Region(c.From)?.Level == key && map.Region(c.To)?.Level == key).ToList();
            foreach (var c in inner)
                breaks.Add($"{level.Name}: the game's gate \"{c.Name ?? c.Key}\" ({c.Needs.Describe()}) is gone with the old ground: what lay behind it is free on the new ground.");
            foreach (var c in map.Costs.Where(c => map.Region(c.Region)?.Level == key))
            {
                // For nothing: what he gives only opened gates of this level's old ground.
                bool opensInner = inner.Any(i => i.Needs.Names().Any(c.Gives.ContainsKey)) &&
                    !map.Connections.Except(inner).Any(o => o.Needs.Names().Any(c.Gives.ContainsKey)) && !map.Locations.Any(l => l.Needs.Names().Any(c.Gives.ContainsKey));
                if (opensInner) breaks.Add($"{level.Name}: Moneybags still takes {c.Gems} gems for \"{c.Name}\", which the new ground does not have (his scene plays with nothing to show).");
            }
            foreach (var s in map.Cutscenes.Where(s => s.Level == key && s.Handling == "keep-ground"))
                breaks.Add($"{level.Name}: the scene \"{s.Name}\" relies on ground that is gone ({string.Join("; ", s.ReliesOn)}).");
            if (home)
            {
                foreach (var c in map.Connections.Where(c => map.Region(c.From)?.Level == key && map.Region(c.To)?.Level != key && c.Needs.Names().Contains("orb") && c.Kind == "whirlwind"))
                    breaks.Add($"{level.Name}: \"{c.Name}\" keeps its gate ({c.Needs.Describe()}) but the high place the whirlwind lifts Spyro to is gone (unproven whether the portal can be reached).");
                breaks.Add($"{level.Name}: the boss door's opening scene (Elora, the door's leaves, the pit) moves with the door (Spyro2Homeworlds.Anchors) but has not been played with its count met.");
            }
            var plan = LogicLevelPlan.FromReach(new LogicReach(key, level.Name, groups) { KeepCosts = true });
            map = map.WithLevel(plan);
        }
        return (map, breaks);
    }
}
