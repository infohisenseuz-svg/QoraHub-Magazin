using System.Globalization;
using QoraHub.Contracts;
using QoraHub.Magazin.Components;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Infrastructure.Backups;
using QoraHub.Magazin.Modules.Clubs;
using QoraHub.Magazin.Modules.Staff;
using QoraHub.Magazin.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

try
{
    // As a Windows service the working folder is C:\Windows\System32 — the app files (wwwroot) are next to the exe.
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
        Args = args,
        ContentRootPath = Microsoft.Extensions.Hosting.WindowsServices.WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : null,
    });

    builder.Host.UseWindowsService();
    // A background job that fails is logged and stops alone; the till keeps working.
    builder.Services.Configure<HostOptions>(o => o.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);

    var logDir = builder.Configuration["Magazin:LogDirectory"]
                 ?? (OperatingSystem.IsWindows() ? @"C:\ProgramData\QoraHubMagazin\logs" : Path.Combine(AppContext.BaseDirectory, "logs"));
    var errorJournal = new ErrorJournal(TimeProvider.System);
    builder.Services.AddSingleton(errorJournal);
    builder.Host.UseSerilog((ctx, lc) => lc
        .ReadFrom.Configuration(ctx.Configuration)
        .WriteTo.Sink(new ErrorJournalSink(errorJournal, "magazin"), Serilog.Events.LogEventLevel.Error)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Component", "Magazin")
        .WriteTo.Console()
        .WriteTo.File(Path.Combine(logDir, "magazin-.log"), rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30, fileSizeLimitBytes: LogLimits.FileBytes, rollOnFileSizeLimit: true,
            outputTemplate: "{Timestamp:yyyy-MM-ddTHH:mm:ss.fffZ} [{Level:u3}] {Component} {TraceId} {SourceContext}: {Message:lj}{NewLine}{Exception}"));

    var connectionString = builder.Configuration.GetConnectionString("Magazin");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException(
            "ConnectionStrings:Magazin is not configured. Set it with: dotnet user-secrets set \"ConnectionStrings:Magazin\" \"Host=localhost;Database=qorahub_magazin;Username=postgres;Password=...\"");

    // The admin UI listens only on this PC (localhost). Phone and network access come in a later stage.
    var adminPort = builder.Configuration.GetValue("Magazin:AdminPort", 5090);
    var dataDir = ServerPaths.DataDirectory(builder.Configuration);
    builder.WebHost.ConfigureKestrel(k => k.ListenLocalhost(adminPort));

    builder.Services.AddQoraHubCore(connectionString);
    builder.Services.AddHostedService<MaintenanceJob>();
    builder.Services.AddSingleton<QoraHub.Magazin.Modules.TelegramSender>();
    builder.Services.AddHostedService(sp => sp.GetRequiredService<QoraHub.Magazin.Modules.TelegramSender>());
    builder.Services.AddHostedService<QoraHub.Magazin.Modules.NoticeWatchJob>();
    // Keys that encrypt the login cookies survive restarts and updates.
    builder.Services.AddDataProtection().SetApplicationName("QoraHub.Magazin")
        .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDir, "keys")));
    builder.Services.AddLocalization(o => o.ResourcesPath = "Resources");

    builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie(o =>
        {
            o.LoginPath = "/login";
            o.AccessDeniedPath = "/";
            o.Cookie.Name = "QoraHubMagazin.Auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.ExpireTimeSpan = TimeSpan.FromHours(14);
            o.SlidingExpiration = true;
        });
    builder.Services.AddAuthorization();
    builder.Services.AddCascadingAuthenticationState();
    builder.Services.AddScoped<AuthenticationStateProvider, RevalidatingAuthStateProvider>();
    builder.Services.AddScoped<IActorIdentityAccessor, AuthStateIdentityAccessor>();

    builder.Services.AddRazorComponents().AddInteractiveServerComponents();

    var app = builder.Build();

    // Migrations on start; a backup is taken first when the DB already has data (DATABASE.md).
    await MigrationRunner.MigrateAsync(app.Services, connectionString, app.Configuration, Log.Logger);

    app.UseSerilogRequestLogging();

    // No MIME sniffing, no framing of the admin UI, no referrer leaks.
    app.Use(async (ctx, next) =>
    {
        var h = ctx.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        h["Referrer-Policy"] = "no-referrer";
        await next();
    });

    // API errors → { code, message, traceId }.
    app.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
    {
        var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
        var traceId = System.Diagnostics.Activity.Current?.TraceId.ToString() ?? ctx.TraceIdentifier;
        if (!ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.Redirect("/error?traceId=" + traceId);
            return;
        }
        var (status, error) = ex is DomainException de
            ? (de.HttpStatus, new ApiError(de.Code, de.Message, traceId))
            : (StatusCodes.Status500InternalServerError, new ApiError(ErrorCodes.Internal, "Internal error", traceId));
        ctx.Response.StatusCode = status;
        await ctx.Response.WriteAsJsonAsync(error);
    }));

    var cultures = new[] { new CultureInfo("ru"), new CultureInfo("uz") };
    app.UseRequestLocalization(new RequestLocalizationOptions
    {
        DefaultRequestCulture = new RequestCulture("ru"),
        SupportedCultures = cultures,
        SupportedUICultures = cultures,
    });

    // First run: everything goes to the setup wizard until a store exists.
    app.Use(async (ctx, next) =>
    {
        var path = ctx.Request.Path;
        var passthrough = path.StartsWithSegments("/setup") || path.StartsWithSegments("/_framework")
            || path.StartsWithSegments("/_blazor") || path.StartsWithSegments("/api")
            || Path.HasExtension(path);
        if (!passthrough && await ctx.RequestServices.GetRequiredService<SetupService>().IsSetupRequiredAsync())
        {
            ctx.Response.Redirect("/setup");
            return;
        }
        await next();
    });

    app.UseAuthentication();
    app.UseAuthorization();
    app.UseAntiforgery();

    app.MapStaticAssets();

    app.MapGet("/api/v1/health", () => Results.Ok(new { status = "ok", version = typeof(Program).Assembly.GetName().Version?.ToString() }));

    // Language switch (RU / O‘zbekcha): remembered in a cookie for a year, then back to the page (local paths only).
    app.MapGet("/culture", (string c, string? r, HttpContext ctx) =>
    {
        var culture = c is "uz" ? "uz" : "ru";
        ctx.Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true });
        var back = "/" + (r ?? "").TrimStart('/');
        return Results.LocalRedirect(back.StartsWith("//") || back.Contains('\\') ? "/" : back);
    });

    app.MapPost("/logout", async (HttpContext ctx) =>
    {
        await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect("/login");
    });

    app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "QoraHub.Magazin terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program;
