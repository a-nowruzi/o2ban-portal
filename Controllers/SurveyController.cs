using Microsoft.AspNetCore.RateLimiting;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using O2BAN.Portal.Data;
using O2BAN.Portal.Models;
using O2BAN.Portal.Services;

namespace O2BAN.Portal.Controllers;

[ApiController]
public class SurveyController(AppDbContext db, QuestionCatalog catalog) : ControllerBase
{
    [HttpPost("/api/survey/submit"), EnableRateLimiting("survey-submit")]
    [RequestSizeLimit(100_000)]
    public async Task<IActionResult> Submit([FromBody] SubmitRequest request, CancellationToken ct)
    {
        if (request.Answers is null || request.Answers.Count == 0)
            return BadRequest(new { message = "پاسخی برای ثبت ارسال نشده است." });

        var questions = catalog.All.ToDictionary(
            q => q.GetProperty("id").GetString()!, q => q, StringComparer.Ordinal);

        foreach (var (id, value) in request.Answers)
        {
            if (!questions.TryGetValue(id, out var q))
                return BadRequest(new { message = "شناسه سؤال نامعتبر است." });

            var type = q.GetProperty("type").GetString();
            if (type == "single")
            {
                if (value.ValueKind != JsonValueKind.String)
                    return BadRequest(new { message = $"ساختار پاسخ {id} نامعتبر است." });
                var answer = value.GetString();
                if (answer is not null &&
                    !q.GetProperty("options").EnumerateArray().Any(o => o.GetString() == answer))
                    return BadRequest(new { message = $"گزینه نامعتبر برای {id}" });
            }
            else if (type == "multi")
            {
                if (value.ValueKind != JsonValueKind.Array)
                    return BadRequest(new { message = $"ساختار پاسخ {id} نامعتبر است." });
                var items = value.EnumerateArray().ToArray();
                if (items.Any(x => x.ValueKind != JsonValueKind.String))
                    return BadRequest(new { message = $"ساختار پاسخ {id} نامعتبر است." });
                var answers = items.Select(x => x.GetString()!).ToArray();
                var options = q.GetProperty("options").EnumerateArray()
                    .Select(x => x.GetString()).ToHashSet(StringComparer.Ordinal);
                if (answers.Distinct(StringComparer.Ordinal).Count() != answers.Length ||
                    answers.Any(x => !options.Contains(x)))
                    return BadRequest(new { message = $"گزینه تکراری یا نامعتبر برای {id}" });
                if (q.TryGetProperty("maxSelections", out var max) &&
                    max.ValueKind == JsonValueKind.Number && answers.Length > max.GetInt32())
                    return BadRequest(new { message = $"حداکثر انتخاب برای {id} رعایت نشده است." });
            }
            else if (type == "text")
            {
                if (value.ValueKind != JsonValueKind.String)
                    return BadRequest(new { message = $"ساختار پاسخ {id} نامعتبر است." });
                var text = value.GetString() ?? "";
                var limit = id == "Q43" ? 250 : 3000;
                if (text.Length > limit)
                    return BadRequest(new { message = $"طول پاسخ {id} بیش از حد مجاز است." });
            }
            else
                return BadRequest(new { message = $"نوع سؤال {id} پشتیبانی نمی‌شود." });
        }

        foreach (var q in catalog.All)
        {
            var id = q.GetProperty("id").GetString()!;
            var required = q.GetProperty("required").GetBoolean();
            if (required && IsVisible(id, request.Answers) && !HasAnswer(request.Answers, id))
                return BadRequest(new { message = $"پاسخ سؤال {id} الزامی است." });
        }

        if (request.Answers.ContainsKey("Q23") && !Contains(request.Answers, "Q22", "تأخیر تحویل"))
            return BadRequest(new { message = "سؤال Q23 فقط در صورت انتخاب تأخیر تحویل در Q22 نمایش داده می‌شود." });
        if (request.Answers.ContainsKey("Q40") &&
            EqualsString(request.Answers, "Q39", "مشکل جدی نداشته‌ایم"))
            return BadRequest(new { message = "سؤال Q40 در این وضعیت نمایش داده نمی‌شود." });
        if (request.Answers.ContainsKey("Q43") && !EqualsString(request.Answers, "Q42", "بله"))
            return BadRequest(new { message = "اطلاعات تماس فقط در صورت تمایل به مصاحبه دریافت می‌شود." });

        var json = JsonSerializer.Serialize(request.Answers);
        var row = new SurveySubmission
        {
            OrganizationCode = string.IsNullOrWhiteSpace(request.OrganizationCode)
                ? null : request.OrganizationCode.Trim(),
            AnswersJson = json,
            ConsentToInterview = EqualsString(request.Answers, "Q42", "بله")
        };
        db.SurveySubmissions.Add(row);
        await db.SaveChangesAsync(ct);
        return Ok(new
        {
            success = true,
            responseCode = row.ResponseCode,
            message = "پاسخ شما با موفقیت ثبت شد."
        });
    }

    private static bool HasAnswer(Dictionary<string, JsonElement> answers, string id)
    {
        if (!answers.TryGetValue(id, out var value)) return false;
        return value.ValueKind switch
        {
            JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
            JsonValueKind.Array => value.GetArrayLength() > 0,
            _ => false
        };
    }

    private static bool IsVisible(string id, Dictionary<string, JsonElement> answers) =>
        id == "Q23" ? Contains(answers, "Q22", "تأخیر تحویل") :
        id == "Q40" ? !EqualsString(answers, "Q39", "مشکل جدی نداشته‌ایم") :
        id == "Q43" ? EqualsString(answers, "Q42", "بله") : true;

    private static bool EqualsString(Dictionary<string, JsonElement> answers, string q, string value) =>
        answers.TryGetValue(q, out var x) &&
        x.ValueKind == JsonValueKind.String && x.GetString() == value;

    private static bool Contains(Dictionary<string, JsonElement> answers, string q, string value) =>
        answers.TryGetValue(q, out var x) && x.ValueKind == JsonValueKind.Array &&
        x.EnumerateArray().Any(v => v.ValueKind == JsonValueKind.String && v.GetString() == value);
}
