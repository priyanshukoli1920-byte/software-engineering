using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ANDtrRecallReview.Models;

// ---------- Dataset entities (imported from FDAdataset.xlsx) ----------

/// <summary>FDA product code, e.g. BSZ "Gas-machine, anesthesia".</summary>
public class ProductCode
{
    [Key, StringLength(3)]
    public string Code { get; set; } = "";

    [Required, StringLength(150)]
    public string Name { get; set; } = "";

    [Required, StringLength(10)]
    public string RegulationNumber { get; set; } = "";

    public ICollection<RecallNotice> Notices { get; set; } = new List<RecallNotice>();
}

/// <summary>Firm that issued a recall. FEI is optional and not unique per firm name.</summary>
public class Firm
{
    public int FirmId { get; set; }

    [Required, StringLength(200)]
    public string FirmName { get; set; } = "";

    public long? FeiNumber { get; set; }

    public ICollection<RecallNotice> Notices { get; set; } = new List<RecallNotice>();

    [NotMapped]
    public string DisplayName => FeiNumber is null ? FirmName : $"{FirmName} (FEI {FeiNumber})";
}

/// <summary>One row of the FDA dataset. RecallNumber is not unique, so NoticeId is the key.</summary>
public class RecallNotice
{
    [Key]
    public int NoticeId { get; set; }

    [Required, StringLength(20)]
    public string RecallNumber { get; set; } = "";

    [Required, StringLength(3)]
    public string Code { get; set; } = "";
    public ProductCode? ProductCode { get; set; }

    public int FirmId { get; set; }
    public Firm? Firm { get; set; }

    [Required]
    public string ProductDescription { get; set; } = "";

    [StringLength(300)]
    public string? TradeName { get; set; }

    [Range(1, 3)]
    public int RecallClass { get; set; }

    public DateTime ClassificationDate { get; set; }
    public DateTime? PostedDate { get; set; }
    public DateTime? TerminationDate { get; set; }

    [Required]
    public string RecallReason { get; set; } = "";

    public ICollection<ReviewItem> ReviewItems { get; set; } = new List<ReviewItem>();

    [NotMapped]
    public bool IsOpen => TerminationDate is null;

    [NotMapped]
    public string ClassLabel => RecallClass switch
    {
        1 => "Class I",
        2 => "Class II",
        _ => "Class III"
    };

    [NotMapped]
    public string ClassDescription => RecallClass switch
    {
        1 => "Most serious: could cause serious injury or death",
        2 => "Could cause temporary or reversible health problems",
        _ => "Unlikely to cause adverse health consequences"
    };
}

// ---------- Application entities ----------

public enum UserRole
{
    Employee,
    Customer
}

public class User
{
    public int UserId { get; set; }

    [Required, StringLength(100)]
    public string FullName { get; set; } = "";

    [Required, StringLength(200), EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string PasswordHash { get; set; } = "";

    public UserRole Role { get; set; }

    [StringLength(150)]
    public string? CompanyName { get; set; }
}

public enum ReviewStatus
{
    [Display(Name = "In progress")] InProgress,
    Completed
}

/// <summary>A risk review groups the notices an employee found relevant for one device.</summary>
public class RiskReview
{
    [Key]
    public int ReviewId { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = "";

    [Required, StringLength(150), Display(Name = "Device under review")]
    public string DeviceUnderReview { get; set; } = "";

    [StringLength(2000)]
    public string? Description { get; set; }

    public ReviewStatus Status { get; set; } = ReviewStatus.InProgress;

    public DateTime CreatedDate { get; set; }

    public int CreatedById { get; set; }
    public User? CreatedBy { get; set; }

    public ICollection<ReviewItem> Items { get; set; } = new List<ReviewItem>();
    public ICollection<ReviewShare> Shares { get; set; } = new List<ReviewShare>();
}

public enum Relevance
{
    High,
    Medium,
    Low
}

/// <summary>A notice selected into a risk review (junction between RiskReview and RecallNotice).</summary>
public class ReviewItem
{
    public int ReviewItemId { get; set; }

    public int ReviewId { get; set; }
    public RiskReview? Review { get; set; }

    public int NoticeId { get; set; }
    public RecallNotice? Notice { get; set; }

    public Relevance Relevance { get; set; } = Relevance.Medium;

    public DateTime AddedDate { get; set; }

    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
}

/// <summary>A comment on a selected notice, written by an employee or a customer.</summary>
public class Comment
{
    public int CommentId { get; set; }

    public int ReviewItemId { get; set; }
    public ReviewItem? ReviewItem { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    [Required, StringLength(1000)]
    public string Text { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}

/// <summary>Gives one customer read-and-comment access to one risk review.</summary>
public class ReviewShare
{
    [Key]
    public int ShareId { get; set; }

    public int ReviewId { get; set; }
    public RiskReview? Review { get; set; }

    public int CustomerId { get; set; }
    public User? Customer { get; set; }

    public DateTime SharedDate { get; set; }
}
