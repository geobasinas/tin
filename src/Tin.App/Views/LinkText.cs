using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Tin.Core.Text;

namespace Tin.Views;

/// <summary>Attached property that shows text in a TextBlock with web addresses as clickable links.</summary>
public static class LinkText
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(LinkText), new PropertyMetadata(null, OnTextChanged));

    public static string? GetText(DependencyObject target) => (string?)target.GetValue(TextProperty);

    public static void SetText(DependencyObject target, string? value) => target.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not TextBlock block) return;
        block.Inlines.Clear();
        foreach (var segment in LinkFinder.Split(e.NewValue as string ?? ""))
        {
            if (segment.Link is null)
            {
                block.Inlines.Add(new Run { Text = segment.Text });
                continue;
            }
            // Hyperlink opens NavigateUri in the default browser. Keyboard users have Ctrl+O on the selected item.
            var link = new Hyperlink { NavigateUri = segment.Link, IsTabStop = false };
            link.Inlines.Add(new Run { Text = segment.Text });
            block.Inlines.Add(link);
        }
    }
}
