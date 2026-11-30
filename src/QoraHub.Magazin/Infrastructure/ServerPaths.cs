namespace QoraHub.Magazin.Infrastructure;

/// <summary>Where the server keeps its files (certificate, game covers). Configurable: Magazin:DataDirectory.</summary>
public static class ServerPaths
{
    public static string DataDirectory(IConfiguration config) =>
        config["Magazin:DataDirectory"]
        ?? (OperatingSystem.IsWindows() ? @"C:\ProgramData\QoraHubMagazin" : Path.Combine(AppContext.BaseDirectory, "data"));

    public static string Covers(IConfiguration config) => Path.Combine(DataDirectory(config), "covers");
    public static string ProductImages(IConfiguration config) => Path.Combine(DataDirectory(config), "products");
}
