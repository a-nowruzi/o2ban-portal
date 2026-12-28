using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using O2BAN.Portal.Data;
using O2BAN.Portal.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.LoginPath = "/Admin/Login";
    o.Cookie.Name = "O2BAN.Admin";
    o.Cookie.HttpOnly = true;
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
var cs = builder.Configuration.GetConnectionString("Default")
         ?? Environment.GetEnvironmentVariable("ConnectionStrings__Default");
if (string.IsNullOrWhiteSpace(cs) || cs.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("ConnectionStrings:Default must contain a configured MariaDB connection string.");
if (string.IsNullOrWhiteSpace(builder.Configuration["Admin:Username"]) ||
    string.IsNullOrWhiteSpace(builder.Configuration["Admin:PasswordHash"]))
    throw new InvalidOperationException("Admin:Username and Admin:PasswordHash must be configured.");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(cs, ServerVersion.AutoDetect(cs), mysql => mysql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null)));
builder.Services.AddSingleton<QuestionCatalog>();
builder.Services.AddScoped<AnalysisService>();

var app = builder.Build();
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Home/Error"); app.UseHsts(); }
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Code First bootstrap for a new installation. For production schema evolution, add EF migrations
// and replace EnsureCreatedAsync with MigrateAsync as documented in README.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
}
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapGet("/health", async (AppDbContext db) =>
{
    try { await db.Database.CanConnectAsync(); return Results.Ok(new { status = "ok", database = "connected" }); }
    catch { return Results.Problem("Database unavailable", statusCode: 503); }
});
app.Run();