using Profile = Novolis.Maui.GraphicalProfile.GraphicalProfile;

namespace Novolis.Maui.Ndjson;

internal static class NdjsonRecordTableRowValueCells
{
    internal static int Render(
        NdjsonRecordTableRow view,
        NdjsonTableRow row,
        int columnIndex)
    {
        foreach (var column in row.Columns)
        {
            var value = row.ValueFor(column.Name);
            view.AddGridCell(
                NdjsonRecordTableRowControls.CreateLabel(
                    value,
                    color: value == "—"
                        ? Novolis.Maui.GraphicalProfile.GraphicalProfile.Muted
                        : Novolis.Maui.GraphicalProfile.GraphicalProfile.Text),
                columnIndex++);
        }

        return columnIndex;
    }
}