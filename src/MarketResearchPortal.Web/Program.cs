using MarketResearchPortal.Web.Data;
using Microting.EntityFrameworkCore.MySql;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString) || connectionString.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("ConnectionStrings:Default is not configured. Set it in appsettings.json or Coolify environment variable ConnectionStrings__Default.");

builder.Services.AddDbContext<ResearchDbContext>(options =>
    options.UseMySql(connectionString, new MariaDbServerVersion(new Version(11, 4, 0)),
        mysql => mysql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null)));

var app = builder.Build();

// Create schema from EF Core entity configuration and insert initial research data.
try
{
    await DatabaseInitializer.InitializeAsync(app.Services);
}
catch (Exception ex)
{
    app.Logger.LogCritical(ex, "Database Code First initialization failed. Check DB host, credentials, permissions and database state.");
    throw;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.MapGet("/health", () => Results.Ok(new { status = "ok", application = "MarketResearchPortal" }));
app.MapGet("/health/db", async (ResearchDbContext db) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync();
        if (!canConnect) return Results.Problem("Database connection unavailable.", statusCode: 503);
        var roles = await db.JobRoles.CountAsync(x => x.IsActive);
        var questionnaires = await db.Questionnaires.CountAsync(x => x.Status == MarketResearchPortal.Web.Models.QuestionnaireStatus.Published);
        return Results.Ok(new { status = "ok", database = "connected", activeRoles = roles, publishedQuestionnaires = questionnaires });
    }
    catch
    {
        return Results.Problem("Database health check failed.", statusCode: 503);
    }
});

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();
