using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentInputTypeGateway
{
    internal static UiTypeResponseDto Execute(Page page, UiTypeRequestDto request)
    {
        var target = ResolveTarget(page, request.ControlId);
        if (target is null)
            return new UiTypeResponseDto(request.RequestId, false, $"Control not found: {request.ControlId}");

        target.Focus();
        if (request.Text is not null)
        {
            var textError = AgentInputTextTarget.ApplyText(request.RequestId, target, request.Text, request.Clear);
            if (textError is not null)
                return textError;
        }

        if (request.Keys is { Length: > 0 })
        {
            var keyError = AgentInputKeyPress.Dispatch(request.RequestId, target, request.Keys);
            if (keyError is not null)
                return keyError;
        }

        return new UiTypeResponseDto(request.RequestId, true, null);
    }

    private static VisualElement? ResolveTarget(Page page, string? controlId)
    {
        return string.IsNullOrWhiteSpace(controlId)
            ? page
            : AgentTreeWalker.FindById(page, controlId);
    }
}