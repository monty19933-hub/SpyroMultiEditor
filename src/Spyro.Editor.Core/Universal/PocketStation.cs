using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Spyro.Editor.Core.Universal;

/// <summary>The Japanese disc supplies the program, icon, hatch odds and all breed records.
/// The bridge only reads the player's US save. All writes are to a brand new raw card.</summary>
public sealed class PocketStation
{
    private const int Block = 8192, CardSize = Block * 16, Program = 2 * Block;
    private const string JapaneseSave = "BISCPS-10083SPYRO", JapaneseApp = "BISCPSP1008300000000";
    private const string AppDigest = "58b7cdd5a5366ab8cb61d9337eb0347fa9ad360dc7518e4b62c5130fab977cc4";
    private const int Collected = 0x1404, Labels = 0x1480, Breed = 0x1500, Cycle = 0x1540, Nursery = 0x1600;
    private readonly byte[] card;
    private Span<byte> Game => card.AsSpan(Block, Block);
    private ReadOnlySpan<byte> App => card.AsSpan(Program, 10 * Block);

    private PocketStation(byte[] bytes) => card = bytes;
    public int Pending => Game.Slice(Collected, 64).Count((byte)1);
    public bool SlotOccupied(int index) => (uint)index < 4 && Game[Nursery + index * 128 + 28] != 0;
    public int Occupied => Enumerable.Range(0, 4).Count(SlotOccupied);
    public int[] PendingEggs => [.. Enumerable.Range(0, 64).Where(i => Game[Collected + i] == 1)];
    public string NurseryInfo(int slot)
    {
        var p = Game.Slice(Nursery + 128 * slot, 36);
        if (p[28] == 0) return "Empty";
        return $"Stats   {U16(p)}   •   {U16(p[2..])}   •   {U16(p[4..])}   •   {U16(p[6..])}";
    }

    private static int U16(ReadOnlySpan<byte> s) => BinaryPrimitives.ReadUInt16LittleEndian(s);
    private static byte Xor(ReadOnlySpan<byte> frame)
    {
        byte sum = 0;
        foreach (byte b in frame) sum ^= b;
        return sum;
    }

    private static byte[] ReadCard(string path)
    {
        using var fs = File.OpenRead(path);
        if (fs.Length != CardSize) throw new InvalidDataException("Choose a raw 128 KiB PlayStation memory card (.mcd or .mcr).");
        byte[] bytes = new byte[CardSize];
        fs.ReadExactly(bytes);
        if (!bytes.AsSpan(0, 2).SequenceEqual("MC"u8) || Xor(bytes.AsSpan(0, 128)) != 0)
            throw new InvalidDataException("The memory card header is invalid.");
        return bytes;
    }

    private static int FindSave(byte[] card, string name)
    {
        for (int i = 1; i < 16; i++)
        {
            var row = card.AsSpan(i * 128, 128);
            if (row[0] != 0x51 || Encoding.ASCII.GetString(row.Slice(10, 20)).TrimEnd((char)0) != name) continue;
            if (Xor(row) != 0 || !card.AsSpan(i * Block, 2).SequenceEqual("SC"u8))
                throw new InvalidDataException("The selected save has a damaged directory or header.");
            return i;
        }
        throw new InvalidDataException($"No active {name} save on this card. Save in the game first, then close the emulator.");
    }

