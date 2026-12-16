using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.Services;

/// <summary>
/// Reads the scrap name off a work order's subordinate parts and names the picker scrap type it means.
/// <para>
/// Where the plant keeps the scrap name (email, 2026-12-16): <c>PART.USER_8</c> is the scrap type, set normally on the
/// base material as <c>Scrap = Skeleton</c>; <c>PART.USER_10</c> is the material description and is where the name
/// lives when USER_8 carries no scrap value (<c>Aluminum 5052-H32</c>). Matching reuses the dunnage notes tokenizer
/// (case, punctuation, letter/digit spacing and simple plurals) and an alias list derived from the last 100 released
/// work orders, so a value written one way still finds the plant's own scrap type.
/// </para>
/// </summary>
public static class ScrapNameMatcher
{
    private const string ScrapFieldPrefix = "Scrap";

    private static readonly char[] ScrapFieldSeparators = [' ', '\t', '=', '-', ':', '.', ','];

    /// <summary>Extra phrases each scrap type is known by, from the released work orders of 2026-12-16.</summary>
    private static readonly IReadOnlyDictionary<string, string[]> s_aliasesByScrapType =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Galvanized Steel"] = ["Galvanized", "Galvanized G90", "Galv"],
            ["5052 aluminum"] = ["5052", "Aluminum 5052", "5052 H32"],
            ["3003 Aluminum"] = ["3003", "Aluminum 3003", "3003 H14"],
            ["Steel"] = ["Hot Rolled", "Cold Rolled", "Carbon Steel", "HRS", "CRS", "CRCS", "4130"],
            ["Skeleton"] = [],
            ["Gaylord"] = ["Alter Gaylord"],
        };

    /// <summary>
    /// Names a picker scrap type from every subordinate part whose USER_8 scrap field or USER_10 description states
    /// one. Only real scrap types are considered: the placeholder and "No Scrap" are decisions, never a name to
    /// find. One match is returned per part, field and scrap type.
    /// </summary>
    /// <param name="parts">The subordinate parts of the whole work order.</param>
    /// <param name="scrapTypes">The scrap types the picker offers, custom ones included.</param>
    public static IReadOnlyList<SetupScrapNameMatch> Match(
        IReadOnlyList<SetupSubordinatePart> parts,
        IReadOnlyList<string> scrapTypes)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(scrapTypes);

        var types = scrapTypes
            .Where(type => ScrapDecisionRules.HasRealScrapDecision(type))
            .Select(type => type!.Trim())
            .Where(type => type.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (parts.Count == 0 || types.Length == 0)
        {
            return Array.Empty<SetupScrapNameMatch>();
        }

        var matches = new List<SetupScrapNameMatch>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var part in parts)
        {
            if (part is null || string.IsNullOrWhiteSpace(part.PartNumber))
            {
                continue;
            }

            foreach (var candidate in CandidateTexts(part))
            {
                var tokens = DunnageNotesMatcher.Tokenize(candidate.Text);
                if (tokens.Count == 0)
                {
                    continue;
                }

                foreach (var type in types)
                {
                    var matchedText = BestPhrase(tokens, type);
                    if (matchedText is null)
                    {
                        continue;
                    }

                    if (!seen.Add($"{part.PartNumber}|{candidate.Source}|{type}"))
                    {
                        continue;
                    }

                    matches.Add(new SetupScrapNameMatch
                    {
                        ScrapType = type,
                        PartNumber = part.PartNumber.Trim(),
                        PartDescription = part.Description?.Trim() ?? string.Empty,
                        Category = part.Category ?? string.Empty,
                        SequenceNumber = part.SequenceNumber?.Trim() ?? string.Empty,
                        Source = candidate.Source,
                        SourceText = candidate.RawText,
                        MatchedText = matchedText,
                    });
                }
            }
        }

        return matches
            .OrderBy(match => match.ScrapType, StringComparer.OrdinalIgnoreCase)
            .ThenBy(match => match.PartNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(match => match.SequenceNumber, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// The scrap value USER_8 carries after its <c>Scrap</c> prefix and separators are removed
    /// (<c>Scrap = Skeleton</c> becomes <c>Skeleton</c>), or empty when USER_8 holds something else (a lubricant,
    /// <c>X</c>, nothing). Only a value that actually says "Scrap ..." names a scrap type.
    /// </summary>
    public static string ScrapFieldValue(string? user8)
    {
        var value = user8?.Trim();
        if (string.IsNullOrEmpty(value)
            || !value.StartsWith(ScrapFieldPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var remainder = value[ScrapFieldPrefix.Length..].TrimStart(ScrapFieldSeparators);
        return remainder.Trim();
    }

    private static IEnumerable<(SetupScrapNameSource Source, string Text, string RawText)> CandidateTexts(SetupSubordinatePart part)
    {
        var scrapField = ScrapFieldValue(part.User8);
        if (scrapField.Length > 0)
        {
            yield return (SetupScrapNameSource.User8, scrapField, part.User8?.Trim() ?? scrapField);
        }

        var description = part.User10?.Trim();
        if (!string.IsNullOrEmpty(description))
        {
            yield return (SetupScrapNameSource.User10, description, description);
        }
    }

    /// <summary>
    /// The phrase of <paramref name="scrapType"/> the text states, or <c>null</c>. A phrase counts when every one of
    /// its words appears in the text, in any order, so "Aluminum 5052-H32" still finds "5052 aluminum"; the longest
    /// phrase wins (a text naming "Galvanized Steel" names that type, not merely Steel).
    /// </summary>
    private static string? BestPhrase(IReadOnlyList<string> textTokens, string scrapType)
    {
        string? best = null;
        var bestScore = 0;

        Consider(scrapType, isDirect: true);

        if (s_aliasesByScrapType.TryGetValue(scrapType, out var aliases))
        {
            foreach (var alias in aliases)
            {
                Consider(alias, isDirect: false);
            }
        }

        return best;

        void Consider(string phrase, bool isDirect)
        {
            var phraseTokens = DunnageNotesMatcher.Tokenize(phrase);
            if (phraseTokens.Count == 0 || !phraseTokens.All(token => textTokens.Contains(token)))
            {
                return;
            }

            // The type's own name is considered first, so a tie keeps it over an alias of the same length.
            if (phraseTokens.Count > bestScore)
            {
                best = isDirect ? scrapType : phrase.Trim();
                bestScore = phraseTokens.Count;
            }
        }
    }
}
