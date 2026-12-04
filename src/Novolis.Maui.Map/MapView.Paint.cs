using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;
using Novolis.Math.Geometry;

namespace Novolis.Maui.Map;

public sealed partial class MapView
{
    /// <inheritdoc />
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.FillColor = Colors.LightGray;
        canvas.FillRectangle(dirtyRect);
        if (!HasValidSize())
            return;

        DrawGrid(canvas);
        DrawTiles(canvas);
        DrawCircles(canvas);
        DrawPolygons(canvas);
        DrawTracks(canvas);
        DrawMarkers(canvas);
        DrawSelectedCoordinate(canvas);
        DrawDrawingPreview(canvas);
        DrawDrawingStatus(canvas);
        DrawStatus(canvas);
        DrawAttribution(canvas);
    }

    void DrawGrid(ICanvas canvas)
    {
        canvas.StrokeColor = Colors.DarkSlateGray.WithAlpha(0.18f);
        canvas.StrokeSize = 1;
        var spacing = global::System.Math.Max(
            32,
            Width / global::System.Math.Pow(2, Viewport.Zoom));
        for (var x = 0d; x < Width; x += spacing)
            canvas.DrawLine((float)x, 0, (float)x, (float)Height);
        for (var y = 0d; y < Height; y += spacing)
            canvas.DrawLine(0, (float)y, (float)Width, (float)y);
    }

    void DrawTiles(ICanvas canvas)
    {
        var visibleKeys = GetVisibleTileKeys();
        var drawn = new HashSet<MapTileKey>();

        foreach (var key in visibleKeys)
        {
            if (_tiles.ContainsKey(key))
                continue;

            for (var zoom = key.Zoom - 1; zoom >= 0; zoom--)
            {
                var scale = 1 << (key.Zoom - zoom);
                var parent = new MapTileKey(
                    zoom,
                    key.X / scale,
                    key.Y / scale);
                if (_tiles.ContainsKey(parent))
                {
                    if (drawn.Add(parent))
                        DrawTile(canvas, parent);
                    break;
                }
            }
        }

        foreach (var key in visibleKeys)
        {
            if (!_tiles.ContainsKey(key))
                continue;

            DrawTile(canvas, key);
        }
    }

    void DrawTile(ICanvas canvas, MapTileKey key)
    {
        if (!_tiles.TryGetValue(key, out var image))
            return;

        var rectangle = WebMercatorTiles.TilePixelRect(
            Viewport.Center,
            Viewport.Zoom,
            Width,
            Height,
            key);
        _tiles.Touch(key);
        canvas.DrawImage(
            image,
            (float)rectangle.X,
            (float)rectangle.Y,
            (float)rectangle.Width,
            (float)rectangle.Height);
    }

    void DrawCircles(ICanvas canvas)
    {
        if (Circles is not { Count: > 0 })
            return;

        var worldPixels = WebMercatorTiles.TileSizePixels
            * global::System.Math.Pow(2, Viewport.Zoom);
        foreach (var overlay in Circles)
        {
            var center = WebMercatorTiles.GeoToPixel(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                overlay.Circle.Center);
            var latitudeRadians = overlay.Circle.Center.Latitude
                * global::System.Math.PI
                / 180d;
            var metersPerPixel = 2
                * global::System.Math.PI
                * GeoDistance.MeanEarthRadiusMeters
                * global::System.Math.Max(0.01, global::System.Math.Cos(latitudeRadians))
                / worldPixels;
            var radius = overlay.Circle.RadiusMeters / metersPerPixel;

            var selected = IsSelected(MapOverlayKind.Circle, overlay.Id);
            var ink = overlay.Ink ?? Colors.DarkSlateBlue;
            canvas.FillColor = ink.WithAlpha(0.18f);
            canvas.FillCircle((float)center.X, (float)center.Y, (float)radius);
            canvas.StrokeColor = selected ? Colors.Gold : ink;
            canvas.StrokeSize = selected ? 3 : 2;
            canvas.DrawCircle((float)center.X, (float)center.Y, (float)radius);
            DrawLabel(canvas, overlay.Label, center.X, center.Y);
        }
    }

    void DrawTracks(ICanvas canvas)
    {
        if (Tracks is not { Count: > 0 })
            return;

        foreach (var track in Tracks)
        {
            if (track.Points.Count < 2)
                continue;

            var selected = IsSelected(MapOverlayKind.Track, track.Id);
            var pixels = WebMercatorTiles.GeoPathToPixels(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                track.Points);
            for (var index = 1; index < pixels.Count; index++)
            {
                var amount = pixels.Count <= 2
                    ? 0
                    : (index - 1) / (double)(pixels.Count - 2);
                canvas.StrokeColor = selected ? Colors.Gold : TrackInk(track, amount);
                canvas.StrokeSize = selected ? 4 : 3;
                canvas.DrawLine(
                    (float)pixels[index - 1].X,
                    (float)pixels[index - 1].Y,
                    (float)pixels[index].X,
                    (float)pixels[index].Y);
            }

            DrawLabel(
                canvas,
                track.Label,
                pixels[pixels.Count / 2].X,
                pixels[pixels.Count / 2].Y);
        }
    }

    void DrawPolygons(ICanvas canvas)
    {
        if (Polygons is not { Count: > 0 })
            return;

        foreach (var polygon in Polygons)
        {
            if (polygon.Points.Count < 2)
                continue;

            var selected = IsSelected(MapOverlayKind.Polygon, polygon.Id);
            var pixels = WebMercatorTiles.GeoPathToPixels(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                polygon.Points);
            if (polygon.Fill is { } fill && polygon.Points.Count >= 3)
            {
                var path = new PathF();
                path.MoveTo((float)pixels[0].X, (float)pixels[0].Y);
                for (var index = 1; index < pixels.Count; index++)
                {
                    path.LineTo((float)pixels[index].X, (float)pixels[index].Y);
                }

                path.Close();
                canvas.FillColor = fill;
                canvas.FillPath(path);
            }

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

            if (polygon.Points[0] != polygon.Points[^1])
            {
                canvas.DrawLine(
                    (float)pixels[^1].X,
                    (float)pixels[^1].Y,
                    (float)pixels[0].X,
                    (float)pixels[0].Y);
            }

            DrawLabel(
                canvas,
                polygon.Label,
                pixels.Average(point => point.X),
                pixels.Average(point => point.Y));
        }
    }

    void DrawDrawingPreview(ICanvas canvas)
    {
        var points = DrawingPoints;
        if (ActiveDrawingKind is not { } kind || points.Count == 0)
            return;

        canvas.StrokeColor = Colors.DarkOrange;
        canvas.StrokeSize = 3;
        if (kind == GeoDrawingKind.Circle && points.Count >= 2)
        {
            var center = WebMercatorTiles.GeoToPixel(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                points[0]);
            var edge = WebMercatorTiles.GeoToPixel(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                points[1]);
            var radius = global::System.Math.Sqrt(
                global::System.Math.Pow(edge.X - center.X, 2)
                + global::System.Math.Pow(edge.Y - center.Y, 2));
            canvas.DrawCircle((float)center.X, (float)center.Y, (float)radius);
            return;
        }

        if (kind == GeoDrawingKind.Rectangle && points.Count >= 2)
        {
            var corners = new GeoRectangle(points[0], points[1]).ClosedCorners;
            var rectanglePixels = WebMercatorTiles.GeoPathToPixels(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                corners);
            for (var index = 1; index < rectanglePixels.Count; index++)
            {
                canvas.DrawLine(
                    (float)rectanglePixels[index - 1].X,
                    (float)rectanglePixels[index - 1].Y,
                    (float)rectanglePixels[index].X,
                    (float)rectanglePixels[index].Y);
            }

            return;
        }

        var pixels = WebMercatorTiles.GeoPathToPixels(
            Viewport.Center,
            Viewport.Zoom,
            Width,
            Height,
            points);
        for (var index = 1; index < pixels.Count; index++)
        {
            canvas.DrawLine(
                (float)pixels[index - 1].X,
                (float)pixels[index - 1].Y,
                (float)pixels[index].X,
                (float)pixels[index].Y);
        }

        if (kind == GeoDrawingKind.Polygon && pixels.Count >= 3)
        {
            canvas.DrawLine(
                (float)pixels[^1].X,
                (float)pixels[^1].Y,
                (float)pixels[0].X,
                (float)pixels[0].Y);
        }
    }

    static Color TrackInk(MapTrackOverlay track, double amount)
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

    static void DrawLabel(ICanvas canvas, string? label, double x, double y)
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

    void DrawMarkers(ICanvas canvas)
    {
        if (Markers is not { Count: > 0 })
            return;

        foreach (var marker in Markers)
        {
            var screen = WebMercatorTiles.GeoToPixel(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                marker.Position);
            var radius = double.IsFinite(marker.RadiusPixels)
                ? global::System.Math.Max(2, marker.RadiusPixels)
                : 6;
            var selected = IsSelected(MapOverlayKind.Marker, marker.Id);
            canvas.FillColor = marker.Ink
                ?? (selected ? Colors.DarkOrange : Colors.DarkCyan);
            canvas.FillCircle((float)screen.X, (float)screen.Y, (float)radius);
            if (selected)
            {
                canvas.StrokeColor = Colors.Gold;
                canvas.StrokeSize = 2;
                canvas.DrawCircle((float)screen.X, (float)screen.Y, (float)(radius + 3));
            }

            if (string.IsNullOrWhiteSpace(marker.Label))
                continue;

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

    void DrawSelectedCoordinate(ICanvas canvas)
    {
        if (SelectedCoordinate is not { } selected || SelectedOverlay is not null)
        {
            return;
        }

        var screen = WebMercatorTiles.GeoToPixel(
            Viewport.Center,
            Viewport.Zoom,
            Width,
            Height,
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

    void DrawStatus(ICanvas canvas)
    {
        if (!IsLoading
            && string.IsNullOrWhiteSpace(ErrorMessage)
            && !HasStaleTiles)
            return;

        var text = IsLoading
            ? "Loading map…"
            : ErrorMessage ?? "Using cached map tiles";
        var width = (float)global::System.Math.Min(
            global::System.Math.Max(220, Width - 20),
            420);
        canvas.FillColor = Colors.White.WithAlpha(0.86f);
        canvas.FillRectangle(10, 10, width, 34);
        canvas.FontColor = Colors.DarkSlateGray;
        canvas.FontSize = 12;
        canvas.DrawString(
            text,
            18,
            15,
            width - 16,
            20,
            HorizontalAlignment.Left,
            VerticalAlignment.Center);
    }

    void DrawDrawingStatus(ICanvas canvas)
    {
        if (!InteractionOptions.ShowMeasurementResults
            || ActiveDrawingKind is not { } kind)
        {
            return;
        }

        var text = GeoMeasurementText.ForDrawing(kind, DrawingPoints);
        var width = (float)global::System.Math.Min(
            global::System.Math.Max(220, Width - 20),
            460);
        var y = (float)global::System.Math.Max(
            48,
            Height - (string.IsNullOrWhiteSpace(Attribution) ? 48 : 78));
        canvas.FillColor = Colors.White.WithAlpha(0.9f);
        canvas.FillRectangle(10, y, width, 34);
        canvas.FontColor = Colors.DarkSlateGray;
        canvas.FontSize = 12;
        canvas.DrawString(
            text,
            18,
            y + 7,
            width - 16,
            20,
            HorizontalAlignment.Left,
            VerticalAlignment.Center);
    }

    void DrawAttribution(ICanvas canvas)
    {
        var attribution = string.IsNullOrWhiteSpace(Attribution)
            ? TileSource?.Template.Attribution
            : Attribution;
        if (string.IsNullOrWhiteSpace(attribution))
            return;

        var width = (float)global::System.Math.Min(
            global::System.Math.Max(160, Width),
            480);
        canvas.FillColor = Colors.White.WithAlpha(0.86f);
        canvas.FillRectangle(0, (float)(Height - 30), width, 30);
        canvas.FontColor = Colors.DarkSlateGray;
        canvas.FontSize = 10;
        canvas.DrawString(
            attribution,
            5,
            (float)(Height - 27),
            width - 10,
            20,
            HorizontalAlignment.Left,
            VerticalAlignment.Center);
    }

    bool IsSelected(MapOverlayKind kind, string id) =>
        SelectedOverlay == new MapOverlayKey(kind, id);

    /// <summary>Requests a redraw and records it for diagnostics.</summary>
    public void RequestRender()
    {
        PerformanceCounters.RecordRedrawRequest();
        Invalidate();
    }

    void InvalidateMap()
    {
        PerformanceCounters.RecordRedrawRequest();
        Invalidate();
    }
}
