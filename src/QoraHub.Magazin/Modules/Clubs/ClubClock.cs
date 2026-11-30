namespace QoraHub.Magazin.Modules.Clubs;

/// <summary>
/// Club-local time rules (R-TIME-1, R-DAY-1, R-TAR-1). All inputs/outputs in UTC except explicit local values.
/// </summary>
public static class ClubClock
{
    public static TimeZoneInfo Zone(string timeZoneId) => TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

    public static DateTime ToLocal(DateTimeOffset utc, TimeZoneInfo tz) => TimeZoneInfo.ConvertTimeFromUtc(utc.UtcDateTime, tz);

    public static DateTimeOffset FromLocal(DateTime local, TimeZoneInfo tz) =>
        new(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), tz), TimeSpan.Zero);

    /// <summary>Business day containing the instant: a day starts at the cutoff (e.g. 06:00) local time.</summary>
    public static DateOnly BusinessDayOf(DateTimeOffset utc, TimeOnly cutoff, TimeZoneInfo tz)
    {
        var local = ToLocal(utc, tz);
        var date = DateOnly.FromDateTime(local);
        return TimeOnly.FromDateTime(local) < cutoff ? date.AddDays(-1) : date;
    }

    /// <summary>[start, end) in UTC of a business day.</summary>
    public static (DateTimeOffset Start, DateTimeOffset End) BusinessDayRange(DateOnly day, TimeOnly cutoff, TimeZoneInfo tz)
    {
        var start = FromLocal(day.ToDateTime(cutoff), tz);
        var end = FromLocal(day.AddDays(1).ToDateTime(cutoff), tz);
        return (start, end);
    }

    /// <summary>
    /// Time-window tariff at a given instant: whether it can be bought now and when it ends (UTC).
    /// Supports windows crossing midnight (22:00–08:00).
    /// </summary>
    public static (bool Inside, DateTimeOffset EndsAt) Window(DateTimeOffset nowUtc, TimeOnly start, TimeOnly end, TimeZoneInfo tz)
    {
        var local = ToLocal(nowUtc, tz);
        var date = DateOnly.FromDateTime(local);
        var t = TimeOnly.FromDateTime(local);

        if (start < end)
            return (t >= start && t < end, FromLocal(date.ToDateTime(end), tz));

        // Crosses midnight.
        if (t >= start) return (true, FromLocal(date.AddDays(1).ToDateTime(end), tz));
        if (t < end) return (true, FromLocal(date.ToDateTime(end), tz));
        return (false, FromLocal(date.AddDays(1).ToDateTime(end), tz));
    }
}
