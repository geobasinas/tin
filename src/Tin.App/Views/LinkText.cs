using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Tin.Core.Text;

namespace Tin.Views;

/// <summary>
/// Attached property that shows item text in a TextBlock with web addresses and attached files as
/// clickable links. Attached images are shown as a thumbnail by the row, so their link text is left out.
/// </summary>
public static class LinkText
{
    /// <summary>Maps an attachment link target to a local file path. Set once at start-up.</summary>
    public static Func<string, string?>? ResolveAttachment { get; set; }

    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(LinkText), new PropertyMetadata(null, OnTextChanged));

    public static string? GetText(DependencyObject target) => (string?)target.GetValue(TextProperty);

    public static void SetText(DependencyObject target, string? value) => target.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not TextBlock block) return;
        block.Inlines.Clear();
        var segments = LinkFinder.Split(e.NewValue as string ?? "");
        var shownImage = false;
        foreach (var segment in segments)
        {
            if (segment.Link is not null)
            {
                // Hyperlink opens NavigateUri in the default browser. Keyboard users have Ctrl+O on the selected item.
                var link = new Hyperlink { NavigateUri = segment.Link, IsTabStop = false };
                link.Inlines.Add(new Run { Text = segment.Text });
                block.Inlines.Add(link);
            }
            else if (segment.Attachment is { } attachment)
            {
                var path = ResolveAttachment?.Invoke(attachment);
                if (segment.IsImage && !shownImage && path is not null && File.Exists(path))
                {
                    shownImage = true; // the row shows this one as a thumbnail
                    continue;
                }
                var link = new Hyperlink { IsTabStop = false };
                link.Inlines.Add(new Run { Text = segment.Text });
                if (path is not null) link.Click += (_, _) => Open(path);
                block.Inlines.Add(link);
            }
            else block.Inlines.Add(new Run { Text = segment.Text });
        }
        // An item that is only the image shown as a thumbnail needs no empty text line above it.
        var onlyImage = shownImage && block.Inlines.All(i => i is Run run && string.IsNullOrWhiteSpace(run.Text));
        block.Tag = onlyImage ? "image-only" : null;
        block.MaxHeight = onlyImage ? 0 : double.PositiveInfinity;
    }

    /// <summary>The first attached image of an item, as a file path, or null.</summary>
    public static string? FirstImagePath(string text)
    {
        if (!text.Contains("](", StringComparison.Ordinal)) return null;
        foreach (var segment in LinkFinder.Split(text))
        {
            if (!segment.IsImage || segment.Attachment is null) continue;
            var path = ResolveAttachment?.Invoke(segment.Attachment);
            return path is not null && File.Exists(path) ? path : null;
        }
        return null;
    }

    /// <summary>Used from XAML to turn a thumbnail path into an image.</summary>
    public static ImageSource? ToImage(string? path) =>
        string.IsNullOrEmpty(path) ? null : new BitmapImage(new Uri(path)) { DecodePixelWidth = 640 };

    /// <summary>Opens a file or folder with its default app.</summary>
    public static void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException) { }
    }
}
