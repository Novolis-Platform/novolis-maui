using Microsoft.Maui.Graphics;

namespace Novolis.Maui.Map;

internal static class MapViewGridRenderer
{
    internal static void Draw(ICanvas canvas, double width, double height, double zoom)
    {
        canvas.StrokeColor = Colors.DarkSlateGray.WithAlpha(0.18f);
        canvas.StrokeSize = 1;
        var spacing = global::System.Math.Max(32, width / global::System.Math.Pow(2, zoom));
        DrawVerticalLines(canvas, width, height, spacing);
        DrawHorizontalLines(canvas, width, height, spacing);
    }

    static void DrawVerticalLines(ICanvas canvas, double width, double height, double spacing)
    {
        for (var x = 0d; x < width; x += spacing)
            canvas.DrawLine((float)x, 0, (float)x, (float)height);
    }

    static void DrawHorizontalLines(ICanvas canvas, double width, double height, double spacing)
    {
        for (var y = 0d; y < height; y += spacing)
            canvas.DrawLine(0, (float)y, (float)width, (float)y);
    }
}