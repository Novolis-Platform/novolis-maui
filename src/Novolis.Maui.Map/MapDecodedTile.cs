using Novolis.IO.Maps;
using GraphicsImage = Microsoft.Maui.Graphics.IImage;

namespace Novolis.Maui.Map;

internal readonly record struct MapDecodedTile(
    MapTileKey Key,
    GraphicsImage? Image,
    bool IsStale,
    bool Failed);