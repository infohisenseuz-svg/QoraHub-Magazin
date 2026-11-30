using QoraHub.Magazin.Infrastructure;

namespace QoraHub.Magazin.Modules.Clubs;

public sealed class Club : IClubOwned
{
    public Guid Id { get; set; }
    Guid IClubOwned.ClubId => Id;
    public string Name { get; set; } = "";
    /// <summary>IANA time zone id, e.g. Asia/Tashkent (R-TIME-1).</summary>
    public string TimeZone { get; set; } = "Asia/Tashkent";
    /// <summary>Business day starts at this local time (R-DAY-1).</summary>
    public TimeOnly BusinessDayCutoff { get; set; } = new(6, 0);
    public string Currency { get; set; } = "UZS";
    public string SettingsJson { get; set; } = "{}";
    public DateTimeOffset CreatedAt { get; set; }
    public uint Version { get; set; }
}
