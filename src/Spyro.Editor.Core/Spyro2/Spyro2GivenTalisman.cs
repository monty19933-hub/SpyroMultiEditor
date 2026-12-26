using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The talisman a level's person holds out at the end of the level: a model of its own in each of the 14 talisman levels, whose class
/// the game reads from a table in the executable (a byte a level, <see cref="Classes"/>). On a random level's ground it wears
/// the same picture as everywhere else (<see cref="Spyro2ThemedTalisman"/>), as a small turning card written over the model's
/// own bytes: the models are 900 bytes and more, the card at most 720, so the level's memory stays as it was.</summary>
public static class Spyro2GivenTalisman
{
    /// <summary>The table's address in the executable (USA).</summary>
    public const uint Classes = 0x800648F4;

    public static int ClassOf(byte[] executable, Spyro2Level level) => executable[(int)(Classes - 0x8000F800) + level.TemplateIndex];

    /// <summary>The level's data (its other objects already written) with the talisman of class <paramref name="cls"/> wearing
    /// <paramref name="picture"/>; null when the level has no such model, or no texture memory left for the picture (then the
    /// game's own stays).</summary>
    public static byte[]? Wear(Spyro2Level level, byte[] entry, int cls, ushort[] picture, uint[] steps)
    {
        var regs = Spyro2Models.Registered(entry);
        int modelEnd = regs.Where(r => r.Slot > 0 && r.Class == 0).Select(r => r.EntryOffset).DefaultIfEmpty(-1).First();
        var mine = regs.FirstOrDefault(r => r.Slot > 0 && r.Class == cls);
        if (cls == 0 || modelEnd < 0 || mine.Class != cls) return null;
        int End(int from) => regs.Where(x => x.EntryOffset > from).Select(x => x.EntryOffset).DefaultIfEmpty(modelEnd).Min();
        // The level's texture memory with everything in it that is used, as for objects brought from other games (Spyro2Spyro1Import).
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        byte[] vram = entry.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray();
        var space = new Spyro2TextureSpace(vram) { ScreenPicturesLast = true };
        foreach (var t in Spyro2LevelData.Parse(level, entry).Textures) space.MarkTerrain(t);
        space.MarkHeaderPictures(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray());
        space.MarkScreenPictures(level.Index, entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray());
        List<byte[]> models = [];
        foreach (var r in regs.Where(r => r.Slot > 0 && r.Class != 0))
        {
            byte[] model = entry.AsSpan(r.EntryOffset, End(r.EntryOffset) - r.EntryOffset).ToArray();
            space.MarkModel(model);
            Spyro2PaletteStacks.MarkModel(space, model);
            models.Add(model);
        }
        space.KeepUnknown();
        int room = End(mine.EntryOffset) - mine.EntryOffset; var fade = Spyro2PaletteStacks.Read(vram, models); var before = space.Save();
        byte[]? card = Spyro2TalismanModel.Build(picture, space, vram, fade, steps, given: true);
        if (card is null)
        {
            // Little texture memory: in small cells, a placed talisman's where it has the same.
            space.Restore(before);
            card = Spyro2TalismanModel.Build(picture, space, vram, fade, steps, given: true, small: true);
        }
        if (card is null || card.Length > room) return null;
        byte[] result = (byte[])entry.Clone();
        vram.CopyTo(result, subs[0].Offset);
        result.AsSpan(mine.EntryOffset, room).Clear();
        card.CopyTo(result, mine.EntryOffset);
        return result;
    }
}
