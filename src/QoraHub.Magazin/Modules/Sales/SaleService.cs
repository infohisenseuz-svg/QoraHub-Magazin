using System.Data;
using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Finance;
using QoraHub.Magazin.Modules.Shifts;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Sales;

/// <summary>One line of the cart. Price is what the till showed: if the product's price changed meanwhile the sale is refused.</summary>
public sealed record CartLine(Guid ProductId, long Qty, long Price);

public sealed record SaleRequest(IReadOnlyList<CartLine> Lines, long Discount, PaymentMethod Method, long Cash);

public sealed record SaleResult(Guid Id, int Number, long Total);

public sealed record ReturnLineRequest(Guid SaleLineId, long Qty);

public sealed record ReceiptLineDto(Guid Id, int LineNo, Guid ProductId, string Name, ProductUnit Unit, long Qty, long Price, long Gross,
    long Discount, long Amount, long ReturnedQty, long ReturnedAmount, long? Cost);

public sealed record ReturnDto(Guid Id, DateTimeOffset OccurredAt, string? EmployeeName, long Amount, PaymentMethod Method, string? Reason);

/// <summary>A receipt for the screen and the printer. Cost and profit are null without products.costs.</summary>
public sealed record ReceiptDto(Guid Id, int Number, DateTimeOffset OccurredAt, string? EmployeeName, long Subtotal, long Discount, long Total,
    PaymentMethod Method, long CashAmount, long CardAmount, IReadOnlyList<ReceiptLineDto> Lines, IReadOnlyList<ReturnDto> Returns, long? Cost)
{
    public long Returned => Returns.Sum(r => r.Amount);
    /// <summary>Cost here is the cost of what was sold minus the cost of what came back.</summary>
    public long? Profit => Cost is { } c ? Total - Returned - c : null;
    public bool FullyReturned => Lines.All(l => l.ReturnedQty >= l.Qty);
}

public sealed record SaleRowDto(Guid Id, int Number, DateTimeOffset OccurredAt, string? EmployeeName, long Total, PaymentMethod Method,
    int Items, long Returned, long? Profit);

/// <summary>Money and goods of a period. Profit is null without products.costs.</summary>
public sealed record SalesSummary(int Receipts, long Sales, long Returns, long Discounts, long? Profit)
{
    public long Revenue => Sales - Returns;
}

