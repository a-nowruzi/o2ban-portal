using Microsoft.AspNetCore.Mvc;

public class HomeController(ILogger<HomeController> logger) : Controller
{
    public IActionResult Index() => View();

    [Route("Home/Error")]
    public IActionResult Error()
    {
        var requestId = HttpContext.TraceIdentifier;
        logger.LogError("An unhandled request error occurred. TraceId: {TraceId}", requestId);
        ViewBag.RequestId = requestId;
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View();
    }
}
