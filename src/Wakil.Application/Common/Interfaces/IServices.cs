using Wakil.Domain.Entities;

namespace Wakil.Application.Common.Interfaces;

public interface IPdfTextExtractor
{
    string ExtractText(Stream pdfStream);
    List<string> Chunk(string text, int maxLen = 800);
}

public interface IGeminiClient
{
    Task<string?> GenerateAsync(string apiKey, string systemPrompt, string userPrompt, CancellationToken ct = default);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}
