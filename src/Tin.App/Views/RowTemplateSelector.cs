using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Tin.ViewModels;

namespace Tin.Views;

public sealed partial class RowTemplateSelector : DataTemplateSelector
{
    public DataTemplate? Item { get; set; }
    public DataTemplate? DoneHeader { get; set; }
    public DataTemplate? GroupHeader { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item) => (item as RowViewModel)?.Kind switch
    {
        RowKind.DoneHeader => DoneHeader,
        RowKind.GroupHeader => GroupHeader,
        _ => Item,
    };

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}
