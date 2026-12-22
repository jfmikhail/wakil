using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Wakil.Application.Services;
using Wakil.Application.Features.Auth;
using Wakil.Application.Features.Dashboard;
using Wakil.Application.Features.Files;
using Wakil.Application.Features.Public;
using Wakil.Application.Features.Services;
using Wakil.Application.Features.Settings;
using Wakil.Application.Features.Slots;
using Wakil.Application.Features.WhatsApp;
using Wakil.Infrastructure;
using Wakil.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(RegisterCommand).Assembly));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "wakil";
        o.ExpireTimeSpan = TimeSpan.FromDays(14);
        o.SlidingExpiration = true;
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// The clinic's clock: customer-facing messages print slot times in clinic wall-clock time.
AgentBrain.ClinicTimeZone = AgentBrain.ResolveClinicTimeZone(app.Configuration["Clinic:TimeZone"]);

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

    // EnsureCreated does not evolve an existing database, so add the WhatsApp columns
    // idempotently on Postgres. (A real deployment would use EF migrations.)
    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Tenants\" ADD COLUMN IF NOT EXISTS \"WhatsAppPhoneNumberId\" text NULL");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Tenants\" ADD COLUMN IF NOT EXISTS \"WhatsAppApiKey\" text NULL");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Tenants\" ADD COLUMN IF NOT EXISTS \"GeminiLastError\" text NULL");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Tenants\" ADD COLUMN IF NOT EXISTS \"GeminiLastErrorAt\" timestamp with time zone NULL");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Tenants\" ADD COLUMN IF NOT EXISTS \"NotificationWhatsAppNumber\" text NULL");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"NeedsAnswer\" boolean NOT NULL DEFAULT false");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"HandedOffQuestion\" text NULL");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"HandedOffAt\" timestamp with time zone NULL");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"CustomerPhone\" text NULL");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"LanguageSet\" boolean NOT NULL DEFAULT false");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS \"PushSubscriptions\" (\"Id\" uuid PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"Endpoint\" text NOT NULL, \"P256dh\" text NOT NULL, \"Auth\" text NOT NULL, \"CreatedAt\" timestamp with time zone NOT NULL DEFAULT now())");
        db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS \"IX_PushSubscriptions_TenantId\" ON \"PushSubscriptions\" (\"TenantId\")");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS \"AppKv\" (\"Key\" text PRIMARY KEY, \"Value\" text NOT NULL)");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"Channel\" text NOT NULL DEFAULT 'web'");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"ExternalContact\" text NULL");
        db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS \"IX_Tenants_WhatsAppPhoneNumberId\" ON \"Tenants\" (\"WhatsAppPhoneNumberId\")");

    // Two-step booking state on the conversation (service -> day -> time).
    db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"BookingStage\" text NULL");
    db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"PendingServiceId\" uuid NULL");
    db.Database.ExecuteSqlRaw("ALTER TABLE \"Conversations\" ADD COLUMN IF NOT EXISTS \"OfferedSlotIds\" text NULL");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS \"Services\" (\"Id\" uuid PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"NameEn\" text NOT NULL DEFAULT '', \"NameAr\" text NOT NULL DEFAULT '', \"PriceEgp\" numeric NOT NULL DEFAULT 0, \"SortOrder\" integer NOT NULL DEFAULT 0, \"CreatedAt\" timestamp with time zone NOT NULL DEFAULT now())");
        db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS \"IX_Services_TenantId\" ON \"Services\" (\"TenantId\")");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Slots\" ADD COLUMN IF NOT EXISTS \"LabelEn\" text NULL");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Slots\" ADD COLUMN IF NOT EXISTS \"LabelAr\" text NULL");
        db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS \"IX_Conversations_Tenant_Channel_Contact\" ON \"Conversations\" (\"TenantId\", \"Channel\", \"ExternalContact\")");
    }

    // Web push identity: generated once, kept in AppKv so subscriptions survive restarts.
    var vapidPub = db.AppKv.FirstOrDefault(x => x.Key == "VapidPublic")?.Value;
    var vapidPriv = db.AppKv.FirstOrDefault(x => x.Key == "VapidPrivate")?.Value;
    if (string.IsNullOrWhiteSpace(vapidPub) || string.IsNullOrWhiteSpace(vapidPriv))
    {
        var keys = WebPush.VapidHelper.GenerateVapidKeys();
        vapidPub = keys.PublicKey;
        vapidPriv = keys.PrivateKey;
        db.AppKv.Add(new Wakil.Domain.Entities.AppKv { Key = "VapidPublic", Value = vapidPub });
        db.AppKv.Add(new Wakil.Domain.Entities.AppKv { Key = "VapidPrivate", Value = vapidPriv });
        db.SaveChanges();
        Console.WriteLine("[push] generated VAPID keys");
    }
    Wakil.Infrastructure.Services.VapidKeys.PublicKey = vapidPub!;
    Wakil.Infrastructure.Services.VapidKeys.PrivateKey = vapidPriv!;

    // Demo wiring: make sure the demo business exists, has bookable slots, and is
    // bound to the Kapso WhatsApp number. Idempotent, safe to run on every start.
    var sandboxNumberId = app.Configuration["Kapso:SandboxPhoneNumberId"];
    var demoTenantSlug = app.Configuration["Kapso:DemoTenantSlug"];
    if (!string.IsNullOrWhiteSpace(demoTenantSlug))
    {
        var demo = db.Tenants.FirstOrDefault(t => t.Slug == demoTenantSlug);
        if (demo is null)
        {
            var hasher = scope.ServiceProvider.GetRequiredService<Wakil.Application.Common.Interfaces.IPasswordHasher>();
            demo = new Wakil.Domain.Entities.Tenant
            {
                Name = "Smile Clinic",
                Slug = demoTenantSlug!,
                Type = Wakil.Domain.Entities.BusinessType.Clinic,
                Email = "demo2@smile-clinic.com",
                PasswordHash = hasher.Hash("demo123456"),
                WelcomeMessage = "أهلاً بك في Smile Clinic. اسألني عن الخدمات والأسعار أو احجز ميعاد."
            };
            db.Tenants.Add(demo);
            db.SaveChanges();
            Console.WriteLine($"[demo] seeded tenant {demo.Slug}");
        }

        if (!string.IsNullOrWhiteSpace(sandboxNumberId) && demo.WhatsAppPhoneNumberId != sandboxNumberId)
        {
            demo.WhatsAppPhoneNumberId = sandboxNumberId;
            db.SaveChanges();
            Console.WriteLine($"[demo] bound WhatsApp number {sandboxNumberId} to {demo.Slug}");
        }

        // Backfill bilingual slot labels for slots created before the split.
        var labelMap = new Dictionary<string, string>
        {
            ["تنظيف الأسنان"] = "Dental cleaning",
            ["كشف عام"] = "General checkup",
            ["تبييض الأسنان"] = "Teeth whitening",
            ["حشو العصب"] = "Root canal",
            ["خلع ضرس"] = "Tooth extraction",
            ["حشو الأسنان"] = "Dental filling",
            ["استشارة تقويم"] = "Braces consultation",
            ["كشف أطفال"] = "Child checkup",
            ["أشعة"] = "X-ray"
        };
        foreach (var slot in db.Slots.Where(x => x.TenantId == demo.Id && x.LabelEn == null).ToList())
        {
            slot.LabelAr ??= slot.Label;
            slot.LabelEn = labelMap.TryGetValue(slot.Label, out var en) ? en : slot.Label;
        }
        db.SaveChanges();

        if (!db.Services.Any(s => s.TenantId == demo.Id))
        {
            var catalog = new (string en, string ar, decimal price)[]
            {
                ("Dental cleaning", "تنظيف الأسنان", 600m),
                ("General checkup", "كشف عام", 300m),
                ("Teeth whitening", "تبييض الأسنان", 2500m),
                ("Root canal", "حشو العصب", 1800m),
                ("Tooth extraction", "خلع ضرس", 500m),
                ("Dental filling", "حشو الأسنان", 700m),
                ("Braces consultation", "استشارة تقويم", 250m),
                ("Child checkup", "كشف أطفال", 200m),
                ("X-ray", "أشعة", 150m)
            };
            var order = 0;
            foreach (var (en, ar, price) in catalog)
                db.Services.Add(new Wakil.Domain.Entities.Service
                {
                    TenantId = demo.Id, NameEn = en, NameAr = ar, PriceEgp = price, SortOrder = order++
                });
            db.SaveChanges();
            Console.WriteLine("[demo] seeded service catalog");
        }

        if (!db.Slots.Any(s => s.TenantId == demo.Id))
        {
            var start = DateTime.UtcNow.Date.AddDays(1).AddHours(9);
            db.Slots.Add(new Wakil.Domain.Entities.Slot { TenantId = demo.Id, StartsAt = start, Label = "تنظيف الأسنان", LabelEn = "Dental cleaning", LabelAr = "تنظيف الأسنان" });
            db.Slots.Add(new Wakil.Domain.Entities.Slot { TenantId = demo.Id, StartsAt = start.AddHours(2), Label = "كشف عام", LabelEn = "General checkup", LabelAr = "كشف عام" });
            db.SaveChanges();
            Console.WriteLine("[demo] seeded two slots");
        }
    }
}

