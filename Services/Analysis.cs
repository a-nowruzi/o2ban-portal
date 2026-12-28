using System.Text.Json;

namespace O2BanSurvey;

public static class Analysis
{
    private static readonly (string Code, string Area, string Definition, string Questions)[] IssueBank =
    [
        ("SC01", "برنامه‌ریزی تأمین", "ضعف پیش‌بینی نیاز و زمان‌بندی خرید", "Q07,Q08,Q27"),
        ("SC02", "شناسایی تأمین‌کننده", "دشواری یافتن گزینه واجد شرایط", "Q08,Q12,Q34"),
        ("SC03", "اعتبار و صلاحیت", "نبود شواهد معتبر درباره توانمندی و سابقه", "Q12,Q13,Q16"),
        ("SC04", "تنوع و تاب‌آوری", "وابستگی به منابع محدود و نبود جایگزین", "Q14,Q15,Q27"),
        ("SC05", "استعلام", "کندی یا نرخ پاسخ پایین به استعلام", "Q17,Q18,Q20"),
        ("SC06", "مقایسه پیشنهاد", "ناهمگونی پیشنهادها و دشواری مقایسه هزینه کل", "Q18,Q21"),
        ("SC07", "سفارش و پیگیری", "ضعف مشاهده‌پذیری وضعیت سفارش", "Q22,Q24"),
        ("SC08", "تحویل و کیفیت", "تأخیر، کسری یا مغایرت تحویل", "Q22,Q23,Q39"),
        ("SC09", "اطلاعات و دیجیتال", "پراکندگی داده و محدودیت ابزارهای فعلی", "Q19,Q24,Q31,Q32"),
        ("SC10", "مالی و هزینه", "هزینه‌های پنهان، سرمایه در گردش و پرداخت", "Q25,Q26,Q27"),
        ("SC11", "عملکرد تأمین‌کننده", "نبود ارزیابی مستمر و تاریخچه عملکرد", "Q13,Q16,Q32"),
        ("SC12", "پذیرش و خرید", "شکاف علاقه، آمادگی تغییر و بودجه", "Q33,Q35,Q36,Q37,Q38")
    ];
    private static string Text(SurveyResponse r, string q) => r.Answers.TryGetValue(q, out var value)
        ? value.ValueKind == JsonValueKind.Array ? string.Join("؛", value.EnumerateArray().Select(x => x.ToString())) : value.ToString()
        : "";

