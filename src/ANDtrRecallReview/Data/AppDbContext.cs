using ANDtrRecallReview.Models;
using Microsoft.EntityFrameworkCore;

namespace ANDtrRecallReview.Data;

/// <summary>Entity Framework Core database context: tables, keys and relationships (see ERD).</summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<ProductCode> ProductCodes => Set<ProductCode>();
    public DbSet<Firm> Firms => Set<Firm>();
    public DbSet<RecallNotice> RecallNotices => Set<RecallNotice>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RiskReview> RiskReviews => Set<RiskReview>();
    public DbSet<ReviewItem> ReviewItems => Set<ReviewItem>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<ReviewShare> ReviewShares => Set<ReviewShare>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ----- Dataset tables -----
        modelBuilder.Entity<RecallNotice>(e =>
        {
            e.HasIndex(n => n.RecallNumber);
            e.HasIndex(n => n.ClassificationDate);
            e.ToTable(t => t.HasCheckConstraint("CK_RecallNotice_Class", "[RecallClass] BETWEEN 1 AND 3"));

            e.HasOne(n => n.ProductCode)
                .WithMany(p => p.Notices)
                .HasForeignKey(n => n.Code)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(n => n.Firm)
                .WithMany(f => f.Notices)
                .HasForeignKey(n => n.FirmId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ----- Users -----
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
        });

        // ----- Risk reviews -----
        modelBuilder.Entity<RiskReview>(e =>
        {
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(r => r.CreatedBy)
                .WithMany()
                .HasForeignKey(r => r.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReviewItem>(e =>
        {
            // A notice can only be added once to the same review
            e.HasIndex(i => new { i.ReviewId, i.NoticeId }).IsUnique();
            e.Property(i => i.Relevance).HasConversion<string>().HasMaxLength(10);

            e.HasOne(i => i.Review)
                .WithMany(r => r.Items)
                .HasForeignKey(i => i.ReviewId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(i => i.Notice)
                .WithMany(n => n.ReviewItems)
                .HasForeignKey(i => i.NoticeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Comment>(e =>
        {
            e.HasOne(c => c.ReviewItem)
                .WithMany(i => i.Comments)
                .HasForeignKey(c => c.ReviewItemId)
                .OnDelete(DeleteBehavior.Cascade);

            // Restrict (not cascade) avoids multiple cascade paths from User in SQL Server
            e.HasOne(c => c.User)
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReviewShare>(e =>
        {
            e.HasIndex(s => new { s.ReviewId, s.CustomerId }).IsUnique();

            e.HasOne(s => s.Review)
                .WithMany(r => r.Shares)
                .HasForeignKey(s => s.ReviewId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(s => s.Customer)
                .WithMany()
                .HasForeignKey(s => s.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
