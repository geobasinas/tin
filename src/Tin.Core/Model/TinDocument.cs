using System.Collections.Immutable;

namespace Tin.Core.Model;

/// <summary>Where a captured item came from.</summary>
public sealed record ItemSource(string? App, string? Title, string? Url, DateTimeOffset? CapturedAt)
{
    public bool IsEmpty => App is null && Title is null && Url is null && CapturedAt is null;
}

public sealed record TinItem(Guid Id, string Text, bool Done, ItemSource? Source = null, bool Pinned = false)
{
    public static TinItem Create(string text, bool done = false, ItemSource? source = null, bool pinned = false) =>
        new(Guid.NewGuid(), NormalizeText(text), done, source, pinned);

    /// <summary>Unifies line endings and drops leading blank lines and trailing whitespace.</summary>
    public static string NormalizeText(string text)
    {
        var t = text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();
        var start = 0;
        while (true)
        {
            var nl = t.IndexOf('\n', start);
            if (nl < 0 || !t.AsSpan(start, nl - start).IsWhiteSpace()) break;
            start = nl + 1;
        }
        return start == 0 ? t : t[start..];
    }
}

public sealed record TinList(Guid Id, string Name, ImmutableList<TinItem> Items)
{
    public static TinList Create(string name, IEnumerable<TinItem>? items = null) =>
        new(Guid.NewGuid(), name, items?.ToImmutableList() ?? ImmutableList<TinItem>.Empty);

    /// <summary>Unchecked items in display order: pinned ones first, otherwise file order.</summary>
    public IEnumerable<TinItem> Active => Items.Where(i => !i.Done).OrderByDescending(i => i.Pinned);
    public IEnumerable<TinItem> Completed => Items.Where(i => i.Done);
}

/// <summary>The whole notes file. Immutable: every edit produces a new document.</summary>
public sealed record TinDocument(ImmutableList<TinList> Lists)
{
    public const string DefaultListName = "Inbox";

    public static TinDocument CreateDefault() => new(ImmutableList.Create(TinList.Create(DefaultListName)));

    public TinList? FindList(Guid listId) => Lists.Find(l => l.Id == listId);

    public (TinList List, TinItem Item)? FindItem(Guid itemId)
    {
        foreach (var list in Lists)
        {
            var item = list.Items.Find(i => i.Id == itemId);
            if (item is not null) return (list, item);
        }
        return null;
    }

    public TinDocument ReplaceList(TinList list)
    {
        var index = Lists.FindIndex(l => l.Id == list.Id);
        return index < 0 ? this : this with { Lists = Lists.SetItem(index, list) };
    }
}
