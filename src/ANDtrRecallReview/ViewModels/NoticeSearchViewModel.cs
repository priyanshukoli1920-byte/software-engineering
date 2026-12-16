using System.ComponentModel.DataAnnotations;
using ANDtrRecallReview.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ANDtrRecallReview.ViewModels;

/// <summary>
/// Search form values (bound from the query string) plus the page of results shown on Notices/Index.
/// </summary>
public class NoticeSearchViewModel : IValidatableObject
{
    // ----- Search input -----
    [StringLength(100, ErrorMessage = "Search text can be at most 100 characters.")]
    [Display(Name = "Search")]
    public string? Q { get; set; }

    [Display(Name = "Smart search")]
    public bool Smart { get; set; }

    [Display(Name = "Product code")]
    public string? Code { get; set; }

    public List<int> Classes { get; set; } = new();

    [Display(Name = "Firm")]
    public int? FirmId { get; set; }

    [DataType(DataType.Date), Display(Name = "Classified from")]
    public DateTime? From { get; set; }

    [DataType(DataType.Date), Display(Name = "to")]
    public DateTime? To { get; set; }

    /// <summary>all | open | terminated</summary>
    public string Status { get; set; } = "all";

    /// <summary>newest | oldest | class | recall | relevance</summary>
    public string Sort { get; set; } = "newest";

    public int Page { get; set; } = 1;

    // ----- Results -----
    public IReadOnlyList<RecallNotice> Results { get; set; } = Array.Empty<RecallNotice>();
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
    public int PageSize { get; set; } = 20;

    public IEnumerable<SelectListItem> CodeOptions { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> FirmOptions { get; set; } = Enumerable.Empty<SelectListItem>();

    public int FirstShown => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastShown => Math.Min(Page * PageSize, TotalCount);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From.HasValue && To.HasValue && From.Value > To.Value)
        {
            yield return new ValidationResult("The 'from' date must be on or before the 'to' date.",
                new[] { nameof(From) });
        }
    }

    /// <summary>
    /// Rebuilds the query string for another page, so that every filter is kept when paging.
    /// </summary>
    public string QueryFor(int page)
    {
        var pairs = new List<KeyValuePair<string, string?>>();
        void Add(string key, string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                pairs.Add(new(key, value));
            }
        }

        Add(nameof(Q), Q);
        if (Smart) Add(nameof(Smart), "true");
        Add(nameof(Code), Code);
        foreach (var c in Classes) Add(nameof(Classes), c.ToString());
        Add(nameof(FirmId), FirmId?.ToString());
        Add(nameof(From), From?.ToString("yyyy-MM-dd"));
        Add(nameof(To), To?.ToString("yyyy-MM-dd"));
        if (Status != "all") Add(nameof(Status), Status);
        Add(nameof(Sort), Sort);
        Add(nameof(Page), page.ToString());
        return QueryString.Create(pairs).ToString();
    }
}
