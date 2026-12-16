using ANDtrRecallReview.Data;
using ANDtrRecallReview.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ANDtrRecallReview.Controllers;

/// <summary>Customer area: shared reviews, notices, employee comments and customer comments (US10-US12).</summary>
[Authorize(Roles = "Customer")]
public class CustomerController : AppController
{
    private readonly AppDbContext _db;

    public CustomerController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Reviews shared with the logged-in customer only (US10).</summary>
    public IActionResult Index()
    {
        var userId = CurrentUserId;
        var shares = _db.ReviewShares.AsNoTracking()
            .Where(s => s.CustomerId == userId)
            .Include(s => s.Review).ThenInclude(r => r!.Items)
            .Include(s => s.Review).ThenInclude(r => r!.CreatedBy)
            .OrderByDescending(s => s.SharedDate)
            .ToList();
        return View(shares);
    }

    /// <summary>Read-only view of a shared review with all comments (US11).</summary>
    public IActionResult Review(int id)
    {
        var userId = CurrentUserId;
        var review = _db.RiskReviews.AsNoTracking()
            .Where(r => r.ReviewId == id && r.Shares.Any(s => s.CustomerId == userId))
            .Include(r => r.Items).ThenInclude(i => i.Notice).ThenInclude(n => n!.Firm)
            .Include(r => r.Items).ThenInclude(i => i.Comments).ThenInclude(c => c.User)
            .Include(r => r.Shares.Where(s => s.CustomerId == userId)) // only this customer's share
            .Include(r => r.CreatedBy)
            .AsSplitQuery()
            .FirstOrDefault();
        return review is null ? NotFound() : View(review);
    }

    /// <summary>Adds a customer comment to a notice in a shared review (US12).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult AddComment(int itemId, string? text)
    {
        var userId = CurrentUserId;
        var item = _db.ReviewItems.FirstOrDefault(i =>
            i.ReviewItemId == itemId && i.Review!.Shares.Any(s => s.CustomerId == userId));
        if (item is null)
        {
            return NotFound();
        }

        var error = CommentRules.Validate(text);
        if (error is not null)
        {
            Flash(error, isError: true);
        }
        else
        {
            _db.Comments.Add(new Comment
            {
                ReviewItemId = itemId,
                UserId = userId,
                Text = text!.Trim(),
                CreatedAt = DateTime.Now
            });
            _db.SaveChanges();
        }
        return RedirectToAction(nameof(Review), null, new { id = item.ReviewId }, "item-" + itemId);
    }
}
