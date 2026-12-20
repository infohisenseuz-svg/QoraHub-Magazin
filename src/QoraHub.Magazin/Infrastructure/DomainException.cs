using QoraHub.Contracts;

namespace QoraHub.Magazin.Infrastructure;

/// <summary>
/// Expected business error. Carries a stable <see cref="ErrorCodes"/> code;
/// UI maps the code to a localized message, API returns it as <see cref="ApiError"/>.
/// </summary>
public sealed class DomainException(string code, string? detail = null) : Exception(detail ?? code)
{
    public string Code { get; } = code;

    /// <summary>Optional values for the localized message (e.g. minutes left).</summary>
    public object[] Args { get; init; } = [];

    public int HttpStatus => Code switch
    {
        ErrorCodes.NotFound => StatusCodes.Status404NotFound,
        ErrorCodes.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorCodes.Forbidden or ErrorCodes.OwnerOnly => StatusCodes.Status403Forbidden,
        ErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
