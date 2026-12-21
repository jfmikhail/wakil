using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wakil.Application.Common.Interfaces;

namespace Wakil.Infrastructure.Services;

public class GeminiClient : IGeminiClient
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<GeminiClient> _log;
    private readonly string _model;

    public GeminiClient(IHttpClientFactory httpFactory, IConfiguration config, ILogger<GeminiClient> log)
    {
        _httpFactory = httpFactory;
        _log = log;
        // Google retires model names; keep this overridable without a rebuild.
        _model = config["Gemini:Model"] ?? "gemini-flash-lite-latest";
    }

    public async Task<GeminiResult> GenerateAsync(string apiKey, string systemPrompt, string userPrompt,
        CancellationToken ct = default)
    {
        // Never log the URL: it carries the key.
        try
        {
            var http = _httpFactory.CreateClient();
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent?key={apiKey}";
            var payload = new
            {
                system_instruction = new { parts = new[] { new { text = systemPrompt } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = userPrompt } } } },
                // Thinking models spend tokens on reasoning first; disable thinking and give room
                // for a short spoken-style answer, or the text comes back empty.
                generationConfig = new { temperature = 0.3, maxOutputTokens = 300 }
            };
            using var res = await http.PostAsJsonAsync(url, payload, ct);
            if (!res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadAsStringAsync(ct);
                var reason = $"HTTP {(int)res.StatusCode} from Gemini: {Short(body)}";
                _log.LogWarning("[gemini] call failed: {Reason}", reason);
                return new GeminiResult(null, reason);
            }

            var body2 = await res.Content.ReadFromJsonAsync<GeminiResponse>(cancellationToken: ct);
            // Responses can carry several parts (and thinking parts); join every real text part.
            var parts = body2?.Candidates?.FirstOrDefault()?.Content?.Parts;
            var text = parts is null
                ? null
                : string.Concat(parts.Where(x => !x.Thought && !string.IsNullOrEmpty(x.Text)).Select(x => x.Text)).Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                _log.LogWarning("[gemini] empty answer (model {Model})", _model);
                return new GeminiResult(null, "Gemini returned an empty answer");
            }
            return new GeminiResult(text, null);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "[gemini] call threw");
            return new GeminiResult(null, $"{ex.GetType().Name}: {Short(ex.Message)}");
        }
    }

    private static string Short(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "(no body)";
        s = s.Replace('\n', ' ').Replace('\r', ' ').Trim();
        return s.Length > 300 ? s[..300] : s;
    }

    private class GeminiResponse
    {
        [JsonPropertyName("candidates")] public List<Candidate>? Candidates { get; set; }
    }
    private class Candidate
    {
        [JsonPropertyName("content")] public Content? Content { get; set; }
    }
    private class Content
    {
        [JsonPropertyName("parts")] public List<Part>? Parts { get; set; }
    }
    private class Part
    {
        [JsonPropertyName("text")] public string? Text { get; set; }
        [JsonPropertyName("thought")] public bool Thought { get; set; }
    }
}
