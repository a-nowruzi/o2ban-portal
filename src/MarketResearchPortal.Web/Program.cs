using Dapper;
using Microsoft.AspNetCore.HttpOverrides;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Coolify's reverse proxy is the trusted ingress. The app is not published directly to the host.
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:Default در تنظیمات برنامه تعریف نشده است.");

builder.Services.AddScoped<Func<MySqlConnection>>(_ => () => new MySqlConnection(connectionString));

var app = builder.Build();

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// TLS is terminated by Coolify's reverse proxy. Do not redirect inside the container.
app.UseStaticFiles();
app.UseRouting();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/health/db", CheckDatabase);

static async Task<IResult> CheckDatabase(Func<MySqlConnection> factory, ILogger<Program> logger)
{
    try
    {
        await using var db = factory();
        await db.OpenAsync();
        var activeRoles = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM JobRoles WHERE IsActive = 1");
        return Results.Ok(new { status = "ok", database = "connected", activeJobRoles = activeRoles });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database health check failed");
        return Results.Problem("اتصال به پایگاه داده برقرار نشد.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();
