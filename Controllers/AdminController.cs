using System.Security.Cryptography;
using System.Text;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using O2BAN.Portal.Services;

namespace O2BAN.Portal.Controllers;

public class AdminController(IConfiguration config, AnalysisService analysis) : Controller
{
    [AllowAnonymous]
    public IActionResult Login() => View();

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string username, string password)
    {
        var expectedUser = config["Admin:Username"] ?? "";
        var passwordHash = config["Admin:PasswordHash"] ?? "";
        if (!FixedEquals(username ?? "", expectedUser) || !VerifyPassword(password ?? "", passwordHash))
        {
            ModelState.AddModelError("", "نام کاربری یا رمز عبور صحیح نیست.");
            return View();
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, expectedUser),
            new Claim(ClaimTypes.Role, "Administrator")
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        return RedirectToAction(nameof(Dashboard));
    }

    [Authorize(Roles = "Administrator")]
    public IActionResult Dashboard() => View();

    [Authorize(Roles = "Administrator"), HttpGet("/api/admin/analysis")]
    public async Task<IActionResult> Analysis(CancellationToken ct) =>
        Ok(await analysis.BuildAsync(ct));

    [Authorize(Roles = "Administrator"), HttpGet("/api/admin/interview-leads")]
    public async Task<IActionResult> InterviewLeads(CancellationToken ct) =>
        Ok(await analysis.GetInterviewLeadsAsync(ct));

    [Authorize(Roles = "Administrator"), HttpGet("/api/admin/qualitative-responses")]
    public async Task<IActionResult> QualitativeResponses(CancellationToken ct) =>
        Ok(await analysis.GetQualitativeResponsesAsync(ct));

    [Authorize(Roles = "Administrator"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    private static bool FixedEquals(string a, string b)
    {
        var aa = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return aa.Length == bb.Length && CryptographicOperations.FixedTimeEquals(aa, bb);
    }

    // Format: pbkdf2-sha256$iterations$base64-salt$base64-hash
    private static bool VerifyPassword(string password, string encoded)
    {
        var parts = encoded.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2-sha256" ||
            !int.TryParse(parts[1], out var iterations) ||
            iterations < 210_000 || iterations > 2_000_000)
            return false;

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            if (salt.Length < 16 || expected.Length < 32) return false;
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
        catch (ArgumentException) { return false; }
    }
}
