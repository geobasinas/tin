using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Tin.Interop;

/// <summary>What a capture produced: text, or files, or an image (as PNG bytes).</summary>
internal sealed record CapturedContent(string? Text, IReadOnlyList<string> Files, byte[]? ImagePng)
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(Text) && Files.Count == 0 && ImagePng is null;

    /// <summary>Reads whatever is on the clipboard now. Text wins over files, files over an image.</summary>
    public static CapturedContent FromClipboard(bool includeText = true)
    {
        var text = includeText ? ClipboardSnapshot.ReadText() : null;
        if (!string.IsNullOrWhiteSpace(text)) return new CapturedContent(text, [], null);
        var files = ClipboardSnapshot.ReadFiles();
        if (files.Count > 0) return new CapturedContent(null, files, null);
        if (ClipboardSnapshot.ReadImage() is var (data, isPng))
            return new CapturedContent(null, [], isPng ? data : DibToPng(data));
        return new CapturedContent(null, [], null);
    }

    /// <summary>Converts a clipboard bitmap (CF_DIB) to PNG, or null if it cannot be decoded.</summary>
    private static byte[]? DibToPng(byte[] dib)
    {
        try { return Task.Run(() => TranscodeAsync(AddFileHeader(dib))).GetAwaiter().GetResult(); }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>A DIB is a .bmp file without its 14-byte file header.</summary>
    private static byte[] AddFileHeader(byte[] dib)
    {
        var headerSize = BitConverter.ToInt32(dib, 0);
        var bitCount = BitConverter.ToUInt16(dib, 14);
        var compression = BitConverter.ToInt32(dib, 16);
        var colours = BitConverter.ToInt32(dib, 32);
        var palette = bitCount <= 8 ? (colours != 0 ? colours : 1 << bitCount) * 4 : 0;
        var masks = headerSize == 40 && compression == 3 ? 12 : 0;

        var file = new byte[14 + dib.Length];
        file[0] = (byte)'B';
        file[1] = (byte)'M';
        BitConverter.TryWriteBytes(file.AsSpan(2), file.Length);
        BitConverter.TryWriteBytes(file.AsSpan(10), 14 + headerSize + masks + palette);
        dib.CopyTo(file, 14);
        return file;
    }

    private static async Task<byte[]> TranscodeAsync(byte[] bmp)
    {
        using var input = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(input))
        {
            writer.WriteBytes(bmp);
            await writer.StoreAsync();
            writer.DetachStream();
        }
        input.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(input);
        // Clipboard bitmaps often carry an all-zero alpha channel, which would save as a fully transparent image.
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);

        using var output = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();

        var png = new byte[output.Size];
        output.Seek(0);
        using var reader = new DataReader(output);
        await reader.LoadAsync((uint)png.Length);
        reader.ReadBytes(png);
        return png;
    }
}
