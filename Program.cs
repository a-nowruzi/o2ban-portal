using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using O2BanSurvey;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("MariaDb");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings__MariaDb with a MariaDB connection string before starting the application.");
var serverVersionText = builder.Configuration["Database:ServerVersion"] ?? "10.11";
var serverVersion = new MariaDbServerVersion(Version.Parse(serverVersionText));
builder.Services.AddDbContext<SurveyDbContext>(options => options.UseMySql(connectionString, serverVersion));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SurveyDbContext>();
    var retries = builder.Configuration.GetValue<int>("Database:StartupRetries", 30);
    var delayMs = builder.Configuration.GetValue<int>("Database:StartupRetryDelayMilliseconds", 2000);
    if (builder.Configuration.GetValue("Database:CreateSchemaOnStartup", true))
    {
        for (var attempt = 1; ; attempt++)
        {
            try { await db.Database.EnsureCreatedAsync(); break; }
            catch when (attempt < retries) { await Task.Delay(delayMs); }
        }
    }
}

app.MapGet("/api/health", async (SurveyDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ok", database = "connected" }) : Results.StatusCode(503));

app.MapPost("/api/responses", async (SubmitResponse request, SurveyDbContext db, CancellationToken ct) =>
{
    if (request.Answers is null || !Enumerable.Range(1, 43).All(i => request.Answers.ContainsKey($"Q{i:00}")))
        return Results.BadRequest(new { message = "پاسخ هر ۴۳ سؤال باید در درخواست وجود داشته باشد." });
    var code = string.IsNullOrWhiteSpace(request.OrganizationCode) ? $"ORG-{Guid.NewGuid():N}"[..12].ToUpperInvariant() : request.OrganizationCode.Trim();
    var response = new SurveyResponse { OrganizationCode = code, Answers = request.Answers, CreatedAtUtc = DateTime.UtcNow };
    db.Responses.Add(response);
    await db.SaveChangesAsync(ct);
    return Results.Created($"/api/responses/{response.Id}", new { response.Id, response.OrganizationCode, response.CreatedAtUtc });
});

app.MapGet("/api/analysis", async (SurveyDbContext db, CancellationToken ct) =>
{
    var responses = await db.Responses.AsNoTracking().ToListAsync(ct);
    return Results.Ok(Analysis.Build(responses));
});

app.MapGet("/health", async (SurveyDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ok", database = "connected" }) : Results.StatusCode(503));
app.Run();
