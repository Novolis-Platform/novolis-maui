using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentScreenshotPlatform
{
    internal static async Task<UiScreenshotResponseDto> CaptureFullScreenAsync(
        VisualElement sizeReference,
        int? maxWidth,
        long requestId)
    {
        if (!Screenshot.Default.IsCaptureSupported)
            return new UiScreenshotResponseDto(requestId, false, "Screenshot capture is not supported.", null, 0, 0);

        var shot = await Screenshot.Default.CaptureAsync().ConfigureAwait(true);
        await using var stream = await shot.OpenReadAsync().ConfigureAwait(true);
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory).ConfigureAwait(true);
        var (width, height) = AgentScreenshotDimensions.FromVisual(sizeReference, maxWidth);
        return new UiScreenshotResponseDto(requestId, true, null, memory.ToArray(), width, height);
    }
}