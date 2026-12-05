using Microsoft.Maui.Graphics;

namespace Novolis.Maui.Map;

internal static class MapViewCircleStrokeRenderer
{
    internal static void Draw(
        ICanvas canvas,
        (double X, double Y) center,
        double radius,
        Color ink,
        bool selected)
    {
        canvas.FillColor = ink.WithAlpha(0.18f);
        canvas.FillCircle((float)center.X, (float)center.Y, (float)radius);
        canvas.StrokeColor = selected ? Colors.Gold : ink;
        canvas.StrokeSize = selected ? 3 : 2;
        canvas.DrawCircle((float)center.X, (float)center.Y, (float)radius);
    }
}