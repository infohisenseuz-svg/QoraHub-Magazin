using System.Data;
using System.Text.Json;
using QoraHub.Contracts;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Infrastructure;

/// <summary>
/// Runs mutating operations in a transaction with a fresh DbContext per attempt.
/// <list type="bullet">
/// <item>R-IDEM-1: with an OperationId the operation runs at most once; a repeat returns the first result.</item>
/// <item>R-FIN-3: Serializable conflicts / deadlocks / xmin conflicts are retried (up to 5 attempts).</item>
/// <item>Known unique/exclusion constraint violations become <see cref="DomainException"/> (see <see cref="DbErrors"/>).</item>
/// </list>
/// The operation must only change the given DbContext (no SaveChanges needed; allowed if it must read generated state).
/// </summary>
public sealed class IdempotencyService(IDbContextFactory<QoraHubDbContext> dbf, TimeProvider time, ILogger<IdempotencyService> log)
{
    /// <summary>Load test 2026-10-03: 50 PCs signing in at the same moment (the club opens) ran out of 5 quick tries
    /// (Serializable reads of the same tables) — 8 tries with a wider random pause spread them out (worst case ≈ 2 s).</summary>
    private const int MaxAttempts = 8;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <param name="request">Audit 2026-10-03: what was asked. The same OperationId with different inputs (the admin changed the
    /// amount after a timeout) is refused with <c>operation_reused</c> instead of silently returning the first result.</param>
    public async Task<T> ExecuteAsync<T>(Guid operationId, string kind, Guid clubId,
        Func<QoraHubDbContext, Task<T>> operation, IsolationLevel isolation = IsolationLevel.ReadCommitted, object? request = null)
    {
        if (operationId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationFailed, "OperationId is required");
        return await RunAsync(operationId, kind, clubId, operation, isolation, Hash(request));
    }

    private static string? Hash(object? request) => request is null ? null
        : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request, Json)));

    /// <summary>Transaction + retry without idempotency (system jobs, non-financial edits).</summary>
    public Task<T> TransactionAsync<T>(Func<QoraHubDbContext, Task<T>> operation, IsolationLevel isolation = IsolationLevel.ReadCommitted) =>
        RunAsync(null, "", Guid.Empty, operation, isolation, null);

    private async Task<T> RunAsync<T>(Guid? operationId, string kind, Guid clubId,
        Func<QoraHubDbContext, Task<T>> operation, IsolationLevel isolation, string? requestHash)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await dbf.CreateDbContextAsync();
            if (operationId is { } opId && await FindAsync(db, opId) is { } done)
                return Replay<T>(done, kind, clubId, requestHash);

            await using var tx = await db.Database.BeginTransactionAsync(isolation);
            try
            {
                var result = await operation(db);
                if (operationId is { } id)
                {
                    db.ProcessedOperations.Add(new ProcessedOperation
                    {
                        OperationId = id,
                        ClubId = clubId,
                        Kind = kind,
                        ResultJson = JsonSerializer.Serialize(result, Json),
                        CreatedAt = time.GetUtcNow(),
                        RequestHash = requestHash,
                    });
                }
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                return result;
            }
            catch (Exception ex) when (operationId is not null && (DbErrors.IsUniqueViolation(ex, "PK_ProcessedOperations")
                                                                  || DbErrors.IsUniqueViolation(ex, "IX_SessionItems_OperationId")
                                                                  || DbErrors.IsUniqueViolation(ex, "IX_Sales_OperationId")
                                                                  || DbErrors.IsUniqueViolation(ex, "IX_SaleReturns_OperationId")))
            {
                // A concurrent duplicate committed first: return its result (audit 2026-10-03: also when the item's index
                // was hit before the processed-operation key).
                await using var db2 = await dbf.CreateDbContextAsync();
                var winner = await FindAsync(db2, operationId.Value) ?? throw new DomainException(ErrorCodes.AlreadyProcessed);
                return Replay<T>(winner, kind, clubId, requestHash);
            }
            catch (Exception ex) when (DbErrors.IsConcurrency(ex))
            {
                if (attempt >= MaxAttempts) throw new DomainException(ErrorCodes.ConcurrencyConflict);
                log.LogInformation("Concurrency conflict on {Kind}, retry {Attempt}", kind, attempt);
                await Task.Delay(Random.Shared.Next(10, 60) * attempt);
            }
            catch (Exception ex) when (DbErrors.MapConstraint(ex) is { } domain)
            {
                throw domain;
            }
        }
    }

    private static Task<ProcessedOperation?> FindAsync(QoraHubDbContext db, Guid operationId) =>
        db.ProcessedOperations.AsNoTracking().FirstOrDefaultAsync(x => x.OperationId == operationId);

    private static T Replay<T>(ProcessedOperation op, string kind, Guid clubId, string? requestHash)
    {
        if (op.Kind != kind || op.ClubId != clubId)
            throw new DomainException(ErrorCodes.ValidationFailed, "OperationId reused for a different operation");
        if (requestHash is not null && op.RequestHash is not null && op.RequestHash != requestHash)
            throw new DomainException(ErrorCodes.OperationReused);
        return JsonSerializer.Deserialize<T>(op.ResultJson, Json)!;
    }
}
