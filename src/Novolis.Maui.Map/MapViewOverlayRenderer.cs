using Microsoft.Maui.Graphics;

namespace Novolis.Maui.Map;

internal static class MapViewOverlayRenderer
{
    internal static void Paint(MapView view, ICanvas canvas)
    {
        var context = MapViewPaintContext.From(view);
        MapViewGridRenderer.Draw(canvas, context.Width, context.Height, context.Viewport.Zoom);
        MapViewTileLayerRenderer.Draw(view, canvas, context);
        MapViewCircleOverlayRenderer.Draw(canvas, context);
        MapViewPolygonOverlayRenderer.Draw(canvas, context);
        MapViewTrackOverlayRenderer.Draw(canvas, context);
        MapViewMarkerOverlayRenderer.Draw(canvas, context);
        MapViewSelectionRenderer.Draw(canvas, context);
        MapViewDrawingPreviewRenderer.Draw(canvas, context);
        MapViewMapBannerRenderer.DrawDrawingStatus(canvas, context);
        MapViewMapBannerRenderer.DrawStatus(canvas, context);
        MapViewMapBannerRenderer.DrawAttribution(canvas, context);
    }
}