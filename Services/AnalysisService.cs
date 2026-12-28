using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using O2BAN.Portal.Data;

namespace O2BAN.Portal.Services;

public sealed class AnalysisService(AppDbContext db, IWebHostEnvironment env)
{
    private static readonly double[] Weights = [.20, .20, .25, .15, .10, .10];

    private sealed record DistributionItem(string label, int count);
    private sealed record ProblemResult(
        string code, string domain, string definition, int affectedResponses,
        double? prevalencePercent, double? weightedScore, ProblemDimensions dimensions);
    private sealed record ProblemDimensions(
        double? frequency, double? severity, double? economicImpact,
        double? solutionGap, double? urgency, double? purchaseReadiness);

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
            var questionIds = p.GetProperty("questions").GetString()!.Split(',');
            var matched = docs.Items.Where(d => questionIds.Any(q => HasSignal(d.RootElement, q))).ToArray();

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
            double? weighted = availableWeight == 0 ? null :
                Math.Round(dimensions.Select((v, i) => (v ?? 0d) * Weights[i]).Sum() / availableWeight, 2);

            problems.Add(new ProblemResult(
                code, domain, definition, matched.Length,
                rows.Count == 0 ? null : Math.Round(100d * matched.Length / rows.Count, 1),
                weighted,
                new ProblemDimensions(dimensions[0], dimensions[1], dimensions[2],
                    dimensions[3], dimensions[4], dimensions[5])));
        }

        return new
        {
            totalResponses = rows.Count,
            independentOrganizations = rows.Where(r => !string.IsNullOrWhiteSpace(r.OrganizationCode))
                .Select(r => r.OrganizationCode!.Trim()).Distinct().Count(),
            interviewInterested = rows.Count(r => r.ConsentToInterview),
            roleDistribution = Distribution(docs.Items, "Q03"),
            sectorDistribution = Distribution(docs.Items, "Q01"),
            topReportedProblems = MultiDistribution(docs.Items, "Q08"),
            priorityChoices = Distribution(docs.Items, "Q34"),
            digitalMaturity = Distribution(docs.Items, "Q31"),
            budgetReadiness = Distribution(docs.Items, "Q37"),
            problems = problems.OrderByDescending(x => x.weightedScore ?? -1)
                .ThenByDescending(x => x.affectedResponses).ToArray(),
            methodology = new
            {
                weights = new
                {
                    frequency = .20, severity = .20, economicImpact = .25,
                    solutionGap = .15, urgency = .10, purchaseReadiness = .10
                },
                note = "امتیاز غربالگری است، نه برآورد نماینده کل بازار. مقادیر نامشخص از مخرج امتیاز حذف می‌شوند و وزن‌های موجود مجدداً نرمال می‌شوند."
            }
        };
    }

    private sealed class DocumentSet : IDisposable
    {
        public JsonDocument[] Items { get; }
        public DocumentSet(IEnumerable<string> json) =>
            Items = json.Select(JsonDocument.Parse).ToArray();
        public void Dispose()
        {
            foreach (var item in Items) item.Dispose();
        }
    }

    private static bool HasSignal(JsonElement root, string q)
    {
        if (!root.TryGetProperty(q, out var value)) return false;
        return value.ValueKind switch
        {
            JsonValueKind.Array => value.GetArrayLength() > 0,
            JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
            _ => false
        };
    }

    private static double? Mean(IEnumerable<double?> values)
    {
        var valid = values.Where(x => x.HasValue).Select(x => x!.Value).ToArray();
        return valid.Length == 0 ? null : Math.Round(valid.Average(), 2);
    }

    private static string? S(JsonElement root, string q) =>
        root.TryGetProperty(q, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static double? FrequencyScore(JsonElement root) => S(root, "Q09") switch
    {
        "تقریباً در همه موارد" => 5, "در اکثر موارد" => 4, "حدود نیمی از موارد" => 3,
        "به‌ندرت" => 2, "فقط در شرایط خاص" => 1, _ => null
    };

    private static double? SeverityScore(JsonElement root)
    {
        var value = S(root, "Q28");
        if (!string.IsNullOrWhiteSpace(value) && char.IsDigit(value[0])) return value[0] - '0';
        return S(root, "Q10") switch
        {
            "بسیار شدید؛ توقف عملیات" => 5, "شدید؛ تأخیر جدی" => 4,
            "متوسط؛ هزینه/دوباره‌کاری" => 3, "محدود؛ اتلاف زمان" => 2,
            "ناچیز" => 1, _ => null
        };
    }

    private static double? EconomicScore(JsonElement root) => S(root, "Q26") switch
    {
        "کمتر از ۱٪" => 1, "۱ تا ۳٪" => 2, "بیش از ۳ تا ۵٪" => 3,
        "بیش از ۵ تا ۱۰٪" => 4, "بیش از ۱۰٪" => 5, _ => null
    };

    private static double? GapScore(JsonElement root)
    {
        var value = S(root, "Q30");
        return !string.IsNullOrWhiteSpace(value) && char.IsDigit(value[0])
            ? 6 - (value[0] - '0') : null;
    }

    private static double? UrgencyScore(JsonElement root) => S(root, "Q11") switch
    {
        "هیچ‌بار" => 1, "۱ تا ۲ بار" => 2, "۳ تا ۵ بار" => 3,
        "۶ تا ۱۰ بار" => 4, "بیش از ۱۰ بار" => 5, _ => null
    };

    private static double? ReadinessScore(JsonElement root) => S(root, "Q37") switch
    {
        "بودجه مشخص و آماده" => 5, "امکان تخصیص با توجیه اقتصادی" => 4,
        "نیازمند تأیید مدیریت ارشد" => 3, "ابتدا پایلوت لازم است" => 3,
        "فعلاً بودجه نداریم" => 1, _ => null
    };

    private static DistributionItem[] Distribution(JsonDocument[] docs, string q) =>
        docs.Select(d => S(d.RootElement, q)).Where(x => !string.IsNullOrWhiteSpace(x))
            .GroupBy(x => x!).Select(g => new DistributionItem(g.Key, g.Count()))
            .OrderByDescending(x => x.count).ThenBy(x => x.label).ToArray();

    private static DistributionItem[] MultiDistribution(JsonDocument[] docs, string q) =>
        docs.Where(d => d.RootElement.TryGetProperty(q, out _))
            .SelectMany(d =>
            {
                var value = d.RootElement.GetProperty(q);
                return value.ValueKind == JsonValueKind.Array
                    ? value.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String)
                        .Select(x => x.GetString() ?? "").ToArray()
                    : Array.Empty<string>();
            })
            .Where(x => x.Length > 0).GroupBy(x => x)
            .Select(g => new DistributionItem(g.Key, g.Count()))
            .OrderByDescending(x => x.count).ThenBy(x => x.label).ToArray();
}
