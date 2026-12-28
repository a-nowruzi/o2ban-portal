using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using O2BAN.Portal.Data;
using O2BAN.Portal.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.LoginPath = "/Admin/Login";
    o.Cookie.Name = "O2BAN.Admin";
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
    o.Events = new CookieAuthenticationEvents
    {
        OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api")) { context.Response.StatusCode = 401; return Task.CompletedTask; }
            context.Response.Redirect(context.RedirectUri); return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();
var cs = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(cs) || cs.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("ConnectionStrings:Default را در appsettings.json یا تنظیمات محیط Coolify تکمیل کنید.");
if (string.IsNullOrWhiteSpace(builder.Configuration["Admin:Username"]) ||
    string.IsNullOrWhiteSpace(builder.Configuration["Admin:PasswordHash"]))
    throw new InvalidOperationException("Admin:Username و Admin:PasswordHash باید تنظیم شوند.");
var serverVersion = builder.Configuration["Database:ServerVersion"] ?? "11.4.0-mariadb";
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(cs, new MariaDbServerVersion(Version.Parse(serverVersion)), mysql =>
        mysql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null)));
builder.Services.AddSingleton<QuestionCatalog>();
builder.Services.AddScoped<AnalysisService>();
var permitLimit = builder.Configuration.GetValue("Security:RateLimit:PermitLimit", 20);
var windowSeconds = builder.Configuration.GetValue("Security:RateLimit:WindowSeconds", 600);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("survey-submit", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, permitLimit),
            Window = TimeSpan.FromSeconds(Math.Max(30, windowSeconds)),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

var app = builder.Build();
if (builder.Configuration.GetValue("Security:ForwardedHeaders", true)) app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    if (builder.Configuration.GetValue("Security:Hsts", true)) app.UseHsts();
}
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Code First bootstrap for a fresh installation. Existing databases are not destructively recreated.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var retries = 0;
    while (true)
    {
        try { await db.Database.EnsureCreatedAsync(); break; }
        catch (Exception ex) when (retries++ < 10)
        {
            logger.LogWarning(ex, "Database is not ready; retry {Attempt}/10", retries);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
{
    try { await db.Database.CanConnectAsync(ct); return Results.Ok(new { status = "ok", database = "connected" }); }
    catch { return Results.Problem("Database unavailable", statusCode: 503); }
});
app.Run();
