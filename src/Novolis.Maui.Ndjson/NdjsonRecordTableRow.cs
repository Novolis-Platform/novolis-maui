using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls.Shapes;
using Novolis.Maui.GraphicalProfile;
using Profile = Novolis.Maui.GraphicalProfile.GraphicalProfile;

namespace Novolis.Maui.Ndjson;

/// <summary>Virtualized, horizontally scrollable table row for one NDJSON record.</summary>
public sealed class NdjsonRecordTableRow : ContentView
{
    private readonly Grid _grid = new() { ColumnSpacing = 0, RowSpacing = 0 };
    private readonly Label _details = new()
    {
        FontFamily = Profile.MonoFontFamily,
        FontSize = 12,
        LineBreakMode = LineBreakMode.NoWrap,
        Padding = new Thickness(12, 10),
    };
    private readonly ScrollView _detailsScroller;
    private readonly Border _detailsBorder;
    private readonly Border _rowBorder;
    private bool _expanded;
    private bool _themeSubscribed;

    /// <summary>Identifies the table row binding.</summary>
    public static readonly BindableProperty RowProperty =
        BindableProperty.Create(
            nameof(Row),
            typeof(NdjsonTableRow),
            typeof(NdjsonRecordTableRow),
            default(NdjsonTableRow),
            propertyChanged: static (bindable, _, _) =>
                ((NdjsonRecordTableRow)bindable).RenderRow());

    /// <summary>Creates a table row.</summary>
    public NdjsonRecordTableRow()
    {
        AutomationId = "NdjsonRecordRow";
        _detailsBorder = new Border
        {
            Background = new SolidColorBrush(Profile.Background),
            Stroke = new SolidColorBrush(Profile.Border),
            StrokeThickness = GraphicalProfileColors.Stroke,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(8) },
            Content = _details,
        };
        _detailsScroller = new ScrollView
        {
            Orientation = ScrollOrientation.Both,
            HeightRequest = 220,
            IsVisible = false,
            Content = _detailsBorder,
        };
        _rowBorder = new Border
        {
            StrokeThickness = GraphicalProfileColors.Stroke,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(0) },
            Content = _grid,
        };
        Content = _rowBorder;
        ApplyTheme();
    }

    /// <summary>Gets or sets the row model.</summary>
    public NdjsonTableRow? Row
    {
        get => (NdjsonTableRow?)GetValue(RowProperty);
        set => SetValue(RowProperty, value);
    }

    /// <inheritdoc />
    protected override void OnParentSet()
    {
        base.OnParentSet();
        if (!_themeSubscribed && Application.Current is { } application)
        {
            application.RequestedThemeChanged += OnRequestedThemeChanged;
            _themeSubscribed = true;
        }
    }

    /// <summary>Applies the current graphical-profile colors.</summary>
    public void ApplyTheme()
    {
        _rowBorder.Background = new SolidColorBrush(Profile.Raised);
        _rowBorder.Stroke = new SolidColorBrush(Profile.Border);
        _detailsBorder.Background = new SolidColorBrush(Profile.Background);
        _detailsBorder.Stroke = new SolidColorBrush(Profile.Border);
        _details.TextColor = Profile.Text;
        if (Row is { } row)
            RenderRow(row, preserveExpanded: _expanded);
    }

    private void RenderRow()
    {
        _expanded = false;
        RenderRow(Row, preserveExpanded: false);
    }

    private void RenderRow(NdjsonTableRow? row, bool preserveExpanded) =>
        NdjsonRecordTableRowLayout.Render(this, row, preserveExpanded);

    internal void ClearGrid()
    {
        _grid.Children.Clear();
        _grid.ColumnDefinitions.Clear();
        _grid.RowDefinitions.Clear();
    }

    internal void SetTableVisible(bool visible) => IsVisible = visible;

    internal void ConfigureGridRows()
    {
        _grid.RowDefinitions.Add(new RowDefinition(new GridLength(62)));
        _grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
    }

    internal void AddGridColumn(double width) =>
        _grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(width)));

    internal void AddGridCell(View content, int column)
    {
        var cell = new Border
        {
            Background = new SolidColorBrush(Profile.Raised),
            Stroke = new SolidColorBrush(Profile.Border),
            StrokeThickness = GraphicalProfileColors.Stroke,
            Content = content,
        };
        Grid.SetColumn(cell, column);
        Grid.SetRow(cell, 0);
        _grid.Add(cell);
    }

    internal void AttachDetailsPane(int columnCount, NdjsonTableRow row, bool preserveExpanded)
    {
        Grid.SetColumn(_detailsScroller, 0);
        Grid.SetColumnSpan(_detailsScroller, columnCount + 1);
        Grid.SetRow(_detailsScroller, 1);
        _grid.Add(_detailsScroller);
        _detailsScroller.IsVisible = preserveExpanded;
        if (preserveExpanded)
            _details.Text = row.Record.Details;
    }

    internal void SetRowSemantics(long recordNumber) =>
        SemanticProperties.SetDescription(this, $"NDJSON table row {recordNumber}");

    internal void OnExpandClicked(object? sender, EventArgs args)
    {
        if (Row is not { } row)
            return;
        _expanded = !_expanded;
        _details.Text = _expanded ? row.Record.Details : string.Empty;
        _detailsScroller.IsVisible = _expanded;
        if (sender is Button button)
            button.Text = _expanded ? "Collapse" : "Expand";
    }

    internal async void OnCopyClicked(object? sender, EventArgs args)
    {
        if (Row is not { } row)
            return;
        await Clipboard.Default.SetTextAsync(row.Record.CopyText);
    }

    private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs args) =>
        ApplyTheme();
}
