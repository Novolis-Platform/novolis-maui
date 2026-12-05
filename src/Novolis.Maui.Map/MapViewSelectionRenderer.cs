using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class MapViewSelectionRenderer
{
    internal static void Draw(ICanvas canvas, MapViewPaintContext context)
    {
        if (context.SelectedCoordinate is not { } selected || context.SelectedOverlay is not null)
            return;

        var screen = WebMercatorTiles.GeoToPixel(
            context.Viewport.Center,
            context.Viewport.Zoom,
            context.Width,
            context.Height,
            selected);
        canvas.StrokeColor = Colors.DarkOrange;
        canvas.StrokeSize = 2;
        canvas.DrawCircle((float)screen.X, (float)screen.Y, 8);
        canvas.DrawLine(
            (float)(screen.X - 11),
            (float)screen.Y,
            (float)(screen.X + 11),
            (float)screen.Y);
        canvas.DrawLine(
            (float)screen.X,
            (float)(screen.Y - 11),
            (float)screen.X,
            (float)(screen.Y + 11));
    }
}