namespace Novolis.Maui.Agent;

internal static class AgentScreenshotDimensions
{
    internal static (int Width, int Height) FromVisual(VisualElement visual, int? maxWidth)
    {
        var width = Math.Max(1, (int)Math.Ceiling(visual.Width));
        var height = Math.Max(1, (int)Math.Ceiling(visual.Height));
        return Scale(width, height, maxWidth);
    }

    internal static (int Width, int Height) Scale(int width, int height, int? maxWidth)
    {
        if (maxWidth is not > 0 || width <= maxWidth.Value)
            return (width, height);

        var scale = maxWidth.Value / (double)width;
        width = maxWidth.Value;
        height = Math.Max(1, (int)Math.Round(height * scale));
        return (width, height);
    }
}