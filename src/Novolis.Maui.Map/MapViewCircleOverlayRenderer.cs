using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;
using Novolis.Math.Geometry;

namespace Novolis.Maui.Map;

internal static class MapViewCircleOverlayRenderer
{
    internal static void Draw(ICanvas canvas, MapViewPaintContext context)
    {
        if (context.Circles is not { Count: > 0 })
            return;

        var worldPixels = WebMercatorTiles.TileSizePixels
            * global::System.Math.Pow(2, context.Viewport.Zoom);
        foreach (var overlay in context.Circles)
            DrawOne(canvas, context, overlay, worldPixels);
    }

    static void DrawOne(
        ICanvas canvas,
        MapViewPaintContext context,
        MapCircleOverlay overlay,
        double worldPixels)
    {
        var center = WebMercatorTiles.GeoToPixel(
            context.Viewport.Center,
            context.Viewport.Zoom,
            context.Width,
            context.Height,
            overlay.Circle.Center);
        var radius = CircleRadiusPixels(overlay.Circle, worldPixels);
        var selected = context.IsOverlaySelected(MapOverlayKind.Circle, overlay.Id);
        var ink = overlay.Ink ?? Colors.DarkSlateBlue;
        MapViewCircleStrokeRenderer.Draw(canvas, center, radius, ink, selected);
        MapViewOverlayLabelRenderer.Draw(canvas, overlay.Label, center.X, center.Y);
    }

    static double CircleRadiusPixels(GeoCircle circle, double worldPixels)
    {
        var latitudeRadians = circle.Center.Latitude * global::System.Math.PI / 180d;
        var metersPerPixel = 2
            * global::System.Math.PI
            * GeoDistance.MeanEarthRadiusMeters
            * global::System.Math.Max(0.01, global::System.Math.Cos(latitudeRadians))
            / worldPixels;
        return circle.RadiusMeters / metersPerPixel;
    }
}