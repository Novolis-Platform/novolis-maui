using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;
using Novolis.Math.Geometry;

namespace Novolis.Maui.Map;

/// <summary>A closed geographic polygon rendered over the map.</summary>
public sealed record MapPolygonOverlay(
    string Id,
    IReadOnlyList<GeoCoordinate> Points,
    string? Label = null,
    Color? Ink = null,
    Color? Fill = null) : IMapOverlay
{
    GeoCoordinate? IMapOverlay.SelectionAnchor =>
        Points is { Count: > 0 } points ? points[0] : null;
}
