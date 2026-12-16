using System.ComponentModel.DataAnnotations;
using ANDtrRecallReview.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ANDtrRecallReview.ViewModels;

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

/// <summary>Data for Notices/Details (US4) and the Add-to-review panel (US6).</summary>
public class NoticeDetailsViewModel
{
    public RecallNotice Notice { get; set; } = null!;

    /// <summary>Other rows with the same recall number (listed under another product code).</summary>
    public List<RecallNotice> OtherListings { get; set; } = new();

    public int FirmNoticeCount { get; set; }

    /// <summary>Only filled for employees.</summary>
    public List<SelectListItem> MyReviews { get; set; } = new();

    /// <summary>Reviews of this employee that already contain the notice.</summary>
    public List<RiskReview> AlreadyIn { get; set; } = new();

    public string? BackUrl { get; set; }
}

/// <summary>Create / edit form for a risk review (US5, US8).</summary>
public class RiskReviewFormViewModel
{
    public int ReviewId { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = "";

    [Required, StringLength(150), Display(Name = "Device under review")]
    public string DeviceUnderReview { get; set; } = "";

    [StringLength(2000)]
    public string? Description { get; set; }

    public ReviewStatus Status { get; set; } = ReviewStatus.InProgress;
}

/// <summary>Share a review with a customer (US9).</summary>
public class ShareViewModel
{
    public RiskReview Review { get; set; } = null!;

    [Required(ErrorMessage = "Choose a customer.")]
    [Display(Name = "Customer")]
    public int? CustomerId { get; set; }

    public List<SelectListItem> Customers { get; set; } = new();
}
