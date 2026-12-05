using System.Reflection;
using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentScreenshotLastFrame
{
    internal static bool TryCapture(
        VisualElement root,
        int? maxWidth,
        long requestId,
        out UiScreenshotResponseDto response)
    {
        response = default!;
        foreach (var visual in Enumerate(root))
        {
            if (!TryGetPng(visual, out var png))
                continue;

            var (width, height) = AgentScreenshotDimensions.FromVisual(visual, maxWidth);
            response = new UiScreenshotResponseDto(requestId, true, null, png, width, height);
            return true;
        }

        return false;
    }

    private static bool TryGetPng(VisualElement visual, out byte[] png)
    {
        png = Array.Empty<byte>();
        var method = visual.GetType().GetMethod(
            "TryGetLastFramePng",
            BindingFlags.Instance | BindingFlags.Public);
        if (method is null || method.ReturnType != typeof(byte[]))
            return false;
        if (method.Invoke(visual, null) is not byte[] bytes || bytes.Length == 0)
            return false;

        png = bytes;
        return true;
    }

    private static IEnumerable<VisualElement> Enumerate(VisualElement root)
    {
        yield return root;
        if (root is not IVisualTreeElement tree)
            yield break;
        foreach (var child in tree.GetVisualChildren())
        {
            if (child is VisualElement visual)
            {
                foreach (var nested in Enumerate(visual))
                    yield return nested;
            }
        }
    }
}