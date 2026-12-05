using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class MapViewMarkerOverlayRenderer
{
    internal static void Draw(ICanvas canvas, MapViewPaintContext context)
    {
        if (context.Markers is not { Count: > 0 })
            return;

        foreach (var marker in context.Markers)
            DrawMarker(canvas, context, marker);
    }

    static void DrawMarker(ICanvas canvas, MapViewPaintContext context, MapMarker marker)
    {
        var screen = WebMercatorTiles.GeoToPixel(
            context.Viewport.Center,
            context.Viewport.Zoom,
            context.Width,
            context.Height,
            marker.Position);
        var radius = double.IsFinite(marker.RadiusPixels)
            ? global::System.Math.Max(2, marker.RadiusPixels)
            : 6;
        var selected = context.IsOverlaySelected(MapOverlayKind.Marker, marker.Id);
        canvas.FillColor = marker.Ink ?? (selected ? Colors.DarkOrange : Colors.DarkCyan);
        canvas.FillCircle((float)screen.X, (float)screen.Y, (float)radius);
        if (selected)
        {
            canvas.StrokeColor = Colors.Gold;
            canvas.StrokeSize = 2;
            canvas.DrawCircle((float)screen.X, (float)screen.Y, (float)(radius + 3));
        }

        DrawMarkerLabel(canvas, marker, screen, radius);
    }

    static void DrawMarkerLabel(
        ICanvas canvas,
        MapMarker marker,
        (double X, double Y) screen,
        double radius)
    {
        if (string.IsNullOrWhiteSpace(marker.Label))
            return;

        canvas.FontColor = Colors.DarkSlateGray;
        canvas.FontSize = 11;
        canvas.DrawString(
            marker.Label,
            (float)(screen.X + radius + 4),
            (float)(screen.Y - 10),
            220,
            20,
            HorizontalAlignment.Left,
            VerticalAlignment.Center);
    }
}