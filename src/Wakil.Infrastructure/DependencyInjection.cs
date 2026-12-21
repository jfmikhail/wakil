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
        var pg = config.GetConnectionString("DefaultConnection");

        // Startup diagnostic (no secret): shape of the configured connection string.
        var connKeys = string.Join(",", Environment.GetEnvironmentVariables().Keys.Cast<string>()
            .Where(k => k.Contains("CONN", StringComparison.OrdinalIgnoreCase)));
        Console.WriteLine($"[db] env conn keys=[{connKeys}] len={pg?.Length ?? -1} hex={(pg is null ? "null" : Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(pg[..Math.Min(14, pg.Length)])))}");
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

        services.AddSingleton<IPdfTextExtractor, PdfTextExtractor>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IGeminiClient, GeminiClient>();
        services.AddSingleton<IWhatsAppSender, KapsoWhatsAppSender>();
        services.AddSingleton<IAgentOptions, AgentOptions>();
        services.AddScoped<Wakil.Application.Services.AgentConversation>();

        return services;
    }
}
