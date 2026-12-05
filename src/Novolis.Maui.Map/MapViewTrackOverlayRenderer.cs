using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class MapViewTrackOverlayRenderer
{
    internal static void Draw(ICanvas canvas, MapViewPaintContext context)
    {
        if (context.Tracks is not { Count: > 0 })
            return;

        foreach (var track in context.Tracks)
            DrawTrack(canvas, context, track);
    }

    static void DrawTrack(ICanvas canvas, MapViewPaintContext context, MapTrackOverlay track)
    {
        if (track.Points.Count < 2)
            return;

        var selected = context.IsOverlaySelected(MapOverlayKind.Track, track.Id);
        var pixels = WebMercatorTiles.GeoPathToPixels(
            context.Viewport.Center,
            context.Viewport.Zoom,
            context.Width,
            context.Height,
            track.Points);
        DrawSegments(canvas, track, pixels, selected);
        MapViewOverlayLabelRenderer.Draw(
            canvas,
            track.Label,
            pixels[pixels.Count / 2].X,
            pixels[pixels.Count / 2].Y);
    }

    static void DrawSegments(
        ICanvas canvas,
        MapTrackOverlay track,
        IReadOnlyList<(double X, double Y)> pixels,
        bool selected)
    {
        for (var index = 1; index < pixels.Count; index++)
        {
            var amount = pixels.Count <= 2 ? 0 : (index - 1) / (double)(pixels.Count - 2);
            canvas.StrokeColor = selected ? Colors.Gold : MapViewTrackInk.Blend(track, amount);
            canvas.StrokeSize = selected ? 4 : 3;
            canvas.DrawLine(
                (float)pixels[index - 1].X,
                (float)pixels[index - 1].Y,
                (float)pixels[index].X,
                (float)pixels[index].Y);
        }
    }
}