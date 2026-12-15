using Tin.Core.Markdown;
using Tin.Core.Model;

namespace Tin.Core.Storage;

/// <summary>
/// Owns the notes file: loads it, saves it atomically with rolling backups, and notices
/// when another program changes it. Not thread-safe; call it from one thread.
/// </summary>
public sealed class DocumentStore : IDisposable
{
    private readonly BackupManager _backups;
    private FileSystemWatcher? _watcher;
    private TinDocument _lastDocument = TinDocument.CreateDefault();
    private string? _lastText;

    public DocumentStore(string path, BackupManager? backups = null)
    {
        Path = System.IO.Path.GetFullPath(path);
        _backups = backups ?? new BackupManager();
    }

    public string Path { get; }

    /// <summary>Raised on a thread-pool thread when the file may have changed on disk. Respond by calling <see cref="SyncFromDisk"/>.</summary>
    public event EventHandler? FileChanged;

    public TinDocument Load()
    {
        var text = AtomicFile.ReadAllTextOrNull(Path);
        _lastDocument = text is null ? TinDocument.CreateDefault() : MarkdownSerializer.Parse(text);
        _lastText = text;
        return _lastDocument;
    }

    /// <summary>
    /// Saves <paramref name="document"/>. If the file changed on disk since the last sync, the two are merged first.
    /// Returns the document that was written.
    /// </summary>
    public TinDocument Save(TinDocument document)
    {
        var onDisk = AtomicFile.ReadAllTextOrNull(Path);
        if (onDisk is not null && onDisk != _lastText)
            document = DocumentMerger.Merge(_lastDocument, document, MarkdownSerializer.Parse(onDisk));

        var text = MarkdownSerializer.Serialize(document);
        if (text != onDisk)
        {
            _backups.BackupIfDue(Path);
            AtomicFile.WriteAllText(Path, text);
        }
        _lastDocument = document;
        _lastText = text;
        return document;
    }

    /// <summary>
    /// Picks up external edits. Returns the merged document when the file differs from the last sync, otherwise null.
    /// </summary>
    public TinDocument? SyncFromDisk(TinDocument current)
    {
        var onDisk = AtomicFile.ReadAllTextOrNull(Path);
        if (onDisk is null || onDisk == _lastText) return null;

        var merged = DocumentMerger.Merge(_lastDocument, current, MarkdownSerializer.Parse(onDisk));
        var text = MarkdownSerializer.Serialize(merged);
        // Only rewrite when Tin has changes of its own to add; otherwise leave the user's file byte-for-byte.
        if (MarkdownSerializer.Serialize(current) != MarkdownSerializer.Serialize(_lastDocument) && text != onDisk)
        {
            AtomicFile.WriteAllText(Path, text);
            _lastText = text;
        }
        else _lastText = onDisk;
        _lastDocument = merged;
        return merged;
    }

    public void StartWatching()
    {
        if (_watcher is not null) return;
        var directory = System.IO.Path.GetDirectoryName(Path)!;
        Directory.CreateDirectory(directory);
        _watcher = new FileSystemWatcher(directory, System.IO.Path.GetFileName(Path))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
        };
        _watcher.Changed += OnWatcherEvent;
        _watcher.Created += OnWatcherEvent;
        _watcher.Renamed += OnWatcherEvent;
        _watcher.EnableRaisingEvents = true;
    }

    private void OnWatcherEvent(object sender, FileSystemEventArgs e) => FileChanged?.Invoke(this, EventArgs.Empty);

    public void Dispose()
    {
        _watcher?.Dispose();
        _watcher = null;
    }
}