// Liveness probe for the keep-alive job: no DB, no auth, fast even on a cold start.
app.MapGet("/health", () => Results.Ok(new { status = "ok", at = DateTime.UtcNow }));

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

Guid? TenantId(HttpContext ctx) =>
    Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

var auth = app.MapGroup("/api/auth");
auth.MapPost("/register", async (RegisterRequest req, IMediator med, HttpContext ctx) =>
{
    var result = await med.Send(new RegisterCommand(req.BusinessName, req.Type, req.Email, req.Password));
    if (!result.Success) return Results.BadRequest(new { error = result.Error });
    await SignIn(ctx, result.TenantId);
    return Results.Ok(new { tenantId = result.TenantId, slug = result.Slug });
});
auth.MapPost("/login", async (LoginRequest req, IMediator med, HttpContext ctx) =>
{
    var tenant = await med.Send(new LoginQuery(req.Email, req.Password));
    if (tenant is null) return Results.Unauthorized();
    await SignIn(ctx, tenant.Id);
    return Results.Ok(new { tenantId = tenant.Id, slug = tenant.Slug, name = tenant.Name });
});
auth.MapPost("/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync();
    return Results.Ok();
});

app.MapGet("/api/me", async (HttpContext ctx, IMediator med) =>
{
    var id = TenantId(ctx);
    if (id is null) return Results.Unauthorized();
    var settings = await med.Send(new GetSettingsQuery(id.Value));
    return settings is null ? Results.Unauthorized() : Results.Ok(settings);
});

