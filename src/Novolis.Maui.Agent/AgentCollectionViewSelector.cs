using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentCollectionViewSelector
{
    internal static UiSelectResponseDto TrySelect(CollectionView collection, UiSelectRequestDto request)
    {
        if (collection.ItemsSource is not System.Collections.IEnumerable items)
            return new UiSelectResponseDto(request.RequestId, false, "CollectionView has no items.");

        var list = items.Cast<object?>().ToList();
        var index = ResolveIndex(list, request);
        if (index is null)
            return new UiSelectResponseDto(request.RequestId, false, "Item not found.");

        collection.SelectedItem = list[index.Value];
        return new UiSelectResponseDto(request.RequestId, true, null, index.Value, list[index.Value]?.ToString());
    }

    private static int? ResolveIndex(IReadOnlyList<object?> list, UiSelectRequestDto request)
    {
        var index = request.Index;
        if (index is null && request.ItemText is { Length: > 0 } text)
        {
            index = FindIndexByText(list, text);
            if (index < 0)
                return null;
        }

        if (index is null || index < 0 || index >= list.Count)
            return null;

        return index.Value;
    }

    private static int FindIndexByText(IReadOnlyList<object?> list, string text)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i]?.ToString()?.Contains(text, StringComparison.OrdinalIgnoreCase) == true)
                return i;
        }

        return -1;
    }
}