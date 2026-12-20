using ClosedXML.Excel;

namespace QoraHub.Magazin.Infrastructure;

/// <summary>0.26: «Скачать Excel». Sheets of plain rows: a bold header, money as whole numbers, dates as dates, sized columns.</summary>
public sealed class ExcelBook
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private readonly XLWorkbook _book = new();

    public ExcelBook Sheet(string name, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
    {
        var ws = _book.Worksheets.Add(Cut(name));
        for (var c = 0; c < headers.Count; c++) ws.Cell(1, c + 1).Value = headers[c];
        ws.Row(1).Style.Font.Bold = true;
        var r = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < row.Count; c++)
            {
                var cell = ws.Cell(r, c + 1);
                switch (row[c])
                {
                    case null: break;
                    case long l: cell.Value = l; cell.Style.NumberFormat.Format = "#,##0"; break;
                    case int i: cell.Value = i; break;
                    case double d: cell.Value = Math.Round(d, 2); break;
                    case decimal m: cell.Value = m; break;
                    case DateTime dt: cell.Value = dt; cell.Style.DateFormat.Format = dt.TimeOfDay == TimeSpan.Zero ? "dd.mm.yyyy" : "dd.mm.yyyy hh:mm"; break;
                    case DateOnly day: cell.Value = day.ToDateTime(TimeOnly.MinValue); cell.Style.DateFormat.Format = "dd.mm.yyyy"; break;
                    case bool b: cell.Value = b ? "да" : "нет"; break;
                    default: cell.Value = row[c]!.ToString(); break;
                }
            }
            r++;
        }
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents(1, Math.Min(r, 300), 8, 60);
        return this;
    }

    public byte[] ToBytes()
    {
        using var ms = new MemoryStream();
        _book.SaveAs(ms);
        _book.Dispose();
        return ms.ToArray();
    }

    // Excel: up to 31 characters, none of : \ / ? * [ ]
    private static string Cut(string name)
    {
        var clean = new string(name.Where(ch => !":\\/?*[]".Contains(ch)).ToArray());
        return clean.Length > 31 ? clean[..31] : clean;
    }
}
