using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentScreenshot
{
    public static async Task<UiScreenshotResponseDto> CaptureAsync(
        Page page,
        string? controlId,
        int? maxWidth,
        long requestId)
    {
        var resolveError = AgentScreenshotTarget.TryResolve(page, controlId, requestId, out var target);
        if (resolveError is not null)
            return resolveError;

        if (AgentScreenshotLastFrame.TryCapture(target, maxWidth, requestId, out var frame))
            return frame;

        return await AgentScreenshotPlatform.CaptureFullScreenAsync(target, maxWidth, requestId).ConfigureAwait(true);
    }
}