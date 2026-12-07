namespace Spyro.Editor.Core.Objectives;

/// <summary>A Sunny Villa hatchling a crossover egg can use.</summary>
public enum CrossoverHatchling
{
    Miles,
    Vanessa,
    Sanders,
    Lucy,
    Emily,
    Daisy,
}

/// <summary>One hatchling for a game export. A level loads one hatchling model for the crossover egg class.</summary>
public sealed class CrossoverHatchlingScope : IDisposable
{
    private static readonly AsyncLocal<CrossoverHatchling> CurrentSelection = new();
    private readonly CrossoverHatchling _previous;
    private bool _disposed;

    public CrossoverHatchlingScope(CrossoverHatchling hatchling)
    {
        if (!Enum.IsDefined(hatchling))
            throw new ArgumentOutOfRangeException(nameof(hatchling));
        _previous = CurrentSelection.Value;
        CurrentSelection.Value = hatchling;
    }

    internal static CrossoverHatchling Selected => CurrentSelection.Value;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CurrentSelection.Value = _previous;
    }
}
