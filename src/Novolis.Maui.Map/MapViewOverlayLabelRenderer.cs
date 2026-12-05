using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace Novolis.Maui.Map;

internal static class MapViewOverlayLabelRenderer
{
    internal static void Draw(ICanvas canvas, string? label, double x, double y)
    {
        if (string.IsNullOrWhiteSpace(label))
            return;

        canvas.FontColor = Colors.DarkSlateGray;
        canvas.FontSize = 11;
        canvas.DrawString(
            label,
            (float)x + 6,
            (float)y - 10,
            220,
            20,
            HorizontalAlignment.Left,
            VerticalAlignment.Center);
    }
}