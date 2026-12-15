using System.Text.RegularExpressions;

namespace Tin.Core.Text;

/// <summary>A run of item text; <see cref="Link"/> is set when the run is a web address.</summary>
public readonly record struct TextSegment(string Text, Uri? Link);

public static partial class LinkFinder
{
    [GeneratedRegex(@"(?:https?://|www\.)[^\s<>""]+", RegexOptions.IgnoreCase)]
    private static partial Regex Url();

    public static IReadOnlyList<TextSegment> Split(string text)
    {
        var segments = new List<TextSegment>();
        var position = 0;
        foreach (Match match in Url().Matches(text))
        {
            var value = TrimTrailingPunctuation(match.Value);
            var address = value.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + value : value;
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) continue;
            if (match.Index > position) segments.Add(new TextSegment(text[position..match.Index], null));
            segments.Add(new TextSegment(value, uri));
            position = match.Index + value.Length;
        }
        if (position < text.Length) segments.Add(new TextSegment(text[position..], null));
        return segments;
    }

    public static Uri? FirstLink(string text) => Split(text).FirstOrDefault(s => s.Link is not null).Link;

    private static string TrimTrailingPunctuation(string url)
    {
        var end = url.Length;
        while (end > 0)
        {
            var c = url[end - 1];
            var head = url.AsSpan(0, end);
            if (".,;:!?'".Contains(c)) { end--; continue; }
            if (c == ')' && head.Count('(') < head.Count(')')) { end--; continue; }
            if (c == ']' && head.Count('[') < head.Count(']')) { end--; continue; }
            break;
        }
        return url[..end];
    }
}
