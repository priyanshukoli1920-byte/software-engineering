using ANDtrRecallReview.Data;
using ANDtrRecallReview.Models;

namespace ANDtrRecallReview.Tests;

/// <summary>Imports the real FDA dataset once and shares it between tests.</summary>
public static class TestData
{
    private static readonly Lazy<NoticeImporter.ImportResult> Lazy = new(Load);

    public static NoticeImporter.ImportResult Import => Lazy.Value;

    public static List<RecallNotice> Notices => Import.Notices;

    private static NoticeImporter.ImportResult Load()
    {
        // The web project copies Data/FDAdataset.xlsx to its output, which flows into the test output.
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "FDAdataset.xlsx");
        var result = NoticeImporter.Parse(path);

        // Give each notice an id and firm id, as the database would.
        var id = 1;
        foreach (var n in result.Notices)
        {
            n.NoticeId = id++;
        }
        var firmId = 1;
        foreach (var f in result.Firms)
        {
            f.FirmId = firmId++;
            foreach (var n in f.Notices)
            {
                n.FirmId = f.FirmId;
            }
        }
        return result;
    }
}
