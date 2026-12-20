using QoraHub.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace QoraHub.Magazin.Infrastructure;

public static class DbErrors
{
    /// <summary>DB constraint name → business error. Invariants live in the DB, messages in the UI.</summary>
    private static readonly Dictionary<string, string> ConstraintCodes = new()
    {
        ["IX_Sessions_Place_Active"] = ErrorCodes.PlaceBusy,
        ["IX_Sessions_Client_Active"] = ErrorCodes.ClientHasActiveSession,
        ["IX_Shifts_Club_Open"] = ErrorCodes.ShiftAlreadyOpen,
        ["IX_Clients_Club_Phone"] = ErrorCodes.PhoneTaken,
        ["IX_GamePlaces_Club_Name"] = ErrorCodes.PlaceNameTaken,
        ["IX_Zones_Club_Name"] = ErrorCodes.NameTaken,
        ["IX_Tariffs_Club_Name"] = ErrorCodes.NameTaken,
        ["IX_ExpenseCategories_Club_Name"] = ErrorCodes.NameTaken,
        ["IX_Roles_ClubId_Name"] = ErrorCodes.RoleNameTaken,
        ["CK_Clients_Balance"] = ErrorCodes.InsufficientBalance,
        ["IX_Ledger_Charge_Once"] = ErrorCodes.AlreadyProcessed,
        ["IX_Ledger_Reversal_Once"] = ErrorCodes.AlreadyProcessed,
        ["IX_Debts_SessionItem"] = ErrorCodes.AlreadyProcessed,
        ["CK_Clients_BonusBalance"] = ErrorCodes.InsufficientBonus,
        ["IX_Ledger_ShopSale_Once"] = ErrorCodes.AlreadyProcessed,
        ["IX_Products_Club_Name"] = ErrorCodes.NameTaken,
        ["IX_ProductBarcodes_Club_Code"] = ErrorCodes.ConcurrencyConflict, // R-SHOP-BARCODE: two people saved one code at once
        ["IX_Games_Club_Name"] = ErrorCodes.NameTaken,
        ["CK_Products_Stock"] = ErrorCodes.ConcurrencyConflict,
        ["EX_Bookings_NoOverlap"] = ErrorCodes.BookingOverlap,
    };

    /// <summary>Optimistic concurrency (xmin) or Serializable conflict / deadlock.</summary>
    public static bool IsConcurrency(Exception ex) =>
        ex is DbUpdateConcurrencyException
        || Find(ex) is { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected };

    public static bool IsUniqueViolation(Exception ex, string? constraint = null) =>
        Find(ex) is { SqlState: PostgresErrorCodes.UniqueViolation } pg
        && (constraint is null || pg.ConstraintName == constraint);

    public static DomainException? MapConstraint(Exception ex) =>
        Find(ex) is { ConstraintName: { } name } && ConstraintCodes.TryGetValue(name, out var code)
            ? new DomainException(code)
            : null;

    private static PostgresException? Find(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
            if (ex is PostgresException pg) return pg;
        return null;
    }
}
