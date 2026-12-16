using System.ComponentModel.DataAnnotations;
using ANDtrRecallReview.Services;
using ANDtrRecallReview.ViewModels;

namespace ANDtrRecallReview.Tests;

/// <summary>Unit tests for keyword search, filters, paging and smart search (US2, US3, US13, US14).</summary>
public class NoticeSearchServiceTests
{
    private readonly NoticeSearchService _service = new();

    private NoticeSearchViewModel Run(NoticeSearchViewModel model)
    {
        _service.Search(TestData.Notices.AsQueryable(), model);
        return model;
    }

    [Fact]
    public void EmptySearch_ReturnsAllNotices_InPagesOfTwenty()
    {
        var result = Run(new NoticeSearchViewModel());
        Assert.Equal(616, result.TotalCount);
        Assert.Equal(31, result.TotalPages);
        Assert.Equal(20, result.Results.Count);
    }

    [Theory]
    [InlineData("luer", 6)]
    [InlineData("LUER", 6)]
    [InlineData("luer seal", 6)]
    [InlineData("terumo", 56)]
    [InlineData("xyzabc", 0)]
    [InlineData("' OR 1=1 --", 0)]
    public void KeywordSearch_ReturnsExpectedCount(string q, int expected)
    {
        Assert.Equal(expected, Run(new NoticeSearchViewModel { Q = q }).TotalCount);
    }

    [Fact]
    public void SearchByRecallNumber_FindsBothListings()
    {
        Assert.Equal(2, Run(new NoticeSearchViewModel { Q = "Z-0361-2016" }).TotalCount);
    }

    [Fact]
    public void SearchHandlesMissingTradeNames()
    {
        // 31 notices have no trade name; searching must not fail on them.
        Assert.Equal(616, Run(new NoticeSearchViewModel { Q = "z-" }).TotalCount);
    }

    [Fact]
    public void FilterByProductCode()
    {
        Assert.Equal(177, Run(new NoticeSearchViewModel { Code = "BSZ" }).TotalCount);
    }

    [Theory]
    [InlineData(1, 175)]
    [InlineData(3, 12)]
    public void FilterByClass(int recallClass, int expected)
    {
        Assert.Equal(expected, Run(new NoticeSearchViewModel { Classes = { recallClass } }).TotalCount);
    }

    [Fact]
    public void FilterByCodeAndKeyword()
    {
        Assert.Equal(24, Run(new NoticeSearchViewModel { Code = "BSZ", Q = "leak" }).TotalCount);
    }

    [Fact]
    public void FilterByDateRange()
    {
        var result = Run(new NoticeSearchViewModel { From = new DateTime(2015, 1, 1), To = new DateTime(2015, 12, 31) });
        Assert.Equal(20, result.TotalCount);
        Assert.All(result.Results, n => Assert.Equal(2015, n.ClassificationDate.Year));
    }

    [Fact]
    public void FilterByStatus_OpenNotices()
    {
        Assert.Equal(116, Run(new NoticeSearchViewModel { Status = "open" }).TotalCount);
    }

    [Fact]
    public void FromAfterTo_IsInvalid()
    {
        var model = new NoticeSearchViewModel { From = new DateTime(2015, 12, 31), To = new DateTime(2015, 1, 1) };
        var errors = model.Validate(new ValidationContext(model)).ToList();
        Assert.Single(errors);
    }

    [Fact]
    public void SortNewestFirst_StartsWithLatestDate()
    {
        var result = Run(new NoticeSearchViewModel { Sort = "newest" });
        Assert.Equal(new DateTime(2026, 9, 16), result.Results[0].ClassificationDate);
    }

    [Fact]
    public void PagingKeepsFilters_InQueryString()
    {
        var model = new NoticeSearchViewModel { Classes = { 1 }, Q = "valve" };
        var query = model.QueryFor(2);
        Assert.Contains("Classes=1", query);
        Assert.Contains("Q=valve", query);
        Assert.Contains("Page=2", query);
    }

    [Fact]
    public void SmartSearch_FindsBritishSpelling()
    {
        Assert.Equal(5, Run(new NoticeSearchViewModel { Q = "anaesthesia" }).TotalCount);
        Assert.Equal(162, Run(new NoticeSearchViewModel { Q = "anaesthesia", Smart = true }).TotalCount);
    }

    [Fact]
    public void SmartSearch_RanksExactRecallNumberFirst()
    {
        var result = Run(new NoticeSearchViewModel { Q = "Z-3192-2026", Smart = true, Sort = "relevance" });
        Assert.Equal("Z-3192-2026", result.Results[0].RecallNumber);
    }

    [Fact]
    public void SynonymMap_ExpandsBothWays()
    {
        Assert.Contains("anaesthesia", SynonymMap.Expand("anesthesia"));
        Assert.Contains("anesthesia", SynonymMap.Expand("Anaesthesia"));
    }
}
