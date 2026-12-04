using Microsoft.Maui.Controls;
using Novolis.IO.Maps;
using Novolis.Math.Geometry;

namespace Novolis.Maui.Map;

public sealed partial class MapView
{
    CancellationTokenSource? _inertiaCancellation;
    int _interactionDepth;
    MapViewport _panStartViewport;
    MapViewport _pinchStartViewport;
    GeoCoordinate _pinchAnchor;
    double _pinchScreenX;
    double _pinchScreenY;
    double _panLastX;
    double _panLastY;
    DateTimeOffset _panLastAt;
    double _panVelocityX;
    double _panVelocityY;
    bool _panActive;
    bool _pinchActive;

    void RegisterGestures()
    {
        var pan = new PanGestureRecognizer();
        pan.PanUpdated += OnPanUpdated;
        GestureRecognizers.Add(pan);

        var pinch = new PinchGestureRecognizer();
        pinch.PinchUpdated += OnPinchUpdated;
        GestureRecognizers.Add(pinch);

        var tap = new TapGestureRecognizer();
        tap.Tapped += OnTapped;
        GestureRecognizers.Add(tap);

        var doubleTap = new TapGestureRecognizer { NumberOfTapsRequired = 2 };
        doubleTap.Tapped += OnDoubleTapped;
        GestureRecognizers.Add(doubleTap);
    }

    /// <summary>
    /// Routes a platform-hosted screen tap through the same selection and drawing
    /// path as the MAUI gesture recognizer.
    /// </summary>
    public bool HandleScreenTap(double screenX, double screenY)
    {
        if (!HasValidSize())
            return false;

        if (IsDrawing)
        {
            return AddDrawingPoint(
                WebMercatorTiles.PixelToGeo(
                    Viewport.Center,
                    Viewport.Zoom,
                    Width,
                    Height,
                    screenX,
                    screenY));
        }

        if (HitTestOverlay(screenX, screenY) is { } overlay)
            return SelectOverlay(overlay);

        SelectCoordinate(
            WebMercatorTiles.PixelToGeo(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                screenX,
                screenY));
        return true;
    }

    /// <summary>Zooms around a screen point while retaining its geographic anchor.</summary>
    public void ZoomAt(double screenX, double screenY, double zoom)
    {
        if (!HasValidSize())
            return;

        var clampedZoom = global::System.Math.Clamp(
            zoom,
            MapViewport.MinimumZoom,
            MapViewport.MaximumZoom);
        var anchor = WebMercatorTiles.PixelToGeo(
            Viewport.Center,
            Viewport.Zoom,
            Width,
            Height,
            screenX,
            screenY);
        var center = WebMercatorTiles.CenterForAnchor(
            clampedZoom,
            Width,
            Height,
            anchor,
            screenX,
            screenY);
        Viewport = new MapViewport(center, clampedZoom);
    }

    /// <summary>Translates the viewport by a screen-pixel delta.</summary>
    public void PanBy(double deltaX, double deltaY)
    {
        if (!HasValidSize())
            return;

        var center = WebMercatorTiles.PixelToGeo(
            Viewport.Center,
            Viewport.Zoom,
            Width,
            Height,
            Width / 2 - deltaX,
            Height / 2 - deltaY);
        Viewport = new MapViewport(center, Viewport.Zoom);
    }

    /// <summary>Defers network refreshes while a continuous camera gesture is active.</summary>
    public void BeginCameraInteraction()
    {
        Interlocked.Increment(ref _interactionDepth);
        CancelInertia();
    }

    /// <summary>Ends a continuous camera gesture and refreshes the final viewport.</summary>
    public void EndCameraInteraction()
    {
        var depth = Interlocked.Decrement(ref _interactionDepth);
        if (depth > 0)
            return;

        Interlocked.Exchange(ref _interactionDepth, 0);
        QueueTileRefresh(immediate: true);
    }

    void OnPanUpdated(object? sender, PanUpdatedEventArgs args)
    {
        if (IsDrawing)
            return;

        switch (args.StatusType)
        {
            case GestureStatus.Started:
                BeginCameraInteraction();
                _panStartViewport = Viewport;
                _panLastX = 0;
                _panLastY = 0;
                _panLastAt = DateTimeOffset.UtcNow;
                _panVelocityX = 0;
                _panVelocityY = 0;
                _panActive = true;
                break;
            case GestureStatus.Running:
                if (!_panActive || !HasValidSize())
                    return;

                var now = DateTimeOffset.UtcNow;
                var elapsed = (now - _panLastAt).TotalSeconds;
                var deltaX = args.TotalX - _panLastX;
                var deltaY = args.TotalY - _panLastY;
                if (elapsed > 0.001)
                {
                    _panVelocityX = deltaX / elapsed;
                    _panVelocityY = deltaY / elapsed;
                }

                var center = WebMercatorTiles.PixelToGeo(
                    _panStartViewport.Center,
                    _panStartViewport.Zoom,
                    Width,
                    Height,
                    Width / 2 - args.TotalX,
                    Height / 2 - args.TotalY);
                Viewport = new MapViewport(center, _panStartViewport.Zoom);
                _panLastX = args.TotalX;
                _panLastY = args.TotalY;
                _panLastAt = now;
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                if (_panActive)
                {
                    _panActive = false;
                    EndCameraInteraction();
                }
                if (global::System.Math.Sqrt(
                        _panVelocityX * _panVelocityX
                        + _panVelocityY * _panVelocityY) >= 140)
                {
                    _ = RunInertiaAsync(_panVelocityX, _panVelocityY);
                }
                break;
        }
    }

