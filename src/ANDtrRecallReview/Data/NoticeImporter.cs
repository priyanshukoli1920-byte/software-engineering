using System.Globalization;
using System.Text.RegularExpressions;
using ANDtrRecallReview.Models;

namespace ANDtrRecallReview.Data;

/// <summary>
/// Reads FDAdataset.xlsx and turns each row into clean RecallNotice, ProductCode and Firm objects.
/// This class does not touch the database, so it can be unit tested on its own.
/// </summary>
public static class NoticeImporter
{
    // Column headers in the FDA spreadsheet. Columns are found by header name, not position.
    private static readonly string[] RequiredHeaders =
    {
        "PRODUCT CODE", "Product Code Name", "Regulation Number", "RECALL_NUMBER", "PRODUCT_DESCRIPTION",
        "TRADE_NAME", "RECALL_CLASS", "CENTER_CLASSIFICATION_DT", "POSTED_INTERNET_DT", "TERMINATION_DT",
        "FEI_NUMBER", "FIRM_NAME", "MANUFACTURER_RECALL_REASON"
    };

    public sealed record ImportResult(
        List<ProductCode> ProductCodes,
        List<Firm> Firms,
        List<RecallNotice> Notices,
        int BlankRows,
        List<string> RejectedRows);

    public static ImportResult Parse(string path) => Parse(XlsxReader.ReadFirstSheet(path));

    public static ImportResult Parse(List<object?[]> rows)
    {
        if (rows.Count == 0)
        {
            throw new InvalidDataException("The spreadsheet is empty.");
        }

        // Map header name -> column index
        var header = rows[0];
        var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < header.Length; i++)
        {
            var name = CleanLine(header[i]?.ToString());
            if (name.Length > 0)
            {
                col[name] = i;
            }
        }
        var missing = RequiredHeaders.Where(h => !col.ContainsKey(h)).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidDataException("Missing columns: " + string.Join(", ", missing));
        }

        object? Cell(object?[] row, string name) => col[name] < row.Length ? row[col[name]] : null;

        var codes = new Dictionary<string, ProductCode>(StringComparer.OrdinalIgnoreCase);
        var firms = new Dictionary<(string, long?), Firm>();
        var notices = new List<RecallNotice>();
        var rejected = new List<string>();
        var blank = 0;

        for (var r = 1; r < rows.Count; r++)
        {
            var row = rows[r];
            if (row.All(v => v is null || string.IsNullOrWhiteSpace(v.ToString())))
            {
                blank++;
                continue;
            }

            var excelRow = r + 1;
            try
            {
                // Product code (deduplicated, trailing spaces and line breaks removed)
                var code = CleanLine(Cell(row, "PRODUCT CODE")?.ToString()).ToUpperInvariant();
                if (!codes.TryGetValue(code, out var productCode))
                {
                    productCode = new ProductCode
                    {
                        Code = code,
                        Name = CleanLine(Cell(row, "Product Code Name")?.ToString()),
                        RegulationNumber = CleanLine(Cell(row, "Regulation Number")?.ToString())
                    };
                    codes[code] = productCode;
                }

                // Firm (same name can appear with different or missing FEI numbers)
                var firmName = CleanLine(Cell(row, "FIRM_NAME")?.ToString());
                var fei = ParseLong(Cell(row, "FEI_NUMBER"));
                if (!firms.TryGetValue((firmName, fei), out var firm))
                {
                    firm = new Firm { FirmName = firmName, FeiNumber = fei };
                    firms[(firmName, fei)] = firm;
                }

                var notice = new RecallNotice
                {
                    RecallNumber = CleanLine(Cell(row, "RECALL_NUMBER")?.ToString()),
                    Code = code,
                    ProductCode = productCode,
                    Firm = firm,
                    ProductDescription = CleanText(Cell(row, "PRODUCT_DESCRIPTION")?.ToString()),
                    TradeName = NullIfEmpty(CleanLine(Cell(row, "TRADE_NAME")?.ToString())),
                    RecallClass = ParseClass(Cell(row, "RECALL_CLASS")),
                    ClassificationDate = ParseDate(Cell(row, "CENTER_CLASSIFICATION_DT"))
                        ?? throw new FormatException("classification date is missing"),
                    PostedDate = ParseDate(Cell(row, "POSTED_INTERNET_DT")),
                    TerminationDate = ParseDate(Cell(row, "TERMINATION_DT")),
                    RecallReason = CleanText(Cell(row, "MANUFACTURER_RECALL_REASON")?.ToString())
                };

                if (notice.RecallNumber.Length == 0 || code.Length == 0 || firmName.Length == 0)
                {
                    throw new FormatException("recall number, product code or firm is missing");
                }

                productCode.Notices.Add(notice);
                firm.Notices.Add(notice);
                notices.Add(notice);
            }
            catch (FormatException ex)
            {
                rejected.Add($"Row {excelRow}: {ex.Message}");
            }
        }

        return new ImportResult(codes.Values.ToList(), firms.Values.ToList(), notices, blank, rejected);
    }

    /// <summary>
    /// Dates in the file are mostly US text (MM/dd/yyyy) but some cells are real Excel dates.
    /// Text must be parsed with an explicit format: a UK server would otherwise read 12/02/2015 as 12 February.
    /// </summary>
    public static DateTime? ParseDate(object? cell)
    {
        switch (cell)
        {
            case null:
                return null;
            case DateTime dt:
                return dt.Date;
            case double serial:
                return DateTime.FromOADate(serial).Date;
        }

        var text = CleanLine(cell.ToString());
        if (text.Length == 0)
        {
            return null;
        }
        string[] formats = { "MM/dd/yyyy", "M/d/yyyy" };
        if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }
        throw new FormatException($"'{text}' is not a valid MM/dd/yyyy date");
    }

    /// <summary>Recall class is stored as text in most rows and as a number in others.</summary>
    public static int ParseClass(object? cell)
    {
        var text = CleanLine(cell?.ToString());
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value is >= 1 and <= 3)
        {
            return value;
        }
        throw new FormatException($"'{text}' is not a recall class (1-3)");
    }

    private static long? ParseLong(object? cell) => cell switch
    {
        null => null,
        double d => (long)d,
        _ => long.TryParse(CleanLine(cell.ToString()), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null
    };

    /// <summary>Single-line value: removes line breaks, trims and collapses repeated spaces.</summary>
    public static string CleanLine(string? value) =>
        value is null ? "" : Regex.Replace(value, @"\s+", " ").Trim();

    /// <summary>Multi-line value: normalises line endings, trims each line and removes runs of blank lines.</summary>
    public static string CleanText(string? value)
    {
        if (value is null)
        {
            return "";
        }
        var text = value.Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = text.Split('\n').Select(l => Regex.Replace(l, @"[ \t]+", " ").Trim());
        text = string.Join("\n", lines);
        text = Regex.Replace(text, @"\n{3,}", "\n\n");
        return text.Trim();
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
