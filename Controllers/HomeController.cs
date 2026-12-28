using Microsoft.AspNetCore.Mvc;
using O2BAN.Portal.Services;
namespace O2BAN.Portal.Controllers;
public class HomeController(QuestionCatalog catalog) : Controller
{
    public IActionResult Index() => View();
    [HttpGet("/api/questions")] public IActionResult Questions() => Json(catalog.All);
    public IActionResult Privacy() => View();
    public IActionResult Error() => View();
}