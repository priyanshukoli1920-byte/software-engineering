using ANDtrRecallReview.Data;
using ANDtrRecallReview.Models;
using ANDtrRecallReview.Services;
using ANDtrRecallReview.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ANDtrRecallReview.Controllers;

/// <summary>Search notices (US2, US3, US13, US14) and notice details (US4).</summary>
[Authorize]
public class NoticesController : AppController
{
    private readonly AppDbContext _db;
    private readonly NoticeSearchService _search;

    public NoticesController(AppDbContext db, NoticeSearchService search)
    {
        _db = db;
        _search = search;
    }

    // GET /Notices?Q=luer&Classes=1&Page=2 ...
    [Authorize(Roles = "Employee")]
    public IActionResult Index([FromQuery] NoticeSearchViewModel model)
    {
        if (ModelState.IsValid)
        {
            var notices = _db.RecallNotices.AsNoTracking()
                .Include(n => n.Firm)
                .Include(n => n.ProductCode);
            _search.Search(notices, model);
        }

        model.CodeOptions = _db.ProductCodes.AsNoTracking()
            .OrderBy(p => p.Code)
            .Select(p => new SelectListItem(p.Code + " - " + p.Name, p.Code))
            .ToList();
        model.FirmOptions = _db.Firms.AsNoTracking()
            .OrderBy(f => f.FirmName).ThenBy(f => f.FeiNumber)
            .ToList()
            .Select(f => new SelectListItem(f.DisplayName, f.FirmId.ToString()))
            .ToList();

        return View(model);
    }

    // GET /Notices/Details/5
    public IActionResult Details(int id, string? back = null)
    {
        var notice = _db.RecallNotices.AsNoTracking()
            .Include(n => n.Firm)
            .Include(n => n.ProductCode)
            .FirstOrDefault(n => n.NoticeId == id);
        if (notice is null)
        {
            return NotFound();
        }

        var isEmployee = User.IsInRole("Employee");
        if (!isEmployee)
        {
            // Customers may only open notices that are part of a review shared with them
            var userId = CurrentUserId;
            var shared = _db.ReviewItems.Any(i => i.NoticeId == id &&
                                                 i.Review!.Shares.Any(s => s.CustomerId == userId));
            if (!shared)
            {
                return Forbid();
            }
        }

        var model = new NoticeDetailsViewModel
        {
            Notice = notice,
            BackUrl = back is not null && Url.IsLocalUrl(back) ? back : null,
            OtherListings = _db.RecallNotices.AsNoTracking()
                .Include(n => n.ProductCode)
                .Where(n => n.RecallNumber == notice.RecallNumber && n.NoticeId != notice.NoticeId)
                .ToList(),
            FirmNoticeCount = _db.RecallNotices.Count(n => n.FirmId == notice.FirmId)
        };

        if (isEmployee)
        {
            var userId = CurrentUserId;
            var myReviews = _db.RiskReviews.AsNoTracking()
                .Where(r => r.CreatedById == userId)
                .Include(r => r.Items)
                .OrderByDescending(r => r.CreatedDate)
                .ToList();
            model.AlreadyIn = myReviews.Where(r => r.Items.Any(i => i.NoticeId == id)).ToList();
            model.MyReviews = myReviews
                .Where(r => r.Status == ReviewStatus.InProgress && r.Items.All(i => i.NoticeId != id))
                .Select(r => new SelectListItem(r.Title, r.ReviewId.ToString()))
                .ToList();
        }

        return View(model);
    }
}