    private static IEnumerable<string> Items(SurveyResponse r, string q) => r.Answers.TryGetValue(q, out var v)
        ? v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.ToString()) : (v.ToString().Length == 0 ? [] : v.ToString().Split('؛', StringSplitOptions.TrimEntries))
        : [];

    private static double? Ordinal(string value, string[] ordered)
    {
        var ix = Array.FindIndex(ordered, x => value.Contains(x, StringComparison.Ordinal));
        return ix < 0 ? null : 1 + 4.0 * (ordered.Length - 1 - ix) / Math.Max(1, ordered.Length - 1);
    }

    public static object Build(List<SurveyResponse> responses)
    {
        var count = responses.Count;
        var topProblems = responses.SelectMany(r => Items(r, "Q08")).GroupBy(x => x).Select(g => new { label = g.Key, count = g.Count(), percent = count == 0 ? 0 : Math.Round(g.Count() * 100.0 / count, 1) }).OrderByDescending(x => x.count).Take(10).ToArray();
        var priority = new[] { ("فراوانی وقوع", .20, new[] { "Q09", "Q11" }), ("شدت پیامد", .20, new[] { "Q10", "Q28" }), ("اثر اقتصادی", .25, new[] { "Q25", "Q26" }), ("شکاف راه‌حل فعلی", .15, new[] { "Q30" }), ("فوریت", .10, new[] { "Q11", "Q39" }), ("آمادگی خرید/تغییر", .10, new[] { "Q33", "Q35", "Q36", "Q37" }) };
        var scored = priority.Select(c => { var samples = responses.SelectMany(r => c.Item3.Select(q => NumericOrOrdinal(Text(r, q), q))).Where(x => x.HasValue).Select(x => x!.Value).ToArray(); return new { criterion = c.Item1, weight = c.Item2, score = samples.Length == 0 ? (double?)null : Math.Round(samples.Average(), 2), valid = samples.Length }; }).ToArray();
        var weighted = scored.Where(x => x.score.HasValue).Sum(x => x.score!.Value * x.weight) / Math.Max(double.Epsilon, scored.Where(x => x.score.HasValue).Sum(x => x.weight));
        var orgCount = responses.Select(x => x.OrganizationCode).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var role = responses.GroupBy(r => Text(r, "Q03")).Where(g => g.Key.Length > 0).Select(g => new { label = g.Key, count = g.Count() }).OrderByDescending(x => x.count).ToArray();
        var lastEvents = responses.GroupBy(r => Text(r, "Q39")).Where(g => g.Key.Length > 0).Select(g => new { label = g.Key, count = g.Count() }).OrderByDescending(x => x.count).ToArray();
        var issueBank = IssueBank.Select(x => new { code = x.Code, area = x.Area, definition = x.Definition, questions = x.Questions }).ToArray();
        return new { responseCount = count, organizationCount = orgCount, priorityScore = count == 0 ? (double?)null : Math.Round(weighted, 2), priorityCriteria = scored, topProblems, issueBank, selectedPriorities = responses.GroupBy(r => Text(r, "Q34")).Where(g => g.Key.Length > 0).Select(g => new { label = g.Key, count = g.Count() }).OrderByDescending(x => x.count).ToArray(), roles = role, recentEvents = lastEvents, caveat = "امتیاز اولویت ابزار غربالگری است؛ نمونه کوچک یا در دسترس نماینده کل بازار نیست. پاسخ‌ها و شرکت‌های مستقل جداگانه شمرده شده‌اند." };
    }

    private static double? NumericOrOrdinal(string value, string q)
    {
        if (q == "Q28") { var digit = value.FirstOrDefault(char.IsDigit); return digit == default ? null : char.GetNumericValue(digit); }
        return q switch
        {
            "Q09" => Ordinal(value, ["تقریباً در همه موارد", "در اکثر موارد", "حدود نیمی", "به‌ندرت", "فقط در شرایط"]),
            "Q10" => Ordinal(value, ["بسیار شدید", "شدید", "متوسط", "محدود", "ناچیز"]),
            "Q11" => Ordinal(value, ["بیش از ۱۰", "۶ تا ۱۰", "۳ تا ۵", "۱ تا ۲", "هیچ‌بار"]),
            "Q25" => Ordinal(value, ["توقف", "افزایش هزینه", "هزینه", "اتلاف", "ندارد"]),
            "Q26" => Ordinal(value, ["بیش از", "زیاد", "متوسط", "کم", "ناچیز"]),
            "Q30" => 6 - Ordinal(value, ["۵ - بسیار راضی", "۴ - راضی", "۳ - متوسط", "۲ - ناراضی", "۱ - بسیار ناراضی"]) ,
            "Q33" => Ordinal(value, ["بسیار زیاد", "به دنبال", "زیاد", "متوسط", "کم"]),
            "Q35" => value.Contains("فعلاً", StringComparison.Ordinal) ? 1 : value.Length == 0 ? null : 4,
            "Q36" => value.Contains("هزینه مستقیمی نکرده", StringComparison.Ordinal) ? 1 : value.Length == 0 ? null : 4,
            "Q37" => Ordinal(value, ["بودجه مشخص", "امکان تخصیص", "تأیید مدیریت", "پایلوت", "فعلاً بودجه"]),
            "Q39" => value.Contains("نداشته", StringComparison.Ordinal) ? 1 : value.Length == 0 ? null : 5,
            _ => null
        };
    }
}
