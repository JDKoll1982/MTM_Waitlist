using System.Text;

using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.Services;

/// <summary>
/// Matches the work-order notes against the receiving dunnage catalogue using configured aliases and each part's
/// own names. Matching is deliberately tolerant of case, punctuation, letter/digit spacing and simple plurals so
/// "40X48 Size Skid" still finds "40 x 48 Skids", while every result remains a candidate the reader validates.
/// </summary>
public static class DunnageNotesMatcher
{
    private const int MinimumSignificantTokenLength = 3;

    private static readonly char[] PhraseDelimiters = ['(', ')', '/', '|', ',', ';', '&', '+', '-'];

    public static IReadOnlyList<SetupDunnageNoteCandidate> Match(
        IReadOnlyList<SetupDunnagePart> parts,
        IReadOnlyList<SetupDunnageAlias> aliases,
        IReadOnlyList<SetupWorkOrderNote> notes)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(aliases);
        ArgumentNullException.ThrowIfNull(notes);

        if (parts.Count == 0 || notes.Count == 0)
        {
            return Array.Empty<SetupDunnageNoteCandidate>();
        }

        var noteLines = BuildNoteLines(notes);
        if (noteLines.Count == 0)
        {
            return Array.Empty<SetupDunnageNoteCandidate>();
        }

        var aliasesByPartId = aliases
            .Where(alias => alias is not null && alias.DunnagePartId > 0 && !string.IsNullOrWhiteSpace(alias.Alias))
            .GroupBy(alias => alias.DunnagePartId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(alias => alias.Alias.Trim()).Where(value => value.Length > 0).ToArray());

        var candidates = new List<SetupDunnageNoteCandidate>();

        foreach (var part in parts)
        {
            if (part is null || string.IsNullOrWhiteSpace(part.Id))
            {
                continue;
            }

            var phrases = BuildPartPhrases(part, aliasesByPartId);
            if (phrases.Count == 0)
            {
                continue;
            }

            var matches = new List<SetupDunnageNoteMatch>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var line in noteLines)
            {
                var best = FindBestMatch(line.Tokens, phrases);
                if (best is null)
                {
                    continue;
                }

                // One part is listed once; the same line naming it twice (through two phrases) is one match.
                if (!seen.Add($"{line.SourceLabel}|{line.Text}|{best.Original}"))
                {
                    continue;
                }

                matches.Add(new SetupDunnageNoteMatch(best.Original, best.Kind, line.SourceLabel, line.Text));
            }

            if (matches.Count == 0)
            {
                continue;
            }

            candidates.Add(new SetupDunnageNoteCandidate
            {
                Part = part,
                Matches = matches
                    .OrderBy(match => match.NoteSourceLabel, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(match => match.NoteLine, StringComparer.OrdinalIgnoreCase)
                    .ToArray(),
            });
        }

        return candidates
            .OrderBy(candidate => candidate.PartName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.PartNumber, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IReadOnlyList<ParsedNoteLine> BuildNoteLines(IReadOnlyList<SetupWorkOrderNote> notes)
    {
        var lines = new List<ParsedNoteLine>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var note in notes)
        {
            if (note is null || string.IsNullOrWhiteSpace(note.Text))
            {
                continue;
            }

            var sourceLabel = string.IsNullOrWhiteSpace(note.SourceLabel) ? "Work order note" : note.SourceLabel.Trim();
            foreach (var rawLine in note.Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Replace("\0", string.Empty, StringComparison.Ordinal).Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                if (!seen.Add($"{sourceLabel}|{line}"))
                {
                    continue;
                }

                var tokens = Tokenize(line);
                if (tokens.Count == 0)
                {
                    continue;
                }

                lines.Add(new ParsedNoteLine(sourceLabel, line, tokens));
            }
        }

        return lines;
    }

    private static IReadOnlyList<PartPhrase> BuildPartPhrases(
        SetupDunnagePart part,
        IReadOnlyDictionary<int, string[]> aliasesByPartId)
    {
        var phrases = new List<PartPhrase>();

        if (int.TryParse(part.Id, out var partId) && aliasesByPartId.TryGetValue(partId, out var partAliases))
        {
            foreach (var alias in partAliases)
            {
                AddPhrase(phrases, alias, "Alias");
            }
        }

        AddNamePhrases(phrases, part.PartNumber, "Part number");
        AddNamePhrases(phrases, part.WaitlistName, "Waitlist name");
        AddNamePhrases(phrases, part.DisplayName, "Part number");
        AddNamePhrases(phrases, part.DunnageTypeName, "Dunnage type");

        return phrases;
    }