var files = app.MapGroup("/api/files").RequireAuthorization();
files.MapGet("/", async (HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new ListDocumentsQuery(TenantId(ctx)!.Value))));
files.MapPost("/", async (HttpContext ctx, IMediator med) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var file = form.Files.GetFile("file");
    if (file is null || file.Length == 0) return Results.BadRequest(new { error = "No file" });
    if (file.Length > 15 * 1024 * 1024)
        return Results.BadRequest(new { error = "This file is larger than 15 MB. Split it into smaller PDFs." });
    await using var stream = file.OpenReadStream();
    var result = await med.Send(new UploadDocumentCommand(TenantId(ctx)!.Value, file.FileName, stream));
    return result.Success ? Results.Ok(result) : Results.BadRequest(new { error = result.Error });
}).DisableAntiforgery();
files.MapDelete("/{id:guid}", async (Guid id, HttpContext ctx, IMediator med) =>
    await med.Send(new DeleteDocumentCommand(TenantId(ctx)!.Value, id)) ? Results.Ok() : Results.NotFound());
files.MapGet("/{id:guid}/chunks", async (Guid id, HttpContext ctx, IMediator med) =>
    await med.Send(new GetDocumentChunksQuery(TenantId(ctx)!.Value, id)) is { } chunks
        ? Results.Ok(chunks) : Results.NotFound());

var slots = app.MapGroup("/api/slots").RequireAuthorization();
slots.MapGet("/", async (HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new ListSlotsQuery(TenantId(ctx)!.Value))));
slots.MapPost("/", async (AddSlotRequest req, HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new AddSlotCommand(TenantId(ctx)!.Value, req.StartsAt, req.Label, req.LabelEn, req.LabelAr))));
slots.MapDelete("/{id:guid}", async (Guid id, HttpContext ctx, IMediator med) =>
{
    var r = await med.Send(new DeleteSlotCommand(TenantId(ctx)!.Value, id));
    return r switch
    {
        Wakil.Application.Features.Slots.DeleteSlotResult.Deleted => Results.Ok(),
        Wakil.Application.Features.Slots.DeleteSlotResult.HasBookings =>
            Results.Conflict(new { error = "Slot has a booking. Cancel the booking first." }),
        _ => Results.NotFound()
    };
});