    void OnPinchUpdated(object? sender, PinchGestureUpdatedEventArgs args)
    {
        switch (args.Status)
        {
            case GestureStatus.Started:
                if (!HasValidSize())
                    return;

                BeginCameraInteraction();
                _pinchActive = true;
                _pinchStartViewport = Viewport;
                _pinchScreenX = args.ScaleOrigin.X * Width;
                _pinchScreenY = args.ScaleOrigin.Y * Height;
                _pinchAnchor = WebMercatorTiles.PixelToGeo(
                    Viewport.Center,
                    Viewport.Zoom,
                    Width,
                    Height,
                    _pinchScreenX,
                    _pinchScreenY);
                break;
            case GestureStatus.Running:
                if (!HasValidSize())
                    return;

                var scale = global::System.Math.Max(0.01, args.Scale);
                var zoom = global::System.Math.Clamp(
                    _pinchStartViewport.Zoom
                        + global::System.Math.Log(scale, 2),
                    MapViewport.MinimumZoom,
                    MapViewport.MaximumZoom);
                var center = WebMercatorTiles.CenterForAnchor(
                    zoom,
                    Width,
                    Height,
                    _pinchAnchor,
                    _pinchScreenX,
                    _pinchScreenY);
                Viewport = new MapViewport(center, zoom);
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                if (_pinchActive)
                {
                    _pinchActive = false;
                    EndCameraInteraction();
                }
                break;
        }
    }

    void OnTapped(object? sender, TappedEventArgs args)
    {
        var position = args.GetPosition(this);
        if (position is null)
            return;

        HandleScreenTap(position.Value.X, position.Value.Y);
    }

    void OnDoubleTapped(object? sender, TappedEventArgs args)
    {
        var position = args.GetPosition(this);
        if (position is null || !HasValidSize() || IsDrawing)
            return;

        var point = position.Value;
        ZoomAt(point.X, point.Y, Viewport.Zoom + 1);
    }

    MapOverlayKey? HitTestOverlay(double x, double y)
    {
        var marker = HitTestMarker(x, y);
        if (marker is not null)
            return MarkerKey(marker);

        var track = HitTestTrack(x, y);
        if (track is not null)
            return new MapOverlayKey(MapOverlayKind.Track, track.Id);

        var polygon = HitTestPolygon(x, y);
        if (polygon is not null)
            return new MapOverlayKey(MapOverlayKind.Polygon, polygon.Id);

        var circle = HitTestCircle(x, y);
        return circle is null
            ? null
            : new MapOverlayKey(MapOverlayKind.Circle, circle.Id);
    }

    MapMarker? HitTestMarker(double x, double y)
    {
        if (Markers is not { Count: > 0 })
            return null;

        for (var index = Markers.Count - 1; index >= 0; index--)
        {
            var marker = Markers[index];
            var screen = WebMercatorTiles.GeoToPixel(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                marker.Position);
            var radius = double.IsFinite(marker.RadiusPixels)
                ? global::System.Math.Max(2, marker.RadiusPixels)
                : 6;
            var hitRadius = radius + 8;
            var deltaX = screen.X - x;
            var deltaY = screen.Y - y;
            if (deltaX * deltaX + deltaY * deltaY <= hitRadius * hitRadius)
                return marker;
        }

        return null;
    }

    MapTrackOverlay? HitTestTrack(double x, double y)
    {
        if (Tracks is not { Count: > 0 })
            return null;

        for (var itemIndex = Tracks.Count - 1; itemIndex >= 0; itemIndex--)
        {
            var track = Tracks[itemIndex];
            if (track.Points.Count < 2)
                continue;

            var pixels = WebMercatorTiles.GeoPathToPixels(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                track.Points);
            for (var index = 1; index < pixels.Count; index++)
            {
                if (DistanceToSegmentSquared(
                        x,
                        y,
                        pixels[index - 1].X,
                        pixels[index - 1].Y,
                        pixels[index].X,
                        pixels[index].Y) <= 100)
                {
                    return track;
                }
            }
        }

        return null;
    }

