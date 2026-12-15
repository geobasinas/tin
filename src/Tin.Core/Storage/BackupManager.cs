using System.Globalization;

namespace Tin.Core.Storage;

/// <summary>Keeps a few timestamped copies of the notes file in a "backups" folder next to it.</summary>
public sealed class BackupManager(TimeProvider? time = null, int keep = 10, TimeSpan? minInterval = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly TimeSpan _minInterval = minInterval ?? TimeSpan.FromMinutes(10);
    private DateTimeOffset? _last;

    public int Keep { get; } = keep;

    public static string DirectoryFor(string notesPath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(notesPath))!, "backups");

    /// <summary>Copies the current file to the backup folder if the last backup is old enough. Call before overwriting.</summary>
    public string? BackupIfDue(string notesPath)
    {
        var now = _time.GetLocalNow();
        if (_last is { } last && now - last < _minInterval) return null;
        if (!File.Exists(notesPath) || new FileInfo(notesPath).Length == 0) return null;

        var directory = DirectoryFor(notesPath);
        Directory.CreateDirectory(directory);
        var stem = Path.GetFileNameWithoutExtension(notesPath);
        var extension = Path.GetExtension(notesPath);
        var stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var target = Path.Combine(directory, $"{stem}-{stamp}{extension}");
        for (var n = 2; File.Exists(target); n++)
            target = Path.Combine(directory, $"{stem}-{stamp}-{n}{extension}");

        File.Copy(notesPath, target);
        _last = now;

        // Only files with Tin's own timestamp pattern count, so a copy the user put here is never deleted.
        var own = new System.Text.RegularExpressions.Regex(
            $@"^{System.Text.RegularExpressions.Regex.Escape(stem)}-\d{{8}}-\d{{6}}(-\d+)?{System.Text.RegularExpressions.Regex.Escape(extension)}$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var old = Directory.GetFiles(directory, $"{stem}-*{extension}")
            .Where(f => own.IsMatch(Path.GetFileName(f)))
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
            .Skip(Keep);
        foreach (var file in old)
        {
            try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return target;
    }
}
