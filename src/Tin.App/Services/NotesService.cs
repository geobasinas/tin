using Microsoft.UI.Dispatching;
using Tin.Core.Editing;
using Tin.Core.Model;
using Tin.Core.Settings;
using Tin.Core.Storage;

namespace Tin.Services;

/// <summary>Connects the editor to the notes file: saves every change and reloads external edits.</summary>
internal sealed class NotesService : IDisposable
{
    private readonly DispatcherQueue _dispatcher;
    private readonly DispatcherQueueTimer _reloadTimer;
    private DocumentStore _store;
    private bool _saving;

    public NotesService(string path, DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
        _reloadTimer = dispatcher.CreateTimer();
        _reloadTimer.Interval = TimeSpan.FromMilliseconds(200);
        _reloadTimer.IsRepeating = false;
        _reloadTimer.Tick += (_, _) => SyncFromDisk();

        _store = Open(path, out var document, out var error);
        Editor = new DocumentEditor(document);
        Editor.Changed += OnEditorChanged;
        SaveError = error;
    }

    public DocumentEditor Editor { get; }

    public string Path => _store.Path;

    /// <summary>Why the last save or load failed, or null when the notes are safely on disk.</summary>
    public string? SaveError { get; private set; }

    public event EventHandler? SaveErrorChanged;

    /// <summary>
    /// Points Tin at a different notes file. An existing file there is opened; otherwise the current notes move to it.
    /// </summary>
    public bool ChangeLocation(string path)
    {
        if (string.Equals(System.IO.Path.GetFullPath(path), _store.Path, StringComparison.OrdinalIgnoreCase)) return true;
        try
        {
            if (!File.Exists(path)) AtomicFile.WriteAllText(path, Tin.Core.Markdown.MarkdownSerializer.Serialize(Editor.Document));
            var store = Open(path, out var document, out var error);
            if (error is not null) { store.Dispose(); SetError(error); return false; }
            _store.Dispose();
            _store = store;
            Editor.LoadExternal(document, resetHistory: true);
            SetError(null);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            SetError(e.Message);
            return false;
        }
    }

    private DocumentStore Open(string path, out TinDocument document, out string? error)
    {
        var store = new DocumentStore(path);
        error = null;
        try
        {
            document = store.Load();
            store.StartWatching();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            document = TinDocument.CreateDefault();
            error = e.Message;
        }
        store.FileChanged += (_, _) => _dispatcher.TryEnqueue(() =>
        {
            _reloadTimer.Stop();
            _reloadTimer.Start();
        });
        return store;
    }

    private void OnEditorChanged(object? sender, DocumentChangedEventArgs e)
    {
        if (e.Persist) Save();
    }

    private void Save()
    {
        if (_saving) return;
        _saving = true;
        try
        {
            var saved = _store.Save(Editor.Document);
            // The file had changed on disk; show the merged result.
            if (!ReferenceEquals(saved, Editor.Document)) Editor.LoadExternal(saved);
            SetError(null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SetError(e.Message);
        }
        finally { _saving = false; }
    }

    private void SyncFromDisk()
    {
        try
        {
            if (_store.SyncFromDisk(Editor.Document) is { } merged) Editor.LoadExternal(merged);
            if (SaveError is not null) Save();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SetError(e.Message);
        }
    }

    private void SetError(string? error)
    {
        if (SaveError == error) return;
        SaveError = error;
        SaveErrorChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _reloadTimer.Stop();
        _store.Dispose();
    }
}
