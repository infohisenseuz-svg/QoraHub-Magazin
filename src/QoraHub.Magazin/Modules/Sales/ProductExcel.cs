using System.Data;
using System.Globalization;
using ClosedXML.Excel;
using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Reports;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace QoraHub.Magazin.Modules.Sales;

/// <param name="Errors">Row number (as in Excel) and what is wrong; such rows are skipped.</param>
public sealed record ImportResult(int Created, int Updated, int Unchanged, IReadOnlyList<ImportError> Errors);

public sealed record ImportError(int Row, string Error);

/// <summary>Stage 1: the product list to and from Excel — a store with 1000+ products is not typed in by hand.
/// The export has the same columns the import reads, so «скачать → поправить → загрузить» works.</summary>
public sealed class ProductExcelService(IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit,
    IdempotencyService ops, TimeProvider time, IStringLocalizer<SharedResource> L)
{
    public const int MaxRows = 20_000;
    public const long MaxBytes = 10 * 1024 * 1024;

    private enum Col { Name, Code, Barcode, Unit, Price, Cost, Stock }

    /// <summary>Header words (lower case, start of the header) for each column, RU and UZ.</summary>
    private static readonly (Col Col, string[] Words)[] Headers =
    [
        (Col.Name, ["название", "наименование", "товар", "nomi", "mahsulot", "name"]),
        (Col.Code, ["артикул", "код", "kod", "artikul", "code"]),
        (Col.Barcode, ["штрих", "barcode", "shtrix", "shtrih"]),
        (Col.Unit, ["ед", "единиц", "birlik", "o‘lchov", "o'lchov", "unit"]),
        (Col.Price, ["цена", "narx", "sotish", "price"]),
        (Col.Cost, ["закуп", "себестоим", "xarid", "cost"]),
        (Col.Stock, ["остат", "количест", "qoldiq", "soni", "stock"]),
    ];

    public async Task<ExportFile> ExportAsync()
    {
        var actor = await actors.RequireAsync(Permissions.ProductsManage);
        var costs = actor.Has(Permissions.ProductsCosts);
        await using var db = await dbf.CreateDbContextAsync();
        var rows = await db.Products.AsNoTracking().Where(p => p.ArchivedAt == null).OrderBy(p => p.Name).ToListAsync();
        var headers = new List<string> { T("M1.Product.Name"), T("M1.Product.Code"), T("M1.Product.Barcode"), T("M1.Product.Unit"), T("M1.Product.Price") };
        if (costs) headers.Add(T("M1.Product.Cost"));
        headers.Add(T("M1.Product.Stock"));
        var book = new ExcelBook().Sheet(T("M1.Nav.Products"), headers, rows.Select(p =>
        {
            var r = new List<object?> { p.Name, p.Code, p.Barcode, UnitWord(p.Unit), p.Price };
            if (costs) r.Add(p.CostPrice);
            r.Add(p.TrackStock ? (decimal)p.StockQty / Qty.Scale : null);
            return (IReadOnlyList<object?>)r;
        }));
        return new ExportFile($"QoraHub-Magazin-products-{time.GetUtcNow():yyyy-MM-dd}.xlsx", book.ToBytes());
    }

    public async Task<ImportResult> ImportAsync(Guid operationId, Stream file)
    {
        var actor = await actors.RequireAsync(Permissions.ProductsManage);
        var costs = actor.Has(Permissions.ProductsCosts);
        var canStock = actor.Has(Permissions.StockWriteOff);
        var (rows, errors) = Read(file);
        if (rows.Count == 0 && errors.Count == 0) throw new DomainException(ErrorCodes.ImportInvalid);

        return await ops.ExecuteAsync(operationId, "product.import", actor.ClubId, isolation: IsolationLevel.Serializable, operation: async db =>
        {
            int created = 0, updated = 0, same = 0;
            var rowErrors = new List<ImportError>(errors);
            var all = await db.Products.Where(p => p.ArchivedAt == null).ToListAsync();
            var byBarcode = all.Where(p => p.Barcode != null).ToDictionary(p => p.Barcode!);
            var byCode = all.Where(p => p.Code != null).GroupBy(p => p.Code!).ToDictionary(g => g.Key, g => g.First());
            var byName = all.GroupBy(p => p.Name.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
            var seenBarcodes = new HashSet<string>();
            var now = time.GetUtcNow();
            foreach (var r in rows)
            {
                ProductInput input;
                try { input = ProductService.Validate(r.Input); }
                catch (DomainException) { rowErrors.Add(new ImportError(r.Line, T("M1.Import.BadRow"))); continue; }
                if (input.Barcode is { } bc && !seenBarcodes.Add(bc)) { rowErrors.Add(new ImportError(r.Line, T("M1.Import.DuplicateBarcode"))); continue; }

                var p = (input.Barcode is { } b ? byBarcode.GetValueOrDefault(b) : null)
                        ?? (input.Code is { } c ? byCode.GetValueOrDefault(c) : null)
                        ?? byName.GetValueOrDefault(input.Name.ToLowerInvariant());
                if (p is null)
                {
                    if (input.Barcode is not null && byBarcode.TryGetValue(input.Barcode, out var taken)) { rowErrors.Add(new ImportError(r.Line, L["Error.barcode_taken", input.Barcode, taken.Name].Value)); continue; }
                    p = new Product
                    {
                        Id = Guid.CreateVersion7(now), ClubId = actor.ClubId, CreatedAt = now, Name = input.Name, Code = input.Code, Barcode = input.Barcode,
                        Unit = input.Unit, Price = input.Price, CostPrice = costs ? input.CostPrice ?? 0 : 0, TrackStock = true,
                    };
                    db.Products.Add(p);
                    if (r.Stock is { } s && s != 0) ProductService.Move(db, p, actor.ClubId, actor.EmployeeId, operationId, now, StockMoveKind.Initial, s, T("M1.Import.Comment"));
                    if (p.Barcode is not null) byBarcode[p.Barcode] = p;
                    if (p.Code is not null) byCode.TryAdd(p.Code, p);
                    byName.TryAdd(p.Name.ToLowerInvariant(), p);
                    created++;
                    continue;
                }
                if (input.Barcode is { } nb && nb != p.Barcode && byBarcode.TryGetValue(nb, out var other) && other.Id != p.Id)
                { rowErrors.Add(new ImportError(r.Line, L["Error.barcode_taken", nb, other.Name].Value)); continue; }
                if (input.Unit == ProductUnit.Piece && p.StockQty % Qty.Scale != 0) { rowErrors.Add(new ImportError(r.Line, T("M1.Import.BadRow"))); continue; }

                var changed = p.Name != input.Name || p.Code != input.Code || (input.Barcode is not null && p.Barcode != input.Barcode)
                              || p.Unit != input.Unit || p.Price != input.Price || (costs && input.CostPrice is { } ic && ic != p.CostPrice);
                var stockDelta = canStock && p.TrackStock && r.Stock is { } st ? st - p.StockQty : 0;
                if (!changed && stockDelta == 0) { same++; continue; }
                var before = new { p.Name, p.Code, p.Barcode, Unit = p.Unit.ToString(), p.Price, p.CostPrice, p.StockQty };
                if (input.Barcode is not null && p.Barcode != input.Barcode)
                {
                    if (p.Barcode is not null) byBarcode.Remove(p.Barcode);
                    byBarcode[input.Barcode] = p;
                    p.Barcode = input.Barcode;
                }
                (p.Name, p.Code, p.Unit, p.Price) = (input.Name, input.Code, input.Unit, input.Price);
                if (costs && input.CostPrice is { } cp) p.CostPrice = cp;
                if (stockDelta != 0) ProductService.Move(db, p, actor.ClubId, actor.EmployeeId, operationId, now, StockMoveKind.Adjust, stockDelta, T("M1.Import.Comment"));
                audit.Add(db, actor.ClubId, actor.EmployeeId, "product.imported", "Product", p.Id, oldValue: before,
                    newValue: new { p.Name, p.Code, p.Barcode, Unit = p.Unit.ToString(), p.Price, p.CostPrice, p.StockQty });
                updated++;
            }
            audit.Add(db, actor.ClubId, actor.EmployeeId, "product.import", "Product", null, newValue: new { created, updated, same, errors = rowErrors.Count });
            return new ImportResult(created, updated, same, rowErrors);
        });
    }

    private sealed record ImportRow(int Line, ProductInput Input, long? Stock);

    private (List<ImportRow> Rows, List<ImportError> Errors) Read(Stream file)
    {
        XLWorkbook book;
        try
        {
            using var ms = new MemoryStream();
            file.CopyTo(ms);
            if (ms.Length is 0 or > MaxBytes) throw new DomainException(ErrorCodes.ImportInvalid);
            ms.Position = 0;
            book = new XLWorkbook(ms);
        }
        catch (Exception ex) when (ex is not DomainException) { throw new DomainException(ErrorCodes.ImportInvalid); }
        using (book)
        {
            var ws = book.Worksheets.First();
            var used = ws.RangeUsed();
            if (used is null) throw new DomainException(ErrorCodes.ImportInvalid);
            var lastRow = used.LastRow().RowNumber();
            var lastCol = used.LastColumn().ColumnNumber();
            if (lastRow - 1 > MaxRows) throw new DomainException(ErrorCodes.ImportInvalid);
            var map = new Dictionary<Col, int>();
            for (var c = 1; c <= lastCol; c++)
            {
                var h = ws.Cell(1, c).GetString().Trim().ToLowerInvariant();
                if (h.Length == 0) continue;
                // «Цена закупки» is the cost, not the price: the more specific words are tried first.
                foreach (var (col, words) in Headers.OrderBy(x => x.Col == Col.Price ? 1 : 0))
                    if (!map.ContainsKey(col) && words.Any(w => h.StartsWith(w, StringComparison.Ordinal) || (col == Col.Cost && h.Contains(w))))
                    {
                        map[col] = c;
                        break;
                    }
            }
            if (!map.ContainsKey(Col.Name) || !map.ContainsKey(Col.Price)) throw new DomainException(ErrorCodes.ImportInvalid);

            var rows = new List<ImportRow>();
            var errors = new List<ImportError>();
            for (var r = 2; r <= lastRow; r++)
            {
                string Get(Col col) => map.TryGetValue(col, out var c) ? ws.Cell(r, c).GetFormattedString().Trim() : "";
                string Raw(Col col) => map.TryGetValue(col, out var c) ? ws.Cell(r, c).Value.ToString(CultureInfo.InvariantCulture).Trim() : "";
                var name = Get(Col.Name);
                if (name.Length == 0 && Get(Col.Price).Length == 0) continue;
                var unit = ParseUnit(Get(Col.Unit));
                if (unit is null) { errors.Add(new ImportError(r, T("M1.Import.BadUnit"))); continue; }
                if (!Money(Raw(Col.Price), out var price)) { errors.Add(new ImportError(r, T("M1.Import.BadPrice"))); continue; }
                long? cost = null;
                if (Raw(Col.Cost) is { Length: > 0 } cs)
                {
                    if (!Money(cs, out var c)) { errors.Add(new ImportError(r, T("M1.Import.BadPrice"))); continue; }
                    cost = c;
                }
                long? stock = null;
                if (Raw(Col.Stock) is { Length: > 0 } ss)
                {
                    if (!Qty.TryParse(ss, unit.Value, out var q, allowZero: true)) { errors.Add(new ImportError(r, T("M1.Import.BadStock"))); continue; }
                    stock = q;
                }
                var barcode = Raw(Col.Barcode);
                rows.Add(new ImportRow(r, new ProductInput(name, Get(Col.Code), barcode.Length == 0 ? null : barcode, unit.Value, price, cost, true, null), stock));
            }
            return (rows, errors);
        }
    }

    /// <summary>A sum from a cell: «12000», «12 000», «12000.0» (Excel numbers come with .0).</summary>
    private static bool Money(string text, out long amount)
    {
        amount = 0;
        var t = text.Replace(" ", "").Replace("\u00A0", "").Replace(',', '.');
        if (!decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d) || d < 0 || d > ProductService.MaxPrice || d != Math.Floor(d)) return false;
        amount = (long)d;
        return true;
    }

    internal static ProductUnit? ParseUnit(string text)
    {
        var t = text.Trim().TrimEnd('.').ToLowerInvariant();
        return t switch
        {
            "" or "шт" or "штук" or "штука" or "dona" or "pcs" or "pc" => ProductUnit.Piece,
            "кг" or "килограмм" or "kg" => ProductUnit.Kilogram,
            "л" or "литр" or "l" or "litr" => ProductUnit.Liter,
            _ => null,
        };
    }

    private static string UnitWord(ProductUnit u) => u switch { ProductUnit.Kilogram => "кг", ProductUnit.Liter => "л", _ => "шт" };

    private string T(string key) => L[key].Value;
}
