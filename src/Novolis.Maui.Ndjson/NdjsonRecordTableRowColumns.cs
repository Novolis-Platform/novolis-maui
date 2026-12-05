namespace Novolis.Maui.Ndjson;

internal static class NdjsonRecordTableRowColumns
{
    internal static void Configure(NdjsonRecordTableRow view, IReadOnlyList<NdjsonTableColumn> columns)
    {
        view.AddGridColumn(NdjsonTableColumn.RecordWidth);
        view.AddGridColumn(NdjsonTableColumn.StatusWidth);
        view.AddGridColumn(NdjsonTableColumn.ActionsWidth);
        foreach (var column in columns)
            view.AddGridColumn(column.Width);
    }
}