    MapPolygonOverlay? HitTestPolygon(double x, double y)
    {
        if (Polygons is not { Count: > 0 })
            return null;

        for (var itemIndex = Polygons.Count - 1; itemIndex >= 0; itemIndex--)
        {
            var polygon = Polygons[itemIndex];
            if (polygon.Points.Count < 3)
                continue;

            var pixels = WebMercatorTiles.GeoPathToPixels(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                polygon.Points);
            if (ContainsPoint(pixels, x, y))
                return polygon;
        }

        return null;
    }

    MapCircleOverlay? HitTestCircle(double x, double y)
    {
        if (Circles is not { Count: > 0 })
            return null;

        for (var index = Circles.Count - 1; index >= 0; index--)
        {
            var circle = Circles[index];
            var center = WebMercatorTiles.GeoToPixel(
                Viewport.Center,
                Viewport.Zoom,
                Width,
                Height,
                circle.Circle.Center);
            var radius = CircleRadiusPixels(circle.Circle);
            var deltaX = center.X - x;
            var deltaY = center.Y - y;
            if (deltaX * deltaX + deltaY * deltaY <= (radius + 8) * (radius + 8))
                return circle;
        }

        return null;
    }

    double CircleRadiusPixels(GeoCircle circle)
    {
        var worldPixels = WebMercatorTiles.TileSizePixels
            * global::System.Math.Pow(2, Viewport.Zoom);
        var latitudeRadians = circle.Center.Latitude
            * global::System.Math.PI
            / 180d;
        var metersPerPixel = 2
            * global::System.Math.PI
            * GeoDistance.MeanEarthRadiusMeters
            * global::System.Math.Max(0.01, global::System.Math.Cos(latitudeRadians))
            / worldPixels;
        return circle.RadiusMeters / metersPerPixel;
    }

    static bool ContainsPoint(
        IReadOnlyList<(double X, double Y)> polygon,
        double x,
        double y)
    {
        var inside = false;
        for (var index = 0; index < polygon.Count; index++)
        {
            var previous = (index + polygon.Count - 1) % polygon.Count;
            var currentPoint = polygon[index];
            var previousPoint = polygon[previous];
            if ((currentPoint.Y > y) == (previousPoint.Y > y))
                continue;

            var crossingX = (previousPoint.X - currentPoint.X)
                * (y - currentPoint.Y)
                / (previousPoint.Y - currentPoint.Y)
                + currentPoint.X;
            if (x < crossingX)
                inside = !inside;
        }

        return inside;
    }

    static double DistanceToSegmentSquared(
        double x,
        double y,
        double startX,
        double startY,
        double endX,
        double endY)
    {
        var deltaX = endX - startX;
        var deltaY = endY - startY;
        var lengthSquared = deltaX * deltaX + deltaY * deltaY;
        if (lengthSquared <= double.Epsilon)
        {
            var pointDeltaX = x - startX;
            var pointDeltaY = y - startY;
            return pointDeltaX * pointDeltaX + pointDeltaY * pointDeltaY;
        }

        var fraction = global::System.Math.Clamp(
            ((x - startX) * deltaX + (y - startY) * deltaY) / lengthSquared,
            0,
            1);
        var closestX = startX + fraction * deltaX;
        var closestY = startY + fraction * deltaY;
        var closestDeltaX = x - closestX;
        var closestDeltaY = y - closestY;
        return closestDeltaX * closestDeltaX + closestDeltaY * closestDeltaY;
    }

    async Task RunInertiaAsync(double velocityX, double velocityY)
    {
        CancelInertia();
        BeginCameraInteraction();
        using var cancellation = new CancellationTokenSource();
        _inertiaCancellation = cancellation;
        try
        {
            while (global::System.Math.Sqrt(
                       velocityX * velocityX + velocityY * velocityY) >= 24)
            {
                await Task.Delay(16, cancellation.Token);
                if (!HasValidSize())
                    break;

                var deltaX = velocityX * 0.016;
                var deltaY = velocityY * 0.016;
                var center = WebMercatorTiles.PixelToGeo(
                    Viewport.Center,
                    Viewport.Zoom,
                    Width,
                    Height,
                    Width / 2 - deltaX,
                    Height / 2 - deltaY);
                Viewport = new MapViewport(center, Viewport.Zoom);
                velocityX *= 0.9;
                velocityY *= 0.9;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_inertiaCancellation, cancellation))
                _inertiaCancellation = null;
            EndCameraInteraction();
        }
    }

    void CancelInertia()
    {
        _inertiaCancellation?.Cancel();
        _inertiaCancellation = null;
    }
}
