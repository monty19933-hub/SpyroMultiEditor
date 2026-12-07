using System.Buffers.Binary;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab: --yotd-arrival-talk &lt;disc&gt; [edits.json]: every area of every level, the people who speak when Spyro stands
/// behind them (YearOfTheDragonArrivalTalk) with the game's angle difference from the area's start (65 or more: they speak as
/// he arrives); with an edits file, the same for each edited level as Create BIN writes it. Prints ARRIVAL_TALK_LAB_OK, or
/// "SPEAKS AT ARRIVAL" lines.</summary>
static class ArrivalTalkLab
{
    static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    public static int Run(string discPath, string? editsPath)
    {
        var disc = new YearOfTheDragonDisc(discPath);
        int bad = 0, seen = 0;
        void Survey(YearOfTheDragonLevel level, byte[] entry, string tag)
        {
            var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
            foreach (var area in YearOfTheDragonAreas.Read(level, entry))
            {
                var (o, s) = subs[area.LogicSubfile];
                byte[] logic = entry.AsSpan(o, s).ToArray();
                var file = YearOfTheDragonLogicFile.Parse(logic, area.Name);
                var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
                var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
                Vector3f start = new(I32(logic, 0) / 16f, I32(logic, 4) / 16f, I32(logic, 8) / 16f);
                for (int i = 0; i < file.ObjectCount; i++)
                {
                    byte[] r = logic.AsSpan(objectsAt + 8 + i * 0x58, 0x58).ToArray();
                    int cls = BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36));
                    if (!YearOfTheDragonArrivalTalk.Classes.Contains(cls)) continue;
                    bool watches = YearOfTheDragonArrivalTalk.Watches(r, logic, ownAt, ownAt + ownLength);
                    int own = I32(r, 0), type = own > ownAt && own < ownAt + ownLength ? I32(logic, own) : -1;
                    Vector3f at = new(I32(r, 0x0C) / 16f, I32(r, 0x10) / 16f, I32(r, 0x14) / 16f);
                    int diff = YearOfTheDragonArrivalTalk.Difference(at, r[0x46], start);
                    bool talks = watches && r[0x48] < 0x80 && YearOfTheDragonArrivalTalk.Talks(at, r[0x46], start);
                    if (watches) seen++; if (talks) bad++;
                    Console.WriteLine($"{tag} {area.Name} #{i} 0x{cls:X3} type 0x{type:X8} at {at.X:0},{at.Y:0},{at.Z:0} h{r[0x46]} start {start.X:0},{start.Y:0} difference {diff}{(watches ? "" : " (no test)")}{(talks ? "  SPEAKS AT ARRIVAL" : "")}");
                }
            }
        }
        foreach (var level in YearOfTheDragonLevels.All) Survey(level, YearOfTheDragonLevels.ReadEntry(disc, level), "game");
        if (editsPath is not null)
        {
            var edits = YotdEdits.Read(editsPath);
            // Other games' objects need their discs and never touch these people: left out here.
            foreach (var a in edits.Areas) a.Foreign = [];
            foreach (var group in edits.Areas.Where(a => !a.IsEmpty).GroupBy(a => a.Level))
            {
                var level = YearOfTheDragonLevels.All[group.Key];
                Survey(level, YearOfTheDragonExport.Preview(disc, level, group).Entry, "built");
            }
        }
        Console.WriteLine($"{seen} people run the test; {bad} speak at the arrival");
        if (bad == 0) Console.WriteLine("ARRIVAL_TALK_LAB_OK");
        return bad == 0 ? 0 : 1;
    }
}
