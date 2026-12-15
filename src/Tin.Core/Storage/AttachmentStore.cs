using System.Globalization;
using System.Text;

namespace Tin.Core.Storage;

/// <summary>
/// Images and files captured into Tin. They are copied into an "attachments" folder next to the
/// notes file and referenced from the item text with an ordinary relative Markdown link, so the
/// notes stay readable and portable in any Markdown tool.
/// </summary>
public static class AttachmentStore
{
    public const string FolderName = "attachments";

    /// <summary>Files larger than this are linked where they are instead of copied.</summary>
    public const long MaxCopyBytes = 100L * 1024 * 1024;

    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp"];

    public static string DirectoryFor(string notesPath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(notesPath))!, FolderName);

    public static bool IsImage(string path) =>
        ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Saves image bytes and returns the Markdown that shows them.</summary>
    public static string SaveImage(string notesPath, ReadOnlySpan<byte> data, string extension, DateTimeOffset now)
    {
        var name = "image-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + extension;
        var target = UniqueTarget(notesPath, name);
        using (var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write)) stream.Write(data);
        return $"![image]({FolderName}/{Path.GetFileName(target)})";
    }

    /// <summary>Copies a file in and returns the Markdown that links to it. Folders and very large files are linked in place.</summary>
    public static string ImportFile(string notesPath, string sourcePath)
    {
        var label = Label(Path.GetFileName(sourcePath.TrimEnd('\\', '/')));
        var info = new FileInfo(sourcePath);
        if (!info.Exists || info.Length > MaxCopyBytes)
            return $"[{label}]({EscapeTarget(new Uri(Path.GetFullPath(sourcePath)).AbsoluteUri)})";

        var target = UniqueTarget(notesPath, SafeName(info.Name));
        File.Copy(sourcePath, target);
        var prefix = IsImage(target) ? "!" : "";
        return $"{prefix}[{label}]({FolderName}/{Path.GetFileName(target)})";
    }

    /// <summary>
    /// The local path a link target points to: a path relative to the notes folder (kept inside it)
    /// or a file: address. Null for anything else.
    /// </summary>
    public static string? Resolve(string notesPath, string target)
    {
        try
        {
            if (Uri.TryCreate(target, UriKind.Absolute, out var uri)) return uri.IsFile ? uri.LocalPath : null;
            var root = Path.GetDirectoryName(Path.GetFullPath(notesPath))!;
            var relative = Uri.UnescapeDataString(target).Replace('/', Path.DirectorySeparatorChar);
            var full = Path.GetFullPath(Path.Combine(root, relative));
            // A drive root already ends with a separator.
            var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
            return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? full : null;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }

    private static string UniqueTarget(string notesPath, string name)
    {
        var directory = DirectoryFor(notesPath);
        Directory.CreateDirectory(directory);
        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        var target = Path.Combine(directory, name);
        for (var n = 2; File.Exists(target); n++) target = Path.Combine(directory, $"{stem}-{n}{extension}");
        return target;
    }

    /// <summary>A file name that needs no escaping inside a Markdown link.</summary>
    private static string SafeName(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (var c in name) sb.Append(char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '-');
        var safe = sb.ToString().Trim('-', '.');
        return safe.Length > 0 ? safe : "file";
    }

    private static string Label(string name) => name.Replace('[', '(').Replace(']', ')');

    private static string EscapeTarget(string uri) => uri.Replace("(", "%28").Replace(")", "%29");
}
