using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ANDtrRecallReview.Controllers;

public class HomeController : AppController
{
    /// <summary>Sends each user to their own start page.</summary>
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return RedirectToAction("Login", "Account");
        }
        return User.IsInRole("Employee")
            ? RedirectToAction("Index", "Notices")
            : RedirectToAction("Index", "Customer");
    }

    /// <summary>Friendly page for unexpected errors (production only).</summary>
    public IActionResult Error()
    {
        ViewData["RequestId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View();
    }

    /// <summary>Friendly page for 404 and other status codes.</summary>
    [Route("Home/HttpStatus/{code:int}")]
    public IActionResult HttpStatus(int code)
    {
        ViewData["Code"] = code;
        return View("StatusCode");
    }
}
