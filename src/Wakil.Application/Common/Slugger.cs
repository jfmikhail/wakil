using System.Text.RegularExpressions;

namespace Wakil.Application.Common;

public static class Slugger
{
    public static string FromName(string name)
    {
        var slug = Regex.Replace(name.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        if (slug.Length < 3)
            slug = "b-" + Guid.NewGuid().ToString("N")[..8];
        return slug;
    }
}

public static class PasswordRules
{
    public static bool IsValid(string password) => !string.IsNullOrWhiteSpace(password) && password.Length >= 6;
}
