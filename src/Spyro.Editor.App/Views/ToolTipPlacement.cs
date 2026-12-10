using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Spyro.Editor.App.Views;

/// <summary>Keeps every tip off the pointer. A tip normally opens 20 below the pointer; near the foot of the screen it
/// is turned to open above it instead, but the toolkit still adds the 20 downwards, so a tip taller than 20 came to
/// lie over the pointer and took the next click (the button under it never heard it). Tips are placed the same way
/// here, from the pointer, except that a turned tip ends the same 20 ABOVE the pointer: where there is room below,
/// nothing moves.</summary>
internal static class ToolTipPlacement
{
    private static readonly ConditionalWeakTable<TopLevel, StrongBox<Point>> LastPointer = new();
    private static bool _installed;

    public static void Install()
    {
        if (_installed) return;
        _installed = true;
        InputElement.PointerMovedEvent.AddClassHandler<TopLevel>((top, e) =>
            LastPointer.GetOrCreateValue(top).Value = e.GetPosition(top), RoutingStrategies.Tunnel, handledEventsToo: true);
        ToolTip.ToolTipOpeningEvent.AddClassHandler<Control>((control, _) =>
        {
            if (ToolTip.GetPlacement(control) != PlacementMode.Pointer) return;
            ToolTip.SetPlacement(control, PlacementMode.Custom);
            ToolTip.SetCustomPopupPlacementCallback(control, Place);
        });
    }

    /// <summary>Where the pointer last was over <paramref name="top"/> (null: not seen yet).</summary>
    internal static Point? PointerOver(TopLevel top) => LastPointer.TryGetValue(top, out var at) ? at.Value : null;

    private static void Place(CustomPopupPlacement placement)
    {
        var control = placement.Target as Control;
        double down = control != null ? Math.Max(0, ToolTip.GetVerticalOffset(control)) : 20;
        double across = control != null ? ToolTip.GetHorizontalOffset(control) : 0;
        if (control != null && TopLevel.GetTopLevel(control) is { } top && PointerOver(top) is { } pointer)
            // From the pointer as before: its foot opens 'down' below it, a turned tip ends 'down' above it.
            placement.AnchorRectangle = new Rect(pointer.X + across, pointer.Y - down, 1, 2 * down);
        // No pointer seen (a tip opened from the keyboard): under the control, or over it when there is no room.
        placement.Anchor = PopupAnchor.BottomLeft;
        placement.Gravity = PopupGravity.BottomRight;
        placement.Offset = default;
    }
}
