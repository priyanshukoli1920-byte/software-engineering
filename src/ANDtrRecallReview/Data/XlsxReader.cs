using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ANDtrRecallReview.Data;

/// <summary>
/// Minimal reader for the first worksheet of an .xlsx file. An .xlsx file is a ZIP of XML parts,
/// so only System.IO.Compression and System.Xml are needed (no third-party package).
/// Each cell value is returned as a string, a double (numeric cell) or null (empty).
/// </summary>
public static class XlsxReader
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static List<object?[]> ReadFirstSheet(string path)
    {
        using var zip = ZipFile.OpenRead(path);

        var sharedStrings = ReadSharedStrings(zip);
        var sheetPath = FindFirstSheetPath(zip);
        var sheet = LoadXml(zip, sheetPath) ?? throw new InvalidDataException("Worksheet not found in " + path);

        var rows = new List<object?[]>();
        foreach (var row in sheet.Descendants(Main + "row"))
        {
            // Excel leaves empty rows out of the file; add them back so row numbers stay correct.
            if (int.TryParse((string?)row.Attribute("r"), out var rowNumber))
            {
                while (rows.Count < rowNumber - 1)
                {
                    rows.Add(Array.Empty<object?>());
                }
            }

            var cells = new SortedDictionary<int, object?>();
            foreach (var c in row.Elements(Main + "c"))
            {
                var column = ColumnIndex((string?)c.Attribute("r") ?? "A1");
                cells[column] = ReadCell(c, sharedStrings);
            }

            var width = cells.Count == 0 ? 0 : cells.Keys.Max() + 1;
            var values = new object?[width];
            foreach (var (col, value) in cells)
            {
                values[col] = value;
            }
            rows.Add(values);
        }
        return rows;
    }

    private static object? ReadCell(XElement c, IReadOnlyList<string> sharedStrings)
    {
        var type = (string?)c.Attribute("t");
        var v = c.Element(Main + "v")?.Value;

        switch (type)
        {
            case "s":
                return v is null ? null : sharedStrings[int.Parse(v, CultureInfo.InvariantCulture)];
            case "inlineStr":
                return DecodeEscapes(string.Concat(c.Descendants(Main + "t").Select(t => t.Value)));
            case "str":
                return v is null ? null : DecodeEscapes(v);
            case "b":
                return v == "1" ? "TRUE" : "FALSE";
            default:
                if (string.IsNullOrEmpty(v))
                {
                    return null;
                }
                return double.Parse(v, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var doc = LoadXml(zip, "xl/sharedStrings.xml");
        if (doc is null)
        {
            return new List<string>();
        }
        // A shared string is either <si><t>..</t></si> or rich text <si><r><t>..</t></r>...</si>
        return doc.Root!.Elements(Main + "si")
            .Select(si => DecodeEscapes(string.Concat(si.Descendants(Main + "t")
                .Where(t => t.Parent?.Name != Main + "rPh")
                .Select(t => t.Value))))
            .ToList();
    }

    private static string FindFirstSheetPath(ZipArchive zip)
    {
        var workbook = LoadXml(zip, "xl/workbook.xml") ?? throw new InvalidDataException("workbook.xml missing");
        var relId = (string?)workbook.Descendants(Main + "sheet").First().Attribute(Rel + "id");
        var rels = LoadXml(zip, "xl/_rels/workbook.xml.rels");
        var target = rels?.Root!.Elements(PkgRel + "Relationship")
            .FirstOrDefault(r => (string?)r.Attribute("Id") == relId)?
            .Attribute("Target")?.Value ?? "worksheets/sheet1.xml";
        return target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
    }

    private static XDocument? LoadXml(ZipArchive zip, string entryName)
    {
        var entry = zip.GetEntry(entryName);
        if (entry is null)
        {
            return null;
        }
        using var stream = entry.Open();
        return XDocument.Load(stream);
    }

    /// <summary>Converts a cell reference such as "K12" to a zero-based column index.</summary>
    public static int ColumnIndex(string cellReference)
    {
        var index = 0;
        foreach (var ch in cellReference.TakeWhile(char.IsLetter))
        {
            index = index * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        }
        return index - 1;
    }

    /// <summary>Excel stores control characters as _xHHHH_ (e.g. _x000D_ = carriage return).</summary>
    public static string DecodeEscapes(string value) =>
        Regex.Replace(value, "_x([0-9A-Fa-f]{4})_",
            m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());
}
