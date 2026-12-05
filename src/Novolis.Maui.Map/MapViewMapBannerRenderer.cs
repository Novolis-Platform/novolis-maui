using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class MapViewMapBannerRenderer
{
    internal static void DrawStatus(ICanvas canvas, MapViewPaintContext context)
    {
        if (!context.IsLoading
            && string.IsNullOrWhiteSpace(context.ErrorMessage)
            && !context.HasStaleTiles)
            return;

        var text = context.IsLoading
            ? "Loading map…"
            : context.ErrorMessage ?? "Using cached map tiles";
        DrawTopBanner(canvas, context.Width, text, maxWidth: 420);
    }

    internal static void DrawDrawingStatus(ICanvas canvas, MapViewPaintContext context)
    {
        if (!context.InteractionOptions.ShowMeasurementResults
            || context.ActiveDrawingKind is not { } kind)
            return;

        var text = GeoMeasurementText.ForDrawing(kind, context.DrawingPoints);
        var width = BannerWidth(context.Width, maxWidth: 460);
        var y = (float)global::System.Math.Max(
            48,
            context.Height - (string.IsNullOrWhiteSpace(context.Attribution) ? 48 : 78));
        DrawBanner(canvas, 10, y, width, text);
    }

    internal static void DrawAttribution(ICanvas canvas, MapViewPaintContext context)
    {
        var attribution = string.IsNullOrWhiteSpace(context.Attribution)
            ? context.TileSource?.Template.Attribution
            : context.Attribution;
        if (string.IsNullOrWhiteSpace(attribution))
            return;

        var width = (float)global::System.Math.Min(global::System.Math.Max(160, context.Width), 480);
        canvas.FillColor = Colors.White.WithAlpha(0.86f);
        canvas.FillRectangle(0, (float)(context.Height - 30), width, 30);
        canvas.FontColor = Colors.DarkSlateGray;
        canvas.FontSize = 10;
        canvas.DrawString(
            attribution,
            5,
            (float)(context.Height - 27),
            width - 10,
            20,
            HorizontalAlignment.Left,
            VerticalAlignment.Center);
    }

    static void DrawTopBanner(ICanvas canvas, double viewWidth, string text, double maxWidth)
    {
        var width = BannerWidth(viewWidth, maxWidth);
        DrawBanner(canvas, 10, 10, width, text);
    }

    static float BannerWidth(double viewWidth, double maxWidth) =>
        (float)global::System.Math.Min(global::System.Math.Max(220, viewWidth - 20), maxWidth);

    static void DrawBanner(ICanvas canvas, float x, float y, float width, string text)
    {
        canvas.FillColor = Colors.White.WithAlpha(0.9f);
        canvas.FillRectangle(x, y, width, 34);
        canvas.FontColor = Colors.DarkSlateGray;
        canvas.FontSize = 12;
        canvas.DrawString(
            text,
            x + 8,
            y + 7,
            width - 16,
            20,
            HorizontalAlignment.Left,
            VerticalAlignment.Center);
    }
}