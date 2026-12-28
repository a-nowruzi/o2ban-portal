using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using O2BAN.Portal.Data;

namespace O2BAN.Portal.Services;

public sealed class AnalysisService(AppDbContext db, IWebHostEnvironment env)
{
    private static readonly double[] Weights = [.20, .20, .25, .15, .10, .10];
    private sealed record DistributionItem(string label, int count);
    private sealed record ProblemResult(string code, string domain, string definition,
        int affectedResponses, double? prevalencePercent, double? weightedScore, ProblemDimensions dimensions);
    private sealed record ProblemDimensions(double? frequency, double? severity, double? economicImpact,
        double? solutionGap, double? urgency, double? purchaseReadiness);
    public sealed record InterviewLead(string responseCode, DateTime createdAtUtc, string contact);

    public async Task<object> BuildAsync(CancellationToken ct)
    {
        var rows = await db.SurveySubmissions.AsNoTracking().ToListAsync(ct);
        var bankPath = Path.Combine(env.ContentRootPath, "Data", "problem-bank.json");
        using var bankDoc = JsonDocument.Parse(await File.ReadAllTextAsync(bankPath, ct));
        using var docs = new DocumentSet(rows.Select(r => r.AnswersJson));
        var problems = new List<ProblemResult>();
        foreach (var p in bankDoc.RootElement.EnumerateArray())
        {
            var code = p.GetProperty("code").GetString()!;
            var domain = p.GetProperty("domain").GetString()!;
            var definition = p.GetProperty("definition").GetString()!;
            var matched = docs.Items.Where(d => HasProblemSignal(d.RootElement, code)).ToArray();
            var dimensions = new double?[]
            {
                Mean(matched.Select(d => FrequencyScore(d.RootElement))),
                Mean(matched.Select(d => SeverityScore(d.RootElement))),
                Mean(matched.Select(d => EconomicScore(d.RootElement))),
                Mean(matched.Select(d => GapScore(d.RootElement))),
                Mean(matched.Select(d => UrgencyScore(d.RootElement))),
                Mean(matched.Select(d => ReadinessScore(d.RootElement)))
            };
            var availableWeight = dimensions.Select((v, i) => v.HasValue ? Weights[i] : 0d).Sum();
            double? weighted = availableWeight == 0 ? null : Math.Round(
                dimensions.Select((v, i) => (v ?? 0d) * Weights[i]).Sum() / availableWeight, 2);
            problems.Add(new ProblemResult(code, domain, definition, matched.Length,
                rows.Count == 0 ? null : Math.Round(100d * matched.Length / rows.Count, 1), weighted,
                new ProblemDimensions(dimensions[0], dimensions[1], dimensions[2], dimensions[3], dimensions[4], dimensions[5])));
        }
        return new
        {
            totalResponses = rows.Count,
            independentOrganizations = rows.Where(r => !string.IsNullOrWhiteSpace(r.OrganizationCode)).Select(r => r.OrganizationCode!.Trim()).Distinct().Count(),
            interviewInterested = rows.Count(r => r.ConsentToInterview),
            roleDistribution = Distribution(docs.Items, "Q03"),
            sectorDistribution = Distribution(docs.Items, "Q01"),
            topReportedProblems = MultiDistribution(docs.Items, "Q08"),
            priorityChoices = Distribution(docs.Items, "Q34"),
            digitalMaturity = Distribution(docs.Items, "Q31"),
            budgetReadiness = Distribution(docs.Items, "Q37"),
            problems = problems.OrderByDescending(x => x.weightedScore ?? -1).ThenByDescending(x => x.affectedResponses).ToArray(),
            methodology = new
            {
                weights = new { frequency = .20, severity = .20, economicImpact = .25, solutionGap = .15, urgency = .10, purchaseReadiness = .10 },
                note = "امتیاز غربالگری است، نه برآورد نماینده کل بازار. برای هر حوزه فقط پاسخ‌های دارای سیگنال مسئله در تعداد افراد درگیر شمرده می‌شوند؛ پاسخ‌های نامشخص از محاسبه هر بُعد حذف و وزن ابعاد دارای داده مجدداً نرمال می‌شود. شمارش سیگنال، اثبات علت ریشه‌ای نیست."
            }
        };
    }

    public sealed record QualitativeResponse(string responseCode, string? latestIssue, string? incidentDescription, string? desiredChange);

