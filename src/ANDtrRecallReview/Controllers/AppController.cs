using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace ANDtrRecallReview.Controllers;

/// <summary>Base controller with helpers shared by all controllers.</summary>
public abstract class AppController : Controller
{
    /// <summary>Id of the logged-in user (stored in the login cookie).</summary>
    protected int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    /// <summary>Shows a one-off message on the next page.</summary>
    protected void Flash(string message, bool isError = false)
    {
        TempData[isError ? "Error" : "Message"] = message;
    }
}
