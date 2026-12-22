using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wakil.Application.Common.Interfaces;
using Wakil.Infrastructure.Persistence;
using Wakil.Infrastructure.Persistence.Repositories;
using Wakil.Infrastructure.Services;

namespace Wakil.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var pg = NormalizeConnectionString(config.GetConnectionString("DefaultConnection"));
        Console.WriteLine($"[db] using {(string.IsNullOrWhiteSpace(pg) ? "SQLite (dev)" : "PostgreSQL")}");

        services.AddDbContext<AppDbContext>(opt =>
        {
            if (!string.IsNullOrWhiteSpace(pg))
                opt.UseNpgsql(pg);
            else
                opt.UseSqlite("Data Source=wakil.db");
        });

        services.AddHttpClient();

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<ISlotRepository, SlotRepository>();
        services.AddScoped<IConversationRepository, ConversationRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IServiceRepository, ServiceRepository>();

        services.AddSingleton<IPdfTextExtractor, PdfTextExtractor>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IGeminiClient, GeminiClient>();
        services.AddSingleton<IWhatsAppSender, KapsoWhatsAppSender>();
        services.AddScoped<IHandoffNotifier, HandoffNotifier>();
        services.AddSingleton<IAgentOptions, AgentOptions>();
        services.AddScoped<Wakil.Application.Services.AgentConversation>();

        return services;
    }

    // Render (and most hosts) hand out a postgres:// URI; Npgsql wants key=value pairs.
    private static string? NormalizeConnectionString(string? cs)
    {
        if (string.IsNullOrWhiteSpace(cs)) return cs;
        if (!cs.StartsWith("postgres://") && !cs.StartsWith("postgresql://")) return cs;

        var uri = new Uri(cs);
        var userInfo = uri.UserInfo.Split(':', 2);
        var database = uri.AbsolutePath.TrimStart('/');
        var port = uri.Port > 0 ? uri.Port : 5432;
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";

        return $"Host={uri.Host};Port={port};Database={database};Username={userInfo[0]};Password={password};SSL Mode=Prefer;Trust Server Certificate=true";
    }
}
