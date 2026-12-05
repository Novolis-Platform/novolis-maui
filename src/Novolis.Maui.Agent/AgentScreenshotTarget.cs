using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentScreenshotTarget
{
    internal static UiScreenshotResponseDto? TryResolve(Page page, string? controlId, long requestId, out VisualElement target)
    {
        target = page;
        if (string.IsNullOrWhiteSpace(controlId))
            return null;

        var match = AgentTreeWalker.FindById(page, controlId);
        if (match is null)
            return new UiScreenshotResponseDto(requestId, false, $"Control not found: {controlId}", null, 0, 0);

        target = match;
        return null;
    }
}