    private static void Format(byte[] bytes)
    {
        for (int i = 0; i < 36; i++)
        {
            var frame = bytes.AsSpan(128 * i, 128);
            if (i == 0) "MC"u8.CopyTo(frame);
            else
            {
                frame[8] = frame[9] = 0xFF;
                if (i >= 16) frame[..4].Fill(0xFF);
                else frame[0] = 0xA0;
            }
            frame[127] = Xor(frame[..127]);
        }
        bytes.AsSpan(0, 128).CopyTo(bytes.AsSpan(63 * 128));

        void Allocate(int first, int blocks, string name)
        {
            for (int k = 0; k < blocks; k++)
            {
                int i = first + k;
                var frame = bytes.AsSpan(i * 128, 128);
                frame[0] = (byte)(k == 0 ? 0x51 : k == blocks - 1 ? 0x53 : 0x52);
                if (k == 0)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(frame[4..], blocks * Block);
                    Encoding.ASCII.GetBytes(name, frame[10..30]);
                }
                if (k + 1 < blocks) BinaryPrimitives.WriteUInt16LittleEndian(frame[8..], (ushort)i);
                frame[127] = Xor(frame[..127]);
            }
        }
        Allocate(1, 1, JapaneseSave);
        Allocate(2, 10, JapaneseApp);
    }

    private static void ReadDisc(FileStream disc, int logicalOffset, Span<byte> data)
    {
        while (!data.IsEmpty)
        {
            int offset = logicalOffset % 2048;
            int n = Math.Min(data.Length, 2048 - offset);
            disc.Position = logicalOffset / 2048 * 2352L + 24 + offset;
            disc.ReadExactly(data[..n]);
            logicalOffset += n;
            data = data[n..];
        }
    }

    private void VerifyProgram()
    {
        if (Convert.ToHexStringLower(SHA256.HashData(App)) != AppDigest ||
            !Game.Slice(4, 23).SequenceEqual(App.Slice(0xCF94, 23)))
            throw new InvalidDataException("The original Japanese PocketStation program and its save title are required.");
    }

    /// <summary>Reopen a dedicated transfer without rerolling pending eggs or discarding the four nursery slots.</summary>
    public static PocketStation Resume(string path)
    {
        var bytes = ReadCard(path);
        if (FindSave(bytes, JapaneseSave) != 1 || FindSave(bytes, JapaneseApp) != 2)
            throw new InvalidDataException("Choose a PocketStation transfer made by this editor.");
        var station = new PocketStation(bytes);
        station.VerifyProgram();
        return station;
    }

    /// <summary>Snapshot of one save, read once before choosing a page. Only the earned
    /// flags and matching hunt map are needed for the transfer. The save is never edited.</summary>
    public sealed class Progress
    {
        private readonly bool[] flags;
        public PocketHunt Hunt { get; }
        public int Earned { get; }
        public int Pages => (flags.Length + 63) / 64;
        internal Progress(PocketHunt hunt, bool[] flags)
        {
            Hunt = hunt;
            this.flags = flags;
            Earned = flags.Count(f => f);
        }
        public int[] OnPage(int page)
        {
            if (page < 1 || page > Pages) throw new InvalidDataException("Select a page containing eggs from this hunt.");
            int start = (page - 1) * 64;
            return [.. Enumerable.Range(0, Math.Min(64, flags.Length - start)).Where(i => flags[start + i])];
        }
        public int[] EarnedPages => [.. Enumerable.Range(1, Pages).Where(p => OnPage(p).Length > 0)];
        public string EggName(int page, int local)
        {
            if (page < 1 || page > Pages || (uint)local >= 64 || (page - 1) * 64 + local >= flags.Length)
                throw new ArgumentOutOfRangeException(nameof(local));
            int index = (page - 1) * 64 + local;
            int level = Hunt.Eggs[index].Level;
            string? slot = Hunt.Host switch
            {
                1 => Generation.RandomGameSlots.SpyroTheDragon.FirstOrDefault(l => l.Index == level)?.Name,
                2 => Spyro2.Spyro2Levels.All.FirstOrDefault(l => l.Index == level)?.Name,
                _ => YearOfTheDragon.YearOfTheDragonLevels.All.FirstOrDefault(l => l.Index == level)?.Name,
            };
            return $"Egg {index + 1} · {slot ?? $"Level {level}"}";
        }
    }

    public static Progress Inspect(string map, string save, int slot = 1)
    {
        var hunt = PocketHunt.Read(map);
        if (slot is < 1 or > 3 || hunt.Host == 2 && slot != 1)
            throw new InvalidDataException("For Spyro 2, use the first save slot. Spyro 1 and 3 support slots 1 to 3.");
        var source = ReadCard(save);
        string name = hunt.Host switch { 1 => "BASCUS-94228SPYRO", 2 => "BASCUS-94425SP2RR", _ => $"BASCUS-94467SPY3_{slot}" };
        int block = FindSave(source, name);
        int masks = hunt.Host switch { 1 => 0x30C + 0x600 * (slot - 1), 2 => 0x3A8, _ => 0x2B0 };
        var flags = hunt.Eggs.Select(egg =>
        {
            int offset = masks + 32 * egg.Level + egg.Bit / 8;
            return (source[block * Block + offset] & 1 << (egg.Bit % 8)) != 0;
        }).ToArray();
        return new Progress(hunt, flags);
    }

    public static PocketStation Transfer(string japan, string map, string save, int slot = 1, int page = 1) =>
        Transfer(japan, Inspect(map, save, slot), page);

    public static PocketStation Transfer(string japan, Progress progress, int page)
    {
        var earned = progress.OnPage(page);
        if (earned.Length == 0)
            throw new InvalidDataException("No earned eggs found on this page. Check the save slot and use the map for the exact game you played.");
        var station = new PocketStation(new byte[CardSize]);
        Format(station.card);
        foreach (int i in earned) station.Game[Collected + i] = 1;
        UniversalJapaneseSource.RequireOriginal(japan);
        using var file = File.OpenRead(japan);
        ReadDisc(file, 25 * 2048 + 0x67FD8, station.Game[..512]);
        ReadDisc(file, 683 * 2048, station.card.AsSpan(Program, 10 * Block));
        station.VerifyProgram();
        return station;
    }

    // The Thumb routines at 4C8C and 4B24 process every outstanding egg in slot order.
    // Cycle-based clutches have a default breed and up to three exceptions. Other
    // clutches use a weighted draw from the program's 15-bit random stream.
    private void Prepare(uint seed)
    {
        if (Game[0x1580] == 0)
        {
            Game[0x1580] = 1;
            App.Slice(0xCFB4, 36).CopyTo(Game[0x1800..]);
            for (int i = 0; i < 4; i++) SetLabel(i, false);
        }
        foreach (int i in PendingEggs)
        {
            if (Game[Breed + i] != 0) continue;
            var row = App.Slice(0x1117C + 12 * i, 12);
            var weights = row.Slice(6, 4);
            int cycle = Game[Cycle + i] + 1;
            if (cycle > Math.Max(Math.Max(weights[0], weights[1]), Math.Max(weights[2], weights[3]))) cycle = 1;
            int pick = 0;
            if (U16(row) != 0)
            {
                for (int k = 1; k < 4; k++)
                    if (weights[k] == cycle) { pick = k; break; }
            }
            else
            {
                seed = unchecked(seed * 1103515245u + 12345);
                int roll = (int)((seed >> 19) & 0xFFF) % (weights[0] + weights[1] + weights[2] + weights[3]);
                while (pick < 3 && roll >= weights[pick]) roll -= weights[pick++];
            }
            Game[Cycle + i] = (byte)cycle;
            Game[Breed + i] = row[pick + 2];
        }
    }

    private void SetLabel(int slot, bool hatching)
    {
        var field = Game.Slice(Labels + 32 * slot, 32);
        field.Clear();
        // The program's single-byte nursery status text in the Japanese game save.
        if (hatching) { field[0] = 0x8F; field[1] = 0x9E; field[2] = 0x89; field[3] = 0xBD; }
        else { field[0] = 0x85; field[1] = 0xA6; field[2] = 0xB6; field[3] = 0x9D; field[4] = 0xBC; }
    }

    public (int Slot, int Breed) Hatch(int index, uint? seed = null)
    {
        if ((uint)index >= 64 || Game[Collected + index] != 1) throw new InvalidOperationException("Select an unhatched egg.");
        int slot = Array.FindIndex(Enumerable.Range(0, 4).ToArray(), i => Game[Nursery + 128 * i + 28] == 0);
        if (slot < 0) throw new InvalidOperationException("All four nursery slots are occupied.");
        Prepare(seed ?? (uint)Random.Shared.NextInt64(1L << 32));
        byte breed = Game[Breed + index];
        if (breed is 0 or > 68) throw new InvalidDataException("Invalid hatch data in the transfer save.");
        var infant = Game.Slice(Nursery + 128 * slot, 36);
        infant.Clear();
        App.Slice(0x10AD4 + 24 * breed, 24).CopyTo(infant);
        infant[21] = (byte)(0x90 | (infant[21] & 15));
        infant[22] = infant[23] = infant[24] = infant[28] = 1;
        infant[29] = 12;
        SetLabel(slot, true);
        Game[Collected + index] = Game[Breed + index] = 0;
        return (slot + 1, breed);
    }

    public sealed record Screen(int Ticks, uint[] Rows);

    // Event 0x48 from the Japanese game. Read only this event's bounded sequence of
    // tiles, including clipping at the edge of the 32 by 32 LCD. Skip the sound cue.
    public IReadOnlyList<Screen> HatchScreens(int slot)
    {
        if (slot is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(slot));
        var infant = Game.Slice(Nursery + 128 * (slot - 1), 36);
        if (infant[28] == 0) return [];
        int egg = U16(infant[10..]) & 15;
        int offset = 0xCFF0 + U16(App[(0x10918 + 2 * 0x48)..]);
        int stop = 0xCFF0 + U16(App[(0x10918 + 2 * 0x49)..]);
        List<Screen> screens = [];
        while (offset < stop && App[offset] < 254)
        {
            var screen = new Screen(App[offset++], new uint[32]);
            screens.Add(screen);
            while (offset < stop && App[offset] != 255)
            {
                int code = App[offset++];
                if (code >= 168) continue;
                int a = (sbyte)App[offset++], b = (sbyte)App[offset++];
                int left = a >> 2, top = b >> 2;
                int tile = code == 0 ? egg : code - 58;
                int sheet = code == 0 ? 0xCA58 : 0xCA70;
                if (code == 0) { left -= 8; top += 4; }
                int start = (int)(BinaryPrimitives.ReadUInt32LittleEndian(App[sheet..]) - 0x02000000u);
                start += (tile / 2) * 64 + (tile & 1) * 2;
                for (int y = 0; y < 16; y++)
                {
                    int line = y + top;
                    if ((uint)line >= 32) continue;
                    uint pixels = (uint)U16(App[(start + 4 * y)..]);
                    if ((b & 2) != 0)
                    {
                        uint flip = 0;
                        for (int k = 0; k < 16; k++) { flip = (flip << 1) | (pixels & 1); pixels >>= 1; }
                        pixels = flip;
                    }
                    screen.Rows[line] |= left < 0 ? pixels >> -left : pixels << left;
                }
            }
            offset++;
        }
        return screens;
    }

    public void SaveNew(string path)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is not (".mcd" or ".mcr"))
            throw new InvalidDataException("Choose a new .mcd or .mcr file for the transfer.");
        using var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        fs.Write(card);
    }
}
