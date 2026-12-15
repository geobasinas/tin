using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Tin.Core.Text;
using Tin.Interop;
using Tin.Services;
using Tin.ViewModels;
using Windows.Graphics;
using Windows.System;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;

namespace Tin.Views;

/// <summary>What the panel needs from the rest of the app.</summary>
internal interface IPanelHost
{
    bool RestoreFocusOnClose { get; }
    void OpenSettings();
    /// <summary>Adds what is on the clipboard as an item: files or an image, and text too when asked.</summary>
    Guid? AddClipboard(bool includeText);
    string? ResolveAttachment(string target);
    Task PasteIntoPreviousAppAsync(string text, ForegroundApp? target);
}

/// <summary>
/// The capture panel: a small borderless always-on-top window that is created once and then only
/// shown and hidden, so it appears instantly.
/// </summary>
internal sealed partial class PanelWindow : Window
{
    private enum HeaderMode { List, Search, NewList, RenameList }

    private const double PanelWidth = 460;
    private const double MinPanelHeight = 96;

    private readonly PanelViewModel _vm;
    private readonly IPanelHost _host;
    private readonly NotesService _notes;
    private HeaderMode _mode = HeaderMode.List;
    private ForegroundApp? _origin;
    private PointInt32 _position = new(-32000, -32000);
    private bool _warmedUp;

    public PanelWindow(PanelViewModel viewModel, NotesService notes, IPanelHost host)
    {
        _vm = viewModel;
        _notes = notes;
        _host = host;
        InitializeComponent();

        var presenter = OverlappedPresenter.Create();
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        NativeWindow.MakeToolWindow(this.Handle());
        this.UseMica(FallbackBackground);

        List.ItemsSource = _vm.Rows;
        _vm.Refreshed += (_, _) => OnRowsRefreshed();
        _notes.SaveErrorChanged += (_, _) => ShowSaveError();
        Activated += OnActivated;
        Root.Loaded += OnRootLoaded;
        OnRowsRefreshed();
        ShowSaveError();

        // Lay the window out once, off screen, so the first real open is as fast as the rest.
        AppWindow.MoveAndResize(new RectInt32(_position.X, _position.Y, 460, 160));
        AppWindow.Show(activateWindow: false);
    }

    public bool IsOpen { get; private set; }

    // ---- Showing and hiding -------------------------------------------------------------

    /// <param name="origin">The app the user came from, to place the panel on its monitor and return focus later.</param>
    /// <param name="selectItem">A just-captured item to select, or null to put the caret in the new-item box.</param>
    public void ShowPanel(ForegroundApp? origin, Guid? selectItem)
    {
        _origin = origin;
        SetMode(HeaderMode.List);
        NewItemBox.Text = "";

        var area = NativeWindow.GetMonitorArea(origin?.Window ?? default);
        var width = (int)Math.Round(PanelWidth * area.Scale);
        _position = new PointInt32(area.Left + (area.Width - width) / 2, area.Top + (int)(area.Height * 0.2));
        AppWindow.MoveAndResize(new RectInt32(_position.X, _position.Y, width, HeightInPixels(area.Scale)));

        IsOpen = true;
        AppWindow.Show(activateWindow: true);
        NativeWindow.Activate(this.Handle());

        if (selectItem is { } id && IndexOf(id) is var index and >= 0) SelectRow(index);
        else
        {
            List.SelectedItem = null;
            NewItemBox.Focus(FocusState.Programmatic);
        }
    }

    public void HidePanel(bool restoreFocus)
    {
        if (!IsOpen) return;
        IsOpen = false;
        CommitEditing();
        // Closing by anything other than Escape keeps what was being typed rather than lose it.
        if (!restoreFocus && _mode == HeaderMode.List && !string.IsNullOrWhiteSpace(NewItemBox.Text)) _vm.Add(NewItemBox.Text);
        AppWindow.Hide();
        if (restoreFocus && _host.RestoreFocusOnClose && _origin is { } origin) NativeWindow.Activate(origin.Window);
    }

