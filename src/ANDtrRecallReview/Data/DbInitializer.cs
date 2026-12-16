using ANDtrRecallReview.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ANDtrRecallReview.Data;

/// <summary>
/// Creates the database on first start-up, imports the FDA dataset and adds demo accounts.
/// </summary>
public static class DbInitializer
{
    public static void Initialise(AppDbContext db, string datasetPath, ILogger logger)
    {
        db.Database.EnsureCreated();

        if (!db.RecallNotices.Any())
        {
            ImportNotices(db, datasetPath, logger);
        }

        if (!db.Users.Any())
        {
            SeedDemoData(db);
        }
    }

    private static void ImportNotices(AppDbContext db, string datasetPath, ILogger logger)
    {
        var result = NoticeImporter.Parse(datasetPath);

        // One transaction: either the whole dataset is imported or nothing is
        using var transaction = db.Database.BeginTransaction();
        db.ProductCodes.AddRange(result.ProductCodes);
        db.Firms.AddRange(result.Firms);
        db.RecallNotices.AddRange(result.Notices);
        db.SaveChanges();
        transaction.Commit();

        logger.LogInformation("Imported {Notices} notices, {Codes} product codes and {Firms} firms ({Blank} blank rows skipped).",
            result.Notices.Count, result.ProductCodes.Count, result.Firms.Count, result.BlankRows);
        foreach (var rejected in result.RejectedRows)
        {
            logger.LogWarning("Import rejected {Row}", rejected);
        }
    }

    /// <summary>Demo accounts and one example review, so the app can be shown straight away.</summary>
    private static void SeedDemoData(AppDbContext db)
    {
        var hasher = new PasswordHasher<User>();
        User NewUser(string name, string email, UserRole role, string password, string? company = null)
        {
            var user = new User { FullName = name, Email = email, Role = role, CompanyName = company };
            user.PasswordHash = hasher.HashPassword(user, password);
            return user;
        }

        var jane = NewUser("Jane Smith", "jane.smith@andtr.com", UserRole.Employee, "Employee123!", "ANDtr");
        var tom = NewUser("Tom Brown", "tom.brown@andtr.com", UserRole.Employee, "Employee123!", "ANDtr");
        var priya = NewUser("Priya Patel", "priya@acmehealth.com", UserRole.Customer, "Customer123!", "Acme Health Ltd");
        var sam = NewUser("Sam Lee", "sam@northwindclinics.com", UserRole.Customer, "Customer123!", "Northwind Clinics");
        db.Users.AddRange(jane, tom, priya, sam);
        db.SaveChanges();

        // Example review with two notices, comments from both sides, shared with Acme Health
        var now = DateTime.Now;
        var review = new RiskReview
        {
            Title = "Cardioplegia delivery set review",
            DeviceUnderReview = "Cardioplegia delivery set",
            Description = "Recalls linked to seal and connector failures in cardioplegia delivery sets.",
            CreatedById = jane.UserId,
            CreatedDate = now.AddDays(-3)
        };
        db.RiskReviews.Add(review);
        db.SaveChanges();

        var notices = db.RecallNotices
            .Where(n => n.RecallNumber == "Z-0361-2016" || n.RecallNumber == "Z-0156-2015")
            .Where(n => n.Code == "BSK")
            .OrderBy(n => n.RecallNumber)
            .ToList();
        foreach (var notice in notices)
        {
            var item = new ReviewItem
            {
                ReviewId = review.ReviewId,
                NoticeId = notice.NoticeId,
                Relevance = Relevance.High,
                AddedDate = now.AddDays(-3)
            };
            item.Comments.Add(new Comment
            {
                UserId = jane.UserId,
                Text = notice.RecallNumber == "Z-0361-2016"
                    ? "Seal failure during use matches failure mode A3 in our risk file."
                    : "Luer connector seal defect: check whether our connector supplier is affected.",
                CreatedAt = now.AddDays(-2)
            });
            db.ReviewItems.Add(item);
        }
        db.ReviewShares.Add(new ReviewShare { ReviewId = review.ReviewId, CustomerId = priya.UserId, SharedDate = now.AddDays(-1) });
        db.SaveChanges();
    }
}
