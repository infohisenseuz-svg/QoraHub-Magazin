using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;

namespace QoraHub.Magazin.Modules.Clients;

public static class PhoneNumber
{
    /// <summary>
    /// Uzbekistan numbers → +998XXXXXXXXX. Accepts "90 123 45 67", "901234567", "998901234567", "+998 (90) 123-45-67".
    /// </summary>
    public static string Normalize(string? input)
    {
        var digits = new string((input ?? "").Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 9) digits = "998" + digits;
        if (digits.Length != 12 || !digits.StartsWith("998")) throw new DomainException(ErrorCodes.PhoneInvalid);
        return "+" + digits;
    }

    public static bool TryNormalize(string? input, out string phone)
    {
        try { phone = Normalize(input); return true; }
        catch (DomainException) { phone = ""; return false; }
    }
}
