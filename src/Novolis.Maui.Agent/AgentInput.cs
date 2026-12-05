using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentInput
{
    public static UiClickResponseDto Click(Page page, UiClickRequestDto request)
    {
        VisualElement? target;
        string? clickedId;
        if (!string.IsNullOrWhiteSpace(request.ControlId))
        {
            target = AgentTreeWalker.FindById(page, request.ControlId);
            if (target is null)
                return new UiClickResponseDto(request.RequestId, false, $"Control not found: {request.ControlId}", null);
            clickedId = request.ControlId;
        }
        else if (request.X is double x && request.Y is double y)
        {
            target = AgentTreeWalker.HitTest(page, x, y);
            if (target is null)
                return new UiClickResponseDto(request.RequestId, false, $"No control at ({x}, {y}).", null);
            clickedId = AgentProperties.GetId(target) ?? target.AutomationId ?? target.GetType().Name;
        }
        else
        {
            return new UiClickResponseDto(request.RequestId, false, "Provide ControlId or X/Y.", null);
        }

        if (!target.IsEnabled)
            return new UiClickResponseDto(request.RequestId, false, "Control is disabled.", clickedId);

        AgentInputPrimaryClick.Invoke(target);
        return new UiClickResponseDto(request.RequestId, true, null, clickedId);
    }

    public static UiFocusResponseDto Focus(Page page, UiFocusRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.ControlId))
            return new UiFocusResponseDto(request.RequestId, false, "ControlId is required.", null);

        var target = AgentTreeWalker.FindById(page, request.ControlId);
        if (target is null)
            return new UiFocusResponseDto(request.RequestId, false, $"Control not found: {request.ControlId}", null);
        if (!target.IsEnabled)
            return new UiFocusResponseDto(request.RequestId, false, "Control is disabled.", request.ControlId);

        target.Focus();
        return new UiFocusResponseDto(request.RequestId, true, null, request.ControlId);
    }

    public static UiScrollResponseDto Scroll(Page page, UiScrollRequestDto request)
    {
        VisualElement? target = string.IsNullOrWhiteSpace(request.ControlId)
            ? page
            : AgentTreeWalker.FindById(page, request.ControlId);
        if (target is null)
            return new UiScrollResponseDto(request.RequestId, false, $"Control not found: {request.ControlId}", null, null);

        var scroll = FindScrollView(target);
        if (scroll is null)
            return new UiScrollResponseDto(request.RequestId, false, "No ScrollView found for target.", null, null);

        var x = scroll.ScrollX + (request.DeltaX ?? 0);
        var y = scroll.ScrollY + (request.DeltaY ?? 0);
        _ = scroll.ScrollToAsync(Math.Max(0, x), Math.Max(0, y), false);
        return new UiScrollResponseDto(request.RequestId, true, null, x, y);
    }

    public static UiSelectResponseDto Select(Page page, UiSelectRequestDto request) =>
        AgentInputSelectGateway.Execute(page, request);

    public static UiTypeResponseDto Type(Page page, UiTypeRequestDto request) =>
        AgentInputTypeGateway.Execute(page, request);

    private static ScrollView? FindScrollView(Element element)
    {
        for (var current = element; current is not null; current = current.Parent)
        {
            if (current is ScrollView scroll)
                return scroll;
        }

        return null;
    }
}