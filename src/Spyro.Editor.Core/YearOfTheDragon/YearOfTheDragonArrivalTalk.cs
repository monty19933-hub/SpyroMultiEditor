using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>People who would speak to Spyro the moment he arrives in their level, and how the editor keeps them from it.
/// Measured in the emulator (USA Rev 1, 2026-11-22) on a random Crystal Islands that stayed black with its pause menu dead:
/// <list type="bullet">
/// <item>A level's arrival runs in steps (0x80053A90, step word 0x8006FCA8; the screen fades in at step 4, word 0x8006C678
/// from 255 down; the pause menu opens only after it). Objects already run during step 3.</item>
/// <item>Crystal Islands' people (class 0x21C, the only class whose code holds this test: every level's code was searched)
/// whose own data's first word is 2 (low three bytes) speak when Spyro stands behind the line 256 units in front of them: the
/// game takes the point 256 units ahead of them (its cosine/sine tables 0x800659F8/0x80065978 by their heading byte +0x46),
/// the angle from it to Spyro (0x8004E8A4, 256 to a turn) and its difference from their heading (0x8004F288): 65 or more
/// starts the talk (0x80051308 sets the game's mode 0x8006E424 to 1).</item>
/// <item>A talk started during the arrival takes the game's mode away from the arrival for good: the fade stays at 255
/// (black), the step stays 3, the pause menu never opens, and Spyro walks to the speaker again and again. In the game's own
/// Crystal Islands every such person has his start ahead of them; on a new ground they stood at random places with their old
/// headings (record 185 of seed 2611: the angle difference was 82).</item>
/// </list>
/// So a new ground turns them to face Spyro's start (<see cref="YearOfTheDragonNewGroundObjects.Place"/>), and Create BIN
/// turns any such person whose place or the start was changed and who would speak at the arrival (old edits included),
/// refusing one that stands too near the start for any heading to help (<see cref="Mend"/>).</summary>
public static class YearOfTheDragonArrivalTalk
{
    /// <summary>The classes whose code speaks when Spyro stands behind them (Crystal Islands' people).</summary>
    public static readonly IReadOnlySet<int> Classes = new HashSet<int> { 0x21C };

    /// <summary>The own data type (first word, low three bytes) that runs the test.</summary>
    public const int WatchingType = 2;

    /// <summary>How far ahead of the person the game puts the line (4,096 world units).</summary>
    public const float Ahead = 256;

    /// <summary>The angle difference (256 to a turn) from which the game starts the talk.</summary>
    public const int Threshold = 65;

    /// <summary>The editor turns a person well before the game's threshold (its angles are rounded).</summary>
    public const int Margin = 8;

    /// <summary>Nearer the start than this, no heading keeps the line behind Spyro (refused).</summary>
    public const float Nearest = Ahead + 64;

    /// <summary>The game's angle difference (0-128) between a person's heading and the way from the point
    /// <see cref="Ahead"/> in front of them to <paramref name="arrival"/>.</summary>
    public static int Difference(Vector3f at, int heading, Vector3f arrival)
    {
        double a = (heading & 0xFF) / 256.0 * 2 * Math.PI;
        double px = at.X + Ahead * Math.Cos(a), py = at.Y + Ahead * Math.Sin(a);
        int angle = (int)Math.Round(Math.Atan2(arrival.Y - py, arrival.X - px) / (2 * Math.PI) * 256) & 0xFF;
        int d = (angle - heading) & 0xFF;
        return d > 128 ? 256 - d : d;
    }

    /// <summary>Whether a watching person at <paramref name="at"/> facing <paramref name="heading"/> would speak to Spyro
    /// arriving at <paramref name="arrival"/> (<paramref name="margin"/>: that much before the game's threshold).</summary>
    public static bool Talks(Vector3f at, int heading, Vector3f arrival, int margin = 0) => Difference(at, heading, arrival) >= Threshold - margin;

    /// <summary>The heading that faces <paramref name="arrival"/> (the line then lies between them and Spyro's start once they
    /// stand <see cref="Nearest"/> or more away).</summary>
    public static int Facing(Vector3f at, Vector3f arrival) => Spyro2Scatter.Facing(at, arrival);

    /// <summary>Whether a record (0x58 bytes) of an object file runs the test: its class is one of <see cref="Classes"/> and
    /// its own data (the file offset in +0x00, within <paramref name="ownAt"/>..<paramref name="ownEnd"/> of
    /// <paramref name="file"/>) starts with type <see cref="WatchingType"/>.</summary>
    public static bool Watches(ReadOnlySpan<byte> record, ReadOnlySpan<byte> file, int ownAt, int ownEnd)
    {
        if (!Classes.Contains(BinaryPrimitives.ReadUInt16LittleEndian(record[0x36..]))) return false;
        int own = BinaryPrimitives.ReadInt32LittleEndian(record);
        if (own <= ownAt || own + 4 > ownEnd || own + 4 > file.Length) return false;
        return (BinaryPrimitives.ReadInt32LittleEndian(file[own..]) & 0xFFFFFF) == WatchingType;
    }

    /// <summary>Create BIN's check of one watching person (a record whose place or heading was edited, or any when the start
    /// moved): the heading to write (turned to face the start when the old one would let them speak at the arrival), or
    /// refused when they stand nearer the start than <see cref="Nearest"/>.</summary>
    public static int Mend(Vector3f at, int heading, Vector3f start, string what)
    {
        if (!Talks(at, heading, start, Margin)) return heading;
        float dx = at.X - start.X, dy = at.Y - start.Y;
        if (dx * dx + dy * dy < Nearest * Nearest)
            throw new InvalidDataException($"{what} stands {MathF.Sqrt(dx * dx + dy * dy):0} units from Spyro's start: as he arrives they would speak to him and the level would stay black (the game starts their talk when he is behind the line {Ahead:0} units in front of them). Move them at least {Nearest:0} units away.");
        return Facing(at, start);
    }
}
