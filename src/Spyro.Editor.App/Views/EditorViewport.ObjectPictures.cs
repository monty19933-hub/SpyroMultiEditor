using Avalonia.Media.Imaging;
using Spyro.Editor.Core.Scene;

namespace Spyro.Editor.App.Views;

/// <summary>Objects drawn with pictures of their own: a view that knows what its objects look like (Spyro 2's tab, from
/// the game's own models) gives a picture per object here; such an object is drawn with it, sized as Spyro the Dragon's
/// icons are, instead of its coloured marker. Objects without one (null) keep their marker. With pictures of its own the
/// map view also skips objects well off the screen, as the Game Camera does.</summary>
public sealed partial class EditorViewport
{
    public Func<Moby, Bitmap?>? MobyIconSource { get; set; }
}
