using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ShopProject.MVC.ViewModels;

namespace ShopProject.MVC.Controllers;

/// <summary>Pages for failed requests; Program.cs sends them here, whatever HTTP method the request had.</summary>
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ErrorController : Controller
{
    [Route("/Error")]
    public IActionResult Index()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View("Error", new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    [Route("/Error/{code:int:range(400,499)}")]
    public IActionResult Status(int code)
    {
        Response.StatusCode = code;
        return View("Status", code);
    }
}
