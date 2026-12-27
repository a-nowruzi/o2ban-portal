using MarketResearchPortal.Web.Data;
using MarketResearchPortal.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MarketResearchPortal.Web.Controllers;

public sealed class ResearchController(ResearchDbContext db, ILogger<ResearchController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Start()
    {
        try
        {
            var roles = await db.JobRoles.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Title)
                .Select(x => new JobRoleOption { Code = x.Code, Title = x.Title })
                .ToListAsync();

            if (roles.Count == 0)
                ViewBag.PageError = "نقش شغلی فعالی ثبت نشده است. پیکربندی اولیه پایگاه داده را بررسی کنید.";

            return View(roles);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load research start page.");
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("DatabaseError");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(ParticipantForm form)
    {
        form.FullName = form.FullName?.Trim() ?? "";
        form.Organization = form.Organization?.Trim();
        form.Industry = form.Industry?.Trim();

        if (string.IsNullOrWhiteSpace(form.FullName) || form.FullName.Length > 120 ||
            string.IsNullOrWhiteSpace(form.Role) || form.Role.Length > 60 ||
            string.IsNullOrWhiteSpace(form.Seniority) || form.Seniority.Length > 40 || !form.Consent)
        {
            ModelState.AddModelError(string.Empty, "نام، سمت، سطح سازمانی و تأیید رضایت الزامی است.");
            return await ReturnStartWithErrors();
        }

        try
        {
            var roleExists = await db.JobRoles.AnyAsync(x => x.Code == form.Role && x.IsActive);
            var seniorityExists = await db.SeniorityLevels.AnyAsync(x => x.Code == form.Seniority && x.IsActive);
            if (!roleExists || !seniorityExists)
            {
                ModelState.AddModelError(string.Empty, "سمت یا سطح سازمانی انتخاب‌شده معتبر نیست.");
                return await ReturnStartWithErrors();
            }

            var token = Guid.NewGuid().ToString("N");
            var participant = new Participant
            {
                FullName = form.FullName,
                OrganizationName = string.IsNullOrWhiteSpace(form.Organization) ? null : form.Organization,
                JobRoleCode = form.Role,
                SeniorityCode = form.Seniority,
                Industry = string.IsNullOrWhiteSpace(form.Industry) ? null : form.Industry,
                ConsentAtUtc = DateTime.UtcNow,
                CreatedAtUtc = DateTime.UtcNow,
                PublicToken = token
            };

            db.Participants.Add(participant);
            await db.SaveChangesAsync();

            var questionnaires = await db.Questionnaires.AsNoTracking()
                .Where(q => q.Status == QuestionnaireStatus.Published &&
                    q.RoleTargets.Any(t => t.JobRoleCode == form.Role &&
                        (t.SeniorityCode == null || t.SeniorityCode == form.Seniority)))
                .OrderBy(q => q.SortOrder).ThenBy(q => q.Id)
                .Select(q => new QuestionnaireSummary { Id = q.Id, Title = q.Title, Description = q.Description })
                .ToListAsync();

            ViewBag.Token = token;
            return View("SelectQuestionnaire", questionnaires);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to create participant or load matched questionnaires.");
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("DatabaseError");
        }
    }

    private async Task<IActionResult> ReturnStartWithErrors()
    {
        try
        {
            var roles = await db.JobRoles.AsNoTracking().Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Title)
                .Select(x => new JobRoleOption { Code = x.Code, Title = x.Title }).ToListAsync();
            return View("Start", roles);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to reload job roles after validation failure.");
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("DatabaseError");
        }
    }

    [HttpGet]
    public async Task<IActionResult> Fill(int id, string token)
    {
        if (id <= 0 || string.IsNullOrWhiteSpace(token)) return BadRequest("پیوند پرسشنامه معتبر نیست.");
        try
        {
            var participantExists = await db.Participants.AsNoTracking().AnyAsync(x => x.PublicToken == token);
            if (!participantExists) return NotFound("نشانی شرکت‌کننده معتبر نیست.");

            var questionnaire = await db.Questionnaires.AsNoTracking()
                .Where(x => x.Id == id && x.Status == QuestionnaireStatus.Published)
                .Select(x => new QuestionnaireSummary { Id=x.Id, Title=x.Title, Description=x.Description })
                .SingleOrDefaultAsync();
            if (questionnaire is null) return NotFound();

            var questions = await db.QuestionnaireQuestions.AsNoTracking()
                .Where(x => x.QuestionnaireId == id && x.Question.Status == QuestionStatus.Active)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                .Select(x => new QuestionItem
                {
                    Id=x.Question.Id, QuestionText=x.Question.QuestionText,
                    AnswerType=x.Question.AnswerType.ToString(), IsRequired=x.Question.IsRequired,
                    HelpText=x.Question.HelpText
                }).ToListAsync();

            ViewBag.Items = questions;
            ViewBag.Token = token;
            return View(questionnaire);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load questionnaire {QuestionnaireId}.", id);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("DatabaseError");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int questionnaireId, string token, Dictionary<int, string?>? answers)
    {
        if (questionnaireId <= 0 || string.IsNullOrWhiteSpace(token))
            return BadRequest("اطلاعات ارسال‌شده معتبر نیست.");

        try
        {
            var participant = await db.Participants.SingleOrDefaultAsync(x => x.PublicToken == token);
            if (participant is null) return NotFound("شرکت‌کننده پیدا نشد.");

            var questionnaire = await db.Questionnaires
                .SingleOrDefaultAsync(x => x.Id == questionnaireId && x.Status == QuestionnaireStatus.Published);
            if (questionnaire is null) return NotFound("پرسشنامه منتشرشده پیدا نشد.");

            var questions = await db.QuestionnaireQuestions
                .Where(x => x.QuestionnaireId == questionnaireId && x.Question.Status == QuestionStatus.Active)
                .Select(x => x.Question).ToListAsync();
            if (questions.Count == 0) return BadRequest("این پرسشنامه هنوز سؤالی ندارد.");

            answers ??= new Dictionary<int, string?>();
            var allowedIds = questions.Select(x => x.Id).ToHashSet();
            if (answers.Keys.Any(id => !allowedIds.Contains(id)))
                return BadRequest("شناسه یکی از پاسخ‌ها معتبر نیست.");
            if (questions.Any(q => q.IsRequired &&
                (!answers.TryGetValue(q.Id, out var value) || string.IsNullOrWhiteSpace(value))))
                return BadRequest("لطفاً به تمام پرسش‌های الزامی پاسخ دهید.");

            var response = new Response
            {
                ParticipantId = participant.Id,
                QuestionnaireId = questionnaire.Id,
                Status = ResponseStatus.Submitted,
                StartedAtUtc = DateTime.UtcNow,
                SubmittedAtUtc = DateTime.UtcNow
            };
            foreach (var question in questions)
            {
                if (!answers.TryGetValue(question.Id, out var value) || string.IsNullOrWhiteSpace(value))
                    continue;
                response.Answers.Add(new Answer
                {
                    QuestionId = question.Id,
                    AnswerText = value.Trim(),
                    CreatedAtUtc = DateTime.UtcNow
                });
            }

            db.Responses.Add(response);
            // A single SaveChangesAsync is transactional for relational providers.
            // Avoid an explicit transaction because EnableRetryOnFailure is configured.
            await db.SaveChangesAsync();
            return View("ThankYou");
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Unable to submit answers for questionnaire {QuestionnaireId}. ExceptionType: {ExceptionType}. InnerException: {InnerException}",
                questionnaireId, ex.GetType().FullName, ex.InnerException?.ToString());
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("DatabaseError");
        }
    }
}
