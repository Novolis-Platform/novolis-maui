using Microsoft.Maui.Graphics;

namespace Novolis.Maui.Map;

internal static class MapViewTrackInk
{
    internal static Color Blend(MapTrackOverlay track, double amount)
    {
        if (track.FromInk is not { } from)
            return Colors.DarkSlateBlue;
        if (track.ToInk is not { } to)
            return from;

        var clamped = (float)global::System.Math.Clamp(amount, 0, 1);
        return Color.FromRgba(
            from.Red + (to.Red - from.Red) * clamped,
            from.Green + (to.Green - from.Green) * clamped,
            from.Blue + (to.Blue - from.Blue) * clamped,
            from.Alpha + (to.Alpha - from.Alpha) * clamped);
    }
}