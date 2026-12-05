using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class MapViewPolygonOverlayRenderer
{
    internal static void Draw(ICanvas canvas, MapViewPaintContext context)
    {
        if (context.Polygons is not { Count: > 0 })
            return;

        foreach (var polygon in context.Polygons)
            DrawPolygon(canvas, context, polygon);
    }

    static void DrawPolygon(ICanvas canvas, MapViewPaintContext context, MapPolygonOverlay polygon)
    {
        if (polygon.Points.Count < 2)
            return;

        var selected = context.IsOverlaySelected(MapOverlayKind.Polygon, polygon.Id);
        var pixels = WebMercatorTiles.GeoPathToPixels(
            context.Viewport.Center,
            context.Viewport.Zoom,
            context.Width,
            context.Height,
            polygon.Points);
        FillPolygon(canvas, polygon, pixels);
        StrokePolygon(canvas, polygon, pixels, selected);
        MapViewOverlayLabelRenderer.Draw(
            canvas,
            polygon.Label,
            pixels.Average(point => point.X),
            pixels.Average(point => point.Y));
    }

    static void FillPolygon(
        ICanvas canvas,
        MapPolygonOverlay polygon,
        IReadOnlyList<(double X, double Y)> pixels)
    {
        if (polygon.Fill is not { } fill || polygon.Points.Count < 3)
            return;

        var path = new PathF();
        path.MoveTo((float)pixels[0].X, (float)pixels[0].Y);
        for (var index = 1; index < pixels.Count; index++)
            path.LineTo((float)pixels[index].X, (float)pixels[index].Y);
        path.Close();
        canvas.FillColor = fill;
        canvas.FillPath(path);
    }

    static void StrokePolygon(
        ICanvas canvas,
        MapPolygonOverlay polygon,
        IReadOnlyList<(double X, double Y)> pixels,
        bool selected)
    {
        canvas.StrokeColor = selected ? Colors.Gold : polygon.Ink ?? Colors.DarkSlateBlue;
        canvas.StrokeSize = selected ? 3 : 2;
        for (var index = 1; index < pixels.Count; index++)
        {
            canvas.DrawLine(
                (float)pixels[index - 1].X,
                (float)pixels[index - 1].Y,
                (float)pixels[index].X,
                (float)pixels[index].Y);
        }

        if (polygon.Points[0] == polygon.Points[^1])
            return;

        canvas.DrawLine(
            (float)pixels[^1].X,
            (float)pixels[^1].Y,
            (float)pixels[0].X,
            (float)pixels[0].Y);
    }
}