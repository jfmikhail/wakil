using System.Text.Json;
using Microsoft.Extensions.Logging;
using WebPush;
using Wakil.Application.Common.Interfaces;
using Wakil.Domain.Entities;
using Wakil.Infrastructure.Persistence;

namespace Wakil.Infrastructure.Services;

// Web push for handoffs: the owner's browser/phone gets the question with a link.
// Silently does nothing when no device subscribed or the push service rejects it;
// the dashboard flag is the guaranteed record.
public class HandoffNotifier : IHandoffNotifier
{
    private readonly AppDbContext _db;
    private readonly ILogger<HandoffNotifier> _log;

    public HandoffNotifier(AppDbContext db, ILogger<HandoffNotifier> log)
    {
        _db = db;
        _log = log;
    }

    public async Task NotifyAsync(Tenant tenant, Conversation conv, string question, CancellationToken ct = default)
    {
        var subs = _db.PushSubscriptions.Where(s => s.TenantId == tenant.Id).ToList();
        if (subs.Count == 0) return;
        if (string.IsNullOrWhiteSpace(VapidKeys.PublicKey) || string.IsNullOrWhiteSpace(VapidKeys.PrivateKey)) return;

        var payload = JsonSerializer.Serialize(new
        {
            title = $"{tenant.Name}: عميل محتاج رد",
            body = question + (string.IsNullOrWhiteSpace(conv.CustomerPhone) ? "" : $" — {conv.CustomerPhone}"),
            url = $"/dashboard?conv={conv.Id}"
        });

        var client = new WebPushClient();
        var vapid = new VapidDetails("mailto:owner@wakil.app", VapidKeys.PublicKey, VapidKeys.PrivateKey);

        foreach (var s in subs)
        {
            try
            {
                await client.SendNotificationAsync(
                    new WebPush.PushSubscription(s.Endpoint, s.P256dh, s.Auth), payload, vapid);
            }
            catch (WebPushException ex) when (ex.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Gone)
            {
                _db.PushSubscriptions.Remove(s);   // the browser dropped it
                _log.LogInformation("[handoff] push subscription gone, removed");
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "[handoff] push failed (ignored)");
            }
        }
        try { await _db.SaveChangesAsync(ct); } catch { /* never fail the turn */ }
    }
}

// VAPID identity for web push, generated once and kept in the database.
public static class VapidKeys
{
    public static string PublicKey = "";
    public static string PrivateKey = "";
}
