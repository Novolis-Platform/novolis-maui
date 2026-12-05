using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;
using GraphicsImage = Microsoft.Maui.Graphics.IImage;

namespace Novolis.Maui.Map;

internal static class MapViewTileLayerRenderer
{
    internal static void Draw(MapView view, ICanvas canvas, MapViewPaintContext context)
    {
        var visibleKeys = view.GetVisibleTileKeys();
        DrawParentTiles(view, canvas, context, visibleKeys);
        DrawVisibleTiles(view, canvas, context, visibleKeys);
    }

    static void DrawParentTiles(
        MapView view,
        ICanvas canvas,
        MapViewPaintContext context,
        IReadOnlyList<MapTileKey> visibleKeys)
    {
        var drawn = new HashSet<MapTileKey>();
        foreach (var key in visibleKeys)
        {
            if (view.TileCache.ContainsKey(key))
                continue;

            var parent = FindParentTile(view, key);
            if (parent is null || !drawn.Add(parent.Value))
                continue;

            DrawSingleTile(view, canvas, context, parent.Value);
        }
    }

    static MapTileKey? FindParentTile(MapView view, MapTileKey key)
    {
        for (var zoom = key.Zoom - 1; zoom >= 0; zoom--)
        {
            var scale = 1 << (key.Zoom - zoom);
            var parent = new MapTileKey(zoom, key.X / scale, key.Y / scale);
            if (view.TileCache.ContainsKey(parent))
                return parent;
        }

        return null;
    }

    static void DrawVisibleTiles(
        MapView view,
        ICanvas canvas,
        MapViewPaintContext context,
        IReadOnlyList<MapTileKey> visibleKeys)
    {
        foreach (var key in visibleKeys)
        {
            if (!view.TileCache.ContainsKey(key))
                continue;

            DrawSingleTile(view, canvas, context, key);
        }
    }

    static void DrawSingleTile(
        MapView view,
        ICanvas canvas,
        MapViewPaintContext context,
        MapTileKey key)
    {
        if (!view.TileCache.TryGetValue(key, out var image))
            return;

        var rectangle = WebMercatorTiles.TilePixelRect(
            context.Viewport.Center,
            context.Viewport.Zoom,
            context.Width,
            context.Height,
            key);
        view.TileCache.Touch(key);
        canvas.DrawImage(
            image,
            (float)rectangle.X,
            (float)rectangle.Y,
            (float)rectangle.Width,
            (float)rectangle.Height);
    }
}