/// <summary>The till: sell, return, receipts (stage 1). A sale writes the receipt, the stock and the ledger in one transaction.</summary>
public sealed class SaleService(IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit, IdempotencyService ops,
    TimeProvider time, INoticeSink notices)
{
    public const int MaxLines = 300;

    public async Task<SaleResult> SellAsync(Guid operationId, SaleRequest request)
    {
        var actor = await actors.RequireAsync(Permissions.SalesSell);
        if (request.Lines is not { Count: > 0 } || request.Lines.Count > MaxLines) throw new DomainException(ErrorCodes.ValidationFailed);
        if (request.Discount < 0) throw new DomainException(ErrorCodes.AmountInvalid);
        if (request.Discount > 0 && !actor.Has(Permissions.SalesDiscount)) throw new DomainException(ErrorCodes.Forbidden, "Missing permission " + Permissions.SalesDiscount);
        if (request.Method is not (PaymentMethod.Cash or PaymentMethod.Card or PaymentMethod.Split)) throw new DomainException(ErrorCodes.PaymentMethodInvalid);
        if (request.Lines.Any(l => l.Qty <= 0 || l.Qty > Qty.Max)) throw new DomainException(ErrorCodes.ValidationFailed);

        var low = new List<string>();
        var result = await ops.ExecuteAsync(operationId, "sale.create", actor.ClubId, request: request, isolation: IsolationLevel.Serializable, operation: async db =>
        {
            low.Clear();
            var now = time.GetUtcNow();
            var ctx = await FinanceService.ContextAsync(db, actor, operationId, now);
            var ids = request.Lines.Select(l => l.ProductId).Distinct().ToList();
            var products = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);

            var sale = new Sale
            {
                Id = Ids.New(time), ClubId = actor.ClubId, ShiftId = ctx.ShiftId!.Value, EmployeeId = actor.EmployeeId,
                OccurredAt = now, OperationId = operationId,
            };
            var lineNo = 0;
            foreach (var l in request.Lines)
            {
                if (!products.TryGetValue(l.ProductId, out var p)) throw new DomainException(ErrorCodes.NotFound);
                if (p.ArchivedAt is not null) throw new DomainException(ErrorCodes.ProductInactive) { Args = [p.Name] };
                if (p.Unit == ProductUnit.Piece && l.Qty % Qty.Scale != 0) throw new DomainException(ErrorCodes.ValidationFailed);
                if (p.Price != l.Price) throw new DomainException(ErrorCodes.PriceChanged) { Args = [p.Name] };
                var gross = Qty.Amount(p.Price, l.Qty);
                sale.Lines.Add(new SaleLine
                {
                    Id = Guid.CreateVersion7(now), ClubId = actor.ClubId, SaleId = sale.Id, LineNo = ++lineNo, ProductId = p.Id,
                    ProductName = p.Name, Unit = p.Unit, Qty = l.Qty, Price = p.Price, Gross = gross,
                    CostPrice = p.CostPrice, Cost = Qty.Amount(p.CostPrice, l.Qty),
                });
            }
            sale.Subtotal = sale.Lines.Sum(x => x.Gross);
            if (request.Discount > sale.Subtotal) throw new DomainException(ErrorCodes.AmountInvalid);
            var shares = Qty.SplitDiscount(sale.Lines.Select(x => x.Gross).ToList(), request.Discount);
            for (var i = 0; i < sale.Lines.Count; i++)
            {
                sale.Lines[i].Discount = shares[i];
                sale.Lines[i].Amount = sale.Lines[i].Gross - shares[i];
            }
            sale.Discount = request.Discount;
            sale.Total = sale.Subtotal - sale.Discount;
            if (sale.Total <= 0) throw new DomainException(ErrorCodes.AmountInvalid);

            var parts = Ledger.TillParts(sale.Total, request.Method, request.Cash);
            sale.PaymentMethod = Ledger.ShownMethod(parts);
            sale.CashAmount = parts.Where(x => x.Method == PaymentMethod.Cash).Sum(x => x.Amount);
            sale.CardAmount = parts.Where(x => x.Method == PaymentMethod.Card).Sum(x => x.Amount);
            sale.Number = (await db.Sales.MaxAsync(s => (int?)s.Number) ?? 0) + 1;
            db.Sales.Add(sale);

            foreach (var line in sale.Lines)
            {
                var p = products[line.ProductId];
                if (!p.TrackStock) continue;
                var before = p.StockQty;
                ProductService.Move(db, p, actor.ClubId, actor.EmployeeId, operationId, now, StockMoveKind.Sale, -line.Qty, null, saleId: sale.Id);
                if (p.MinStockQty is { } min && before > min && p.StockQty <= min) low.Add($"{p.Name}: {Web.Fmt.Qty(p.StockQty, p.Unit)}");
            }
            foreach (var (method, amount) in parts) Ledger.Sale(db, ctx, method, amount, sale.Id);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "sale.created", "Sale", sale.Id,
                newValue: new { sale.Number, sale.Total, sale.Discount, Method = sale.PaymentMethod.ToString(), Lines = sale.Lines.Count });
            return new SaleResult(sale.Id, sale.Number, sale.Total);
        });
        foreach (var text in low.Distinct())
            notices.Publish(new Notice(NoticeKinds.LowStock, "📦 Заканчивается: " + text, DedupeKey: "low:" + text.Split(':')[0], Repeat: TimeSpan.FromHours(12)));
        return result;
    }

    /// <summary>Goods of a receipt come back: stock +, money − from the till (cash or card). Partial returns are allowed.</summary>
    public async Task<Guid> ReturnAsync(Guid operationId, Guid saleId, IReadOnlyList<ReturnLineRequest> lines, PaymentMethod method, string? reason)
    {
        var actor = await actors.RequireAsync(Permissions.SalesReturn);
        Ledger.EnsureTillMethod(method);
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason?.Length > 200) throw new DomainException(ErrorCodes.ValidationFailed);
        var asked = (lines ?? []).Where(l => l.Qty > 0).ToList();
        if (asked.Count == 0 || asked.Select(l => l.SaleLineId).Distinct().Count() != asked.Count) throw new DomainException(ErrorCodes.ValidationFailed);
        string? noticeText = null;
        var id = await ops.ExecuteAsync(operationId, "sale.return", actor.ClubId, request: new { saleId, asked, method, reason }, isolation: IsolationLevel.Serializable, operation: async db =>
        {
            var now = time.GetUtcNow();
            var ctx = await FinanceService.ContextAsync(db, actor, operationId, now);
            var sale = await db.Sales.Include(s => s.Lines).FirstOrDefaultAsync(s => s.Id == saleId) ?? throw new DomainException(ErrorCodes.NotFound);
            var done = await db.SaleReturnLines.Where(r => db.SaleReturns.Any(x => x.Id == r.SaleReturnId && x.SaleId == saleId))
                .GroupBy(r => r.SaleLineId).Select(g => new { g.Key, Qty = g.Sum(x => x.Qty), Amount = g.Sum(x => x.Amount), Cost = g.Sum(x => x.Cost) })
                .ToDictionaryAsync(x => x.Key);
            var ret = new SaleReturn
            {
                Id = Ids.New(time), ClubId = actor.ClubId, SaleId = sale.Id, ShiftId = ctx.ShiftId!.Value, EmployeeId = actor.EmployeeId,
                OccurredAt = now, PaymentMethod = method, Reason = reason, OperationId = operationId,
            };
            var productIds = asked.Select(a => sale.Lines.FirstOrDefault(l => l.Id == a.SaleLineId)?.ProductId ?? Guid.Empty).Distinct().ToList();
            var products = await db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
            foreach (var a in asked)
            {
                var line = sale.Lines.FirstOrDefault(l => l.Id == a.SaleLineId) ?? throw new DomainException(ErrorCodes.NotFound);
                var already = done.GetValueOrDefault(line.Id);
                var alreadyQty = already?.Qty ?? 0;
                if (alreadyQty + a.Qty > line.Qty) throw new DomainException(ErrorCodes.ReturnTooMuch) { Args = [line.ProductName] };
                if (line.Unit == ProductUnit.Piece && a.Qty % Qty.Scale != 0) throw new DomainException(ErrorCodes.ValidationFailed);
                var amount = Qty.ReturnShare(line.Amount, line.Qty, alreadyQty, already?.Amount ?? 0, a.Qty);
                var cost = Qty.ReturnShare(line.Cost, line.Qty, alreadyQty, already?.Cost ?? 0, a.Qty);
                ret.Lines.Add(new SaleReturnLine
                {
                    Id = Guid.CreateVersion7(now), ClubId = actor.ClubId, SaleReturnId = ret.Id, SaleLineId = line.Id, ProductId = line.ProductId,
                    Qty = a.Qty, Amount = amount, Cost = cost,
                });
                if (products.TryGetValue(line.ProductId, out var p) && p.TrackStock)
                    ProductService.Move(db, p, actor.ClubId, actor.EmployeeId, operationId, now, StockMoveKind.Return, a.Qty, reason, returnId: ret.Id);
            }
            ret.Amount = ret.Lines.Sum(l => l.Amount);
            db.SaleReturns.Add(ret);
            if (ret.Amount > 0) Ledger.SaleReturn(db, ctx, method, ret.Amount, ret.Id);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "sale.returned", "Sale", sale.Id,
                newValue: new { ReturnId = ret.Id, ret.Amount, Method = method.ToString(), reason, Lines = ret.Lines.Count });
            noticeText = $"↩️ Возврат по чеку №{sale.Number}: {Web.Fmt.Money(ret.Amount)} сум ({(method == PaymentMethod.Cash ? "наличные" : "карта")}), {actor.DisplayName}."
                         + (reason is null ? "" : $" Причина: {reason}");
            return ret.Id;
        });
        if (noticeText is not null) notices.Publish(new Notice(NoticeKinds.Refund, noticeText));
        return id;
    }

    public async Task<ReceiptDto> GetReceiptAsync(Guid saleId)
    {
        var actor = await RequireViewerAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var sale = await db.Sales.AsNoTracking().Include(s => s.Lines).FirstOrDefaultAsync(s => s.Id == saleId) ?? throw new DomainException(ErrorCodes.NotFound);
        return await BuildAsync(db, sale, actor);
    }

    public async Task<ReceiptDto?> FindByNumberAsync(int number)
    {
        var actor = await RequireViewerAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var sale = await db.Sales.AsNoTracking().Include(s => s.Lines).FirstOrDefaultAsync(s => s.Number == number);
        return sale is null ? null : await BuildAsync(db, sale, actor);
    }

    public async Task<IReadOnlyList<SaleRowDto>> ListShiftAsync(Guid shiftId, int take = 500)
    {
        var actor = await RequireViewerAsync();
        await using var db = await dbf.CreateDbContextAsync();
        return await Rows(db, db.Sales.AsNoTracking().Where(s => s.ShiftId == shiftId), actor, take);
    }

    public async Task<IReadOnlyList<SaleRowDto>> ListRangeAsync(DateTimeOffset from, DateTimeOffset to, int take = 2000)
    {
        var actor = await actors.RequireAsync(Permissions.FinanceView);
        await using var db = await dbf.CreateDbContextAsync();
        return await Rows(db, db.Sales.AsNoTracking().Where(s => s.OccurredAt >= from && s.OccurredAt < to), actor, take);
    }

    /// <summary>Totals of the sales made and the returns done in a period (a return counts on the day it was done).</summary>
    public async Task<SalesSummary> SummaryAsync(DateTimeOffset from, DateTimeOffset to)
    {
        var actor = await actors.RequireAsync(Permissions.FinanceView);
        await using var db = await dbf.CreateDbContextAsync();
        var sales = db.Sales.AsNoTracking().Where(s => s.OccurredAt >= from && s.OccurredAt < to);
        var returns = db.SaleReturns.AsNoTracking().Where(r => r.OccurredAt >= from && r.OccurredAt < to);
        var count = await sales.CountAsync();
        var total = await sales.SumAsync(s => (long?)s.Total) ?? 0;
        var discounts = await sales.SumAsync(s => (long?)s.Discount) ?? 0;
        var back = await returns.SumAsync(r => (long?)r.Amount) ?? 0;
        long? profit = null;
        if (actor.Has(Permissions.ProductsCosts))
        {
            var cost = await db.SaleLines.Where(l => sales.Any(s => s.Id == l.SaleId)).SumAsync(l => (long?)l.Cost) ?? 0;
            var backCost = await db.SaleReturnLines.Where(l => returns.Any(r => r.Id == l.SaleReturnId)).SumAsync(l => (long?)l.Cost) ?? 0;
            profit = total - back - (cost - backCost);
        }
        return new SalesSummary(count, total, back, discounts, profit);
    }

    private async Task<Actor> RequireViewerAsync()
    {
        var actor = await actors.RequireAsync();
        if (!actor.Has(Permissions.SalesSell) && !actor.Has(Permissions.FinanceView) && !actor.Has(Permissions.SalesReturn))
            throw new DomainException(ErrorCodes.Forbidden);
        return actor;
    }

    private static async Task<IReadOnlyList<SaleRowDto>> Rows(QoraHubDbContext db, IQueryable<Sale> q, Actor actor, int take)
    {
        var costs = actor.Has(Permissions.ProductsCosts);
        var rows = await q.OrderByDescending(s => s.OccurredAt).Take(take)
            .Select(s => new
            {
                s.Id, s.Number, s.OccurredAt, s.Total, s.PaymentMethod,
                Employee = db.Employees.Where(e => e.Id == s.EmployeeId).Select(e => e.DisplayName).FirstOrDefault(),
                Items = s.Lines.Count,
                Returned = db.SaleReturns.Where(r => r.SaleId == s.Id).Sum(r => (long?)r.Amount) ?? 0,
                Cost = s.Lines.Sum(l => l.Cost),
                ReturnedCost = db.SaleReturnLines.Where(l => db.SaleReturns.Any(r => r.Id == l.SaleReturnId && r.SaleId == s.Id)).Sum(l => (long?)l.Cost) ?? 0,
            })
            .ToListAsync();
        return rows.Select(r => new SaleRowDto(r.Id, r.Number, r.OccurredAt, r.Employee, r.Total, r.PaymentMethod, r.Items, r.Returned,
            costs ? r.Total - r.Returned - (r.Cost - r.ReturnedCost) : null)).ToList();
    }

    private static async Task<ReceiptDto> BuildAsync(QoraHubDbContext db, Sale sale, Actor actor)
    {
        var costs = actor.Has(Permissions.ProductsCosts);
        var returns = await db.SaleReturns.AsNoTracking().Where(r => r.SaleId == sale.Id).OrderBy(r => r.OccurredAt)
            .Select(r => new ReturnDto(r.Id, r.OccurredAt, db.Employees.Where(e => e.Id == r.EmployeeId).Select(e => e.DisplayName).FirstOrDefault(),
                r.Amount, r.PaymentMethod, r.Reason))
            .ToListAsync();
        var returned = await db.SaleReturnLines.AsNoTracking().Where(l => db.SaleReturns.Any(r => r.Id == l.SaleReturnId && r.SaleId == sale.Id))
            .GroupBy(l => l.SaleLineId).Select(g => new { g.Key, Qty = g.Sum(x => x.Qty), Amount = g.Sum(x => x.Amount), Cost = g.Sum(x => x.Cost) })
            .ToDictionaryAsync(x => x.Key);
        var employee = await db.Employees.Where(e => e.Id == sale.EmployeeId).Select(e => e.DisplayName).FirstOrDefaultAsync();
        var lines = sale.Lines.OrderBy(l => l.LineNo).Select(l =>
        {
            var r = returned.GetValueOrDefault(l.Id);
            return new ReceiptLineDto(l.Id, l.LineNo, l.ProductId, l.ProductName, l.Unit, l.Qty, l.Price, l.Gross, l.Discount, l.Amount,
                r?.Qty ?? 0, r?.Amount ?? 0, costs ? l.Cost : null);
        }).ToList();
        long? cost = costs ? sale.Lines.Sum(l => l.Cost) : null;
        long? backCost = costs ? returned.Values.Sum(x => x.Cost) : null;
        return new ReceiptDto(sale.Id, sale.Number, sale.OccurredAt, employee, sale.Subtotal, sale.Discount, sale.Total, sale.PaymentMethod,
            sale.CashAmount, sale.CardAmount, lines, returns, cost - backCost);
    }
}
