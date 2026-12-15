using System.Runtime.InteropServices;
using System.Text;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;

namespace Tin.Interop;

/// <param name="Text">The selected text, when UI Automation could read it.</param>
/// <param name="IsPassword">The focused control is a password field; nothing may be captured.</param>
/// <param name="SelectionKnown">UI Automation answered for the selection (so empty really means nothing selected).</param>
/// <param name="FocusKnown">The focused control was found, so it is known not to be a password field.</param>
internal readonly record struct SelectionReading(string? Text, bool IsPassword, bool SelectionKnown, bool FocusKnown);

/// <summary>
/// Reads the selection and the browser address through UI Automation. Calls run on the thread pool
/// with a time limit, because a hung app must not hang Tin.
/// </summary>
internal sealed class UiaReader
{
    private readonly Lazy<IUIAutomation?> _automation = new(Create, LazyThreadSafetyMode.ExecutionAndPublication);

    private static IUIAutomation? Create()
    {
        try { return (IUIAutomation)new CUIAutomation(); }
        catch (COMException) { return null; }
        catch (InvalidCastException) { return null; }
    }

    /// <summary>Loads UI Automation ahead of the first capture.</summary>
    public void Warm() => Task.Run(() => _automation.Value);

    public SelectionReading ReadSelection(TimeSpan timeout)
    {
        var task = Task.Run(ReadSelectionCore);
        try { return task.Wait(timeout) ? task.Result : default; }
        catch (AggregateException) { return default; }
    }

    public Task<string?> ReadBrowserUrlAsync(HWND window, TimeSpan timeout)
    {
        var task = Task.Run(() => ReadBrowserUrlCore(window));
        return Task.WhenAny(task, Task.Delay(timeout)).ContinueWith(
            _ => task.IsCompletedSuccessfully ? task.Result : null, TaskScheduler.Default);
    }

    private SelectionReading ReadSelectionCore()
    {
        if (_automation.Value is not { } automation) return default;
        try
        {
            var focused = automation.GetFocusedElement();
            if (focused is null) return default;
            if (focused.CurrentIsPassword) return new SelectionReading(null, IsPassword: true, SelectionKnown: true, FocusKnown: true);

            // The selection may belong to the focused control or to a container (for example a web document).
            var walker = automation.ControlViewWalker;
            var element = focused;
            for (var depth = 0; element is not null && depth < 5; depth++)
            {
                if (TryGetPattern<IUIAutomationTextPattern>(element, UIA_PATTERN_ID.UIA_TextPatternId) is { } text)
                {
                    var selected = SelectedText(text);
                    if (selected.Length > 0 || depth == 0)
                        return new SelectionReading(selected.Length > 0 ? selected : null, false, SelectionKnown: true, FocusKnown: true);
                }
                element = walker.GetParentElement(element);
            }
            return new SelectionReading(null, false, SelectionKnown: false, FocusKnown: true);
        }
        catch (COMException) { return default; }
        catch (InvalidCastException) { return default; }
        catch (UnauthorizedAccessException) { return default; }
    }

    private static string SelectedText(IUIAutomationTextPattern pattern)
    {
        var ranges = pattern.GetSelection();
        if (ranges is null) return "";
        var builder = new StringBuilder();
        var count = ranges.Length;
        for (var i = 0; i < count; i++)
        {
            var part = TakeString(ranges.GetElement(i).GetText(-1));
            if (part.Length == 0) continue;
            if (builder.Length > 0) builder.Append('\n');
            builder.Append(part);
        }
        return builder.ToString();
    }

    private string? ReadBrowserUrlCore(HWND window)
    {
        if (_automation.Value is not { } automation) return null;
        try
        {
            var root = automation.ElementFromHandle(window);
            if (root is null) return null;
            var edits = root.FindAll(TreeScope.TreeScope_Descendants,
                automation.CreatePropertyCondition(UIA_PROPERTY_ID.UIA_ControlTypePropertyId, (int)UIA_CONTROLTYPE_ID.UIA_EditControlTypeId));
            if (edits is null) return null;
            var count = Math.Min(edits.Length, 12);
            for (var i = 0; i < count; i++)
            {
                if (TryGetPattern<IUIAutomationValuePattern>(edits.GetElement(i), UIA_PATTERN_ID.UIA_ValuePatternId) is not { } value) continue;
                if (NormalizeUrl(TakeString(value.CurrentValue)) is { } url) return url;
            }
        }
        catch (COMException) { }
        catch (InvalidCastException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    /// <summary>Address bars often hide the scheme; this turns what they show back into a URL, or null if it is not one.</summary>
    internal static string? NormalizeUrl(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || text.Any(char.IsWhiteSpace)) return null;
        if (!text.Contains("://", StringComparison.Ordinal))
        {
            var host = text.Split('/', '?', '#')[0];
            if (!host.Contains('.') && !host.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)) return null;
            text = "https://" + text;
        }
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "file" ? text : null;
    }

    private static T? TryGetPattern<T>(IUIAutomationElement element, UIA_PATTERN_ID id) where T : class
    {
        try { return element.GetCurrentPattern(id) as T; }
        catch (COMException) { return null; }
        catch (InvalidCastException) { return null; }
    }

    private static string TakeString(BSTR value)
    {
        nint pointer = value;
        if (pointer == 0) return "";
        try { return Marshal.PtrToStringBSTR(pointer); }
        finally { Marshal.FreeBSTR(pointer); }
    }
}
