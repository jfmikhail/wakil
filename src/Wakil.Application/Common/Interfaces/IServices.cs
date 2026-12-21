using Wakil.Domain.Entities;

namespace Wakil.Application.Common.Interfaces;

public interface IPdfTextExtractor
{
    string ExtractText(Stream pdfStream);
    List<string> Chunk(string text, int maxLen = 800);
}

// The model either answers, or it fails with a reason the owner can be shown.
public record GeminiResult(string? Text, string? Error)
{
    public bool Ok => !string.IsNullOrWhiteSpace(Text);
}

public interface IGeminiClient
{
    Task<GeminiResult> GenerateAsync(string apiKey, string systemPrompt, string userPrompt, CancellationToken ct = default);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

// Sends a WhatsApp text message through Kapso (a WhatsApp Cloud API provider).
public interface IWhatsAppSender
{
    Task<bool> SendTextAsync(string phoneNumberId, string apiKey, string to, string text, CancellationToken ct = default);
}

// Project-wide fallbacks used when a tenant has not connected its own credentials yet.
public interface IAgentOptions
{
    string? DefaultGeminiKey { get; }
    string? DefaultWhatsAppApiKey { get; }
}
