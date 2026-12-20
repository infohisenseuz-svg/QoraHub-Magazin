using System.Data;
using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Sales;

/// <summary>A product as screens see it. CostPrice is 0 for an employee without products.costs.</summary>
public sealed record ProductDto(Guid Id, string Name, string? Code, string? Barcode, ProductUnit Unit, long Price, long CostPrice,
    bool TrackStock, long StockQty, long? MinStockQty, bool Archived)
{
    public bool Low => TrackStock && (StockQty <= 0 || (MinStockQty is { } m && StockQty <= m));
}

/// <summary>What the product form sends. Stock is set only when the product is created; later it changes by sales,
/// returns and corrections.</summary>
public sealed record ProductInput(string Name, string? Code, string? Barcode, ProductUnit Unit, long Price, long? CostPrice,
    bool TrackStock, long? MinStockQty, long InitialStock = 0);

public sealed record StockMoveDto(DateTimeOffset OccurredAt, StockMoveKind Kind, long QtyDelta, long StockAfter, string? EmployeeName,
    int? SaleNumber, string? Comment);

/// <summary>Products, prices and stock corrections (stage 1). Every change is audited; stock changes go to StockMovements.</summary>
public sealed class ProductService(IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit,
    IdempotencyService ops, TimeProvider time)
{
    public const int MaxName = 200;
    public const int MaxCode = 50;
    public const int MaxBarcode = 64;
    public const long MaxPrice = 1_000_000_000_000;

    /// <summary>Search by name, code or barcode. Empty query = the first products by name. Seller sees no costs.</summary>
    public async Task<IReadOnlyList<ProductDto>> SearchAsync(string? query, bool includeArchived = false, int take = 50)
    {
        var actor = await actors.RequireAsync();
        if (!actor.Has(Permissions.SalesSell) && !actor.Has(Permissions.ProductsManage)) throw new DomainException(ErrorCodes.Forbidden);
        await using var db = await dbf.CreateDbContextAsync();
        var q = db.Products.AsNoTracking();
        if (!includeArchived) q = q.Where(p => p.ArchivedAt == null);
        var text = (query ?? "").Trim();
        if (text.Length > 0)
        {
            var like = "%" + EscapeLike(text) + "%";
            q = q.Where(p => EF.Functions.ILike(p.Name, like, "\\") || p.Barcode == text || (p.Code != null && EF.Functions.ILike(p.Code, like, "\\")));
        }
        var rows = await q.OrderBy(p => p.ArchivedAt != null).ThenBy(p => p.Name).Take(Math.Clamp(take, 1, 500)).ToListAsync();
        return rows.Select(p => ToDto(p, actor)).ToList();
    }

    /// <summary>Counted products at or below their minimum (or at zero and below), lowest first.</summary>
    public async Task<IReadOnlyList<ProductDto>> LowStockAsync(int take = 50)
    {
        var actor = await actors.RequireAsync(Permissions.ProductsManage);
        await using var db = await dbf.CreateDbContextAsync();
        var rows = await db.Products.AsNoTracking()
            .Where(p => p.ArchivedAt == null && p.TrackStock && (p.StockQty <= 0 || (p.MinStockQty != null && p.StockQty <= p.MinStockQty)))
            .OrderBy(p => p.StockQty).Take(take).ToListAsync();
        return rows.Select(p => ToDto(p, actor)).ToList();
    }

    public async Task<int> CountAsync()
    {
        await actors.RequireAsync(Permissions.ProductsManage);
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Products.CountAsync(p => p.ArchivedAt == null);
    }

    /// <summary>A scan at the till: the product with exactly this barcode (or code), or null.</summary>
    public async Task<ProductDto?> FindByBarcodeAsync(string code)
    {
        var actor = await actors.RequireAsync(Permissions.SalesSell);
        var c = (code ?? "").Trim();
        if (c.Length == 0) return null;
        await using var db = await dbf.CreateDbContextAsync();
        var p = await db.Products.AsNoTracking().Where(x => x.ArchivedAt == null && (x.Barcode == c || x.Code == c))
            .OrderBy(x => x.Barcode == c ? 0 : 1).FirstOrDefaultAsync();
        return p is null ? null : ToDto(p, actor);
    }

    public async Task<ProductDto> GetAsync(Guid id)
    {
        var actor = await actors.RequireAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var p = await db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) ?? throw new DomainException(ErrorCodes.NotFound);
        return ToDto(p, actor);
    }

    public async Task<Guid> CreateAsync(Guid operationId, ProductInput input)
    {
        var actor = await actors.RequireAsync(Permissions.ProductsManage);
        var clean = Validate(input);
        if (clean.InitialStock < 0 || clean.InitialStock > Qty.Max || (!clean.TrackStock && clean.InitialStock != 0)) throw new DomainException(ErrorCodes.ValidationFailed);
        return await ops.ExecuteAsync(operationId, "product.create", actor.ClubId, request: clean, isolation: IsolationLevel.Serializable, operation: async db =>
        {
            await EnsureBarcodeFreeAsync(db, clean.Barcode, null);
            var now = time.GetUtcNow();
            var p = new Product { Id = Ids.New(time), ClubId = actor.ClubId, CreatedAt = now };
            Apply(p, clean, actor);
            db.Products.Add(p);
            if (clean.InitialStock != 0) Move(db, p, actor.ClubId, actor.EmployeeId, operationId, now, StockMoveKind.Initial, clean.InitialStock, null);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "product.created", "Product", p.Id, newValue: AuditView(p));
            return p.Id;
        });
    }

    public async Task UpdateAsync(Guid id, ProductInput input)
    {
        var actor = await actors.RequireAsync(Permissions.ProductsManage);
        var clean = Validate(input);
        await ops.TransactionAsync(async db =>
        {
            var p = await db.Products.FirstOrDefaultAsync(x => x.Id == id) ?? throw new DomainException(ErrorCodes.NotFound);
            await EnsureBarcodeFreeAsync(db, clean.Barcode, id);
            if (!clean.TrackStock && p.TrackStock && p.StockQty != 0) throw new DomainException(ErrorCodes.ValidationFailed, "Stock must be zero to stop counting it");
            var before = AuditView(p);
            Apply(p, clean, actor);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "product.updated", "Product", p.Id, oldValue: before, newValue: AuditView(p));
            return true;
        }, IsolationLevel.Serializable);
    }

    /// <summary>Hide from sale (no deletes: old receipts keep pointing at the product). Archived = false brings it back.</summary>
    public async Task SetArchivedAsync(Guid id, bool archived)
    {
        var actor = await actors.RequireAsync(Permissions.ProductsManage);
        await ops.TransactionAsync(async db =>
        {
            var p = await db.Products.FirstOrDefaultAsync(x => x.Id == id) ?? throw new DomainException(ErrorCodes.NotFound);
            if (!archived && p.Barcode is not null) await EnsureBarcodeFreeAsync(db, p.Barcode, id);
            p.ArchivedAt = archived ? time.GetUtcNow() : null;
            audit.Add(db, actor.ClubId, actor.EmployeeId, archived ? "product.archived" : "product.restored", "Product", p.Id);
            return true;
        }, IsolationLevel.Serializable);
    }

    /// <summary>Correct the stock by hand: + found, − damaged/short. A reason is required. Needs stock.writeoff.</summary>
    public async Task<long> AdjustStockAsync(Guid operationId, Guid productId, long delta, string reason)
    {
        var actor = await actors.RequireAsync(Permissions.StockWriteOff);
        if (delta == 0 || Math.Abs(delta) > Qty.Max) throw new DomainException(ErrorCodes.ValidationFailed);
        reason = (reason ?? "").Trim();
        if (reason.Length is 0 or > 200) throw new DomainException(ErrorCodes.ValidationFailed);
        return await ops.ExecuteAsync(operationId, "stock.adjust", actor.ClubId, request: new { productId, delta, reason }, isolation: IsolationLevel.Serializable, operation: async db =>
        {
            var p = await db.Products.FirstOrDefaultAsync(x => x.Id == productId) ?? throw new DomainException(ErrorCodes.NotFound);
            if (!p.TrackStock) throw new DomainException(ErrorCodes.ValidationFailed);
            if (p.Unit == ProductUnit.Piece && delta % Qty.Scale != 0) throw new DomainException(ErrorCodes.ValidationFailed);
            var before = p.StockQty;
            Move(db, p, actor.ClubId, actor.EmployeeId, operationId, time.GetUtcNow(), StockMoveKind.Adjust, delta, reason);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "stock.adjusted", "Product", p.Id, oldValue: new { stock = before }, newValue: new { stock = p.StockQty, delta, reason });
            return p.StockQty;
        });
    }

    public async Task<IReadOnlyList<StockMoveDto>> HistoryAsync(Guid productId, int take = 100)
    {
        await actors.RequireAsync(Permissions.ProductsManage);
        await using var db = await dbf.CreateDbContextAsync();
        return await db.StockMovements.AsNoTracking().Where(m => m.ProductId == productId)
            .OrderByDescending(m => m.OccurredAt).Take(take)
            .Select(m => new StockMoveDto(m.OccurredAt, m.Kind, m.QtyDelta, m.StockAfter,
                db.Employees.Where(e => e.Id == m.EmployeeId).Select(e => e.DisplayName).FirstOrDefault(),
                db.Sales.Where(s => s.Id == m.SaleId).Select(s => (int?)s.Number).FirstOrDefault()
                    ?? db.SaleReturns.Where(r => r.Id == m.SaleReturnId).Select(r => db.Sales.Where(s => s.Id == r.SaleId).Select(s => (int?)s.Number).FirstOrDefault()).FirstOrDefault(),
                m.Comment))
            .ToListAsync();
    }

    /// <summary>The one place that changes a product's stock: the cached value and its journal row together.</summary>
    internal static StockMovement Move(QoraHubDbContext db, Product p, Guid clubId, Guid? employeeId, Guid operationId, DateTimeOffset now,
        StockMoveKind kind, long delta, string? comment, Guid? saleId = null, Guid? returnId = null)
    {
        p.StockQty += delta;
        if (Math.Abs(p.StockQty) > Qty.Max) throw new DomainException(ErrorCodes.ValidationFailed);
        var m = new StockMovement
        {
            Id = Guid.CreateVersion7(now), ClubId = clubId, ProductId = p.Id, OccurredAt = now, EmployeeId = employeeId,
            Kind = kind, QtyDelta = delta, StockAfter = p.StockQty, SaleId = saleId, SaleReturnId = returnId,
            OperationId = operationId, Comment = comment,
        };
        db.StockMovements.Add(m);
        return m;
    }

    internal static ProductDto ToDto(Product p, Actor actor) => new(p.Id, p.Name, p.Code, p.Barcode, p.Unit, p.Price,
        actor.Has(Permissions.ProductsCosts) ? p.CostPrice : 0, p.TrackStock, p.StockQty, p.MinStockQty, p.ArchivedAt is not null);

    /// <summary>Cost is changed only by someone who may see it; otherwise the old value stays.</summary>
    private static void Apply(Product p, ProductInput c, Actor actor)
    {
        p.Name = c.Name;
        p.Code = c.Code;
        p.Barcode = c.Barcode;
        p.Unit = c.Unit;
        p.Price = c.Price;
        if (c.CostPrice is { } cost && actor.Has(Permissions.ProductsCosts)) p.CostPrice = cost;
        p.TrackStock = c.TrackStock;
        p.MinStockQty = c.TrackStock ? c.MinStockQty : null;
    }

    internal static ProductInput Validate(ProductInput i)
    {
        var name = (i.Name ?? "").Trim();
        var code = Blank(i.Code);
        var barcode = Blank(i.Barcode);
        if (name.Length is 0 or > MaxName || code?.Length > MaxCode) throw new DomainException(ErrorCodes.ValidationFailed);
        if (barcode is not null && (barcode.Length > MaxBarcode || barcode.Any(char.IsWhiteSpace))) throw new DomainException(ErrorCodes.BarcodeInvalid);
        if (!Enum.IsDefined(i.Unit)) throw new DomainException(ErrorCodes.ValidationFailed);
        if (i.Price is < 0 or > MaxPrice || i.CostPrice is < 0 or > MaxPrice) throw new DomainException(ErrorCodes.AmountInvalid);
        if (i.MinStockQty is < 0 or > Qty.Max) throw new DomainException(ErrorCodes.ValidationFailed);
        if (i.Unit == ProductUnit.Piece && (i.InitialStock % Qty.Scale != 0 || i.MinStockQty % Qty.Scale is > 0)) throw new DomainException(ErrorCodes.ValidationFailed);
        return i with { Name = name, Code = code, Barcode = barcode };
    }

    private static async Task EnsureBarcodeFreeAsync(QoraHubDbContext db, string? barcode, Guid? self)
    {
        if (barcode is null) return;
        var owner = await db.Products.Where(p => p.Barcode == barcode && p.ArchivedAt == null && p.Id != self).Select(p => p.Name).FirstOrDefaultAsync();
        if (owner is not null) throw new DomainException(ErrorCodes.BarcodeTaken) { Args = [barcode, owner] };
    }

    private static object AuditView(Product p) => new { p.Name, p.Code, p.Barcode, Unit = p.Unit.ToString(), p.Price, p.CostPrice, p.TrackStock, p.MinStockQty };

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