var services = app.MapGroup("/api/services").RequireAuthorization();
services.MapGet("/", async (HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new ListServicesQuery(TenantId(ctx)!.Value))));
services.MapPost("/", async (AddServiceRequest req, HttpContext ctx, IMediator med) =>
{
    if (req.PriceEgp <= 0) return Results.BadRequest(new { error = "Price must be greater than zero" });
    var dto = await med.Send(new AddServiceCommand(TenantId(ctx)!.Value, req.NameEn, req.NameAr, req.PriceEgp));
    return dto is null ? Results.BadRequest(new { error = "Name and a price above zero are required" }) : Results.Ok(dto);
});
services.MapPut("/{id:guid}", async (Guid id, AddServiceRequest req, HttpContext ctx, IMediator med) =>
{
    if (req.PriceEgp <= 0) return Results.BadRequest(new { error = "Price must be greater than zero" });
    var dto = await med.Send(new UpdateServiceCommand(TenantId(ctx)!.Value, id, req.NameEn, req.NameAr, req.PriceEgp));
    return dto is null ? Results.BadRequest(new { error = "Name and a price above zero are required" }) : Results.Ok(dto);
});
services.MapDelete("/{id:guid}", async (Guid id, HttpContext ctx, IMediator med) =>
    await med.Send(new DeleteServiceCommand(TenantId(ctx)!.Value, id)) ? Results.Ok() : Results.NotFound());

app.MapGet("/api/push/key", () => Results.Ok(new { publicKey = Wakil.Infrastructure.Services.VapidKeys.PublicKey }));

app.MapPost("/api/push/subscribe", async (HttpContext ctx, AppDbContext db, PushSubscribeRequest req) =>
{
    var tenantId = TenantId(ctx)!.Value;
    if (string.IsNullOrWhiteSpace(req.Endpoint) || string.IsNullOrWhiteSpace(req.P256dh) || string.IsNullOrWhiteSpace(req.Auth))
        return Results.BadRequest(new { error = "Bad subscription" });
    var existing = db.PushSubscriptions.FirstOrDefault(s => s.Endpoint == req.Endpoint);
    if (existing is null)
        db.PushSubscriptions.Add(new Wakil.Domain.Entities.PushSubscription
        {
            TenantId = tenantId, Endpoint = req.Endpoint, P256dh = req.P256dh, Auth = req.Auth
        });
    else
    {
        existing.TenantId = tenantId;
        existing.P256dh = req.P256dh;
        existing.Auth = req.Auth;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { subscribed = true });
}).RequireAuthorization();

app.MapGet("/api/conversations", async (HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new ListConversationsQuery(TenantId(ctx)!.Value)))).RequireAuthorization();
app.MapDelete("/api/conversations/{id:guid}", async (Guid id, HttpContext ctx, IMediator med) =>
    await med.Send(new DeleteConversationCommand(TenantId(ctx)!.Value, id)) ? Results.Ok() : Results.NotFound()).RequireAuthorization();
app.MapGet("/api/conversations/{id:guid}/messages", async (Guid id, HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new GetConversationQuery(TenantId(ctx)!.Value, id)))).RequireAuthorization();
app.MapGet("/api/bookings", async (HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new ListBookingsQuery(TenantId(ctx)!.Value)))).RequireAuthorization();
app.MapDelete("/api/bookings/{id:guid}", async (Guid id, HttpContext ctx, IMediator med) =>
    await med.Send(new DeleteBookingCommand(TenantId(ctx)!.Value, id)) ? Results.Ok() : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/settings", async (HttpContext ctx, IMediator med) =>
{
    var s = await med.Send(new GetSettingsQuery(TenantId(ctx)!.Value));
    return s is null ? Results.NotFound() : Results.Ok(s);
}).RequireAuthorization();
app.MapPut("/api/settings", async (UpdateSettingsRequest req, HttpContext ctx, IMediator med) =>
{
    var result = await med.Send(new UpdateSettingsCommand(TenantId(ctx)!.Value, req.GeminiKey, req.WelcomeMessage,
        req.NotificationWhatsAppNumber, req.ClearGeminiKey));
    return result.Saved ? Results.Ok(result) : Results.NotFound();
}).RequireAuthorization();

var pub = app.MapGroup("/api/public");
pub.MapGet("/{slug}", async (string slug, IMediator med) =>
    await med.Send(new GetPublicBusinessQuery(slug)) is { } b ? Results.Ok(b) : Results.NotFound());
