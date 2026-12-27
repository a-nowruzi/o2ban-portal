using MarketResearchPortal.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace MarketResearchPortal.Web.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ResearchDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");

        // Code First: schema is created from ResearchDbContext, not from hand-written SQL.
        await db.Database.EnsureCreatedAsync();

        if (!await db.SeniorityLevels.AnyAsync())
        {
            db.SeniorityLevels.AddRange(
                new SeniorityLevel { Code="expert", Title="کارشناس", SortOrder=1, IsActive=true },
                new SeniorityLevel { Code="supervisor", Title="سرپرست", SortOrder=2, IsActive=true },
                new SeniorityLevel { Code="manager", Title="مدیر", SortOrder=3, IsActive=true },
                new SeniorityLevel { Code="executive", Title="مدیر ارشد / مدیرعامل", SortOrder=4, IsActive=true });
        }

        if (!await db.JobRoles.AnyAsync())
        {
            db.JobRoles.AddRange(new[]
            {
                new JobRole { Code="purchase-specialist", Title="کارشناس خرید", GroupCode="Buyer", SortOrder=1 },
                new JobRole { Code="purchase-manager", Title="مدیر خرید", GroupCode="Buyer", SortOrder=2 },
                new JobRole { Code="supply-specialist", Title="کارشناس تأمین", GroupCode="Buyer", SortOrder=3 },
                new JobRole { Code="supply-manager", Title="مدیر تأمین", GroupCode="Buyer", SortOrder=4 },
                new JobRole { Code="commercial-manager", Title="مدیر بازرگانی", GroupCode="Buyer", SortOrder=5 },
                new JobRole { Code="scm-manager", Title="مدیر زنجیره تأمین", GroupCode="Buyer", SortOrder=6 },
                new JobRole { Code="supplier-sales", Title="کارشناس فروش تأمین‌کننده", GroupCode="Supplier", SortOrder=7 },
                new JobRole { Code="supplier-sales-manager", Title="مدیر فروش تأمین‌کننده", GroupCode="Supplier", SortOrder=8 },
                new JobRole { Code="supplier-ceo", Title="مدیرعامل شرکت تأمین‌کننده", GroupCode="Supplier", SortOrder=9 },
                new JobRole { Code="logistics-manager", Title="مدیر انبار و لجستیک", GroupCode="Operations", SortOrder=10 },
                new JobRole { Code="quality-specialist", Title="کارشناس کنترل کیفیت", GroupCode="Quality", SortOrder=11 },
                new JobRole { Code="quality-manager", Title="مدیر کیفیت", GroupCode="Quality", SortOrder=12 },
                new JobRole { Code="contract-specialist", Title="کارشناس قراردادها و مناقصات", GroupCode="Commercial", SortOrder=13 },
                new JobRole { Code="executive", Title="مدیر ارشد / مدیرعامل سازمان خریدار", GroupCode="Executive", SortOrder=14 }
            });
        }

        if (!await db.ResearchDomains.AnyAsync())
        {
            var domains = new[]
            {
                ("planning","برنامه‌ریزی خرید","نیازسنجی و بودجه"),
                ("supplier-discovery","شناسایی تأمین‌کننده","کشف منابع مناسب"),
                ("supplier-validation","ارزیابی و اعتبارسنجی","توانمندی و شواهد"),
                ("rfq","استعلام و RFQ","ارسال درخواست و دریافت پیشنهاد"),
                ("evaluation","ارزیابی پیشنهادها","مقایسه قیمت و شرایط"),
                ("contracts","مذاکره و قرارداد","تعهدات و شرایط پرداخت"),
                ("orders","سفارش‌گذاری","ثبت و کنترل سفارش"),
                ("inventory","موجودی و ظرفیت","موجودی و ظرفیت عرضه"),
                ("delivery","تحویل و لجستیک","زمان تحویل و مغایرت"),
                ("quality","کیفیت و عملکرد","کیفیت و ارزیابی"),
                ("risk","مدیریت ریسک","وابستگی و ریسک تأمین"),
                ("technology","فناوری و داده","سیستم‌ها و گزارش‌گیری")
            };
            db.ResearchDomains.AddRange(domains.Select((d,i) => new ResearchDomain { Code=d.Item1, Title=d.Item2, Description=d.Item3, SortOrder=i+1 }));
        }

        await db.SaveChangesAsync();

        if (!await db.Questionnaires.AnyAsync())
        {
            db.Questionnaires.AddRange(
                new Questionnaire { Code="BUYER_CORE_V1", Title="شناخت فرایند خرید سازمانی", Description="تجربه واقعی خرید، ارزیابی تأمین‌کننده، استعلام و تحویل.", VersionNo=1, Status=QuestionnaireStatus.Published, SortOrder=1, PublishedAtUtc=DateTime.UtcNow, CreatedAtUtc=DateTime.UtcNow },
                new Questionnaire { Code="SUPPLIER_CORE_V1", Title="شناخت چالش‌های تأمین‌کنندگان", Description="جذب مشتری سازمانی، دریافت درخواست و ارائه پیشنهاد.", VersionNo=1, Status=QuestionnaireStatus.Published, SortOrder=2, PublishedAtUtc=DateTime.UtcNow, CreatedAtUtc=DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        if (!await db.QuestionnaireRoleTargets.AnyAsync())
        {
            var buyer = await db.Questionnaires.SingleAsync(x => x.Code == "BUYER_CORE_V1");
            var supplier = await db.Questionnaires.SingleAsync(x => x.Code == "SUPPLIER_CORE_V1");
            var roles = await db.JobRoles.ToListAsync();
            db.QuestionnaireRoleTargets.AddRange(
                roles.Where(x => x.GroupCode != "Supplier").Select(x => new QuestionnaireRoleTarget { QuestionnaireId=buyer.Id, JobRoleCode=x.Code })
                .Concat(roles.Where(x => x.GroupCode == "Supplier").Select(x => new QuestionnaireRoleTarget { QuestionnaireId=supplier.Id, JobRoleCode=x.Code })));
            await db.SaveChangesAsync();
        }

        if (!await db.Questions.AnyAsync())
        {
            var domainIds = await db.ResearchDomains.ToDictionaryAsync(x => x.Code, x => x.Id);
            var questionSeeds = new[]
            {
                new { Code="BUY_001", Domain="planning", Text="آخرین درخواست خریدی که از ابتدا تا تحویل مدیریت کردید را مرحله‌به‌مرحله توضیح می‌دهید؟", Help="روی یک نمونه واقعی تمرکز کنید.", Type=AnswerType.text, Objective="شناخت جریان واقعی خرید" },
                new { Code="BUY_002", Domain="supplier-discovery", Text="در آخرین موردی که به تأمین‌کننده جدید نیاز داشتید، چگونه گزینه‌ها را شناسایی کردید؟", Help="منابع اطلاعاتی و زمان صرف‌شده را مشخص کنید.", Type=AnswerType.text, Objective="کشف دشواری شناسایی" },
                new { Code="BUY_003", Domain="supplier-validation", Text="در آخرین ارزیابی تأمین‌کننده جدید، چه اطلاعاتی را نتوانستید به‌سادگی تأیید کنید؟", Help="در صورت امکان نمونه مشخص بیان کنید.", Type=AnswerType.text, Objective="کشف شکاف اعتبارسنجی" },
                new { Code="BUY_004", Domain="rfq", Text="در سه ماه گذشته چند درخواست استعلام به دلیل ناقص بودن مشخصات نیازمند رفت‌وبرگشت شده است؟", Help="عدد تقریبی را وارد کنید.", Type=AnswerType.number, Objective="اندازه‌گیری اصطکاک RFQ" },
                new { Code="BUY_005", Domain="evaluation", Text="در آخرین مقایسه پیشنهادها، کدام معیارها تصمیم‌گیری را دشوار کردند؟", Help="برای مثال قیمت کل، کیفیت، تحویل و پرداخت.", Type=AnswerType.text, Objective="شناخت دشواری مقایسه" },
                new { Code="BUY_006", Domain="delivery", Text="آخرین تأخیر یا مغایرت مهم در تحویل چه پیامدی برای سازمان داشت؟", Help="اثر بر هزینه یا عملیات را شرح دهید.", Type=AnswerType.text, Objective="اندازه‌گیری پیامد تحویل" },
                new { Code="SUP_001", Domain="supplier-discovery", Text="آخرین مشتری سازمانی جدید شما از چه مسیری با شرکتتان آشنا شد؟", Help="مسیر واقعی جذب مشتری را شرح دهید.", Type=AnswerType.text, Objective="شناخت کانال جذب" },
                new { Code="SUP_002", Domain="rfq", Text="در سه ماه گذشته چند درخواست قیمت دریافت کردید که اطلاعات کافی برای تهیه پیشنهاد نداشت؟", Help="عدد تقریبی را وارد کنید.", Type=AnswerType.number, Objective="اندازه‌گیری کیفیت RFQ" },
                new { Code="SUP_003", Domain="supplier-validation", Text="در آخرین مذاکره با خریدار جدید، برای اثبات توانمندی شرکت چه مدارکی ارائه کردید؟", Help="مشخص کنید کدام شواهد درخواست شد.", Type=AnswerType.text, Objective="شناخت موانع اعتماد" },
                new { Code="SUP_004", Domain="rfq", Text="در آخرین موردی که برای تهیه پیشنهاد زمان گذاشتید اما به سفارش نرسیدید، چه اتفاقی افتاد؟", Help="یک نمونه واقعی و علت را توضیح دهید.", Type=AnswerType.text, Objective="کشف هزینه فرصت" },
                new { Code="SUP_005", Domain="inventory", Text="چگونه موجودی یا ظرفیت قابل تعهد شرکت را به خریدار اعلام و به‌روز می‌کنید؟", Help="ابزار و تناوب به‌روزرسانی را بیان کنید.", Type=AnswerType.text, Objective="شناخت دقت ظرفیت" }
            };
            foreach (var s in questionSeeds)
                db.Questions.Add(new Question { Code=s.Code, DomainId=domainIds[s.Domain], QuestionText=s.Text, HelpText=s.Help, AnswerType=s.Type, IsRequired=true, Status=QuestionStatus.Active, ResearchObjective=s.Objective });
            await db.SaveChangesAsync();

            var buyerQ = await db.Questionnaires.SingleAsync(x => x.Code == "BUYER_CORE_V1");
            var supplierQ = await db.Questionnaires.SingleAsync(x => x.Code == "SUPPLIER_CORE_V1");
            var questions = await db.Questions.ToListAsync();
            db.QuestionnaireQuestions.AddRange(
                questions.Where(x => x.Code.StartsWith("BUY_")).Select((x,i) => new QuestionnaireQuestion { QuestionnaireId=buyerQ.Id, QuestionId=x.Id, SortOrder=i+1 })
                .Concat(questions.Where(x => x.Code.StartsWith("SUP_")).Select((x,i) => new QuestionnaireQuestion { QuestionnaireId=supplierQ.Id, QuestionId=x.Id, SortOrder=i+1 })));
            await db.SaveChangesAsync();
        }

        logger.LogInformation("Code First database initialization completed. Roles: {RoleCount}, questionnaires: {QuestionnaireCount}",
            await db.JobRoles.CountAsync(), await db.Questionnaires.CountAsync());
    }
}
