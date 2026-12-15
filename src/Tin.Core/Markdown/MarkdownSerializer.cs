using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Tin.Core.Model;

namespace Tin.Core.Markdown;

/// <summary>
/// Reads and writes the notes file. The format is plain Markdown: a "## Name" heading per list,
/// a task-list line ("- [ ] text" or "- [x] text") per item, continuation lines indented by two
/// spaces, and an optional trailing HTML comment holding where the item was captured from.
/// </summary>
public static partial class MarkdownSerializer
{
    private const string Indent = "  ";

    [GeneratedRegex(@"^[-*+] (?:\[( |x|X)\](?: |$))?(.*)$")]
    private static partial Regex ItemStart();

    [GeneratedRegex(@"^<!-- tin\b(.*)-->\s*$")]
    private static partial Regex MetaLine();

    [GeneratedRegex("(\\w+)=\"([^\"]*)\"")]
    private static partial Regex MetaAttribute();

    public static string Serialize(TinDocument document)
    {
        var sb = new StringBuilder("# Tin\n");
        foreach (var list in document.Lists)
        {
            sb.Append("\n## ").Append(CleanName(list.Name)).Append("\n\n");
            foreach (var item in list.Items)
            {
                var lines = item.Text.Split('\n');
                sb.Append(item.Done ? "- [x] " : "- [ ] ").Append(lines[0]).Append('\n');
                for (var i = 1; i < lines.Length; i++)
                {
                    if (lines[i].Length > 0) sb.Append(Indent).Append(lines[i]);
                    sb.Append('\n');
                }
                var meta = FormatMeta(item.Source, item.Pinned);
                // An item whose own last line looks like metadata gets an empty marker so it reads back as text.
                if (meta is null && lines.Length > 1 && MetaLine().IsMatch(lines[^1])) meta = "<!-- tin -->";
                if (meta is not null) sb.Append(Indent).Append(meta).Append('\n');
            }
        }
        return sb.ToString();
    }

    public static TinDocument Parse(string markdown)
    {
        var lists = new List<(string Name, List<TinItem> Items)>();
        List<TinItem>? current = null;
        List<string>? itemLines = null;
        var itemDone = false;
        var pendingBlank = 0;
        var sawTitle = false;

        List<TinItem> ListNamed(string name)
        {
            foreach (var l in lists)
                if (string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) return l.Items;
            var items = new List<TinItem>();
            lists.Add((name, items));
            return items;
        }

        void Flush()
        {
            if (itemLines is null) return;
            ItemSource? source = null;
            var pinned = false;
            if (itemLines.Count > 1 && MetaLine().Match(itemLines[^1]) is { Success: true } m)
            {
                (source, pinned) = ParseMeta(m.Groups[1].Value);
                itemLines.RemoveAt(itemLines.Count - 1);
            }
            var text = TinItem.NormalizeText(string.Join('\n', itemLines));
            if (text.Length > 0)
            {
                current ??= ListNamed(TinDocument.DefaultListName);
                current.Add(new TinItem(Guid.NewGuid(), text, itemDone, source, pinned));
            }
            itemLines = null;
        }

        foreach (var raw in markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                if (itemLines is not null) pendingBlank++;
                continue;
            }

            var indented = raw.StartsWith(Indent, StringComparison.Ordinal) || raw[0] == '\t';
            if (indented && itemLines is not null)
            {
                for (; pendingBlank > 0; pendingBlank--) itemLines.Add("");
                itemLines.Add(raw[0] == '\t' ? raw[1..] : raw[Indent.Length..]);
                continue;
            }

            Flush();
            pendingBlank = 0;
            var line = raw.TrimStart();

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                var name = CleanName(line[3..]);
                current = ListNamed(name.Length > 0 ? name : TinDocument.DefaultListName);
            }
            else if (line.StartsWith("# ", StringComparison.Ordinal) && !sawTitle && lists.Count == 0)
            {
                sawTitle = true;
            }
            else if (ItemStart().Match(line) is { Success: true } start)
            {
                itemDone = start.Groups[1].Success && start.Groups[1].Value != " ";
                itemLines = [start.Groups[2].Value];
            }
            else
            {
                // Anything else a person typed into the file is kept as an unchecked item.
                itemDone = false;
                itemLines = [line];
            }
        }
        Flush();

        if (lists.Count == 0) return TinDocument.CreateDefault();
        return new TinDocument(lists.Select(l => TinList.Create(l.Name, l.Items)).ToImmutableList());
    }

    public static string CleanName(string name) =>
        string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string? FormatMeta(ItemSource? source, bool pinned)
    {
        if ((source is null || source.IsEmpty) && !pinned) return null;
        var sb = new StringBuilder("<!-- tin");
        if (pinned) sb.Append(" pinned=\"true\"");
        source ??= new ItemSource(null, null, null, null);
        void Add(string key, string? value)
        {
            if (!string.IsNullOrEmpty(value)) sb.Append(' ').Append(key).Append("=\"").Append(Encode(value)).Append('"');
        }
        Add("app", source.App);
        Add("title", source.Title);
        Add("url", source.Url);
        Add("at", source.CapturedAt?.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture));
        return sb.Append(" -->").ToString();
    }

    private static (ItemSource? Source, bool Pinned) ParseMeta(string attributes)
    {
        string? app = null, title = null, url = null;
        var pinned = false;
        DateTimeOffset? at = null;
        foreach (Match m in MetaAttribute().Matches(attributes))
        {
            var value = Decode(m.Groups[2].Value);
            switch (m.Groups[1].Value)
            {
                case "app": app = value; break;
                case "title": title = value; break;
                case "url": url = value; break;
                case "pinned": pinned = value == "true"; break;
                case "at":
                    if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) at = parsed;
                    break;
            }
        }
        var source = new ItemSource(app, title, url, at);
        return (source.IsEmpty ? null : source, pinned);
    }

    private static string Encode(string value) => value
        .Replace("&", "&amp;").Replace("\"", "&quot;").Replace("--", "-&#45;").Replace(">", "&gt;")
        .Replace('\n', ' ').Replace('\r', ' ');

    private static string Decode(string value) => value
        .Replace("&gt;", ">").Replace("&#45;", "-").Replace("&quot;", "\"").Replace("&amp;", "&");
}
