using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class ProjectedScenePointRenderer
{
    internal readonly record struct DrawContext(
        double Width,
        double Height,
        bool ShowLabels,
        Color PointColor,
        Color SelectedPointColor,
        Color LabelColor,
        ProjectedScenePoint? SelectedPoint,
        Func<double, double, (double X, double Y)> WorldToScreen);

    internal static void Draw(
        ICanvas canvas,
        IReadOnlyList<ProjectedScenePoint> points,
        DrawContext context)
    {
        foreach (var point in points)
            DrawPoint(canvas, point, context);
    }

    static void DrawPoint(ICanvas canvas, ProjectedScenePoint point, DrawContext context)
    {
        var screen = context.WorldToScreen(point.X, point.Y);
        var selected = string.Equals(point.Id, context.SelectedPoint?.Id, StringComparison.Ordinal);
        var radius = point.RadiusPixels ?? (selected ? 5 : 3);
        if (!IsVisible(screen, context.Width, context.Height, radius))
            return;

        DrawPointBody(canvas, screen, radius, selected, context);
        DrawPointLabel(canvas, point, screen, radius, selected, context);
    }

    static bool IsVisible((double X, double Y) screen, double width, double height, double radius) =>
        screen.X >= -radius
        && screen.X <= width + radius
        && screen.Y >= -radius
        && screen.Y <= height + radius;

    static void DrawPointBody(
        ICanvas canvas,
        (double X, double Y) screen,
        double radius,
        bool selected,
        DrawContext context)
    {
        canvas.FillColor = selected ? context.SelectedPointColor : context.PointColor;
        canvas.FillCircle((float)screen.X, (float)screen.Y, (float)radius);
        if (!selected)
            return;

        canvas.StrokeColor = context.SelectedPointColor;
        canvas.StrokeSize = 2;
        canvas.DrawCircle((float)screen.X, (float)screen.Y, (float)(radius + 3));
    }

    static void DrawPointLabel(
        ICanvas canvas,
        ProjectedScenePoint point,
        (double X, double Y) screen,
        double radius,
        bool selected,
        DrawContext context)
    {
        if (!context.ShowLabels || string.IsNullOrWhiteSpace(point.Label))
            return;

        canvas.FontColor = context.LabelColor;
        canvas.FontSize = 11;
        canvas.DrawString(
            point.Label,
            (float)(screen.X + radius + 4),
            (float)(screen.Y - 10),
            220,
            20,
            HorizontalAlignment.Left,
            VerticalAlignment.Center);
    }
}