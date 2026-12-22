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

    // The slot name in the language of the conversation, never the other language.
    public static string SlotLabel(Slot slot, bool ar)
    {
        if (ar)
            return string.IsNullOrWhiteSpace(slot.LabelAr)
                ? (string.IsNullOrWhiteSpace(slot.LabelEn) ? slot.Label : slot.LabelEn)
                : slot.LabelAr;
        return string.IsNullOrWhiteSpace(slot.LabelEn)
            ? (string.IsNullOrWhiteSpace(slot.LabelAr) ? slot.Label : slot.LabelAr)
            : slot.LabelEn;
    }


    // --- Clinic clock -------------------------------------------------------
    // Slots are stored in UTC; a customer reading "12:00" must see clinic wall-clock
    // time, not the server's. Configured once at startup (Clinic:TimeZone).
    public static TimeZoneInfo ClinicTimeZone { get; set; } = ResolveClinicTimeZone(null);

    public static TimeZoneInfo ResolveClinicTimeZone(string? id)
    {
        foreach (var candidate in new[] { id, "Africa/Cairo" })
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            try { return TimeZoneInfo.FindSystemTimeZoneById(candidate!); }
            catch { /* fall through to the fixed offset */ }
        }
        return TimeZoneInfo.CreateCustomTimeZone("ClinicFixed", TimeSpan.FromHours(2), "Clinic (UTC+2)", "Clinic (UTC+2)");
    }

    private static readonly string[] ArDays =
        { "الأحد", "الاتنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" };

    private static readonly string[] ArMonths =
        { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };

    private static readonly string[] EnDays =
        { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };

    private static readonly string[] EnMonths =
        { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

    // "الأربعاء 23 ديسمبر، 12:00 م" / "Wednesday 23 December, 12:00 PM"
    public static string WhenLabel(DateTime startsAt, bool ar)
    {
        var utc = startsAt.Kind == DateTimeKind.Utc
            ? startsAt
            : DateTime.SpecifyKind(startsAt, DateTimeKind.Utc);
        var t = TimeZoneInfo.ConvertTimeFromUtc(utc, ClinicTimeZone);
        var h12 = t.Hour % 12;
        if (h12 == 0) h12 = 12;
        var mins = t.Minute.ToString("00");
        return ar
            ? $"{ArDays[(int)t.DayOfWeek]} {t.Day} {ArMonths[t.Month - 1]}، {h12}:{mins} {(t.Hour < 12 ? "ص" : "م")}"
            : $"{EnDays[(int)t.DayOfWeek]} {t.Day} {EnMonths[t.Month - 1]}, {h12}:{mins} {(t.Hour < 12 ? "AM" : "PM")}";
    }

    private static DateTime AsUtc(DateTime t) =>
        t.Kind == DateTimeKind.Utc ? t : DateTime.SpecifyKind(t, DateTimeKind.Utc);

    public static DateTime ClinicToday() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ClinicTimeZone).Date;

    public static DateTime SlotLocalDay(Slot slot) =>
        TimeZoneInfo.ConvertTimeFromUtc(AsUtc(slot.StartsAt), ClinicTimeZone).Date;

    public static string DayLabel(DateTime day, bool ar) => ar
        ? $"{ArDays[(int)day.DayOfWeek]} {day.Day} {ArMonths[day.Month - 1]}"
        : $"{EnDays[(int)day.DayOfWeek]} {day.Day} {EnMonths[day.Month - 1]}";

    private static DayOfWeek DayOfWeekFor(int arIndex) => arIndex switch
    {
        0 => DayOfWeek.Sunday, 1 => DayOfWeek.Monday, 2 => DayOfWeek.Tuesday, 3 => DayOfWeek.Wednesday,
        4 => DayOfWeek.Thursday, 5 => DayOfWeek.Friday, _ => DayOfWeek.Saturday
    };

    public static string ServiceName(Service s, bool ar) => ar
        ? (string.IsNullOrWhiteSpace(s.NameAr) ? s.NameEn : s.NameAr!)
        : (string.IsNullOrWhiteSpace(s.NameEn) ? (s.NameAr ?? "") : s.NameEn);

    // Which slots belong to which service: slots carry the service name as their label.
    public static bool SlotMatchesService(Slot slot, Service svc)
    {
        var names = new[] { svc.NameAr, svc.NameEn }
            .Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()).ToList();
        var labels = new[] { slot.LabelAr, slot.LabelEn, slot.Label }
            .Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l!.Trim()).ToList();
        if (names.Count == 0 || labels.Count == 0) return false;
        if (labels.Any(l => names.Any(n => string.Equals(l, n, StringComparison.OrdinalIgnoreCase)))) return true;
        return labels.Any(l => names.Any(n => n.Length >= 3 && l.Contains(n, StringComparison.OrdinalIgnoreCase)));
    }

    // "1. كشف عام" ... so the customer answers with a number.
    public static string ServiceChoiceReply(List<Service> services, bool ar)
    {
        var header = ar ? "تحب تحجز إيه؟" : "What would you like to book?";
        var lines = services.Select((s, i) => $"{i + 1}. {ServiceName(s, ar)}");
        var footer = ar ? "ابعت رقم الخدمة." : "Send the service number.";
        return header + "\n" + string.Join("\n", lines) + "\n" + footer;
    }

    public static string DayChoiceReply(bool ar)
    {
        var today = ClinicToday();
        var tomorrow = today.AddDays(1);
        return ar
            ? $"تحب أنهي يوم؟\n1. النهاردة — {DayLabel(today, true)}\n2. بكرة — {DayLabel(tomorrow, true)}\n3. يوم تاني — اكتب التاريخ (مثلاً 25/12)"
            : $"Which day?\n1. Today — {DayLabel(today, false)}\n2. Tomorrow — {DayLabel(tomorrow, false)}\n3. Another day — type the date (for example 25/12)";
    }

    // A day the customer typed: "25/12", "25-12-2026", "25 ديسمبر", "النهاردة", "بكرة".
    public static DateTime? ParseDay(string text)
    {
        var t = text.Trim().ToLowerInvariant();
        var today = ClinicToday();
        if (Regex.IsMatch(t, @"النهاردة|النهارده|اليوم|today")) return today;
        if (Regex.IsMatch(t, @"بكرة|بكره|غدا|غداً|غدًا|tomorrow")) return today.AddDays(1);

        // A weekday name means its next occurrence.
        for (var i = 0; i < ArDays.Length; i++)
        {
            if (t.Contains(ArDays[i]) || t.Contains(EnDays[i].ToLowerInvariant()))
            {
                var delta = ((int)DayOfWeekFor(i) - (int)today.DayOfWeek + 7) % 7;
                return today.AddDays(delta == 0 ? 7 : delta);
            }
        }

        var m = Regex.Match(t, @"\b(\d{1,2})\s*[/\-.\s]\s*(\d{1,2})(?:\s*[/\-.]\s*(\d{2,4}))?\b");
        if (m.Success)
        {
            var d = int.Parse(m.Groups[1].Value);
            var mo = int.Parse(m.Groups[2].Value);
            var y = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : today.Year;
            if (y < 100) y += 2000;
            if (mo is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, mo))
            {
                var candidate = new DateTime(y, mo, d);
                if (candidate < today && !m.Groups[3].Success) candidate = candidate.AddYears(1);
                return candidate;
            }
        }

        for (var i = 0; i < ArMonths.Length; i++)
        {
            if (t.Contains(ArMonths[i]) || t.Contains(EnMonths[i].ToLowerInvariant()))
            {
                var dm = Regex.Match(t, @"(\d{1,2})");
                if (dm.Success && int.TryParse(dm.Groups[1].Value, out var dd) && dd >= 1 && dd <= DateTime.DaysInMonth(today.Year, i + 1))
                {
                    var candidate = new DateTime(today.Year, i + 1, dd);
                    if (candidate < today) candidate = candidate.AddYears(1);
                    return candidate;
                }
            }
        }

        // A bare day number ("25") when that day is still ahead this month.
        var bare = Regex.Match(t, @"^\s*(\d{1,2})\s*$");
        if (bare.Success && int.TryParse(bare.Groups[1].Value, out var day) && day >= 1 && day <= 31)
        {
            if (day >= today.Day && day <= DateTime.DaysInMonth(today.Year, today.Month))
                return new DateTime(today.Year, today.Month, day);
            var next = today.AddMonths(1);
            if (day <= DateTime.DaysInMonth(next.Year, next.Month))
                return new DateTime(next.Year, next.Month, day);
        }
        return null;
    }

    // The slots for one service on one day, earliest first.
    public static List<Slot> SlotsForServiceOnDay(List<Slot> freeSlots, Service svc, DateTime localDay) =>
        freeSlots.Where(s => SlotLocalDay(s) == localDay.Date && SlotMatchesService(s, svc))
                 .OrderBy(s => s.StartsAt).ToList();

    public static string DaySlotsReply(Service svc, List<Slot> slots, DateTime day, bool ar, DateTime? movedFrom = null)
    {
        var name = ServiceName(svc, ar);
        string head;
        if (movedFrom is null)
            head = ar ? $"مواعيد {name} يوم {DayLabel(day, true)}:" : $"{name} on {DayLabel(day, false)}:";
        else
            head = ar
                ? $"مفيش مواعيد {name} يوم {DayLabel(movedFrom.Value, true)}. أقرب يوم فيه مواعيد {DayLabel(day, true)}:"
                : $"No {name} slots on {DayLabel(movedFrom.Value, false)}. The next day with an opening is {DayLabel(day, false)}:";
        var lines = slots.Select((s, i) => $"{i + 1}. {WhenLabel(s.StartsAt, ar)}");
        var footer = ar ? "ابعت رقم الميعاد اللي يناسبك." : "Send the number of the slot that suits you.";
        return head + "\n" + string.Join("\n", lines) + "\n" + footer;
    }

    public static string NoSlotsForServiceReply(Service svc, DateTime day, bool ar) =>
        ar
            ? $"مفيش مواعيد لـ{ServiceName(svc, true)} يوم {DayLabel(day, true)}، ومفيش مواعيد قريبة تانية. سيب رقمك وهنكلمك أول ما يتفتح ميعاد."
            : $"No {ServiceName(svc, false)} slots on {DayLabel(day, false)}, and nothing open in the next few weeks. Leave your number and we will call you when one opens.";

    // A slot as a customer needs to read it: what it is, and when it is.
    public static string SlotLine(Slot slot, bool ar) => $"{SlotLabel(slot, ar)} — {WhenLabel(slot.StartsAt, ar)}";

    public static string ListSlotsReply(Tenant tenant, List<Slot> freeSlots, bool ar)
    {
        if (freeSlots.Count == 0)
            return ar
                ? "للأسف مفيش مواعيد فاضية دلوقتي. سيب رقمك وهنكلمك أول ما يتفتح ميعاد."
                : "Sorry, no free slots right now. Leave your number and we will call you once one opens up.";
        // Numbered in time order: the customer replies with the number, so the order
        // shown must be the order the pick index resolves against.
        var ordered = freeSlots.OrderBy(s => s.StartsAt).ToList();
        var lines = ordered.Select((s, i) => $"{i + 1}. {SlotLine(s, ar)}");
        var header = ar ? "المواعيد المتاحة:" : "Available slots:";
        var footer = ar ? "ابعت رقم الميعاد اللي يناسبك." : "Send the number of the slot that suits you.";
        return header + "\n" + string.Join("\n", lines) + "\n" + footer;
    }

    public static string AskNameReply(bool ar) =>
        ar ? "تمام! ممكن اسمك عشان أسجل الحجز؟" : "Great! May I have your name to confirm the booking?";

    public static string BookingConfirmedReply(Tenant tenant, Slot slot, string name, bool ar) =>
        ar
            ? $"اتأكد الحجز يا {name}! ميعادك: {SlotLine(slot, true)}. نستناك."
            : $"Booked, {name}! Your slot: {SlotLine(slot, false)}. See you then.";

    private static readonly Regex WhenRe = new(
        @"(امتى|إمتى|ايمتى|فين ميعادي|ميعادي امتى|معادي|وقت الحجز|الحجز امتى|when is|what time is|my appointment|my booking)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool AsksWhen(string text) => WhenRe.IsMatch(text);

    // Whole-message acknowledgements and closers. Anchored, so "الحجز تمام؟" stays a question.
    private static readonly Regex AckRe = new(
        @"^[\s\p{So}!.,؟?]*(" +
        @"تمام|تم|ماشي|ماشى|أوك|اوك|أوكي|اوكي|حاضر|شكرا|شكرًا|متشكر|متشكرة|ربنا يخليك|تسلم|تسلمي|سلام|باي|مع السلامة|" +
        @"ok|okay|thanks|thank you|thx|ty|cheers|see you|bye|cool|great|perfect|got it|noted|sounds good|alright" +
        @")[\s\p{So}!.,؟?]*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsAcknowledgement(string text) =>
        text.Trim().Length <= 30 && AckRe.IsMatch(text.Trim());

    public static string AckReply(bool ar, bool hasBooking) =>
        ar
            ? (hasBooking ? "تم، نستناك في الميعاد. لو محتاج أي حاجة أنا هنا." : "تحت أمرك. لو عايز تعرف أسعار أو تحجز، قولي.")
            : (hasBooking ? "Done, see you then. Anything else, just ask." : "You're welcome. If you want prices or a booking, just say so.");

    private static readonly Regex PriceRe = new(
        @"(اسعار|أسعار|السعر|سعر|بكام|كام|بكم|price|prices|cost|costs|how much|fees?|rate)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool WantsPrices(string text) => PriceRe.IsMatch(text);

    // Opening hours and cancellation/reschedule questions. These contain booking words
    // ("مواعيد", "appointment") but must be answered from the documents, not with the slot list.
    private static readonly Regex HoursRe = new(
        @"(مواعيد\s+(ال)?(عمل|شغل)|ساعات\s+(ال)?(عمل|شغل)|بتفتحوا|بتقفلوا|تفتحوا|تقفلوا|open(ing)?\s+(hours|times)|working\s+hours|closing\s+time|what\s+time.*(open|close)|when.*(open|close))",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex PolicyRe = new(
        @"(الغاء|إلغاء|ألغي|الغي|غيار|أأجل|cancel|reschedul|refund|سياسة)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool WantsPolicyOrHours(string text) => HoursRe.IsMatch(text) || PolicyRe.IsMatch(text);

    private static string Price(decimal v) => v == Math.Floor(v) ? ((long)v).ToString() : v.ToString("0.##");

    public static string PricesListReply(Tenant tenant, List<Service> services, bool ar)
    {
        if (services.Count == 0)
            return ar ? "مفيش أسعار متسجلة دلوقتي، هحوّل سؤالك للفريق."
                      : "No prices are set up yet, I'll pass this to the team.";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(ar ? $"أسعار {tenant.Name}:" : $"{tenant.Name} prices:");
        for (var i = 0; i < services.Count; i++)
        {
            var sv = services[i];
            var name = ar ? (string.IsNullOrWhiteSpace(sv.NameAr) ? sv.NameEn : sv.NameAr) : sv.NameEn;
            var amount = ar ? $"{Price(sv.PriceEgp)} جنيه" : $"{Price(sv.PriceEgp)} EGP";
            sb.AppendLine($"{i + 1}. {name} — {amount}");
        }
        sb.Append(ar ? "لو عايز تحجز، ابعت كلمة حجز." : "If you want to book, just say book.");
        return sb.ToString();
    }

    public static string ServicePriceReply(Tenant tenant, Service sv, bool ar)
    {
        var name = ar ? (string.IsNullOrWhiteSpace(sv.NameAr) ? sv.NameEn : sv.NameAr) : sv.NameEn;
        var amount = ar ? $"{Price(sv.PriceEgp)} جنيه" : $"{Price(sv.PriceEgp)} EGP";
        return ar ? $"{name} في {tenant.Name}: {amount}." : $"{name} at {tenant.Name}: {amount}.";
    }

    private static string StripArabicArticle(string w) =>
        w.StartsWith("ال") && w.Length > 3 ? w[2..] : w;

    // Does the message name one of the catalog services? Matches either language's name.
    // Scores every service and takes the best match, so "dental filling" beats "dental cleaning"
    // on the shared word "dental"; a single shared word only wins when no other service shares it.
    public static Service? MatchService(string text, List<Service> services)
    {
        var t = text.ToLowerInvariant();
        var qWords = Retrieval.Tokenize(text).Select(StripArabicArticle).ToHashSet();

        Service? best = null;
        var bestScore = 0;
        var bestTies = 0;

        foreach (var sv in services)
        {
            var en = sv.NameEn.ToLowerInvariant().Trim();
            var arName = (sv.NameAr ?? "").Trim();
            var score = 0;

            if (en.Length >= 3 && t.Contains(en)) score = 1000 + en.Length;
            else if (arName.Length >= 2 && t.Contains(arName)) score = 1000 + arName.Length;
            else
            {
                // Arabic name words, with and without "ال": "التبييض" should match "تبييض الأسنان"
                var arWords = Retrieval.Tokenize(arName).Select(StripArabicArticle).Where(w => w.Length >= 3).ToList();
                var words = en.Split(new[] { ' ', '(', ')', '/', ',', '-' }, StringSplitOptions.RemoveEmptyEntries)
                              .Where(w => w.Length >= 4).ToList();

                if (arWords.Count > 0 && arWords.All(qWords.Contains)) score = 500 + arWords.Count;
                else if (words.Count > 0 && words.All(t.Contains)) score = 500 + words.Count;
                else
                {
                    var hit = words.Count(t.Contains) + arWords.Count(qWords.Contains);
                    if (hit > 0) score = 100 + hit;
                }
            }

            if (score > bestScore) { bestScore = score; best = sv; bestTies = 1; }
            else if (score == bestScore && score > 0) bestTies++;
        }

        // A single generic word ("checkup", "consultation") shared by two services is not a match:
        // return nothing and let the caller show the full price list instead of guessing.
        if (bestScore < 500 && bestTies > 1) return null;
        return best;
    }

    public static string MyBookingReply(Tenant tenant, Slot slot, string name, bool ar)
    {
        return ar
            ? $"ميعادك يا {name}: {SlotLine(slot, true)} في {tenant.Name}. لو محتاج تغيّره قولي."
            : $"Your appointment at {tenant.Name} is {SlotLine(slot, false)}. Tell me if you need to change it.";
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

    // A customer replying with a phone number: 8-15 digits and nothing but phone punctuation.
    public static bool LooksLikePhone(string text)
    {
        var digits = text.Count(char.IsDigit);
        if (digits < 8 || digits > 15) return false;
        return text.All(c => char.IsDigit(c) || char.IsWhiteSpace(c) || c is '+' or '-' or '(' or ')');
    }

    // The model sometimes decides on its own to hand the question to the team; that is
    // still a handoff and must flag the conversation.
    public static bool LooksLikeHandoff(string text)
    {
        var t = text.ToLowerInvariant();
        return t.Contains("pass it to the team") || t.Contains("pass your question to the team")
            || t.Contains("pass this to the team") || t.Contains("هحوّل") || t.Contains("هحول")
            || t.Contains("أحوّل") || t.Contains("تحويل") || t.Contains("الفريق هيرد");
    }

    public static string PhoneSavedReply(bool ar) =>
        ar ? "تم، سجلت رقمك والفريق هيتواصل معاك." : "Saved your number, the team will call you back.";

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

    // Small Arabic→English glossary: enough to let an Arabic question reach English
    // documents. The reply language is decided separately, from the customer's message.
    private static readonly Dictionary<string, string> Glossary = new()
    {
        ["اسعار"] = "price prices", ["أسعار"] = "price prices", ["سعر"] = "price",
        ["بكام"] = "price", ["كام"] = "price how much", ["بكم"] = "price",
        ["مواعيد"] = "hours times", ["ساعات"] = "hours", ["العمل"] = "working",
        ["مفتوح"] = "open", ["مقفول"] = "closed", ["بتقفلوا"] = "closed close closing",
        ["تقفلوا"] = "closed close", ["بتفتحوا"] = "open opens", ["امتى"] = "when time hours",
        ["دكتور"] = "doctor", ["دكاترة"] = "doctors", ["طبيب"] = "doctor", ["أطباء"] = "doctors",
        ["تخصص"] = "specialty", ["تبييض"] = "whitening", ["تنظيف"] = "cleaning",
        ["كشف"] = "checkup", ["حشو"] = "filling", ["خلع"] = "extraction",
        ["تقويم"] = "braces", ["أسنان"] = "dental teeth", ["اطفال"] = "children",
        ["تأمين"] = "insurance", ["دفع"] = "payment", ["فيزا"] = "card",
        ["عنوان"] = "address", ["مكان"] = "location", ["فين"] = "where",
        ["رمضان"] = "ramadan", ["جمعة"] = "friday", ["حجز"] = "booking", ["موعد"] = "appointment",
        ["غيار"] = "reschedule", ["الغاء"] = "cancellation", ["سيارة"] = "parking",
        ["باركنج"] = "parking", ["تقسيط"] = "installments",
        // English policy words, so "can I cancel my appointment" reaches the booking rules
        // (the document says "Cancellation", not "cancel").
        ["cancel"] = "cancellation cancelling", ["reschedul"] = "rescheduling reschedule"
    };

    public static string ExpandQuery(string question)
    {
        var extra = new List<string>();
        foreach (var (ar, en) in Glossary)
            if (question.Contains(ar, StringComparison.OrdinalIgnoreCase))
                extra.Add(en);
        return extra.Count == 0 ? question : question + " " + string.Join(' ', extra);
    }

    public static List<(Chunk chunk, int score)> Search(string question, List<Chunk> chunks, int topN = 3)
    {
        var qTokens = Tokenize(ExpandQuery(question));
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
