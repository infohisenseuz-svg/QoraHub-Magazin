using QoraHub.Magazin.Modules.Finance;
using QoraHub.Magazin.Modules.Sales;
using QoraHub.Magazin.Modules.Shifts;

namespace QoraHub.Magazin.Tests;

/// <summary>Stage 1: quantities in thousandths and the money of a receipt.</summary>
public class QtyTests
{
    [Theory]
    [InlineData("1", ProductUnit.Piece, 1000)]
    [InlineData("12", ProductUnit.Piece, 12000)]
    [InlineData("0,35", ProductUnit.Kilogram, 350)]
    [InlineData("0.350", ProductUnit.Kilogram, 350)]
    [InlineData("1 250,5", ProductUnit.Liter, 1250500)]
    [InlineData("350г", ProductUnit.Kilogram, 350)]
    [InlineData("350 g", ProductUnit.Kilogram, 350)]
    [InlineData("1,5 кг", ProductUnit.Kilogram, 1500)]
    [InlineData("500мл", ProductUnit.Liter, 500)]
    [InlineData("2 л", ProductUnit.Liter, 2000)]
    [InlineData("3 шт", ProductUnit.Piece, 3000)]
    [InlineData(",5", ProductUnit.Liter, 500)]
    public void Parses(string text, ProductUnit unit, long expected)
    {
        Assert.True(Qty.TryParse(text, unit, out var q));
        Assert.Equal(expected, q);
    }

    [Theory]
    [InlineData("", ProductUnit.Piece)]
    [InlineData("0", ProductUnit.Piece)]
    [InlineData("1,5", ProductUnit.Piece)]
    [InlineData("0,0001", ProductUnit.Kilogram)]
    [InlineData("-1", ProductUnit.Kilogram)]
    [InlineData("1.2.3", ProductUnit.Kilogram)]
    [InlineData("abc", ProductUnit.Kilogram)]
    [InlineData("350г", ProductUnit.Piece)]
    [InlineData("1,5г", ProductUnit.Kilogram)]
    [InlineData("9999999999", ProductUnit.Kilogram)]
    public void Refuses(string text, ProductUnit unit) => Assert.False(Qty.TryParse(text, unit, out _));

    [Fact]
    public void ZeroOnlyWhenAllowed()
    {
        Assert.True(Qty.TryParse("0", ProductUnit.Kilogram, out var q, allowZero: true));
        Assert.Equal(0, q);
    }

    [Theory]
    [InlineData(1000, "1")]
    [InlineData(350, "0,35")]
    [InlineData(1250500, "1250,5")]
    [InlineData(-1500, "-1,5")]
    public void Numbers(long qty, string text) => Assert.Equal(text, Qty.Number(qty));

    [Theory]
    [InlineData(250_000, 350, 87_500)]   // 350 г краски по 250 000 за кг
    [InlineData(18_000, 2000, 36_000)]
    [InlineData(1_001, 500, 501)]        // 500,5 → 501 (половина — вверх)
    [InlineData(999, 1, 1)]              // 0,999 → 1
    [InlineData(3, 1, 0)]                // 0,003 → 0
    public void Amount(long price, long qty, long expected) => Assert.Equal(expected, Qty.Amount(price, qty));

    [Fact]
    public void DiscountAddsUpExactly()
    {
        long[] gross = [36_000, 87_500, 45_000];
        var parts = Qty.SplitDiscount(gross, 1_500);
        Assert.Equal(1_500, parts.Sum());
        Assert.Equal([320, 779, 401], parts);
    }

    [Fact]
    public void DiscountNeverMoreThanLine()
    {
        long[] gross = [1, 1, 1];
        Assert.Equal([1, 1, 1], Qty.SplitDiscount(gross, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => Qty.SplitDiscount(gross, 4));
    }

    [Fact]
    public void ReturnsOfALineAddUpToWhatWasPaid()
    {
        // 3 шт за 10 000 (после скидки): возвращают по одной — 3 333 + 3 333 + 3 334
        var a = Qty.ReturnShare(10_000, 3000, 0, 0, 1000);
        var b = Qty.ReturnShare(10_000, 3000, 1000, a, 1000);
        var c = Qty.ReturnShare(10_000, 3000, 2000, a + b, 1000);
        Assert.Equal(10_000, a + b + c);
        Assert.Throws<ArgumentOutOfRangeException>(() => Qty.ReturnShare(10_000, 3000, 3000, 10_000, 1000));
    }

    [Fact]
    public void Percent() => Assert.Equal(16_850, Qty.Percent(168_500, 10m));

    [Fact]
    public void ShiftTotalsCountSalesAndReturns()
    {
        var at = DateTimeOffset.UnixEpoch;
        LedgerFact F(LedgerType t, PaymentMethod m, long till) => new(t, m, till, null, at, null, null, null);
        var t = ShiftTotals.From([
            F(LedgerType.Sale, PaymentMethod.Cash, 100_000),
            F(LedgerType.Sale, PaymentMethod.Card, 50_000),
            F(LedgerType.SaleReturn, PaymentMethod.Cash, -20_000),
            F(LedgerType.Expense, PaymentMethod.Cash, -5_000),
        ]);
        Assert.Equal(130_000, t.Revenue);
        Assert.Equal(75_000, t.NetCash);
        Assert.Equal(50_000, t.NetCard);
        Assert.Equal(20_000, t.Returns);
    }

    [Fact]
    public void ExcelUnits()
    {
        Assert.Equal(ProductUnit.Piece, ProductExcelService.ParseUnit(""));
        Assert.Equal(ProductUnit.Piece, ProductExcelService.ParseUnit("шт."));
        Assert.Equal(ProductUnit.Kilogram, ProductExcelService.ParseUnit("КГ"));
        Assert.Equal(ProductUnit.Liter, ProductExcelService.ParseUnit("litr"));
        Assert.Null(ProductExcelService.ParseUnit("ящик"));
    }
}

public class UpdateVersionTests
{
    [Theory]
    [InlineData("0.3.0", "0.2.0", true)]
    [InlineData("0.10.0", "0.9.1", true)]
    [InlineData("0.2.0", "0.2.0", false)]
    [InlineData("0.1.9", "0.2.0", false)]
    [InlineData("bad", "0.2.0", false)]
    public void Newer(string latest, string current, bool expected) =>
        Assert.Equal(expected, QoraHub.Magazin.Modules.Clubs.UpdateService.IsNewer(latest, current));
}
