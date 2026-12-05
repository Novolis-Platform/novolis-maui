using Novolis.IO.Maps;

namespace Novolis.Maui.Map;

internal static class ProjectedSceneBoundsFitter
{
    internal static void ValidateArguments(
        double paddingFraction,
        double minimumScale,
        double maximumScale)
    {
        if (!double.IsFinite(paddingFraction) || paddingFraction is < 0 or >= 0.5)
            throw new ArgumentOutOfRangeException(nameof(paddingFraction));
        if (!double.IsFinite(minimumScale) || minimumScale <= 0)
            throw new ArgumentOutOfRangeException(nameof(minimumScale));
        if (!double.IsFinite(maximumScale) || maximumScale < minimumScale)
            throw new ArgumentOutOfRangeException(nameof(maximumScale));
    }

    internal static (double Scale, double OffsetX, double OffsetY) ComputeCamera(
        IReadOnlyList<ProjectedScenePoint> points,
        double width,
        double height,
        double paddingFraction,
        double minimumScale,
        double maximumScale)
    {
        var minX = points.Min(point => point.X);
        var maxX = points.Max(point => point.X);
        var minY = points.Min(point => point.Y);
        var maxY = points.Max(point => point.Y);
        var spanX = global::System.Math.Max(maxX - minX, 1e-6);
        var spanY = global::System.Math.Max(maxY - minY, 1e-6);
        var usableWidth = width * (1 - 2 * paddingFraction);
        var usableHeight = height * (1 - 2 * paddingFraction);
        var scale = global::System.Math.Clamp(
            global::System.Math.Min(usableWidth / spanX, usableHeight / spanY),
            minimumScale,
            maximumScale);
        var centerX = (minX + maxX) / 2;
        var centerY = (minY + maxY) / 2;
        return (scale, -centerX * scale, centerY * scale);
    }
}