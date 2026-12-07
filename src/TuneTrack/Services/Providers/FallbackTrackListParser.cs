namespace TuneTrack.Services.Providers;

using System.Text.RegularExpressions;
using TuneTrack.Models;

public static partial class FallbackTrackListParser
{
    public static List<AnalyzedTrack> ParseTrackList(string rawText)
    {
        var tracks = new List<AnalyzedTrack>();
        if (string.IsNullOrWhiteSpace(rawText))
            return tracks;

        var lines = rawText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var trimmed = StripLeadingNumber(line.Trim());
            if (string.IsNullOrWhiteSpace(trimmed))
                continue;

            tracks.Add(ParseSingleLine(trimmed));
        }

        return tracks;
    }

    /// <summary>
    /// Parses tracklist lines and reports lines that lack an artist-title separator or look like URLs.
    /// </summary>
    public static (List<AnalyzedTrack> Tracks, List<string> InvalidLines) ParseWithValidation(string rawText)
    {
        var tracks = new List<AnalyzedTrack>();
        var invalidLines = new List<string>();
        if (string.IsNullOrWhiteSpace(rawText))
            return (tracks, invalidLines);

        var lines = rawText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var rawLine in lines)
        {
            string trimmedRaw = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(trimmedRaw))
                continue;

            string stripped = StripLeadingNumber(trimmedRaw);
            if (string.IsNullOrWhiteSpace(stripped))
            {
                invalidLines.Add(trimmedRaw);
                continue;
            }

            if (TryParseStructuredLine(stripped, out var track))
            {
                tracks.Add(track!);
            }
            else
            {
                invalidLines.Add(trimmedRaw);
            }
        }

        return (tracks, invalidLines);
    }

    public static AnalyzedTrack ParseSingleLine(string line)
    {
        if (TryParseStructuredLine(line, out var parsed))
        {
            return parsed!;
        }

        // Fallback: Entire line is title with unknown artist
        return new AnalyzedTrack
        {
            Title = NormalizeSpaces(line),
            Artist = "Various Artists",
            DurationMs = 180000
        };
    }

    private static bool TryParseStructuredLine(string line, out AnalyzedTrack? track)
    {
        track = null;
        string normalized = NormalizeSpaces(line);
        if (string.IsNullOrWhiteSpace(normalized) ||
            Uri.TryCreate(normalized, UriKind.Absolute, out _))
        {
            return false;
        }

        // 1. Prefer spaced separators (" - ", " – ", " — ", " | ") so hyphenated names like "Jay-Z" stay intact
        var spacedMatch = SpacedSeparatorRegex().Match(normalized);
        if (spacedMatch.Success && spacedMatch.Index > 0)
        {
            string artist = NormalizeSpaces(normalized[..spacedMatch.Index]);
            string title = NormalizeSpaces(normalized[(spacedMatch.Index + spacedMatch.Length)..]);
            if (!string.IsNullOrEmpty(artist) && !string.IsNullOrEmpty(title))
            {
                track = new AnalyzedTrack { Artist = artist, Title = title, DurationMs = 180000 };
                return true;
            }
        }

        // 2. Fall back to unspaced em-dash, en-dash, or pipe
        foreach (char sep in new[] { '—', '–', '|' })
        {
            int idx = normalized.IndexOf(sep);
            if (idx > 0 && idx < normalized.Length - 1)
            {
                string artist = NormalizeSpaces(normalized[..idx]);
                string title = NormalizeSpaces(normalized[(idx + 1)..]);
                if (!string.IsNullOrEmpty(artist) && !string.IsNullOrEmpty(title))
                {
                    track = new AnalyzedTrack { Artist = artist, Title = title, DurationMs = 180000 };
                    return true;
                }
            }
        }

        // 3. Check for "Title by Artist"
        int byIdx = normalized.IndexOf(" by ", StringComparison.OrdinalIgnoreCase);
        if (byIdx > 0 && byIdx + 4 < normalized.Length)
        {
            string title = NormalizeSpaces(normalized[..byIdx]);
            string artist = NormalizeSpaces(normalized[(byIdx + 4)..]);
            if (!string.IsNullOrEmpty(artist) && !string.IsNullOrEmpty(title))
            {
                track = new AnalyzedTrack { Artist = artist, Title = title, DurationMs = 180000 };
                return true;
            }
        }

        return false;
    }

    private static string StripLeadingNumber(string line)
    {
        var dotOrParenMatch = LeadingDotOrParenRegex().Match(line);
        if (dotOrParenMatch.Success)
        {
            return line[dotOrParenMatch.Length..].Trim();
        }

        var dashMatch = LeadingDashNumberRegex().Match(line);
        if (dashMatch.Success)
        {
            string remainder = line[dashMatch.Length..].Trim();
            if (HasTrackSeparator(remainder))
            {
                return remainder;
            }
        }

        return line;
    }

    private static bool HasTrackSeparator(string text) =>
        SpacedSeparatorRegex().IsMatch(text) ||
        text.IndexOfAny(new[] { '—', '–', '|' }) > 0 ||
        text.Contains(" by ", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeSpaces(string value) =>
        MultiWhitespaceRegex().Replace(value.Trim(), " ");

    [GeneratedRegex(@"\s+(?:—|–|-|\|)\s+")]
    private static partial Regex SpacedSeparatorRegex();

    [GeneratedRegex(@"^\d+\s*[.)]\s*")]
    private static partial Regex LeadingDotOrParenRegex();

    [GeneratedRegex(@"^\d{1,3}\s*[-–—]\s*")]
    private static partial Regex LeadingDashNumberRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiWhitespaceRegex();
}
