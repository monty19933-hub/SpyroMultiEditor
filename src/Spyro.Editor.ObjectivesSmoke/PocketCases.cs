using System.Text;
using Spyro.Editor.Core.Universal;

internal static class PocketCases
{
    // Only the user's original Japanese disc can supply the program. The US save fixtures
    // below contain one isolated flag from each trilogy save/reload test, no personal data.
    public static void Run(string source)
    {
        string dir = Directory.CreateTempSubdirectory("pocket-check-").FullName;
        try
        {
            void Check(bool condition, string label)
            {
                if (!condition) throw new InvalidDataException(label);
                Console.WriteLine($"ok   {label}");
            }
            foreach (var (host, file, block, offset, bit) in new[]
            {
                (1, "BASCUS-94228SPYRO", 1, 9004, 209),
                (2, "BASCUS-94425SP2RR", 2, 17352, 204),
                (3, "BASCUS-94467SPY3_1", 2, 17104, 253)
            })
            {
                string image = Path.Combine(dir, $"hunt{host}.bin"), raw = image + ".mcd";
                var bytes = new byte[131072];
                bytes[0] = 77; bytes[1] = 67; bytes[127] = 77 ^ 67;
                bytes[8192 * block] = 83; bytes[8192 * block + 1] = 67;
                bytes[128 * block] = 0x51;
                Encoding.ASCII.GetBytes(file).CopyTo(bytes, block * 128 + 10);
                for (int k = 0; k < 127; k++) bytes[block * 128 + 127] ^= bytes[block * 128 + k];
                bytes[offset + bit / 8] = (byte)(1 << (bit % 8));
                File.WriteAllBytes(raw, bytes);
                var rows = Enumerable.Range(0, 64).Select(i => new HuntEgg(1, i)).Append(new(1, bit));
                var entry = PocketHunt.Stage(image, image, host, rows).Single();
                string map = entry.StagedPath!;
                bool empty = false;
                try { PocketStation.Transfer(source, map, raw); } catch (InvalidDataException ex) when (ex.Message.Contains("No earned")) { empty = true; }
                Check(empty, $"game {host} ignores unearned eggs on page 1");
                var progress = PocketStation.Inspect(map, raw);
                string place = host switch { 1 => "Stone Hill", 2 => "Glimmer", _ => "Sunny Villa" };
                Check(progress.Pages == 2 && progress.EarnedPages.SequenceEqual([2]) && progress.Earned == 1 &&
                    progress.EggName(2, 0) == $"Egg 65 · {place}", $"game {host} skips an empty page and names the source level");
                bytes[offset] |= 0x04;
                File.WriteAllBytes(raw, bytes);
                var both = PocketStation.Inspect(map, raw);
                Check(both.EarnedPages.SequenceEqual([1, 2]) && both.Earned == 2 && both.OnPage(1).SequenceEqual([2]) &&
                    progress.EarnedPages.SequenceEqual([2]), "two nonempty pages and an independent snapshot of the first card");
                bytes[offset] &= 0xFB;
                File.WriteAllBytes(raw, bytes);
                var transfer = PocketStation.Transfer(source, progress, 2);
                Check(transfer.PendingEggs.SequenceEqual([0]), $"game {host} reads only its actual flag from the second page");
                string original = image + "-new.mcd";
                transfer.SaveNew(original);
                bool refused = false;
                try { transfer.SaveNew(raw); } catch (IOException) { refused = true; }
                Check(refused && bytes.SequenceEqual(File.ReadAllBytes(raw)), "input protected");
                var station = PocketStation.Resume(original);
                var hatch = station.Hatch(0, 123);
                Check(hatch == (1, 21) && station.Pending == 0 && station.Occupied == 1, "one egg consumed by one hatch");
                var screens = station.HatchScreens(hatch.Slot);
                var frames = screens.SelectMany(s => s.Rows).SelectMany(BitConverter.GetBytes).ToArray();
                Check(screens.Count == 8 && screens.Sum(s => s.Ticks) == 260 &&
                    Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(frames)) ==
                    "874d6411c24f65a9f64a3db4f890acccdb9225a20c4a428442a66041a4ca2280",
                    "all 8 screens match the 32 by 32 output of the native Japanese hatch event");
                string saved = image + "-replay.mcd", after = image + "-after.mcd";
                station.SaveNew(saved);
                var opened = PocketStation.Resume(saved);
                var replay = opened.HatchScreens(1);
                opened.SaveNew(after);
                Check(opened.SlotOccupied(0) && !opened.SlotOccupied(1) && opened.HatchScreens(2).Count == 0 &&
                    replay.Select(s => s.Ticks).SequenceEqual(screens.Select(s => s.Ticks)) &&
                    replay.SelectMany(s => s.Rows).SequenceEqual(screens.SelectMany(s => s.Rows)) &&
                    File.ReadAllBytes(saved).SequenceEqual(File.ReadAllBytes(after)), "replay after reopening preserves every frame and card byte");
                bool twice = false;
                try { station.Hatch(0); } catch (InvalidOperationException) { twice = true; }
                Check(twice, "cannot hatch twice");
                if (host != 1) continue;
                Array.Fill(bytes, (byte)255, offset, 8);
                File.WriteAllBytes(raw, bytes);
                var all = PocketStation.Transfer(source, map, raw);
                for (int i = 0; i < 4; i++) all.Hatch(i, 123);
                bool full = false;
                try { all.Hatch(4); } catch (InvalidOperationException) { full = true; }
                string finished = image + "-hatch.mcd";
                all.SaveNew(finished);
                var resumed = PocketStation.Resume(finished);
                Check(full && resumed.Occupied == 4 && resumed.Pending == 60, "nursery limit and pending eggs survive reopening");
                var save = File.ReadAllBytes(finished).AsSpan(8192, 8192);
                Check(Convert.ToHexStringLower(save.Slice(0x1504, 60)) ==
                    "1f190f262743192312421c1f3534383d223743393d421c223b1c01012e0c0b171f190f2627201f23123a1c1f3534413d223743403e423422251c0101",
                    "all pending choices agree with the Japanese program for a fixed seed");
            }
            Console.WriteLine("POCKET_CASES_OK");
        }
        finally { Directory.Delete(dir, true); }
    }
}
