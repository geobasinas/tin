using System.Globalization;
using Tin.Core.Model;
using Windows.UI.Text;

namespace Tin.ViewModels;

public enum RowKind { Item, DoneHeader, GroupHeader }

/// <summary>One row of the panel list: an item, the "Done" header, or a list-name header in search results.</summary>
public sealed class RowViewModel(RowKind kind, Guid id) : Observable
{
    private string _text = "";
    private string _source = "";
    private string? _imagePath;
    private bool _done, _editing, _hovered, _selected, _expanded, _pinned;
    private int _count;

    public RowKind Kind { get; } = kind;

    /// <summary>The item id, or the list id for header rows.</summary>
    public Guid Id { get; } = id;

    public string Key => $"{Kind}:{Id}";

    public string Text { get => _text; set => Set(ref _text, value); }

    public bool Done
    {
        get => _done;
        set { if (Set(ref _done, value)) { Raise(nameof(TextOpacity)); Raise(nameof(Decorations)); Raise(nameof(ShowPin)); } }
    }

    public bool Pinned { get => _pinned; set { if (Set(ref _pinned, value)) Raise(nameof(ShowPin)); } }

    public bool ShowPin => _pinned && !_done;

    /// <summary>File path of the item's first attached image, shown as a thumbnail.</summary>
    public string? ImagePath { get => _imagePath; set { if (Set(ref _imagePath, value)) Raise(nameof(HasImage)); } }

    public bool HasImage => _imagePath is not null;

    public string Source { get => _source; set { if (Set(ref _source, value)) Raise(nameof(ShowSource)); } }

    public bool IsEditing
    {
        get => _editing;
        set { if (Set(ref _editing, value)) { Raise(nameof(IsNotEditing)); Raise(nameof(ShowActions)); Raise(nameof(ActionsOpacity)); } }
    }

    public bool IsHovered { get => _hovered; set { if (Set(ref _hovered, value)) RaiseActions(); } }

    public bool IsSelected { get => _selected; set { if (Set(ref _selected, value)) { RaiseActions(); Raise(nameof(ShowSource)); Raise(nameof(MaxLines)); } } }

    public int Count { get => _count; set { if (Set(ref _count, value)) Raise(nameof(CountText)); } }

    public bool Expanded { get => _expanded; set { if (Set(ref _expanded, value)) Raise(nameof(Chevron)); } }

    public bool IsNotEditing => !_editing;
    public bool ShowActions => (_hovered || _selected) && !_editing;
    public double ActionsOpacity => ShowActions ? 1 : 0;
    public bool ShowSource => _selected && _source.Length > 0;
    public double TextOpacity => _done ? 0.6 : 1;
    public TextDecorations Decorations => _done ? TextDecorations.Strikethrough : TextDecorations.None;
    public int MaxLines => _selected ? 0 : 8;
    public string CountText => _count.ToString(CultureInfo.CurrentCulture);
    public string Chevron => _expanded ? "\uE70D" : "\uE76C";

    private void RaiseActions()
    {
        Raise(nameof(ShowActions));
        Raise(nameof(ActionsOpacity));
    }

    public static string FormatSource(ItemSource? source)
    {
        if (source is null) return "";
        var parts = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(source.App)) parts.Add(source.App);
        var title = source.Title?.Trim() ?? "";
        // Most window titles end with the app name, which is already shown.
        if (source.App is { Length: > 0 } app && title.EndsWith(app, StringComparison.OrdinalIgnoreCase))
            title = title[..^app.Length].TrimEnd(' ', '-', '–', '—', '|');
        if (title.Length > 0) parts.Add(title.Length > 48 ? title[..47] + "…" : title);
        if (source.CapturedAt is { } at)
        {
            var local = at.ToLocalTime();
            parts.Add(local.Date == DateTime.Today ? local.ToString("t", CultureInfo.CurrentCulture) : local.ToString("d MMM", CultureInfo.CurrentCulture));
        }
        return string.Join(" · ", parts);
    }
}