    public async Task<IReadOnlyList<QualitativeResponse>> GetQualitativeResponsesAsync(CancellationToken ct)
    {
        var rows = await db.SurveySubmissions.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
        var result = new List<QualitativeResponse>();
        foreach (var row in rows)
        {
            try
            {
                using var doc = JsonDocument.Parse(row.AnswersJson);
                var root = doc.RootElement;
                var incident = S(root, "Q40");
                var desired = S(root, "Q41");
                if (!string.IsNullOrWhiteSpace(incident) || !string.IsNullOrWhiteSpace(desired))
                    result.Add(new QualitativeResponse(row.ResponseCode, S(root, "Q39"), incident, desired));
            }
            catch (JsonException) { /* malformed legacy row is excluded from the qualitative view */ }
        }
        return result;
    }

    public async Task<IReadOnlyList<InterviewLead>> GetInterviewLeadsAsync(CancellationToken ct)
    {
        var rows = await db.SurveySubmissions.AsNoTracking().Where(x => x.ConsentToInterview)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
        var result = new List<InterviewLead>();
        foreach (var row in rows)
        {
            try
            {
                using var doc = JsonDocument.Parse(row.AnswersJson);
                if (doc.RootElement.TryGetProperty("Q43", out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()))
                    result.Add(new InterviewLead(row.ResponseCode, row.CreatedAtUtc, v.GetString()!));
            }
            catch (JsonException) { /* malformed legacy row is excluded from the contact view */ }
        }
        return result;
    }

    private sealed class DocumentSet : IDisposable
    {
        public JsonDocument[] Items { get; }
        public DocumentSet(IEnumerable<string> json) => Items = json.Select(JsonDocument.Parse).ToArray();
        public void Dispose() { foreach (var item in Items) item.Dispose(); }
    }
    private static string? S(JsonElement root, string q) => root.TryGetProperty(q, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static string[] A(JsonElement root, string q) => root.TryGetProperty(q, out var v) && v.ValueKind == JsonValueKind.Array
        ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString() ?? "").ToArray() : [];
    private static bool HasAny(JsonElement root, string q, params string[] choices) => A(root, q).Intersect(choices, StringComparer.Ordinal).Any();
    private static bool IsOneOf(string? value, params string[] choices) => value is not null && choices.Contains(value, StringComparer.Ordinal);

