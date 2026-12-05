namespace Novolis.Maui.Ndjson;

internal static class NdjsonRecordTableRowLayout
{
    internal static void Render(NdjsonRecordTableRow view, NdjsonTableRow? row, bool preserveExpanded)
    {
        view.ClearGrid();
        if (row is null)
        {
            view.SetTableVisible(false);
            return;
        }

        view.SetTableVisible(true);
        view.ConfigureGridRows();
        NdjsonRecordTableRowColumns.Configure(view, row.Columns);
        var columnIndex = NdjsonRecordTableRowHeaderCells.Render(view, row, preserveExpanded);
        columnIndex = NdjsonRecordTableRowValueCells.Render(view, row, columnIndex);
        view.AttachDetailsPane(columnIndex, row, preserveExpanded);
        view.SetRowSemantics(row.Record.Number);
    }
}