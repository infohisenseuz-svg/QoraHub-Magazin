using QoraHub.Magazin.Modules.Clubs;
using QoraHub.Magazin.Modules.Finance;
using QoraHub.Magazin.Modules.Shifts;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace QoraHub.Magazin.Infrastructure;

public static class ServiceRegistration
{
    /// <summary>Domain + data services. Shared by the web host and the tests.</summary>
    public static IServiceCollection AddQoraHubCore(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton(TimeProvider.System);
        services.TryAddSingleton(sp => new QoraHub.Contracts.ErrorJournal(sp.GetRequiredService<TimeProvider>()));
        services.AddLocalization(o => o.ResourcesPath = "Resources"); // 0.26: exports and bot texts use the same RU/UZ texts
        services.AddScoped<TenantContext>();
        services.AddDbContextFactory<QoraHubDbContext>(
            o => o.UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable("__EFMigrationsHistory")),
            ServiceLifetime.Scoped);

        services.AddSingleton<AuditService>();
        services.AddSingleton(sp => new Backups.SystemHealth { StartedAt = sp.GetRequiredService<TimeProvider>().GetUtcNow() });
        services.AddSingleton<Backups.BackupService>();
        services.AddScoped<IdempotencyService>();
        services.AddSingleton<SetupState>();
        services.AddScoped<SetupService>();

        services.AddScoped<ActorService>();
        services.AddScoped<StaffAuthService>();
        services.AddScoped<EmployeeService>();
        services.AddScoped<RoleService>();
        services.AddScoped<ClubSettingsService>();
        services.AddScoped<UpdateService>();
        services.AddHttpClient(UpdateService.HttpName, c =>
        {
            c.Timeout = TimeSpan.FromMinutes(10);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("QoraHubMagazin-Updater");
        });
        services.AddScoped<TelegramSettingsService>();
        services.AddScoped<ShiftService>();
        services.AddScoped<Components.Shared.ShiftGate>(); // R-SIMPLE-3/5
        services.AddScoped<FinanceService>();
        services.AddScoped<Modules.Sales.ProductService>();
        services.AddScoped<Modules.Sales.SaleService>();
        services.AddScoped<Modules.Sales.ProductExcelService>();
        services.AddScoped<Modules.Staff.ThemeService>();
        services.AddDataProtection();
        services.AddScoped<Modules.Staff.PayrollService>();
        services.AddScoped<Modules.Reports.ExportService>();
        services.AddSingleton<Modules.NoticeQueue>();
        services.TryAddSingleton<Modules.INoticeSink>(sp => sp.GetRequiredService<Modules.NoticeQueue>());
        services.TryAddSingleton<Modules.TelegramApi>();
        services.AddScoped<Modules.TelegramBackup>();
        services.AddSingleton<Modules.TelegramTopics>(); // R-TG-TOPICS (0.37)
        return services;
    }
}
