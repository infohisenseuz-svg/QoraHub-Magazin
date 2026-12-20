using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Finance;

namespace QoraHub.Magazin.Modules.Sales;

/// <summary>How a product is counted. Quantities are kept in thousandths of the unit (see <see cref="Qty"/>):
/// 1 шт = 1000, 1 кг = 1000 (= 1000 г), 1 л = 1000 (= 1000 мл). Pieces are always whole.</summary>
public enum ProductUnit { Piece, Kilogram, Liter }

/// <summary>A product of the store. Price and cost are whole sums per unit (per piece, per kg, per litre).
/// StockQty is the current stock in thousandths; every change of it has a <see cref="StockMovement"/> row.</summary>
public sealed class Product : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Shop code (артикул), optional.</summary>
    public string? Code { get; set; }
    public string? Barcode { get; set; }
    public ProductUnit Unit { get; set; }
    public long Price { get; set; }
    /// <summary>Purchase price per unit; seen only with products.costs.</summary>
    public long CostPrice { get; set; }
    /// <summary>False for services and goods that are not counted (stock is not changed by sales).</summary>
    public bool TrackStock { get; set; } = true;
    public long StockQty { get; set; }
    /// <summary>Owner gets a Telegram notice when the stock falls to this (thousandths); null = no notice.</summary>
    public long? MinStockQty { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public uint Version { get; set; }
}

public enum StockMoveKind
{
    /// <summary>Stock entered when the product was created or imported.</summary>
    Initial,
    Sale,
    Return,
    /// <summary>Correction by hand (recount, damage, found).</summary>
    Adjust,
}

/// <summary>Immutable stock change (append-only, like the ledger).</summary>
public sealed class StockMovement : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Guid ProductId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public Guid? EmployeeId { get; set; }
    public StockMoveKind Kind { get; set; }
    public long QtyDelta { get; set; }
    public long StockAfter { get; set; }
    public Guid? SaleId { get; set; }
    public Guid? SaleReturnId { get; set; }
    public Guid OperationId { get; set; }
    public string? Comment { get; set; }
}

/// <summary>A receipt (чек). Immutable: a mistake is fixed by a return.</summary>
public sealed class Sale : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    /// <summary>Receipt number, 1, 2, 3… per store.</summary>
    public int Number { get; set; }
    public Guid ShiftId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    /// <summary>Sum of the lines before the discount.</summary>
    public long Subtotal { get; set; }
    public long Discount { get; set; }
    /// <summary>Paid: Subtotal − Discount = CashAmount + CardAmount.</summary>
    public long Total { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public long CashAmount { get; set; }
    public long CardAmount { get; set; }
    public Guid OperationId { get; set; }
    public List<SaleLine> Lines { get; set; } = [];
}

public sealed class SaleLine : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Guid SaleId { get; set; }
    public int LineNo { get; set; }
    public Guid ProductId { get; set; }
    /// <summary>Name and unit as they were at the sale (the product can be renamed later).</summary>
    public string ProductName { get; set; } = "";
    public ProductUnit Unit { get; set; }
    public long Qty { get; set; }
    public long Price { get; set; }
    /// <summary>Price × quantity, rounded to a whole sum.</summary>
    public long Gross { get; set; }
    /// <summary>This line's share of the receipt discount.</summary>
    public long Discount { get; set; }
    /// <summary>Gross − Discount: what the customer paid for the line.</summary>
    public long Amount { get; set; }
    public long CostPrice { get; set; }
    public long Cost { get; set; }
}

/// <summary>Goods of a sale brought back; money goes back from the till.</summary>
public sealed class SaleReturn : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Guid SaleId { get; set; }
    public Guid ShiftId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public long Amount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? Reason { get; set; }
    public Guid OperationId { get; set; }
    public List<SaleReturnLine> Lines { get; set; } = [];
}

public sealed class SaleReturnLine : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Guid SaleReturnId { get; set; }
    public Guid SaleLineId { get; set; }
    public Guid ProductId { get; set; }
    public long Qty { get; set; }
    public long Amount { get; set; }
    public long Cost { get; set; }
}
