using Dapper;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

public class ResearchController(Func<MySqlConnection> factory, ILogger<ResearchController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Start()
    {
        try
        {
            await using var db = factory();
            await db.OpenAsync();
            var roles = (await db.QueryAsync<JobRoleOption>(
                "SELECT Code, Title FROM JobRoles WHERE IsActive = 1 ORDER BY SortOrder, Title")).ToList();
            if (roles.Count == 0)
            {
                logger.LogWarning("No active job roles were found. Check whether database/seed.sql was executed.");
                ViewBag.PageError = "نقش شغلی فعالی در سامانه ثبت نشده است. ابتدا فایل seed.sql را روی دیتابیس اجرا کنید.";
            }
            return View(roles);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not load the research start page or JobRoles table.");
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("DatabaseError");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(ParticipantForm form)
    {
        if (string.IsNullOrWhiteSpace(form.FullName) || form.FullName.Trim().Length > 120 ||
            string.IsNullOrWhiteSpace(form.Role) || string.IsNullOrWhiteSpace(form.Seniority) || !form.Consent)
        {
            ModelState.AddModelError(string.Empty, "نام، سمت، سطح سازمانی و تأیید رضایت الزامی است.");
            return await ReturnStartWithErrors();
        }

        try
        {
            await using var db = factory();
            await db.OpenAsync();

            var validRole = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM JobRoles WHERE Code = @Role AND IsActive = 1", new { form.Role });
            var validSeniority = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM SeniorityLevels WHERE Code = @Seniority AND IsActive = 1", new { form.Seniority });
            if (validRole == 0 || validSeniority == 0)
            {
                ModelState.AddModelError(string.Empty, "سمت یا سطح سازمانی انتخاب‌شده معتبر نیست.");
                return await ReturnStartWithErrors();
            }

            var token = Guid.NewGuid().ToString("N");
            await db.ExecuteAsync("""
                INSERT INTO Participants
                    (FullName, OrganizationName, JobRoleCode, SeniorityCode, Industry, ConsentAtUtc, PublicToken)
                VALUES
                    (@FullName, @Organization, @Role, @Seniority, @Industry, UTC_TIMESTAMP(), @Token)
                """, new
            {
                FullName = form.FullName.Trim(),
                Organization = string.IsNullOrWhiteSpace(form.Organization) ? null : form.Organization.Trim(),
                form.Role,
                form.Seniority,
                Industry = string.IsNullOrWhiteSpace(form.Industry) ? null : form.Industry.Trim(),
                Token = token
            });

            var questionnaires = (await db.QueryAsync<QuestionnaireSummary>("""
                SELECT DISTINCT q.Id, q.Title, q.Description
                FROM Questionnaires q
                INNER JOIN QuestionnaireRoleTargets t ON t.QuestionnaireId = q.Id
                WHERE t.JobRoleCode = @Role
                  AND (t.SeniorityCode IS NULL OR t.SeniorityCode = @Seniority)
                  AND q.Status = 'Published'
                ORDER BY q.SortOrder, q.Id
                """, new { form.Role, form.Seniority })).ToList();

            ViewBag.Token = token;
            ViewBag.NoQuestionnaires = questionnaires.Count == 0;
            return View("SelectQuestionnaire", questionnaires);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not create participant or load matched questionnaires.");
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("DatabaseError");
        }
    }

    private async Task<IActionResult> ReturnStartWithErrors()
    {
        try
        {
            await using var db = factory();
            await db.OpenAsync();
            return View("Start", (await db.QueryAsync<JobRoleOption>(
                "SELECT Code, Title FROM JobRoles WHERE IsActive = 1 ORDER BY SortOrder, Title")).ToList());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not reload roles after form validation failed.");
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
            await using var db = factory();
            await db.OpenAsync();
            var participantExists = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM Participants WHERE PublicToken = @token", new { token });
            if (participantExists == 0) return NotFound("نشانی شرکت‌کننده معتبر نیست.");

            var questionnaire = await db.QuerySingleOrDefaultAsync<QuestionnaireSummary>(
                "SELECT Id, Title, Description FROM Questionnaires WHERE Id = @id AND Status = 'Published'", new { id });
            if (questionnaire is null) return NotFound();

            var questions = (await db.QueryAsync<QuestionItem>("""
                SELECT x.Id, x.QuestionText, x.AnswerType, x.IsRequired
                FROM Questions x
                INNER JOIN QuestionnaireQuestions l ON l.QuestionId = x.Id
                WHERE l.QuestionnaireId = @id AND x.Status = 'Active'
                ORDER BY l.SortOrder, l.Id
                """, new { id })).ToList();
            ViewBag.Items = questions;
            ViewBag.Token = token;
            return View(questionnaire);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not load questionnaire {QuestionnaireId}.", id);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("DatabaseError");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int questionnaireId, string token, Dictionary<int, string?>? answers)
    {
        if (questionnaireId <= 0 || string.IsNullOrWhiteSpace(token)) return BadRequest("اطلاعات ارسال‌شده معتبر نیست.");
        try
        {
            await using var db = factory();
            await db.OpenAsync();
            await using var tx = await db.BeginTransactionAsync();

            var participantId = await db.QuerySingleOrDefaultAsync<long?>(
                "SELECT Id FROM Participants WHERE PublicToken = @token", new { token }, tx);
            if (participantId is null) return NotFound("شرکت‌کننده پیدا نشد.");

            var published = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM Questionnaires WHERE Id = @questionnaireId AND Status = 'Published'",
                new { questionnaireId }, tx);
            if (published == 0) return NotFound("پرسشنامه منتشرشده پیدا نشد.");

            var questions = (await db.QueryAsync<QuestionItem>("""
                SELECT x.Id, x.QuestionText, x.AnswerType, x.IsRequired
                FROM Questions x
                INNER JOIN QuestionnaireQuestions l ON l.QuestionId = x.Id
                WHERE l.QuestionnaireId = @questionnaireId AND x.Status = 'Active'
                """, new { questionnaireId }, tx)).ToList();
            if (questions.Count == 0) return BadRequest("این پرسشنامه هنوز سؤالی ندارد.");

            answers ??= new Dictionary<int, string?>();
            var allowedIds = questions.Select(q => q.Id).ToHashSet();
            if (answers.Keys.Any(id => !allowedIds.Contains(id))) return BadRequest("شناسه یکی از پاسخ‌ها معتبر نیست.");
            if (questions.Any(q => q.IsRequired && (!answers.TryGetValue(q.Id, out var value) || string.IsNullOrWhiteSpace(value))))
                return BadRequest("لطفاً به تمام پرسش‌های الزامی پاسخ دهید.");

            await db.ExecuteAsync("""
                INSERT INTO Responses (ParticipantId, QuestionnaireId, Status, StartedAtUtc, SubmittedAtUtc)
                VALUES (@participantId, @questionnaireId, 'Submitted', UTC_TIMESTAMP(), UTC_TIMESTAMP())
                """, new { participantId, questionnaireId }, tx);
            var responseId = await db.ExecuteScalarAsync<long>("SELECT LAST_INSERT_ID()", transaction: tx);

            foreach (var question in questions)
            {
                if (!answers.TryGetValue(question.Id, out var answer) || string.IsNullOrWhiteSpace(answer)) continue;
                await db.ExecuteAsync(
                    "INSERT INTO Answers (ResponseId, QuestionId, AnswerText) VALUES (@responseId, @questionId, @answer)",
                    new { responseId, questionId = question.Id, answer = answer.Trim() }, tx);
            }

            await tx.CommitAsync();
            return View("ThankYou");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not submit answers for questionnaire {QuestionnaireId}.", questionnaireId);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("DatabaseError");
        }
    }
}
