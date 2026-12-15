using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Memory;

namespace Tin.Interop;

/// <summary>
/// A copy of everything on the clipboard, in every format, so it can be put back exactly after the
/// Ctrl+C fallback. If the clipboard holds something that cannot be copied faithfully,
/// <see cref="TryCapture"/> returns null and the fallback is skipped rather than risk changing it.
/// </summary>
internal sealed unsafe class ClipboardSnapshot
{
    private const uint CfBitmap = 2, CfMetafilePict = 3, CfDib = 8, CfPalette = 9, CfUnicodeText = 13, CfEnhMetafile = 14, CfHDrop = 15, CfDibV5 = 17;
    private const long MaxBytes = 256L * 1024 * 1024;

    private readonly List<(uint Format, byte[] Data)> _formats = [];

    private ClipboardSnapshot() { }

    public static ClipboardSnapshot? TryCapture()
    {
        if (!Open()) return null;
        try
        {
            var snapshot = new ClipboardSnapshot();
            var formats = new List<uint>();
            for (var f = PInvoke.EnumClipboardFormats(0); f != 0; f = PInvoke.EnumClipboardFormats(f)) formats.Add(f);

            long total = 0;
            foreach (var format in formats)
            {
                if (IsHandleFormat(format))
                {
                    // GDI handles cannot be copied as bytes. Windows recreates bitmaps and palettes from the DIB; anything else is a deal-breaker.
                    var synthesized = format is CfBitmap or CfPalette && (formats.Contains(CfDib) || formats.Contains(CfDibV5));
                    if (!synthesized) return null;
                    continue;
                }

                var handle = PInvoke.GetClipboardData(format);
                if (handle.IsNull) continue; // the owner declined to render it; it was not available to anyone
                var memory = new HGLOBAL(handle.Value);
                var size = (long)PInvoke.GlobalSize(memory);
                total += size;
                if (total > MaxBytes) return null;
                var pointer = PInvoke.GlobalLock(memory);
                if (pointer is null) return null;
                try { snapshot._formats.Add((format, new ReadOnlySpan<byte>(pointer, (int)size).ToArray())); }
                finally { PInvoke.GlobalUnlock(memory); }
            }
            return snapshot;
        }
        finally { PInvoke.CloseClipboard(); }
    }

    /// <summary>Puts the captured content back, replacing whatever is there now.</summary>
    public bool Restore()
    {
        if (!Open()) return false;
        try
        {
            PInvoke.EmptyClipboard();
            foreach (var (format, data) in _formats)
            {
                var memory = PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, (nuint)Math.Max(data.Length, 1));
                if (memory.IsNull) continue;
                var pointer = PInvoke.GlobalLock(memory);
                if (pointer is not null)
                {
                    data.CopyTo(new Span<byte>(pointer, data.Length));
                    PInvoke.GlobalUnlock(memory);
                }
                if (pointer is null || PInvoke.SetClipboardData(format, new HANDLE(memory.Value)).IsNull)
                    PInvoke.GlobalFree(memory);
            }
            return true;
        }
        finally { PInvoke.CloseClipboard(); }
    }

    public static string? ReadText()
    {
        if (!Open()) return null;
        try
        {
            var handle = PInvoke.GetClipboardData(CfUnicodeText);
            if (handle.IsNull) return null;
            var memory = new HGLOBAL(handle.Value);
            var chars = (int)(PInvoke.GlobalSize(memory) / sizeof(char));
            var pointer = (char*)PInvoke.GlobalLock(memory);
            if (pointer is null) return null;
            try
            {
                var span = new ReadOnlySpan<char>(pointer, chars);
                var end = span.IndexOf('\0');
                return (end >= 0 ? span[..end] : span).ToString();
            }
            finally { PInvoke.GlobalUnlock(memory); }
        }
        finally { PInvoke.CloseClipboard(); }
    }

    /// <summary>Paths of files on the clipboard (copied in File Explorer), or an empty list.</summary>
    public static IReadOnlyList<string> ReadFiles()
    {
        if (ReadBytes(CfHDrop) is not { Length: > 20 } data) return [];
        var offset = BitConverter.ToInt32(data, 0);
        var wide = BitConverter.ToInt32(data, 16) != 0;
        if (offset < 20 || offset >= data.Length) return [];
        var text = wide
            ? System.Text.Encoding.Unicode.GetString(data, offset, (data.Length - offset) & ~1)
            : System.Text.Encoding.Default.GetString(data, offset, data.Length - offset);
        var end = text.IndexOf("\0\0", StringComparison.Ordinal);
        if (end >= 0) text = text[..end];
        return text.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>An image on the clipboard: PNG bytes when the source app offers them, otherwise a device-independent bitmap.</summary>
    public static (byte[] Data, bool IsPng)? ReadImage()
    {
        var png = PInvoke.RegisterClipboardFormat("PNG");
        if (png != 0 && ReadBytes(png) is { Length: > 8 } encoded) return (encoded, true);
        return ReadBytes(CfDib) is { Length: > 40 } dib ? (dib, false) : null;
    }

    private static byte[]? ReadBytes(uint format)
    {
        if (!PInvoke.IsClipboardFormatAvailable(format) || !Open()) return null;
        try
        {
            var handle = PInvoke.GetClipboardData(format);
            if (handle.IsNull) return null;
            var memory = new HGLOBAL(handle.Value);
            var size = (long)PInvoke.GlobalSize(memory);
            if (size <= 0 || size > MaxBytes) return null;
            var pointer = PInvoke.GlobalLock(memory);
            if (pointer is null) return null;
            try { return new ReadOnlySpan<byte>(pointer, (int)size).ToArray(); }
            finally { PInvoke.GlobalUnlock(memory); }
        }
        finally { PInvoke.CloseClipboard(); }
    }

    public static bool SetText(string text)
    {
        if (!Open()) return false;
        try
        {
            PInvoke.EmptyClipboard();
            var bytes = (text.Length + 1) * sizeof(char);
            var memory = PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, (nuint)bytes);
            if (memory.IsNull) return false;
            var pointer = (char*)PInvoke.GlobalLock(memory);
            if (pointer is null) { PInvoke.GlobalFree(memory); return false; }
            text.CopyTo(new Span<char>(pointer, text.Length));
            pointer[text.Length] = '\0';
            PInvoke.GlobalUnlock(memory);
            if (!PInvoke.SetClipboardData(CfUnicodeText, new HANDLE(memory.Value)).IsNull) return true;
            PInvoke.GlobalFree(memory);
            return false;
        }
        finally { PInvoke.CloseClipboard(); }
    }

    private static bool IsHandleFormat(uint format) =>
        format is CfBitmap or CfMetafilePict or CfPalette or CfEnhMetafile
            or 0x0080 or 0x0082 or 0x0083 or 0x008E   // owner display and DSP handle formats
            or >= 0x0300 and <= 0x03FF;               // CF_GDIOBJFIRST..LAST

    /// <summary>The window that owns clipboard data Tin places. Windows requires an owner to set data after emptying.</summary>
    public static HWND Owner { get; set; }

    private static bool Open()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (PInvoke.OpenClipboard(Owner)) return true;
            Thread.Sleep(10); // another program has it open for a moment
        }
        return false;
    }
}
