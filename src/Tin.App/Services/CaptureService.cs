using Tin.Interop;
using Windows.Win32;

namespace Tin.Services;

/// <summary>
/// Reads the text selected in the app the user is working in. UI Automation first; if the app does
/// not expose its selection, a Ctrl+C round trip that leaves the clipboard exactly as it was.
/// Password fields are never read, by either route.
/// </summary>
internal sealed class CaptureService(UiaReader uia)
{
    private static readonly TimeSpan UiaTimeout = TimeSpan.FromMilliseconds(250);
    private const int CopyTimeoutMs = 300;

    public string? ReadSelection(ForegroundApp app)
    {
        if (NativeWindow.IsPasswordEditFocused(app.Window)) return null;

        var reading = uia.ReadSelection(UiaTimeout);
        if (reading.IsPassword) return null;
        if (!string.IsNullOrWhiteSpace(reading.Text)) return reading.Text;
        if (reading.SelectionKnown) return null;      // the app answered: nothing is selected
        if (!reading.FocusKnown) return null;         // cannot rule out a password field, so do not copy
        return CopySelection();
    }

    private static string? CopySelection()
    {
        // The trigger keys must be up, or the app would see Shift+Ctrl+C or similar.
        if (!InputSender.WaitForModifiersReleased(400)) return null;
        var snapshot = ClipboardSnapshot.TryCapture();
        if (snapshot is null) return null;            // could not guarantee a faithful restore

        var before = PInvoke.GetClipboardSequenceNumber();
        string? text = null;
        try
        {
            InputSender.SendCopy();
            var deadline = Environment.TickCount64 + CopyTimeoutMs;
            while (PInvoke.GetClipboardSequenceNumber() == before && Environment.TickCount64 < deadline) Thread.Sleep(5);
            if (PInvoke.GetClipboardSequenceNumber() == before) return null; // nothing was copied; clipboard untouched

            Thread.Sleep(15); // let the app finish placing all its formats
            text = ClipboardSnapshot.ReadText();
        }
        finally
        {
            if (PInvoke.GetClipboardSequenceNumber() != before) snapshot.Restore();
        }
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
