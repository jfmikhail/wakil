using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Wakil.Application.Common.Interfaces;

namespace Wakil.Infrastructure.Services;

public class GeminiClient : IGeminiClient
{
    private readonly IHttpClientFactory _httpFactory;

    public GeminiClient(IHttpClientFactory httpFactory) => _httpFactory = httpFactory;

    public async Task<string?> GenerateAsync(string apiKey, string systemPrompt, string userPrompt,
        CancellationToken ct = default)
    {
        try
        {
            var http = _httpFactory.CreateClient();
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent?key={apiKey}";
            var payload = new
            {
                system_instruction = new { parts = new[] { new { text = systemPrompt } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = userPrompt } } } },
                generationConfig = new { temperature = 0.3, maxOutputTokens = 300 }
            };
            using var res = await http.PostAsJsonAsync(url, payload, ct);
            if (!res.IsSuccessStatusCode) return null;
            var body = await res.Content.ReadFromJsonAsync<GeminiResponse>(cancellationToken: ct);
            return body?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text?.Trim();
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
    }
}
