using Novolis.IO.Maps;
namespace Novolis.Maui.Map;

internal readonly struct MapViewPaintContext
{
    public MapViewport Viewport { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public IReadOnlyList<MapCircleOverlay>? Circles { get; init; }
    public IReadOnlyList<MapTrackOverlay>? Tracks { get; init; }
    public IReadOnlyList<MapPolygonOverlay>? Polygons { get; init; }
    public IReadOnlyList<MapMarker>? Markers { get; init; }
    public Novolis.Math.Geometry.GeoCoordinate? SelectedCoordinate { get; init; }
    public MapOverlayKey? SelectedOverlay { get; init; }
    public GeoDrawingKind? ActiveDrawingKind { get; init; }
    public IReadOnlyList<Novolis.Math.Geometry.GeoCoordinate> DrawingPoints { get; init; }
    public MapInteractionOptions InteractionOptions { get; init; }
    public bool IsLoading { get; init; }
    public string? ErrorMessage { get; init; }
    public bool HasStaleTiles { get; init; }
    public string? Attribution { get; init; }
    public IMapRasterSource? TileSource { get; init; }

    public static MapViewPaintContext From(MapView view) =>
        new()
        {
            Viewport = view.Viewport,
            Width = view.Width,
            Height = view.Height,
            Circles = view.Circles,
            Tracks = view.Tracks,
            Polygons = view.Polygons,
            Markers = view.Markers,
            SelectedCoordinate = view.SelectedCoordinate,
            SelectedOverlay = view.SelectedOverlay,
            ActiveDrawingKind = view.ActiveDrawingKind,
            DrawingPoints = view.DrawingPoints,
            InteractionOptions = view.InteractionOptions,
            IsLoading = view.IsLoading,
            ErrorMessage = view.ErrorMessage,
            HasStaleTiles = view.HasStaleTiles,
            Attribution = view.Attribution,
            TileSource = view.TileSource,
        };

    public bool IsOverlaySelected(MapOverlayKind kind, string id) =>
        SelectedOverlay == new MapOverlayKey(kind, id);
}