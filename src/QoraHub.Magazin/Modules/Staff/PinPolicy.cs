using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using Microsoft.AspNetCore.Identity;

namespace QoraHub.Magazin.Modules.Staff;

/// <summary>Employee password rules (R-STAFF-1/2): 4–100 characters (0.56; 6 since 0.53; an old 6-digit PIN is a valid password),
/// PBKDF2 hash, never stored in plain text. The name stays from the PIN days.</summary>
public static class PinPolicy
{
    public const int Length = 4; // R-PASS-4 (0.56, owner 2026-10-29): at least 4 characters
    public const int MaxLength = 100;
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Subject = new();

    public static void EnsureFormat(string? pin)
    {
        if (pin is null || pin.Length < Length || pin.Length > MaxLength || pin.Trim().Length != pin.Length)
            throw new DomainException(ErrorCodes.PinFormat);
    }

    /// <summary>Confirmation is checked on its own: new == confirmation (no other hidden rules).</summary>
    public static void EnsureConfirmation(string newPin, string? confirmation)
    {
        if (!string.Equals(newPin, confirmation, StringComparison.Ordinal))
            throw new DomainException(ErrorCodes.PinConfirmationMismatch);
    }

    public static string Hash(string pin) => Hasher.HashPassword(Subject, pin);

    public static bool Verify(string hash, string? pin) =>
        pin is not null && Hasher.VerifyHashedPassword(Subject, hash, pin) != PasswordVerificationResult.Failed;
}
