namespace ANDtrRecallReview.Services;

/// <summary>
/// Spelling variants and synonyms used by smart search (US14).
/// The dataset uses US spelling, so British spelling would otherwise miss most results
/// (e.g. "anaesthesia" matches 5 notices, "anesthesia" matches 161).
/// </summary>
public static class SynonymMap
{
    private static readonly string[][] Groups =
    {
        // British / US spelling
        new[] { "anaesthesia", "anesthesia" },
        new[] { "anaesthetic", "anesthetic" },
        new[] { "haemo", "hemo" },
        new[] { "oesophageal", "esophageal" },
        new[] { "paediatric", "pediatric" },
        new[] { "sterilisation", "sterilization" },
        new[] { "sterilised", "sterilized" },
        new[] { "labelling", "labeling" },
        new[] { "colour", "color" },
        new[] { "fibre", "fiber" },
        new[] { "litre", "liter" },
        // Domain synonyms
        new[] { "ventilator", "resuscitator", "respirator" },
        new[] { "pacemaker", "pacer" },
        new[] { "leak", "leakage" },
        new[] { "crack", "cracked", "fracture" }
    };

    private static readonly Dictionary<string, string[]> Lookup = BuildLookup();

    private static Dictionary<string, string[]> BuildLookup()
    {
        var lookup = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in Groups)
        {
            foreach (var word in group)
            {
                lookup[word] = group;
            }
        }
        return lookup;
    }

    /// <summary>Returns the word plus all its variants, in lower case.</summary>
    public static IReadOnlyList<string> Expand(string word)
    {
        var lower = word.ToLowerInvariant();
        return Lookup.TryGetValue(lower, out var group)
            ? group.Select(g => g.ToLowerInvariant()).Prepend(lower).Distinct().ToList()
            : new List<string> { lower };
    }
}
