using QoraHub.Magazin.Infrastructure;

namespace QoraHub.Magazin.Modules.Shifts;

/// <summary>One open shift per club at a time (R-SHIFT-1). Totals come from the ledger, not from this row.</summary>
public sealed class Shift : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public DateTimeOffset OpenedAt { get; set; }
    public Guid OpenedBy { get; set; }
    public long OpeningCash { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public long? ExpectedCash { get; set; }
    public long? CountedCash { get; set; }
    public long? CashDifference { get; set; }
    public string? Comment { get; set; }
    /// <summary>R-ADMIN-EASY-6 (0.93): «Записка следующей смене», written at closing (≤500 chars).</summary>
    public string? HandoverNote { get; set; }
    public uint Version { get; set; }
}
