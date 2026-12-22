using MediatR;
using Wakil.Application.Common.Interfaces;
using Wakil.Application.Services;
using Wakil.Domain.Entities;

namespace Wakil.Application.Features.WhatsApp;

// One inbound WhatsApp text message, already normalized by the API layer from the
// Kapso webhook payload. Resolves the tenant by its WhatsApp phone number id,
// runs the same agent turn as the web chat, and sends the reply back over WhatsApp.
public record HandleInboundWhatsAppCommand(string PhoneNumberId, string FromPhone, string? ContactName, string Text)
    : IRequest<bool>;

public class HandleInboundWhatsAppHandler : IRequestHandler<HandleInboundWhatsAppCommand, bool>
{
    private readonly ITenantRepository _tenants;
    private readonly IConversationRepository _conversations;
    private readonly IUnitOfWork _uow;
    private readonly AgentConversation _agent;
    private readonly IWhatsAppSender _sender;
    private readonly IAgentOptions _options;
    private readonly IHandoffNotifier _notifier;

    public HandleInboundWhatsAppHandler(ITenantRepository tenants, IConversationRepository conversations,
        IUnitOfWork uow, AgentConversation agent, IWhatsAppSender sender, IAgentOptions options,
        IHandoffNotifier notifier)
    {
        _notifier = notifier;
        _tenants = tenants;
        _conversations = conversations;
        _uow = uow;
        _agent = agent;
        _sender = sender;
        _options = options;
    }

    public async Task<bool> Handle(HandleInboundWhatsAppCommand cmd, CancellationToken ct)
    {
        var tenant = await _tenants.ByWhatsAppNumber(cmd.PhoneNumberId, ct);
        if (tenant is null) return false;

        var contact = cmd.FromPhone.TrimStart('+');
        var conv = await _conversations.ByContact(tenant.Id, "whatsapp", contact, ct);
        if (conv is null)
        {
            conv = new Conversation
            {
                TenantId = tenant.Id, Channel = "whatsapp", ExternalContact = contact,
                CustomerName = string.IsNullOrWhiteSpace(cmd.ContactName) ? null : cmd.ContactName
            };
            _conversations.Add(conv);
        }
        else if (string.IsNullOrWhiteSpace(conv.CustomerName) && !string.IsNullOrWhiteSpace(cmd.ContactName))
        {
            conv.CustomerName = cmd.ContactName;
        }

        _conversations.AddMessage(new Message { ConversationId = conv.Id, FromCustomer = true, Text = cmd.Text });

        var reply = await _agent.ReplyAsync(tenant, conv, cmd.Text, ct);
        _conversations.AddMessage(new Message { ConversationId = conv.Id, FromCustomer = false, Text = reply });
        await _uow.SaveChangesAsync(ct);

        var apiKey = string.IsNullOrWhiteSpace(tenant.WhatsAppApiKey) ? _options.DefaultWhatsAppApiKey : tenant.WhatsAppApiKey;
        if (!string.IsNullOrWhiteSpace(apiKey))
            await _sender.SendTextAsync(cmd.PhoneNumberId, apiKey!, contact, reply, ct);

        if (conv.NeedsAnswer && conv.HandedOffQuestion == cmd.Text.Trim())
            await _notifier.NotifyAsync(tenant, conv, conv.HandedOffQuestion!, ct);

        return true;
    }
}
