using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentInputKeyPress
{
    internal static UiTypeResponseDto? Dispatch(long requestId, VisualElement target, IReadOnlyList<string> keys)
    {
        foreach (var key in keys)
        {
            var normalized = key.Trim().ToLowerInvariant();
            switch (normalized)
            {
                case "enter" or "return":
                    AgentInputCompletion.SendCompleted(target);
                    break;
                case "tab":
                case "escape":
                    break;
                default:
                    return new UiTypeResponseDto(requestId, false, $"Unsupported key '{key}'.");
            }
        }

        return null;
    }
}