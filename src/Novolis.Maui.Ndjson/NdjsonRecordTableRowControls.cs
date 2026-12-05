using Novolis.Maui.GraphicalProfile;
using Profile = Novolis.Maui.GraphicalProfile.GraphicalProfile;

namespace Novolis.Maui.Ndjson;

internal static class NdjsonRecordTableRowControls
{
    internal static Label CreateLabel(string text, bool bold = false, Color? color = null) =>
        new()
        {
            Text = text,
            TextColor = color ?? Profile.Text,
            FontFamily = Profile.MonoFontFamily,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
            FontSize = 12,
            MaxLines = 2,
            LineBreakMode = LineBreakMode.TailTruncation,
            VerticalTextAlignment = TextAlignment.Center,
            Margin = new Thickness(10, 8),
        };

    internal static View CreateActionStrip(
        NdjsonRecordTableRow view,
        NdjsonTableRow row,
        bool preserveExpanded)
    {
        var expand = CreateButton(preserveExpanded ? "Collapse" : "Expand", $"NdjsonExpand{row.Record.Number}");
        expand.Clicked += view.OnExpandClicked;
        var copy = CreateButton("Copy", $"NdjsonCopy{row.Record.Number}");
        copy.Clicked += view.OnCopyClicked;
        return new HorizontalStackLayout
        {
            Spacing = 6,
            Padding = new Thickness(6, 0),
            VerticalOptions = LayoutOptions.Center,
            Children = { expand, copy },
        };
    }

    static Button CreateButton(string text, string automationId) =>
        new()
        {
            Text = text,
            AutomationId = automationId,
            FontFamily = Profile.FontFamily,
            FontAttributes = FontAttributes.Bold,
            FontSize = 11,
            MinimumHeightRequest = GraphicalProfileColors.TouchTarget,
            Padding = new Thickness(9, 5),
            CornerRadius = (int)GraphicalProfileColors.ControlRadius,
            BorderWidth = GraphicalProfileColors.Stroke,
            BorderColor = Profile.Border,
            BackgroundColor = Profile.ActionSoft,
            TextColor = Profile.Text,
        };
}