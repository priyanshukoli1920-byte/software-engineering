using ANDtrRecallReview.Data;
using ANDtrRecallReview.Models;
using ANDtrRecallReview.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ANDtrRecallReview.Controllers;

/// <summary>Employee risk reviews: create, add notices, comment, edit, remove and report (US5-US8, US15).</summary>
[Authorize(Roles = "Employee")]
public class RiskReviewsController : AppController
{
    private readonly AppDbContext _db;

    public RiskReviewsController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Only reviews created by the logged-in employee.</summary>
    private IQueryable<RiskReview> MyReviews => _db.RiskReviews.Where(r => r.CreatedById == CurrentUserId);

    /// <summary>Loads a review with notices, comments and shares, or null if it is not this employee's.</summary>
    private RiskReview? LoadReview(int id) =>
        MyReviews
            .Include(r => r.Items).ThenInclude(i => i.Notice).ThenInclude(n => n!.Firm)
            .Include(r => r.Items).ThenInclude(i => i.Comments).ThenInclude(c => c.User)
            .Include(r => r.Shares).ThenInclude(s => s.Customer)
            .Include(r => r.CreatedBy)
            .AsSplitQuery()
            .FirstOrDefault(r => r.ReviewId == id);

    // ----- List and create -----

    public IActionResult Index()
    {
        var reviews = MyReviews.AsNoTracking()
            .Include(r => r.Items)
            .Include(r => r.Shares).ThenInclude(s => s.Customer)
            .OrderByDescending(r => r.CreatedDate)
            .ToList();
        return View(reviews);
    }

    [HttpGet]
    public IActionResult Create() => View(new RiskReviewFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create(RiskReviewFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }
        var review = new RiskReview
        {
            Title = model.Title.Trim(),
            DeviceUnderReview = model.DeviceUnderReview.Trim(),
            Description = model.Description?.Trim(),
            CreatedById = CurrentUserId,
            CreatedDate = DateTime.Now
        };
        _db.RiskReviews.Add(review);
        _db.SaveChanges();
        Flash("Risk review created. Search for notices and add them to it.");
        return RedirectToAction(nameof(Details), new { id = review.ReviewId });
    }

    // ----- View, edit and delete -----

    public IActionResult Details(int id)
    {
        var review = LoadReview(id);
        return review is null ? NotFound() : View(review);
    }

    [HttpGet]
    public IActionResult Edit(int id)
    {
        var review = MyReviews.AsNoTracking().FirstOrDefault(r => r.ReviewId == id);
        if (review is null)
        {
            return NotFound();
        }
        return View(new RiskReviewFormViewModel
        {
            ReviewId = review.ReviewId,
            Title = review.Title,
            DeviceUnderReview = review.DeviceUnderReview,
            Description = review.Description,
            Status = review.Status
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Edit(int id, RiskReviewFormViewModel model)
    {
        var review = MyReviews.FirstOrDefault(r => r.ReviewId == id);
        if (review is null)
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            return View(model);
        }
        review.Title = model.Title.Trim();
        review.DeviceUnderReview = model.DeviceUnderReview.Trim();
        review.Description = model.Description?.Trim();
        review.Status = model.Status;
        _db.SaveChanges();
        Flash("Review updated.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Delete(int id)
    {
        var review = MyReviews.FirstOrDefault(r => r.ReviewId == id);
        if (review is null)
        {
            return NotFound();
        }
        _db.RiskReviews.Remove(review); // items, comments and shares are removed by cascade
        _db.SaveChanges();
        Flash($"Review \"{review.Title}\" deleted.");
        return RedirectToAction(nameof(Index));
    }

    // ----- Notices in a review -----

    /// <summary>Adds a notice to a review from the notice details page (US6).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult AddNotice(int reviewId, int noticeId, Relevance relevance)
    {
        var review = MyReviews.FirstOrDefault(r => r.ReviewId == reviewId);
        if (review is null || !_db.RecallNotices.Any(n => n.NoticeId == noticeId))
        {
            return NotFound();
        }
        if (_db.ReviewItems.Any(i => i.ReviewId == reviewId && i.NoticeId == noticeId))
        {
            Flash("This notice is already in that review.", isError: true);
            return RedirectToAction("Details", "Notices", new { id = noticeId });
        }

        _db.ReviewItems.Add(new ReviewItem
        {
            ReviewId = reviewId,
            NoticeId = noticeId,
            Relevance = relevance,
            AddedDate = DateTime.Now
        });
        _db.SaveChanges();
        Flash($"Notice added to \"{review.Title}\".");
        return RedirectToAction("Details", "Notices", new { id = noticeId });
    }

    /// <summary>Changes the relevance rating of a selected notice (US7).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult UpdateRelevance(int itemId, Relevance relevance)
    {
        var item = FindMyItem(itemId);
        if (item is null)
        {
            return NotFound();
        }
        item.Relevance = relevance;
        _db.SaveChanges();
        return RedirectToAction(nameof(Details), null, new { id = item.ReviewId }, "item-" + itemId);
    }

    /// <summary>Removes a notice and its comments from a review (US8).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RemoveItem(int itemId)
    {
        var item = FindMyItem(itemId);
        if (item is null)
        {
            return NotFound();
        }
        _db.ReviewItems.Remove(item);
        _db.SaveChanges();
        Flash("Notice removed from the review.");
        return RedirectToAction(nameof(Details), new { id = item.ReviewId });
    }

    /// <summary>Adds an employee comment to a selected notice (US7).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult AddComment(int itemId, string? text)
    {
        var item = FindMyItem(itemId);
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
                UserId = CurrentUserId,
                Text = text!.Trim(),
                CreatedAt = DateTime.Now
            });
            _db.SaveChanges();
        }
        return RedirectToAction(nameof(Details), null, new { id = item.ReviewId }, "item-" + itemId);
    }

    /// <summary>Printable report of the review's findings; the browser can save it as PDF (US15).</summary>
    public IActionResult Report(int id)
    {
        var review = LoadReview(id);
        return review is null ? NotFound() : View(review);
    }

    private ReviewItem? FindMyItem(int itemId)
    {
        var userId = CurrentUserId;
        return _db.ReviewItems.FirstOrDefault(i => i.ReviewItemId == itemId && i.Review!.CreatedById == userId);
    }
}

/// <summary>Validation shared by employee and customer comments.</summary>
public static class CommentRules
{
    public const int MaxLength = 1000;

    public static string? Validate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "A comment cannot be empty.";
        }
        if (text.Trim().Length > MaxLength)
        {
            return $"A comment can be at most {MaxLength} characters.";
        }
        return null;
    }
}
