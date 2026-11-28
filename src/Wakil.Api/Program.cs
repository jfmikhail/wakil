using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Wakil.Application.Features.Auth;
using Wakil.Application.Features.Dashboard;
using Wakil.Application.Features.Files;
using Wakil.Application.Features.Public;
using Wakil.Application.Features.Settings;
using Wakil.Application.Features.Slots;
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

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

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
    await using var stream = file.OpenReadStream();
    var result = await med.Send(new UploadDocumentCommand(TenantId(ctx)!.Value, file.FileName, stream));
    return result.Success ? Results.Ok(result) : Results.BadRequest(new { error = result.Error });
}).DisableAntiforgery();
files.MapDelete("/{id:guid}", async (Guid id, HttpContext ctx, IMediator med) =>
    await med.Send(new DeleteDocumentCommand(TenantId(ctx)!.Value, id)) ? Results.Ok() : Results.NotFound());

var slots = app.MapGroup("/api/slots").RequireAuthorization();
slots.MapGet("/", async (HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new ListSlotsQuery(TenantId(ctx)!.Value))));
slots.MapPost("/", async (AddSlotRequest req, HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new AddSlotCommand(TenantId(ctx)!.Value, req.StartsAt, req.Label))));
slots.MapDelete("/{id:guid}", async (Guid id, HttpContext ctx, IMediator med) =>
    await med.Send(new DeleteSlotCommand(TenantId(ctx)!.Value, id)) ? Results.Ok() : Results.NotFound());

app.MapGet("/api/conversations", async (HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new ListConversationsQuery(TenantId(ctx)!.Value)))).RequireAuthorization();
app.MapGet("/api/conversations/{id:guid}/messages", async (Guid id, HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new GetConversationQuery(TenantId(ctx)!.Value, id)))).RequireAuthorization();
app.MapGet("/api/bookings", async (HttpContext ctx, IMediator med) =>
    Results.Ok(await med.Send(new ListBookingsQuery(TenantId(ctx)!.Value)))).RequireAuthorization();

app.MapGet("/api/settings", async (HttpContext ctx, IMediator med) =>
{
    var s = await med.Send(new GetSettingsQuery(TenantId(ctx)!.Value));
    return s is null ? Results.NotFound() : Results.Ok(s);
}).RequireAuthorization();
app.MapPut("/api/settings", async (UpdateSettingsRequest req, HttpContext ctx, IMediator med) =>
    await med.Send(new UpdateSettingsCommand(TenantId(ctx)!.Value, req.GeminiKey, req.WelcomeMessage))
        ? Results.Ok() : Results.NotFound()).RequireAuthorization();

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
public record AddSlotRequest(DateTime StartsAt, string Label);
public record UpdateSettingsRequest(string? GeminiKey, string? WelcomeMessage);
public record ChatRequest(Guid? ConversationId, string Text);
