using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Wakil.Application.Common.Interfaces;

namespace Wakil.Infrastructure.Services;

public class GeminiClient : IGeminiClient
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly string _model;

    public GeminiClient(IHttpClientFactory httpFactory, IConfiguration config)
    {
        _httpFactory = httpFactory;
        // Google retires model names; keep this overridable without a rebuild.
        _model = config["Gemini:Model"] ?? "gemini-flash-latest";
    }

    public async Task<string?> GenerateAsync(string apiKey, string systemPrompt, string userPrompt,
        CancellationToken ct = default)
    {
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
                generationConfig = new { temperature = 0.3, maxOutputTokens = 800, thinkingConfig = new { thinkingBudget = 0 } }
            };
            using var res = await http.PostAsJsonAsync(url, payload, ct);
            if (!res.IsSuccessStatusCode) return null;
            var body = await res.Content.ReadFromJsonAsync<GeminiResponse>(cancellationToken: ct);
            // Responses can carry several parts (and thinking parts); join every real text part.
            var parts = body?.Candidates?.FirstOrDefault()?.Content?.Parts;
            var text = parts is null
                ? null
                : string.Concat(parts.Where(x => !x.Thought && !string.IsNullOrEmpty(x.Text)).Select(x => x.Text)).Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch
        {
            return null;
        }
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