    private static void AddNamePhrases(List<PartPhrase> phrases, string? value, string kind)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var trimmed = value.Trim();
        AddPhrase(phrases, trimmed, kind);

        // A waitlist name such as "Short Gaylords (>36 Inches)" and a type such as "Gaylords / Bulk Bins"
        // carry qualifiers; their parts are usable phrases in their own right, so a note saying "gaylord"
        // still offers the parts of that type as candidates for the reader to validate.
        foreach (var segment in trimmed.Split(PhraseDelimiters, StringSplitOptions.RemoveEmptyEntries))
        {
            AddPhrase(phrases, segment.Trim(), kind);
        }
    }

    private static void AddPhrase(List<PartPhrase> phrases, string original, string kind)
    {
        var tokens = Tokenize(original);
        if (!IsSignificant(tokens))
        {
            return;
        }

        if (phrases.Any(existing => existing.TokenKey == string.Join(' ', tokens)))
        {
            return;
        }

        phrases.Add(new PartPhrase(original.Trim(), kind, tokens, string.Join(' ', tokens)));
    }

    private static bool IsSignificant(IReadOnlyList<string> tokens) =>
        tokens.Count > 0 && tokens.Any(token => token.Length >= MinimumSignificantTokenLength);

    private static PartPhrase? FindBestMatch(IReadOnlyList<string> lineTokens, IReadOnlyList<PartPhrase> phrases)
    {
        PartPhrase? best = null;

        foreach (var phrase in phrases)
        {
            if (!IsOrderedSubsequence(lineTokens, phrase.Tokens))
            {
                continue;
            }

            if (best is null
                || phrase.Tokens.Count > best.Tokens.Count
                || (phrase.Tokens.Count == best.Tokens.Count && phrase.Original.Length > best.Original.Length))
            {
                best = phrase;
            }
        }

        return best;
    }

    private static bool IsOrderedSubsequence(IReadOnlyList<string> lineTokens, IReadOnlyList<string> phraseTokens)
    {
        var phraseIndex = 0;
        foreach (var token in lineTokens)
        {
            if (string.Equals(token, phraseTokens[phraseIndex], StringComparison.Ordinal))
            {
                phraseIndex++;
                if (phraseIndex == phraseTokens.Count)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Splits text into comparable words: lower case, a boundary between letters and digits (so "40X48"
    /// becomes "40 x 48"), punctuation treated as a separator, and a simple plural removed.
    /// </summary>
    internal static IReadOnlyList<string> Tokenize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<string>();
        }

        var builder = new StringBuilder(value.Length + 8);
        var previousIsDigit = false;

        foreach (var character in value.Trim())
        {
            if (char.IsLetterOrDigit(character))
            {
                var isDigit = char.IsDigit(character);
                if (builder.Length > 0 && isDigit != previousIsDigit)
                {
                    builder.Append(' ');
                }

                builder.Append(char.ToLowerInvariant(character));
                previousIsDigit = isDigit;
            }
            else
            {
                builder.Append(' ');
            }
        }

        return builder
            .ToString()
            .Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(Singularize)
            .Where(token => token.Length > 0)
            .ToArray();
    }

    private static string Singularize(string token)
    {
        if (token.Length <= 2)
        {
            return token;
        }

        if (token.Length > 4 && token.EndsWith("ies", StringComparison.Ordinal))
        {
            return token[..^3] + "y";
        }

        if (token.EndsWith("ches", StringComparison.Ordinal)
            || token.EndsWith("shes", StringComparison.Ordinal)
            || token.EndsWith("xes", StringComparison.Ordinal)
            || token.EndsWith("zes", StringComparison.Ordinal)
            || token.EndsWith("sses", StringComparison.Ordinal))
        {
            return token[..^2];
        }

        if (token.EndsWith('s') && !token.EndsWith("ss", StringComparison.Ordinal))
        {
            return token[..^1];
        }

        return token;
    }

    private sealed record ParsedNoteLine(string SourceLabel, string Text, IReadOnlyList<string> Tokens);

    private sealed record PartPhrase(string Original, string Kind, IReadOnlyList<string> Tokens, string TokenKey);
}