    private void OnActivated(object sender, WindowActivatedEventArgs e)
    {
        if (e.WindowActivationState != WindowActivationState.Deactivated || !IsOpen) return;
        HidePanel(restoreFocus: false);
    }

    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        if (_warmedUp) return;
        _warmedUp = true;
        Root.XamlRoot.Changed += (_, _) => UpdateSize();
        if (!IsOpen) AppWindow.Hide();
    }

    private void OnLayoutSizeChanged(object sender, SizeChangedEventArgs e) => UpdateSize();

    private int HeightInPixels(double scale) =>
        (int)Math.Ceiling(Math.Max(Layout.ActualHeight, MinPanelHeight) * scale) + 2;

    private void UpdateSize()
    {
        if (!IsOpen || Root.XamlRoot is null) return;
        var scale = Root.XamlRoot.RasterizationScale;
        var size = new SizeInt32((int)Math.Round(PanelWidth * scale), HeightInPixels(scale));
        if (AppWindow.Size.Width != size.Width || AppWindow.Size.Height != size.Height) AppWindow.Resize(size);
    }

    private void ShowSaveError()
    {
        SaveErrorBar.Message = _notes.SaveError ?? "";
        SaveErrorBar.IsOpen = _notes.SaveError is not null;
    }

    // ---- Rows and selection -------------------------------------------------------------

    private RowViewModel? SelectedRow => List.SelectedItem as RowViewModel;

    private int IndexOf(Guid itemId)
    {
        for (var i = 0; i < _vm.Rows.Count; i++)
            if (_vm.Rows[i].Kind == RowKind.Item && _vm.Rows[i].Id == itemId) return i;
        return -1;
    }

    private void OnRowsRefreshed()
    {
        ListName.Text = _vm.CurrentListName;
        var empty = _vm.Rows.Count == 0;
        List.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        EmptyText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _vm.IsSearching ? "No results" : "Nothing here yet";
        List.CanReorderItems = !_vm.IsSearching;
        List.CanDragItems = !_vm.IsSearching;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        foreach (var removed in e.RemovedItems.OfType<RowViewModel>()) removed.IsSelected = false;
        foreach (var added in e.AddedItems.OfType<RowViewModel>()) added.IsSelected = true;
    }

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        // List-name headers in search results are labels, not things to select.
        var selectable = (args.Item as RowViewModel)?.Kind != RowKind.GroupHeader;
        args.ItemContainer.IsEnabled = selectable;
        args.ItemContainer.IsHitTestVisible = selectable;
    }

    /// <summary>Selects and focuses the nearest selectable row at or after <paramref name="index"/>.</summary>
    private void SelectRow(int index)
    {
        var rows = _vm.Rows;
        if (rows.Count == 0)
        {
            NewItemBox.Focus(FocusState.Programmatic);
            return;
        }
        index = Math.Clamp(index, 0, rows.Count - 1);
        while (index < rows.Count - 1 && rows[index].Kind == RowKind.GroupHeader) index++;
        if (rows[index].Kind == RowKind.GroupHeader) return;

        var row = rows[index];
        List.SelectedItem = row;
        List.ScrollIntoView(row);
        List.UpdateLayout();
        (List.ContainerFromItem(row) as ListViewItem)?.Focus(FocusState.Keyboard);
        // A row that was only just added gets its container a moment later.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (ReferenceEquals(List.SelectedItem, row)) (List.ContainerFromItem(row) as ListViewItem)?.Focus(FocusState.Keyboard);
        });
    }

    private void KeepSelectionAfter(Action change)
    {
        var index = List.SelectedIndex;
        change();
        SelectRow(index);
    }

    // ---- Item actions -------------------------------------------------------------------

    // Actions take a set of rows: the whole selection from the keyboard, or one row from its buttons.

    private List<RowViewModel> SelectedItemRows() =>
        [.. _vm.Rows.Where(r => r.Kind == RowKind.Item && List.SelectedItems.Contains(r))];

    /// <summary>A row's buttons act on the whole selection when that row is part of it.</summary>
    private List<RowViewModel> RowsFor(RowViewModel row)
    {
        var selected = SelectedItemRows();
        return selected.Count > 1 && selected.Contains(row) ? selected : [row];
    }

    private static Guid[] Ids(List<RowViewModel> rows) => [.. rows.Select(r => r.Id)];

    private void Toggle(List<RowViewModel> rows) =>
        KeepSelectionAfter(() => _vm.SetDone(Ids(rows), !rows.All(r => r.Done)));

    private void Delete(List<RowViewModel> rows) => KeepSelectionAfter(() => _vm.Delete(Ids(rows)));

    private void Pin(List<RowViewModel> rows)
    {
        var ids = Ids(rows);
        _vm.SetPinned(ids, !rows.All(r => r.Pinned));
        if (ids.Length == 1) SelectRow(IndexOf(ids[0]));
    }

    /// <summary>The rows' text in display order, joined into one block.</summary>
    private string TextOf(List<RowViewModel> rows)
    {
        var texts = rows.Select(r => _vm.Item(r.Id)?.Text).OfType<string>().ToList();
        var separator = texts.Any(t => t.Contains('\n')) ? "\n\n" : "\n";
        return string.Join(separator, texts).Replace("\n", "\r\n");
    }

    private void Copy(List<RowViewModel> rows)
    {
        if (rows.Count > 0) ClipboardSnapshot.SetText(TextOf(rows));
    }

    private void PasteIntoPreviousApp(List<RowViewModel> rows)
    {
        if (rows.Count == 0) return;
        var text = TextOf(rows);
        var target = _origin;
        HidePanel(restoreFocus: false);
        _ = _host.PasteIntoPreviousAppAsync(text, target);
    }

    /// <summary>Opens the item's first web link, or else its first attached file.</summary>
    private void OpenLink(RowViewModel row)
    {
        if (LinkFinder.FirstLink(row.Text) is { } link) _ = Launcher.LaunchUriAsync(link);
        else if (LinkFinder.FirstAttachment(row.Text) is { } target && _host.ResolveAttachment(target) is { } path) LinkText.Open(path);
    }

    private void SelectAllItems()
    {
        List.SelectedItems.Clear();
        foreach (var row in _vm.Rows.Where(r => r.Kind == RowKind.Item)) List.SelectedItems.Add(row);
    }

    private void Move(RowViewModel row, int direction)
    {
        if (_vm.IsSearching || !_vm.Move(row.Id, direction)) return;
        SelectRow(IndexOf(row.Id));
    }

    private void ShowMoveToListMenu(List<RowViewModel> rows)
    {
        if (rows.Count == 0) return;
        // Selected rows scrolled out of view have no container; anchor to one that does, or to the list.
        var container = rows.Select(r => List.ContainerFromItem(r)).OfType<FrameworkElement>().FirstOrDefault() ?? List;
        var ids = Ids(rows);
        var menu = new MenuFlyout();
        foreach (var list in _vm.Lists)
        {
            var target = list.Id;
            var entry = new MenuFlyoutItem { Text = list.Name, IsEnabled = !ids.All(id => list.Items.Any(i => i.Id == id)) };
            entry.Click += (_, _) => KeepSelectionAfter(() => _vm.MoveToList(ids, target));
            menu.Items.Add(entry);
        }
        menu.ShowAt(container);
    }

    private void ToggleDoneSection(bool? expand = null) =>
        KeepSelectionAfter(() => _vm.DoneExpanded = expand ?? !_vm.DoneExpanded);

    private static RowViewModel? RowOf(object sender) => (sender as FrameworkElement)?.DataContext as RowViewModel;

    private void OnRowCheckClick(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } row) _vm.Toggle(row.Id); }
    private void OnRowCopyClick(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } row) Copy(RowsFor(row)); }
    private void OnRowPasteClick(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } row) PasteIntoPreviousApp(RowsFor(row)); }
    private void OnRowDeleteClick(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } row) _vm.Delete(Ids(RowsFor(row))); }
    private void OnRowPinClick(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } row) Pin(RowsFor(row)); }
    private void OnRowPointerEntered(object sender, PointerRoutedEventArgs e) { if (RowOf(sender) is { } row) row.IsHovered = true; }
    private void OnRowPointerExited(object sender, PointerRoutedEventArgs e) { if (RowOf(sender) is { } row) row.IsHovered = false; }
    private void OnRowDoubleTapped(object sender, DoubleTappedRoutedEventArgs e) { if (RowOf(sender) is { } row) BeginEdit(row); }
    private void OnDoneHeaderTapped(object sender, TappedRoutedEventArgs e) => _vm.DoneExpanded = !_vm.DoneExpanded;
    private void OnClearDoneClick(object sender, RoutedEventArgs e) => _vm.ClearDone();

    // ---- Editing an item in place ---------------------------------------------------------

    private RowViewModel? EditingRow => _vm.Rows.FirstOrDefault(r => r.IsEditing);

    private TextBox? EditBoxOf(RowViewModel row) => VisualTree.FindDescendant<TextBox>(List.ContainerFromItem(row));

    private void BeginEdit(RowViewModel row)
    {
        if (row.Kind != RowKind.Item || row.IsEditing) return;
        CommitEditing();
        List.SelectedItem = row;
        row.IsEditing = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (EditBoxOf(row) is not { } box) return;
            box.Text = row.Text;
            box.Focus(FocusState.Programmatic);
            box.SelectionStart = box.Text.Length;
        });
    }

    private void CommitEditing()
    {
        if (EditingRow is not { } row) return;
        var text = EditBoxOf(row)?.Text;
        row.IsEditing = false;
        if (text is not null) _vm.Edit(row.Id, text);
    }

    private void CancelEditing()
    {
        if (EditingRow is { } row) row.IsEditing = false;
    }

    private void OnEditLostFocus(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { IsEditing: true }) CommitEditing();
    }

    // ---- Header: list switcher, search, list naming -----------------------------------------

    private void SetMode(HeaderMode mode)
    {
        _mode = mode;
        var typing = mode != HeaderMode.List;
        ListButton.Visibility = typing ? Visibility.Collapsed : Visibility.Visible;
        HeaderBox.Visibility = typing ? Visibility.Visible : Visibility.Collapsed;
        NewItemBox.Visibility = typing ? Visibility.Collapsed : Visibility.Visible;
        HeaderBox.PlaceholderText = mode == HeaderMode.Search ? "Search" : "List name";
        AutomationProperties.SetName(HeaderBox, HeaderBox.PlaceholderText);
        HeaderBox.Text = mode == HeaderMode.RenameList ? _vm.CurrentListName : "";
        if (mode != HeaderMode.Search && _vm.Query.Length > 0) _vm.Query = "";
        if (typing)
        {
            HeaderBox.Focus(FocusState.Programmatic);
            HeaderBox.SelectAll();
        }
    }

    private void OnHeaderTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_mode == HeaderMode.Search) _vm.Query = HeaderBox.Text;
    }

    private void ConfirmHeader()
    {
        var text = HeaderBox.Text;
        switch (_mode)
        {
            case HeaderMode.Search:
                SelectRow(0);
                return;
            case HeaderMode.NewList:
                _vm.NewList(text);
                break;
            case HeaderMode.RenameList:
                _vm.RenameCurrentList(text);
                break;
        }
        SetMode(HeaderMode.List);
        NewItemBox.Focus(FocusState.Programmatic);
    }

    private void OnSearchClick(object sender, RoutedEventArgs e)
    {
        if (_mode == HeaderMode.Search)
        {
            SetMode(HeaderMode.List);
            NewItemBox.Focus(FocusState.Programmatic);
        }
        else SetMode(HeaderMode.Search);
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => _host.OpenSettings();

    private void OnListMenuOpening(object? sender, object e)
    {
        ListMenu.Items.Clear();
        var lists = _vm.Lists;
        for (var i = 0; i < lists.Count; i++)
        {
            var id = lists[i].Id;
            var entry = new RadioMenuFlyoutItem
            {
                Text = lists[i].Name,
                GroupName = "Lists",
                IsChecked = id == _vm.CurrentList.Id,
                KeyboardAcceleratorTextOverride = i < 9 ? $"Ctrl+{i + 1}" : "",
            };
            entry.Click += (_, _) => SwitchTo(() => _vm.SwitchList(id));
            ListMenu.Items.Add(entry);
        }
        ListMenu.Items.Add(new MenuFlyoutSeparator());
        ListMenu.Items.Add(MenuItem("New list", "Ctrl+Shift+N", () => SetMode(HeaderMode.NewList)));
        ListMenu.Items.Add(MenuItem("Rename list", "", () => SetMode(HeaderMode.RenameList)));
        var delete = MenuItem("Delete list", "", () => SwitchTo(_vm.DeleteCurrentList));
        delete.IsEnabled = lists.Count > 1;
        ListMenu.Items.Add(delete);
    }

    private static MenuFlyoutItem MenuItem(string text, string shortcut, Action invoke)
    {
        var item = new MenuFlyoutItem { Text = text, KeyboardAcceleratorTextOverride = shortcut };
        item.Click += (_, _) => invoke();
        return item;
    }

    private void SwitchTo(Action change)
    {
        CommitEditing();
        if (_mode != HeaderMode.List) SetMode(HeaderMode.List);
        change();
        List.SelectedItem = null;
        NewItemBox.Focus(FocusState.Programmatic);
    }

    // ---- Reordering by drag ---------------------------------------------------------------

    private void OnDragItemsStarting(object sender, DragItemsStartingEventArgs e)
    {
        if (_vm.IsSearching || e.Items.FirstOrDefault() is not RowViewModel { Kind: RowKind.Item }) e.Cancel = true;
    }

    private void OnDragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        if (args.Items.FirstOrDefault() is not RowViewModel { Kind: RowKind.Item } row) return;
        var index = _vm.Rows.IndexOf(row);
        if (index >= 0)
        {
            var position = _vm.Rows.Take(index).Count(r => r.Kind == RowKind.Item && r.Done == row.Done && (row.Done || r.Pinned == row.Pinned));
            _vm.MoveTo(row.Id, position);
        }
        _vm.Refresh(); // also puts the row back if it was dropped somewhere it cannot live
        List.SelectedItem = row;
    }

    // ---- Keyboard ---------------------------------------------------------------------------

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var ctrl = IsDown(VirtualKey.Control);
        var shift = IsDown(VirtualKey.Shift);
        var alt = IsDown(VirtualKey.Menu);
        var focus = FocusManager.GetFocusedElement(Root.XamlRoot);
        var textBox = focus as TextBox;
        var inNewItem = ReferenceEquals(textBox, NewItemBox);
        var inHeader = ReferenceEquals(textBox, HeaderBox);
        var inEdit = textBox is not null && !inNewItem && !inHeader;

        e.Handled = HandleKey(e.Key, ctrl, shift, alt, textBox, inNewItem, inHeader, inEdit);
    }

    private bool HandleKey(VirtualKey key, bool ctrl, bool shift, bool alt, TextBox? textBox, bool inNewItem, bool inHeader, bool inEdit)
    {
        if (key == VirtualKey.Escape)
        {
            if (ListMenu.IsOpen) return false; // the menu closes itself
            if (inEdit)
            {
                var row = EditingRow;
                CancelEditing();
                if (row is not null) SelectRow(_vm.Rows.IndexOf(row));
            }
            else if (_mode != HeaderMode.List)
            {
                SetMode(HeaderMode.List);
                NewItemBox.Focus(FocusState.Programmatic);
            }
            else HidePanel(restoreFocus: true);
            return true;
        }

        if (ctrl && !alt)
        {
            switch (key)
            {
                case VirtualKey.F: SetMode(HeaderMode.Search); return true;
                case VirtualKey.L:
                    if (_mode != HeaderMode.List) SetMode(HeaderMode.List);
                    ListButton.Flyout.ShowAt(ListButton);
                    return true;
                case VirtualKey.N when shift: SetMode(HeaderMode.NewList); return true;
                case VirtualKey.N:
                    CommitEditing();
                    NewItemBox.Focus(FocusState.Programmatic);
                    return true;
                case VirtualKey.Z or VirtualKey.Y:
                    // Inside a text box with something typed, these keep their normal text meaning.
                    if (textBox is not null && (textBox.CanUndo || textBox.CanRedo || textBox.Text.Length > 0)) return false;
                    if (key == VirtualKey.Y || shift) _vm.Redo(); else _vm.Undo();
                    return true;
                case >= VirtualKey.Number1 and <= VirtualKey.Number9:
                    SwitchTo(() => _vm.SwitchListByIndex(key - VirtualKey.Number1));
                    return true;
                case VirtualKey.Tab:
                    SwitchTo(() => _vm.SwitchListBy(shift ? -1 : 1));
                    return true;
                case (VirtualKey)188: // comma
                    _host.OpenSettings();
                    return true;
                case VirtualKey.Delete when shift:
                    _vm.ClearDone();
                    return true;
            }
        }

        if (inNewItem)
        {
            // Pasting files or an image (there is no text to paste) adds them as an item.
            if (key == VirtualKey.V && ctrl && !shift && string.IsNullOrEmpty(ClipboardSnapshot.ReadText()))
                return _host.AddClipboard(includeText: false) is not null;
            if (key == VirtualKey.Enter && !shift)
            {
                if (!string.IsNullOrWhiteSpace(NewItemBox.Text)) _vm.Add(NewItemBox.Text);
                NewItemBox.Text = "";
                return true;
            }
            if (key == VirtualKey.Down && !alt && !NewItemBox.Text.Contains('\r') && _vm.Rows.Count > 0)
            {
                SelectRow(0);
                return true;
            }
            return false;
        }

        if (inHeader)
        {
            if (key == VirtualKey.Enter) { ConfirmHeader(); return true; }
            if (key == VirtualKey.Down && _mode == HeaderMode.Search) { SelectRow(0); return true; }
            return false;
        }

        if (inEdit)
        {
            if (key == VirtualKey.Enter && !shift)
            {
                var row = EditingRow;
                CommitEditing();
                if (row is not null) SelectRow(Math.Max(IndexOf(row.Id), 0));
                return true;
            }
            return false;
        }

        if (SelectedRow is not { } selected || VisualTree.FindAncestor<ListView>(FocusManager.GetFocusedElement(Root.XamlRoot) as DependencyObject) is null)
            return false;

        var rows = SelectedItemRows();
        var single = List.SelectedItems.Count == 1;

        if (key == VirtualKey.A && ctrl) { SelectAllItems(); return true; }
        if (key == VirtualKey.V && ctrl && !shift)
        {
            if (_host.AddClipboard(includeText: true) is { } added) SelectRow(IndexOf(added));
            return true;
        }

        if (selected.Kind == RowKind.DoneHeader && single)
        {
            switch (key)
            {
                case VirtualKey.Enter or VirtualKey.Space: ToggleDoneSection(); return true;
                case VirtualKey.Right: ToggleDoneSection(true); return true;
                case VirtualKey.Left: ToggleDoneSection(false); return true;
                case VirtualKey.Up when List.SelectedIndex == 0: NewItemBox.Focus(FocusState.Keyboard); return true;
            }
            return false;
        }

        if (rows.Count == 0) return false;
        switch (key)
        {
            case VirtualKey.Enter when ctrl:
            case VirtualKey.Space when !ctrl:
                Toggle(rows);
                return true;
            case VirtualKey.Enter:
                List.SelectedItem = null;
                NewItemBox.Focus(FocusState.Keyboard);
                return true;
            case VirtualKey.F2 when single: BeginEdit(rows[0]); return true;
            case VirtualKey.Delete when !ctrl: Delete(rows); return true;
            case VirtualKey.C when ctrl && !shift: Copy(rows); return true;
            case VirtualKey.V when ctrl && shift: PasteIntoPreviousApp(rows); return true;
            case VirtualKey.P when ctrl: Pin(rows); return true;
            case VirtualKey.M when ctrl: ShowMoveToListMenu(rows); return true;
            case VirtualKey.O when ctrl: OpenLink(rows[0]); return true;
            case VirtualKey.Up when alt && single: Move(rows[0], -1); return true;
            case VirtualKey.Down when alt && single: Move(rows[0], 1); return true;
            case VirtualKey.Up when !shift && single && List.SelectedIndex == 0:
                List.SelectedItem = null;
                (_mode == HeaderMode.List ? NewItemBox : HeaderBox).Focus(FocusState.Keyboard);
                return true;
        }
        return false;
    }
}
