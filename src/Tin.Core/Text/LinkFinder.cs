using System.Text.RegularExpressions;

namespace Tin.Core.Text;

/// <summary>
/// A run of item text. <see cref="Link"/> is set for a web address. <see cref="Attachment"/> is set
/// for a Markdown link to a file ("[name](attachments/x.pdf)") or image ("![name](attachments/x.png)"),
/// and holds the link target exactly as written.
/// </summary>
public readonly record struct TextSegment(string Text, Uri? Link, string? Attachment = null, bool IsImage = false);

public static partial class LinkFinder
{
    [GeneratedRegex(@"(?:https?://|www\.)[^\s<>""]+", RegexOptions.IgnoreCase)]
    private static partial Regex Url();

    // The target may contain one level of balanced parentheses, as Wikipedia addresses do.
    [GeneratedRegex(@"(!?)\[([^\]\n]*)\]\(((?:[^()\s]|\([^()\s]*\))+)\)")]
    private static partial Regex MarkdownLink();

    public static IReadOnlyList<TextSegment> Split(string text)
    {
        var segments = new List<TextSegment>();
        var position = 0;
        foreach (Match match in MarkdownLink().Matches(text))
        {
            if (match.Index > position) SplitUrls(text[position..match.Index], segments);
            var label = match.Groups[2].Value;
            var target = match.Groups[3].Value;
            var image = match.Groups[1].Length > 0;
            if (Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
                segments.Add(new TextSegment(label.Length > 0 ? label : target, uri));
            else
                segments.Add(new TextSegment(label.Length > 0 ? label : target, null, target, image));
            position = match.Index + match.Length;
        }
        if (position < text.Length) SplitUrls(text[position..], segments);
        return segments;
    }

    private static void SplitUrls(string text, List<TextSegment> segments)
    {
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
    }

    public static Uri? FirstLink(string text) => Split(text).FirstOrDefault(s => s.Link is not null).Link;

    public static string? FirstAttachment(string text) => Split(text).FirstOrDefault(s => s.Attachment is not null).Attachment;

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
