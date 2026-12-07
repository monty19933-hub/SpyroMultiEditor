using SkyCodec = Spyro.Editor.Core.Spyro2.Spyro2Sky;

namespace Spyro.Editor.Core.Sky;

/// <summary>A sky from another game, kept in a level's look edits as the level will store it: the block in Spyro 2's (and Year
/// of the Dragon's: the two lay skies out the same way, <see cref="Spyro2.Spyro2Sky"/>) layout, with where it came from for
/// the lists. The block is read from the user's disc (or the editor's cache of it) when the sky is chosen, so Create BIN needs
/// no other disc for it. A Spyro the Dragon sky is kept turned into that layout (<see cref="Spyro1Skies"/>).</summary>
public sealed class OtherGameSky
{
    public const string Spyro2 = "spyro2", YearOfTheDragon = "yotd", Spyro1 = "spyro1";

    /// <summary><see cref="Spyro2"/>, <see cref="YearOfTheDragon"/> or <see cref="Spyro1"/>.</summary>
    public string Game { get; set; } = YearOfTheDragon;
    /// <summary>The level of that game (its index in the game's order).</summary>
    public int Level { get; set; }
    /// <summary>"Sunny Villa (Year of the Dragon)", "Stone Hill (Spyro the Dragon)".</summary>
    public string Name { get; set; } = "";
    /// <summary>The sky block, base64.</summary>
    public string Block { get; set; } = "";

    /// <summary>The block's bytes (checked to be a sky).</summary>
    public byte[] Bytes()
    {
        byte[] block;
        try { block = Convert.FromBase64String(Block); }
        catch (FormatException) { throw new InvalidDataException($"The sky of {Name} kept in your edits is damaged: choose it again."); }
        _ = SkyCodec.Decode(block);
        return block;
    }

    /// <summary>The key a list knows the sky by ("yotd:1").</summary>
    public string Key => $"{Game}:{Level}";

    public static OtherGameSky Of(string game, int level, string name, byte[] block)
    {
        _ = SkyCodec.Decode(block);
        return new OtherGameSky { Game = game, Level = level, Name = name, Block = Convert.ToBase64String(block) };
    }
}
