using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentInputSelectGateway
{
    internal static UiSelectResponseDto Execute(Page page, UiSelectRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.ControlId))
            return new UiSelectResponseDto(request.RequestId, false, "ControlId is required.");

        var target = AgentTreeWalker.FindById(page, request.ControlId);
        if (target is null)
            return new UiSelectResponseDto(request.RequestId, false, $"Control not found: {request.ControlId}");
        if (!target.IsEnabled)
            return new UiSelectResponseDto(request.RequestId, false, "Control is disabled.");

        if (target is CollectionView collection)
            return AgentCollectionViewSelector.TrySelect(collection, request);

        return new UiSelectResponseDto(
            request.RequestId,
            false,
            $"Select not supported on {target.GetType().Name} (need CollectionView).");
    }
}