    // Affected-response counts use explicit issue-related answers, not mere presence of an answer.
    private static bool HasProblemSignal(JsonElement r, string code) => code switch
    {
        "SC01" => HasAny(r,"Q07","برنامه‌ریزی نیاز","ثبت و تأیید درخواست") || HasAny(r,"Q08","ضعف برنامه‌ریزی خرید") || HasAny(r,"Q27","ضعف برنامه‌ریزی","ضعف فرایند داخلی"),
        "SC02" => HasAny(r,"Q08","یافتن تأمین‌کننده مناسب") || HasAny(r,"Q12","یافتن گزینه مناسب زمان‌بر است","دسترسی به خارج از شبکه دشوار است","یافتن جایگزین دشوار است") || IsOneOf(S(r,"Q34"),"شناسایی تأمین‌کننده معتبر"),
        "SC03" => HasAny(r,"Q12","توان واقعی تأمین‌کننده مشخص نیست","اعتبار ادعاها قابل بررسی نیست","سوابق عملکرد در دسترس نیست") || HasAny(r,"Q13","سوابق مشتریان","ظرفیت واقعی","کیفیت","تحویل به‌موقع","تعهدات انجام‌نشده","مجوزها و مدارک","توان مالی/اعتباری") || IsOneOf(S(r,"Q16"),"سوابق پراکنده","تجربه افراد","ارزیابی منظم نداریم"),
        "SC04" => IsOneOf(S(r,"Q14"),"بسیار زیاد؛ تک‌منبعی برای اقلام مهم","زیاد؛ عمدتاً دو منبع") || IsOneOf(S(r,"Q15"),"جایگزین هست اما فعال‌سازی زمان‌بر است","باید از ابتدا جست‌وجو کنیم","احتمال اختلال جدی/توقف") || HasAny(r,"Q27","وابستگی به روابط شخصی"),
        "SC05" => HasAny(r,"Q18","عدم پاسخ‌گویی","دیر رسیدن پاسخ") || IsOneOf(S(r,"Q20"),"۴ تا ۷ روز","۸ تا ۱۴ روز","بیش از ۱۴ روز"),
        "SC06" => HasAny(r,"Q18","قالب‌های متفاوت","مشخصات فنی غیرقابل‌مقایسه","قیمت غیرشفاف","هزینه حمل/جانبی نامشخص","شرایط پرداخت متفاوت","نبود سوابق قیمت قبلی","مقایسه دستی") || IsOneOf(S(r,"Q34"),"مقایسه پیشنهادها"),
        "SC07" => HasAny(r,"Q22","نبود پیگیری وضعیت") || IsOneOf(S(r,"Q24"),"سیستمی اما غیربه‌روز","تماس و پیام","فایل‌ها و منابع پراکنده","سیستم مشخص نداریم") || IsOneOf(S(r,"Q34"),"پیگیری سفارش/تحویل"),
        "SC08" => HasAny(r,"Q22","تأخیر تحویل","تحویل ناقص","مغایرت مشخصات","کیفیت نامناسب","عدم پایبندی به تعهد") || S(r,"Q23") is not null && S(r,"Q23") != "نامشخص" || IsOneOf(S(r,"Q39"),"تأخیر تحویل","کیفیت نامناسب","ناتوانی در انجام تعهد","نبود موجودی"),
        "SC09" => HasAny(r,"Q19","تلفن","پیام‌رسان","Excel") || IsOneOf(S(r,"Q24"),"تماس و پیام","فایل‌ها و منابع پراکنده","سیستم مشخص نداریم") || IsOneOf(S(r,"Q31"),"عمدتاً دستی","Excel و ابزار عمومی","بخشی با نرم‌افزار داخلی") || HasAny(r,"Q32","نبود داده یکپارچه تأمین‌کنندگان","نبود گزارش تحلیلی","عدم اتصال به سیستم‌ها","نبود سوابق عملکرد"),
        "SC10" => HasAny(r,"Q25","خرید گران‌تر","توقف عملیات","تأخیر به مشتری","خرید اضطراری","حمل اضافی","خواب سرمایه/موجودی","دوباره‌کاری/ضایعات","جریمه/خسارت","از دست دادن مشتری") || IsOneOf(S(r,"Q26"),"بیش از ۳ تا ۵٪","بیش از ۵ تا ۱۰٪","بیش از ۱۰٪") || HasAny(r,"Q27","محدودیت نقدینگی"),
        "SC11" => HasAny(r,"Q13","سوابق مشتریان","تحویل به‌موقع","تعهدات انجام‌نشده") || IsOneOf(S(r,"Q16"),"سوابق پراکنده","تجربه افراد","ارزیابی منظم نداریم") || HasAny(r,"Q32","نبود سوابق عملکرد"),
        "SC12" => IsOneOf(S(r,"Q33"),"بسیار زیاد؛ به دنبال راهکاریم","زیاد؛ با اثبات کارایی","متوسط؛ ابتدا پایلوت") || IsOneOf(S(r,"Q35"),"اشتراک سامانه جدید","پایلوت و سپس تصمیم","خرید/ارتقای نرم‌افزار فعلی") || HasAny(r,"Q36","خرید نرم‌افزار","مشاوره/خدمات تخصصی","استخدام/واحد تخصصی","توسعه سیستم داخلی") || IsOneOf(S(r,"Q37"),"بودجه مشخص و آماده","امکان تخصیص با توجیه اقتصادی","نیازمند تأیید مدیریت ارشد","ابتدا پایلوت لازم است"),
        _ => false
    };

