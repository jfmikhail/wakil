using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Wakil.Application.Common.Interfaces;

namespace Wakil.Infrastructure.Services;

// Kapso exposes the WhatsApp Cloud API as a proxy: POST /meta/whatsapp/v24.0/{phone_number_id}/messages
// authenticated with the project API key. Each tenant can bring its own Kapso project (own key + number).
public class KapsoWhatsAppSender : IWhatsAppSender
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly string _baseUrl;

    public KapsoWhatsAppSender(IHttpClientFactory httpFactory, IConfiguration config)
    {
        _httpFactory = httpFactory;
        _baseUrl = (config["Kapso:BaseUrl"] ?? "https://api.kapso.ai/meta/whatsapp/v24.0").TrimEnd('/');
    }

    public async Task<bool> SendTextAsync(string phoneNumberId, string apiKey, string to, string text,
        CancellationToken ct = default)
    {
        try
        {
            var http = _httpFactory.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/{phoneNumberId}/messages");
            req.Headers.Add("X-API-Key", apiKey);
            req.Content = JsonContent.Create(new
            {
                messaging_product = "whatsapp",
                to,
                type = "text",
                text = new { body = text }
            });
            using var res = await http.SendAsync(req, ct);
            return res.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}

public class AgentOptions : IAgentOptions
{
    public AgentOptions(IConfiguration config)
    {
        DefaultGeminiKey = config["Gemini:ApiKey"];
        DefaultWhatsAppApiKey = config["Kapso:ApiKey"];
    }

    public string? DefaultGeminiKey { get; }
    public string? DefaultWhatsAppApiKey { get; }
}
