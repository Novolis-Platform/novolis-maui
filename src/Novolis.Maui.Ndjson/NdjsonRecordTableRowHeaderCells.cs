using Profile = Novolis.Maui.GraphicalProfile.GraphicalProfile;

namespace Novolis.Maui.Ndjson;

internal static class NdjsonRecordTableRowHeaderCells
{
    internal static int Render(NdjsonRecordTableRow view, NdjsonTableRow row, bool preserveExpanded)
    {
        var columnIndex = 0;
        view.AddGridCell(
            NdjsonRecordTableRowControls.CreateLabel($"#{row.Record.Number:N0}", bold: true),
            columnIndex++);
        view.AddGridCell(
            NdjsonRecordTableRowControls.CreateLabel(
                row.Record.Status,
                bold: true,
                color: row.Record.IsValid
                    ? Novolis.Maui.GraphicalProfile.GraphicalProfile.Accent
                    : Novolis.Maui.GraphicalProfile.GraphicalProfile.Danger),
            columnIndex++);
        view.AddGridCell(
            NdjsonRecordTableRowControls.CreateActionStrip(view, row, preserveExpanded),
            columnIndex++);
        return columnIndex;
    }
}