pub.MapGet("/{slug}/slots", async (string slug, IMediator med) =>
    Results.Ok(await med.Send(new GetPublicSlotsQuery(slug))));
pub.MapPost("/{slug}/chat", async (string slug, ChatRequest req, IMediator med) =>
{
    if (string.IsNullOrWhiteSpace(req.Text)) return Results.BadRequest(new { error = "Empty message" });
    var reply = await med.Send(new SendCustomerMessageCommand(slug, req.ConversationId, req.Text));
    return reply is null ? Results.NotFound() : Results.Ok(reply);
});


// --- WhatsApp channel: Kapso webhook -------------------------------------
// Kapso posts each WhatsApp event here (X-Webhook-Event: whatsapp.message.received),
// signed with HMAC-SHA256 over the raw body using the webhook secret.
app.MapPost("/api/whatsapp/kapso", async (HttpContext ctx, IMediator med, IConfiguration cfg) =>
{
    using var ms = new MemoryStream();
    await ctx.Request.Body.CopyToAsync(ms);
    var raw = ms.ToArray();

    var secret = cfg["Kapso:WebhookSecret"];
    if (!string.IsNullOrWhiteSpace(secret))
    {
        var sig = ctx.Request.Headers["X-Webhook-Signature"].ToString().Trim().ToLowerInvariant();
        var expected = Convert.ToHexString(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), raw)).ToLowerInvariant();
        if (sig.Length != expected.Length ||
            !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(sig), Encoding.UTF8.GetBytes(expected)))
        {
            return Results.Unauthorized();
        }
    }

    var eventName = ctx.Request.Headers["X-Webhook-Event"].ToString();
    if (eventName.Length > 0 && eventName != "whatsapp.message.received")
        return Results.Ok(new { received = true, handled = 0 });

    using var doc = JsonDocument.Parse(raw);
    var root = doc.RootElement;

    var items = new List<JsonElement>();
    if (root.TryGetProperty("batch", out var batch) && batch.ValueKind == JsonValueKind.True &&
        root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
    {
        items.AddRange(data.EnumerateArray());
    }
    else
    {
        items.Add(root);
    }

    var handled = 0;
    foreach (var item in items)
    {
        if (!item.TryGetProperty("message", out var message)) continue;

        var inbound = message.TryGetProperty("kapso", out var kapso)
                      && kapso.TryGetProperty("direction", out var direction)
                      && direction.GetString() == "inbound";
        if (!inbound) continue;

        var type = message.TryGetProperty("type", out var t) ? t.GetString() : null;
        string? text = null;
        if (type == "text" && message.TryGetProperty("text", out var textNode)
            && textNode.TryGetProperty("body", out var body))
            text = body.GetString();
        else if (type == "button" && message.TryGetProperty("button", out var buttonNode)
                 && buttonNode.TryGetProperty("text", out var buttonText))
            text = buttonText.GetString();
        if (string.IsNullOrWhiteSpace(text)) continue;

        var from = message.TryGetProperty("from", out var fromNode) ? fromNode.GetString() : null;
        var phoneNumberId = item.TryGetProperty("phone_number_id", out var pnid) ? pnid.GetString() : null;
        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(phoneNumberId)) continue;

        string? contactName = null;
        if (item.TryGetProperty("conversation", out var conversation)
            && conversation.TryGetProperty("contact_name", out var cn))
            contactName = cn.GetString();

        var ok = await med.Send(new HandleInboundWhatsAppCommand(phoneNumberId!, from!, contactName, text!));
        if (ok) handled++;
    }

    return Results.Ok(new { received = true, handled });
});

app.MapFallbackToFile("index.html");
app.MapDefaultEndpoints();

app.Run();

static async Task SignIn(HttpContext ctx, Guid tenantId)
{
    var claims = new[] { new Claim(ClaimTypes.NameIdentifier, tenantId.ToString()) };
    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
}

public record RegisterRequest(string BusinessName, string Type, string Email, string Password);
public record LoginRequest(string Email, string Password);
public record AddSlotRequest(DateTime StartsAt, string Label, string? LabelEn, string? LabelAr);
public record UpdateSettingsRequest(string? GeminiKey, string? WelcomeMessage,
    string? NotificationWhatsAppNumber, bool ClearGeminiKey = false);
public record PushSubscribeRequest(string Endpoint, string P256dh, string Auth);
public record ChatRequest(Guid? ConversationId, string Text);
public record AddServiceRequest(string NameEn, string NameAr, decimal PriceEgp);
