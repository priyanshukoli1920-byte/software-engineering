using ANDtrRecallReview.Data;
using ANDtrRecallReview.Models;
using ANDtrRecallReview.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ANDtrRecallReview.Controllers;

/// <summary>Sharing a risk review with customers (US9).</summary>
[Authorize(Roles = "Employee")]
public class SharesController : AppController
{
    private readonly AppDbContext _db;

    public SharesController(AppDbContext db)
    {
        _db = db;
    }

    private RiskReview? LoadMyReview(int reviewId)
    {
        var userId = CurrentUserId;
        return _db.RiskReviews
            .Include(r => r.Shares).ThenInclude(s => s.Customer)
            .FirstOrDefault(r => r.ReviewId == reviewId && r.CreatedById == userId);
    }

    [HttpGet]
    public IActionResult Create(int reviewId)
    {
        var review = LoadMyReview(reviewId);
        if (review is null)
        {
            return NotFound();
        }
        return View(BuildModel(review));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create(int reviewId, int? customerId)
    {
        var review = LoadMyReview(reviewId);
        if (review is null)
        {
            return NotFound();
        }

        var customer = customerId is null
            ? null
            : _db.Users.FirstOrDefault(u => u.UserId == customerId && u.Role == UserRole.Customer);
        if (customer is null)
        {
            ModelState.AddModelError("CustomerId", "Choose a customer.");
            return View(BuildModel(review));
        }
        if (review.Shares.Any(s => s.CustomerId == customer.UserId))
        {
            ModelState.AddModelError("CustomerId", "This review is already shared with that customer.");
            return View(BuildModel(review));
        }

        _db.ReviewShares.Add(new ReviewShare
        {
            ReviewId = reviewId,
            CustomerId = customer.UserId,
            SharedDate = DateTime.Now
        });
        _db.SaveChanges();
        Flash($"Review shared with {customer.FullName} ({customer.CompanyName}).");
        return RedirectToAction("Details", "RiskReviews", new { id = reviewId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Remove(int shareId)
    {
        var userId = CurrentUserId;
        var share = _db.ReviewShares.FirstOrDefault(s => s.ShareId == shareId && s.Review!.CreatedById == userId);
        if (share is null)
        {
            return NotFound();
        }
        _db.ReviewShares.Remove(share);
        _db.SaveChanges();
        Flash("Sharing removed. The customer can no longer see this review.");
        return RedirectToAction("Create", new { reviewId = share.ReviewId });
    }

    private ShareViewModel BuildModel(RiskReview review)
    {
        var sharedWith = review.Shares.Select(s => s.CustomerId).ToList();
        return new ShareViewModel
        {
            Review = review,
            Customers = _db.Users.AsNoTracking()
                .Where(u => u.Role == UserRole.Customer && !sharedWith.Contains(u.UserId))
                .OrderBy(u => u.CompanyName).ThenBy(u => u.FullName)
                .ToList()
                .Select(u => new SelectListItem($"{u.CompanyName} - {u.FullName}", u.UserId.ToString()))
                .ToList()
        };
    }
}
