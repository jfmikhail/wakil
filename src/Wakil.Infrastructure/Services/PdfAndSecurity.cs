using System.Security.Cryptography;
using System.Text;
using UglyToad.PdfPig;
using Wakil.Application.Common.Interfaces;

namespace Wakil.Infrastructure.Services;

public class PdfTextExtractor : IPdfTextExtractor
{
    // One line of the page = one line of text. PdfPig's page.Text glues every text
    // fragment together with no separators, which used to collapse a whole document
    // into a single line and defeat the chunker below. Words are grouped by baseline
    // so each visual line survives, in reading order.
    public string ExtractText(Stream pdfStream)
    {
        using var doc = PdfDocument.Open(pdfStream);
        var sb = new StringBuilder();
        foreach (var page in doc.GetPages())
        {
            var words = page.GetWords().ToList();
            if (words.Count == 0)
            {
                sb.AppendLine(page.Text);
                sb.AppendLine();
                continue;
            }

            foreach (var line in words
                .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 3.0))
                .OrderByDescending(g => g.Key)
                .Select(g => string.Join(" ", g.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text))))
            {
                sb.AppendLine(line);
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    // Split into ~800-char chunks on line boundaries, and inside a line when the line
    // alone is longer than the limit (a long paragraph with no line breaks).
    public List<string> Chunk(string text, int maxLen = 800)
    {
        var chunks = new List<string>();
        var current = new StringBuilder();

        void Flush()
        {
            if (current.Length == 0) return;
            chunks.Add(current.ToString().TrimEnd());
            current.Clear();
        }

        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                              .Select(l => l.Trim())
                              .Where(l => l.Length > 0);

        foreach (var raw in lines)
        {
            foreach (var line in SplitLongLine(raw, maxLen))
            {
                if (current.Length + line.Length + 1 > maxLen && current.Length > 0)
                    Flush();
                current.AppendLine(line);
            }
        }
        Flush();
        return chunks;
    }

    // A line longer than the limit is cut at the last sentence end (or space) in the window.
    private static IEnumerable<string> SplitLongLine(string line, int maxLen)
    {
        if (line.Length <= maxLen)
        {
            yield return line;
            yield break;
        }

        var start = 0;
        while (start < line.Length)
        {
            var take = Math.Min(maxLen, line.Length - start);
            if (start + take < line.Length)
            {
                var window = line.Substring(start, take);
                var cut = window.LastIndexOfAny(new[] { '.', '!', '?', '؛' });
                if (cut < take / 2) cut = window.LastIndexOf(' ');
                if (cut > 0) take = cut + 1;
            }
            yield return line.Substring(start, take).Trim();
            start += take;
        }
    }
}

public class PasswordHasher : IPasswordHasher
{
    private const int Iterations = 100_000;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string stored)
    {
        var parts = stored.Split('.');
        if (parts.Length != 3) return false;
        var iterations = int.Parse(parts[0]);
        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
