using ANDtrRecallReview.Data;

namespace ANDtrRecallReview.Tests;

/// <summary>Unit tests for importing FDAdataset.xlsx (data import used by every user story).</summary>
public class NoticeImporterTests
{
    private static readonly NoticeImporter.ImportResult Data = TestData.Import;

    [Fact]
    public void Import_ReadsAllNotices_AndSkipsBlankRows()
    {
        Assert.Equal(616, Data.Notices.Count);
        Assert.Equal(12, Data.BlankRows);
        Assert.Empty(Data.RejectedRows);
    }

    [Fact]
    public void Import_CreatesTwelveProductCodes_WithoutTrailingSpaces()
    {
        Assert.Equal(12, Data.ProductCodes.Count);
        Assert.All(Data.ProductCodes, p => Assert.Equal(p.RegulationNumber.Trim(), p.RegulationNumber));
        Assert.All(Data.ProductCodes, p => Assert.DoesNotContain("\n", p.Name));
    }

    [Fact]
    public void Import_DecodesCarriageReturns_InDescriptions()
    {
        Assert.DoesNotContain(Data.Notices, n => n.ProductDescription.Contains("_x000D_"));
        Assert.DoesNotContain(Data.Notices, n => n.ProductDescription.Contains('\r'));
    }

    [Fact]
    public void Import_ReadsUsDates_AsMonthFirst()
    {
        // The sheet says 12/02/2015 (US format) = 2 December 2015, not 12 February.
        var notice = Data.Notices.First(n => n.RecallNumber == "Z-0361-2016");
        Assert.Equal(new DateTime(2015, 12, 2), notice.ClassificationDate);
        Assert.Equal(new DateTime(2016, 11, 17), notice.TerminationDate);
    }

    [Fact]
    public void Import_ReadsRealExcelDates()
    {
        // Z-2695-2018 is stored as an Excel date number, not text.
        var notice = Data.Notices.First(n => n.RecallNumber == "Z-2695-2018");
        Assert.Equal(new DateTime(2018, 8, 8), notice.ClassificationDate);
    }

    [Fact]
    public void Import_KeepsDuplicateRecallNumbers_AsSeparateNotices()
    {
        Assert.Equal(2, Data.Notices.Count(n => n.RecallNumber == "Z-0361-2016"));
    }

    [Fact]
    public void Import_ReadsRecallClass_FromTextAndNumberCells()
    {
        Assert.Equal(175, Data.Notices.Count(n => n.RecallClass == 1));
        Assert.Equal(429, Data.Notices.Count(n => n.RecallClass == 2));
        Assert.Equal(12, Data.Notices.Count(n => n.RecallClass == 3));
    }

    [Fact]
    public void ParseDate_RejectsInvalidDate()
    {
        Assert.Throws<FormatException>(() => NoticeImporter.ParseDate("31/10/2014"));
    }

    [Fact]
    public void ParseClass_RejectsValueOutsideOneToThree()
    {
        Assert.Throws<FormatException>(() => NoticeImporter.ParseClass("4"));
    }

    [Fact]
    public void CleanLine_CollapsesSpacesAndLineBreaks()
    {
        Assert.Equal("JUBE TRACHEOSTOMY AND TUBE CUFF", NoticeImporter.CleanLine("JUBE TRACHEOSTOMY AND TUBE \nCUFF "));
    }
}