    private static double? Mean(IEnumerable<double?> values) { var v = values.Where(x => x.HasValue).Select(x => x!.Value).ToArray(); return v.Length == 0 ? null : Math.Round(v.Average(), 2); }
    private static int? DigitValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var c = value[0];
        if (c >= '0' && c <= '9') return c - '0';
        if (c >= '۰' && c <= '۹') return c - '۰';
        if (c >= '٠' && c <= '٩') return c - '٠';
        return null;
    }
    private static double? Ordinal(string? value, params string[] ordered) { var i = Array.IndexOf(ordered, value); return i < 0 ? null : i + 1; }
    private static double? FrequencyScore(JsonElement r) => Mean([Ordinal(S(r,"Q09"),"فقط در شرایط خاص","به‌ندرت","حدود نیمی از موارد","در اکثر موارد","تقریباً در همه موارد"), Ordinal(S(r,"Q11"),"هیچ‌بار","۱ تا ۲ بار","۳ تا ۵ بار","۶ تا ۱۰ بار","بیش از ۱۰ بار")]);
    private static double? SeverityScore(JsonElement r)
    {
        var v28 = DigitValue(S(r,"Q28"));
        return Mean([Ordinal(S(r,"Q10"),"ناچیز","محدود؛ اتلاف زمان","متوسط؛ هزینه/دوباره‌کاری","شدید؛ تأخیر جدی","بسیار شدید؛ توقف عملیات"), v28]);
    }
    private static double? EconomicScore(JsonElement r)
    {
        var q26 = Ordinal(S(r,"Q26"),"کمتر از ۱٪","۱ تا ۳٪","بیش از ۳ تا ۵٪","بیش از ۵ تا ۱۰٪","بیش از ۱۰٪");
        var q25Items = A(r,"Q25").Where(x => x != "قابل محاسبه نیست" && x != "سایر").ToArray();
        double? q25 = q25Items.Length == 0 ? null : Math.Min(5, q25Items.Length + 1);
        return Mean([q26,q25]);
    }
    private static double? GapScore(JsonElement r) { var digit=DigitValue(S(r,"Q30")); return digit.HasValue ? 6-digit.Value : null; }
    private static double? UrgencyScore(JsonElement r)
    {
        var q11=Ordinal(S(r,"Q11"),"هیچ‌بار","۱ تا ۲ بار","۳ تا ۵ بار","۶ تا ۱۰ بار","بیش از ۱۰ بار");
        double? q39=IsOneOf(S(r,"Q39"),"مشکل جدی نداشته‌ایم") ? 1d : S(r,"Q39") is null ? null : 5d;
        double? q34=IsOneOf(S(r,"Q34"),"سایر") || S(r,"Q34") is null ? null : 4d;
        return Mean([q11,q39,q34]);
    }
    private static double? ReadinessScore(JsonElement r)
    {
        var q33=Ordinal(S(r,"Q33"),"فعلاً برنامه‌ای نداریم","کم؛ تغییر دشوار است","متوسط؛ ابتدا پایلوت","زیاد؛ با اثبات کارایی","بسیار زیاد؛ به دنبال راهکاریم");
        double? q35 = S(r,"Q35") switch
        {
            "فعلاً اقدامی نمی‌کنیم" => 1, "هنوز تصمیم نداریم" => 2,
            "امکانات و نیروهای داخلی" => 3, "خرید/ارتقای نرم‌افزار فعلی" => 4,
            "اشتراک سامانه جدید" => 5, "پایلوت و سپس تصمیم" => 4, "برون‌سپاری" => 4, _ => null
        };
        double? q37 = S(r,"Q37") switch
        {
            "فعلاً بودجه نداریم" => 1, "ابتدا پایلوت لازم است" => 3,
            "نیازمند تأیید مدیریت ارشد" => 3, "امکان تخصیص با توجیه اقتصادی" => 4,
            "بودجه مشخص و آماده" => 5, _ => null
        };
        double? q36=HasAny(r,"Q36","خرید نرم‌افزار","مشاوره/خدمات تخصصی","استخدام/واحد تخصصی","توسعه سیستم داخلی") ? 4d : IsOneOf(S(r,"Q36"),"هزینه مستقیمی نکرده‌ایم") ? 2d : null;
        return Mean([q33,q35,q36,q37]);
    }
    private static DistributionItem[] Distribution(JsonDocument[] docs,string q) => docs.Select(d=>S(d.RootElement,q)).Where(x=>!string.IsNullOrWhiteSpace(x)).GroupBy(x=>x!).Select(g=>new DistributionItem(g.Key,g.Count())).OrderByDescending(x=>x.count).ThenBy(x=>x.label).ToArray();
    private static DistributionItem[] MultiDistribution(JsonDocument[] docs,string q) => docs.SelectMany(d=>A(d.RootElement,q)).Where(x=>x.Length>0).GroupBy(x=>x).Select(g=>new DistributionItem(g.Key,g.Count())).OrderByDescending(x=>x.count).ThenBy(x=>x.label).ToArray();
}
