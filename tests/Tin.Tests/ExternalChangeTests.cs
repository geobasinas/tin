using Tin.Core.Markdown;
using Tin.Core.Model;
using Tin.Core.Storage;

namespace Tin.Tests;

public class ExternalChangeTests
{
    private static TinDocument With(TinDocument document, params TinItem[] items) =>
        document.ReplaceList(document.Lists[0] with { Items = [.. items] });

    private static string[] Texts(TinDocument document, int list = 0) =>
        [.. document.Lists[list].Items.Select(i => i.Text)];

    [Fact]
    public void An_external_edit_is_picked_up()
    {
        using var temp = new TempFolder();
        var store = new DocumentStore(temp.File("Tin.md"));
        var document = store.Save(With(store.Load(), TinItem.Create("a")));

        File.WriteAllText(store.Path, "## Inbox\n\n- [ ] a\n- [ ] added in notepad\n");
        var synced = store.SyncFromDisk(document);

        Assert.NotNull(synced);
        Assert.Equal(["a", "added in notepad"], Texts(synced));
        Assert.Equal(document.Lists[0].Items[0].Id, synced.Lists[0].Items[0].Id);
        Assert.Null(store.SyncFromDisk(synced));
    }

    [Fact]
    public void Tins_own_saves_are_not_reported_as_external()
    {
        using var temp = new TempFolder();
        var store = new DocumentStore(temp.File("Tin.md"));
        var document = store.Save(With(store.Load(), TinItem.Create("a")));
        Assert.Null(store.SyncFromDisk(document));
    }

    [Fact]
    public void Saving_over_an_external_edit_keeps_both_sides()
    {
        using var temp = new TempFolder();
        var store = new DocumentStore(temp.File("Tin.md"));
        var a = TinItem.Create("a");
        var b = TinItem.Create("b");
        var document = store.Save(With(store.Load(), a, b));

        File.WriteAllText(store.Path, "## Inbox\n\n- [ ] a\n- [ ] b\n- [ ] theirs\n\n## Their list\n\n- [ ] x\n");
        // Meanwhile in Tin: delete "a", check "b", add "mine".
        var mine = With(document, TinItem.Create("mine"), b with { Done = true });
        var saved = store.Save(mine);

        Assert.Equal(["mine", "b", "theirs"], Texts(saved));
        Assert.True(saved.Lists[0].Items[1].Done);
        Assert.Equal(["x"], Texts(saved, 1));
        Assert.Equal(MarkdownSerializer.Serialize(saved), File.ReadAllText(store.Path));
    }

    [Fact]
    public void Deleting_the_file_externally_does_not_lose_the_notes()
    {
        using var temp = new TempFolder();
        var store = new DocumentStore(temp.File("Tin.md"));
        var document = store.Save(With(store.Load(), TinItem.Create("a")));
        File.Delete(store.Path);
        Assert.Null(store.SyncFromDisk(document));
        store.Save(With(document, TinItem.Create("a"), TinItem.Create("b")));
        Assert.Equal(["a", "b"], Texts(new DocumentStore(store.Path).Load()));
    }

    [Fact]
    public void Merge_handles_duplicates_and_list_changes()
    {
        var baseDoc = new TinDocument([TinList.Create("Inbox", [TinItem.Create("dup"), TinItem.Create("dup")]), TinList.Create("Old")]);
        var mine = new TinDocument([baseDoc.Lists[0] with { Items = baseDoc.Lists[0].Items.RemoveAt(0) }, TinList.Create("New in Tin", [TinItem.Create("n")])]);
        var theirs = MarkdownSerializer.Parse("## Inbox\n\n- [ ] dup\n- [ ] dup\n- [ ] dup\n\n## Old\n\n## New on disk\n");

        var merged = DocumentMerger.Merge(baseDoc, mine, theirs);

        Assert.Equal(["Inbox", "New on disk", "New in Tin"], merged.Lists.Select(l => l.Name));
        Assert.Equal(["dup", "dup"], Texts(merged));
    }

    [Fact]
    public async Task The_watcher_reports_changes()
    {
        using var temp = new TempFolder();
        using var store = new DocumentStore(temp.File("Tin.md"));
        store.Save(With(store.Load(), TinItem.Create("a")));
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.FileChanged += (_, _) => changed.TrySetResult();
        store.StartWatching();

        File.WriteAllText(store.Path, "## Inbox\n\n- [ ] changed\n");

        Assert.Same(changed.Task, await Task.WhenAny(changed.Task, Task.Delay(TimeSpan.FromSeconds(5))));
    }

    [Fact]
    public void A_list_renamed_in_tin_keeps_notes_added_to_it_on_disk()
    {
        var baseDoc = new TinDocument([TinList.Create("Old", [TinItem.Create("a")])]);
        var mine = new TinDocument([baseDoc.Lists[0] with { Name = "New" }]);
        var theirs = MarkdownSerializer.Parse("## Old\n\n- [ ] a\n- [ ] added on disk\n");

        var merged = DocumentMerger.Merge(baseDoc, mine, theirs);

        Assert.Equal(["New"], merged.Lists.Select(l => l.Name));
        Assert.Equal(["a", "added on disk"], Texts(merged));
    }

    [Fact]
    public void Undo_cannot_drop_an_external_edit()
    {
        var editor = new Tin.Core.Editing.DocumentEditor(TinDocument.CreateDefault());
        editor.AddItem(editor.Document.Lists[0].Id, "mine");
        var external = editor.Document.ReplaceList(editor.Document.Lists[0] with { Items = editor.Document.Lists[0].Items.Add(TinItem.Create("theirs")) });
        editor.LoadExternal(external);
        Assert.False(editor.Undo());
        Assert.Equal(["mine", "theirs"], Texts(editor.Document));
    }

    [Fact]
    public void Backup_cleanup_leaves_files_tin_did_not_create()
    {
        using var temp = new TempFolder();
        var clock = new FakeClock(new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero));
        var store = new DocumentStore(temp.File("Tin.md"), new BackupManager(clock, keep: 1, minInterval: TimeSpan.Zero));
        var document = store.Load();
        Directory.CreateDirectory(Path.Combine(temp.Path, "backups"));
        var manual = Path.Combine(temp.Path, "backups", "Tin-archive.md");
        File.WriteAllText(manual, "keep me");
        for (var i = 0; i < 3; i++)
        {
            document = store.Save(With(document, TinItem.Create("item " + i)));
            clock.Now += TimeSpan.FromMinutes(1);
        }
        Assert.True(File.Exists(manual));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(temp.Path, "backups")).Length);
    }

    [Fact]
    public void A_rename_that_collides_with_a_list_created_on_disk_gives_one_list()
    {
        var baseDoc = new TinDocument([TinList.Create("Old", [TinItem.Create("a")])]);
        var mine = new TinDocument([baseDoc.Lists[0] with { Name = "New" }]);
        var theirs = MarkdownSerializer.Parse("## Old\n\n- [ ] a\n\n## New\n\n- [ ] b\n");

        var merged = DocumentMerger.Merge(baseDoc, mine, theirs);

        Assert.Equal(["New"], merged.Lists.Select(l => l.Name));
        Assert.Equal(["a", "b"], Texts(merged));
    }
}
