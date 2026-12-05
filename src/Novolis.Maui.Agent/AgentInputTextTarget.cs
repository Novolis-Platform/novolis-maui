using Novolis.Maui.Agent.Protocol.Dto;

namespace Novolis.Maui.Agent;

internal static class AgentInputTextTarget
{
    internal static UiTypeResponseDto? ApplyText(long requestId, VisualElement target, string text, bool clear)
    {
        return target switch
        {
            Entry entry => ApplyEntry(entry, text, clear),
            Editor editor => ApplyEditor(editor, text, clear),
            SearchBar search => ApplySearchBar(search, text, clear),
            _ => new UiTypeResponseDto(requestId, false, $"Cannot type into {target.GetType().Name}."),
        };
    }

    private static UiTypeResponseDto? ApplyEntry(Entry entry, string text, bool clear)
    {
        entry.Text = clear ? text : (entry.Text ?? string.Empty) + text;
        return null;
    }

    private static UiTypeResponseDto? ApplyEditor(Editor editor, string text, bool clear)
    {
        editor.Text = clear ? text : (editor.Text ?? string.Empty) + text;
        return null;
    }

    private static UiTypeResponseDto? ApplySearchBar(SearchBar search, string text, bool clear)
    {
        search.Text = clear ? text : (search.Text ?? string.Empty) + text;
        return null;
    }
}