using System.Text.RegularExpressions;
using Wakil.Domain.Entities;

namespace Wakil.Application.Services;

// Deterministic agent brain: intents (greeting, list slots, book, name capture)
// plus retrieval over the tenant's document chunks. The LLM is optional polish.
public static class AgentBrain
{
    private static readonly Regex GreetingRe = new(
        @"^(السلام عليكم|اهلا|أهلا|مرحبا|هاي|صباح|مساء|ازيك|hello|hi|hey|good morning|good evening|salut)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex BookingIntentRe = new(
        @"(احجز|حجز|عايز احجز|عاوز احجز|ميعاد|مواعيد|معاد|كشف|turn|book|booking|appointment|reserve|reservation|schedule)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SlotsInquiryRe = new(
        @"(مواعيد|متاح|فاضي|فارغ|available|slots?|open times?|when can)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static bool IsArabic(string text) => text.Any(c => c >= '\u0600' && c <= '\u06FF');

    public static bool IsGreeting(string text) => GreetingRe.IsMatch(text.Trim());

    public static bool WantsSlots(string text) =>
        BookingIntentRe.IsMatch(text) || SlotsInquiryRe.IsMatch(text);

    // Extracts a slot pick: "1", "٢", "الأول", "الساعة 5", "5pm" etc.
    public static int? ExtractPick(string text, int max)
    {
        var m = Regex.Match(text, @"([0-9\u0660-\u0669]{1,2})");
        if (m.Success)
        {
            var digits = m.Groups[1].Value
                .Replace('\u0660', '0').Replace('\u0661', '1').Replace('\u0662', '2')
                .Replace('\u0663', '3').Replace('\u0664', '4').Replace('\u0665', '5')
                .Replace('\u0666', '6').Replace('\u0667', '7').Replace('\u0668', '8')
                .Replace('\u0669', '9');
            if (int.TryParse(digits, out var n) && n >= 1 && n <= max)
                return n;
        }
        return null;
    }

    public static string ListSlotsReply(Tenant tenant, List<Slot> freeSlots, bool ar)
    {
        if (freeSlots.Count == 0)
            return ar
                ? "للأسف مفيش مواعيد فاضية دلوقتي. سيب رقمك وهنكلمك أول ما يتفتح ميعاد."
                : "Sorry, no free slots right now. Leave your number and we will call you once one opens up.";
        var lines = freeSlots.Select((s, i) => $"{i + 1}. {s.Label}");
        var header = ar ? "المواعيد المتاحة:" : "Available slots:";
        var footer = ar ? "ابعت رقم الميعاد اللي يناسبك." : "Send the number of the slot that suits you.";
        return header + "\n" + string.Join("\n", lines) + "\n" + footer;
    }

    public static string AskNameReply(bool ar) =>
        ar ? "تمام! ممكن اسمك عشان أسجل الحجز؟" : "Great! May I have your name to confirm the booking?";

    public static string BookingConfirmedReply(Tenant tenant, Slot slot, string name, bool ar) =>
        ar
            ? $"اتأكد الحجز يا {name}! ميعادك: {slot.Label}. نستناك."
            : $"Booked, {name}! Your slot: {slot.Label}. See you then.";

    private static readonly Regex WhenRe = new(
        @"(امتى|إمتى|ايمتى|فين ميعادي|ميعادي امتى|معادي|وقت الحجز|الحجز امتى|when is|what time is|my appointment|my booking)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool AsksWhen(string text) => WhenRe.IsMatch(text);

    public static string MyBookingReply(Tenant tenant, Slot slot, string name, bool ar)
    {
        var when = slot.StartsAt.ToString("dddd d MMMM, h:mm tt");
        return ar
            ? $"ميعادك يا {name}: {slot.Label} — {when} في {tenant.Name}. لو محتاج تغيّره قولي."
            : $"Your appointment at {tenant.Name} is {slot.Label} — {when}. Tell me if you need to change it.";
    }

    public static string SlotTakenReply(bool ar) =>
        ar ? "للأسف الميعاد ده اتحجز دلوقتي. تحب تختار رقم تاني من المتاح؟"
           : "Sorry, that slot was just taken. Would you like to pick another number?";

    public static string GreetingReply(Tenant tenant, bool ar)
    {
        if (!string.IsNullOrWhiteSpace(tenant.WelcomeMessage))
            return tenant.WelcomeMessage!;
        return ar
            ? $"أهلاً بيك في {tenant.Name}! أنا المساعد الذكي. اسألني عن أي حاجة، ولو عايز تحجز ميعاد قولي."
            : $"Welcome to {tenant.Name}! I'm the smart assistant. Ask me anything, or tell me if you'd like to book a slot.";
    }

    public static string FallbackReply(bool ar) =>
        ar
            ? "معلش، مش لاقي إجابة أكيدة عن ده في معلوماتي. هحوّل سؤالك للفريق وهيردوا عليك قريب."
            : "Sorry, I don't have a sure answer for that. I'll pass your question to the team and they'll get back to you soon.";
}

public static class Retrieval
{
    private static readonly Regex TokenSplitter = new(@"[^\p{L}\p{Nd}]+", RegexOptions.Compiled);

    public static HashSet<string> Tokenize(string text) =>
        TokenSplitter.Split(text.ToLowerInvariant()).Where(t => t.Length >= 2).ToHashSet();

    public static List<(Chunk chunk, int score)> Search(string question, List<Chunk> chunks, int topN = 3)
    {
        var qTokens = Tokenize(question);
        if (qTokens.Count == 0) return new();
        var scored = new List<(Chunk, int)>();
        foreach (var c in chunks)
        {
            var cTokens = Tokenize(c.Text);
            var score = qTokens.Intersect(cTokens).Count();
            if (score > 0) scored.Add((c, score));
        }
        return scored.OrderByDescending(s => s.Item2).Take(topN).ToList();
    }

    public static string ComposeAnswer(List<(Chunk chunk, int score)> hits)
    {
        var best = hits.First().chunk.Text;
        return best.Length > 700 ? best[..700] + "…" : best;
    }
}
