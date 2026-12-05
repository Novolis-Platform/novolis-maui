using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;
using Novolis.Math.Geometry;

namespace Novolis.Maui.Map;

internal static class MapViewDrawingPreviewRenderer
{
    internal static void Draw(ICanvas canvas, MapViewPaintContext context)
    {
        if (context.ActiveDrawingKind is not { } kind || context.DrawingPoints.Count == 0)
            return;

        canvas.StrokeColor = Colors.DarkOrange;
        canvas.StrokeSize = 3;
        if (kind == GeoDrawingKind.Circle && context.DrawingPoints.Count >= 2)
        {
            DrawCirclePreview(canvas, context);
            return;
        }

        if (kind == GeoDrawingKind.Rectangle && context.DrawingPoints.Count >= 2)
        {
            DrawRectanglePreview(canvas, context);
            return;
        }

        DrawPolylinePreview(canvas, context, kind);
    }

    static void DrawCirclePreview(ICanvas canvas, MapViewPaintContext context)
    {
        var center = GeoToScreen(context, context.DrawingPoints[0]);
        var edge = GeoToScreen(context, context.DrawingPoints[1]);
        var radius = global::System.Math.Sqrt(
            global::System.Math.Pow(edge.X - center.X, 2)
            + global::System.Math.Pow(edge.Y - center.Y, 2));
        canvas.DrawCircle((float)center.X, (float)center.Y, (float)radius);
    }

    static void DrawRectanglePreview(ICanvas canvas, MapViewPaintContext context)
    {
        var corners = new GeoRectangle(context.DrawingPoints[0], context.DrawingPoints[1]).ClosedCorners;
        var rectanglePixels = WebMercatorTiles.GeoPathToPixels(
            context.Viewport.Center,
            context.Viewport.Zoom,
            context.Width,
            context.Height,
            corners);
        DrawPolyline(canvas, rectanglePixels);
    }

    static void DrawPolylinePreview(ICanvas canvas, MapViewPaintContext context, GeoDrawingKind kind)
    {
        var pixels = WebMercatorTiles.GeoPathToPixels(
            context.Viewport.Center,
            context.Viewport.Zoom,
            context.Width,
            context.Height,
            context.DrawingPoints);
        DrawPolyline(canvas, pixels);
        if (kind == GeoDrawingKind.Polygon && pixels.Count >= 3)
        {
            canvas.DrawLine(
                (float)pixels[^1].X,
                (float)pixels[^1].Y,
                (float)pixels[0].X,
                (float)pixels[0].Y);
        }
    }

    static void DrawPolyline(ICanvas canvas, IReadOnlyList<(double X, double Y)> pixels)
    {
        for (var index = 1; index < pixels.Count; index++)
        {
            canvas.DrawLine(
                (float)pixels[index - 1].X,
                (float)pixels[index - 1].Y,
                (float)pixels[index].X,
                (float)pixels[index].Y);
        }
    }

    static (double X, double Y) GeoToScreen(MapViewPaintContext context, GeoCoordinate coordinate) =>
        WebMercatorTiles.GeoToPixel(
            context.Viewport.Center,
            context.Viewport.Zoom,
            context.Width,
            context.Height,
            coordinate);
}