using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Clubs;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace QoraHub.Magazin.Modules.Reports;

public sealed record ExportFile(string Name, byte[] Bytes)
{
    public string Base64 => Convert.ToBase64String(Bytes);
}

/// <summary>«Скачать Excel». Every export checks the same permission as the page it is on; the numbers are the page's numbers.
/// Sales, stock and period reports are added in stage 5.</summary>
public sealed class ExportService(IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, PayrollService payroll, TimeProvider time,
    IStringLocalizer<SharedResource> L)
{
    private string T(string key) => L[key].Value;

    /// <summary>The store's business day now (for the month shown first).</summary>
    public async Task<DateOnly> TodayAsync()
    {
        await actors.RequireAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var club = await db.Clubs.AsNoTracking().SingleAsync();
        return ClubClock.BusinessDayOf(time.GetUtcNow(), club.BusinessDayCutoff, ClubClock.Zone(club.TimeZone));
    }

    public async Task<ExportFile> PayrollAsync(DateOnly month)
    {
        var rows = await payroll.MonthAsync(month);
        var book = new ExcelBook().Sheet(T("Pay.Title"),
            [T("Export.Employee"), T("Pay.Shifts"), T("Export.Hours"), T("Pay.ForHours"), T("Pay.ForShifts"), T("Pay.ForShop"),
             T("Pay.Shortage"), T("Pay.Adjustments"), T("Pay.Total"), T("Pay.Paid"), T("Pay.Left")],
            rows.Select(r => (IReadOnlyList<object?>)[r.Name, r.Shifts, r.Hours, r.ForHours, r.ForShifts, r.ForShop,
                -r.Shortage, r.Adjustments, r.Total, r.Paid, r.Left]));
        return new ExportFile($"QoraHub-Magazin-pay-{month:yyyy-MM}.xlsx", book.ToBytes());
    }
}
