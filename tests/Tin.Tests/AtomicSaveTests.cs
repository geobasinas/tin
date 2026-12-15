using Tin.Core.Markdown;
using Tin.Core.Model;
using Tin.Core.Storage;

namespace Tin.Tests;

public class AtomicSaveTests
{
    [Fact]
    public void Writes_new_file_and_creates_the_folder()
    {
        using var temp = new TempFolder();
        var path = Path.Combine(temp.Path, "nested", "Tin.md");
        AtomicFile.WriteAllText(path, "hello");
        Assert.Equal("hello", File.ReadAllText(path));
    }

    [Fact]
    public void Replaces_existing_content_and_leaves_no_temporary_files()
    {
        using var temp = new TempFolder();
        var path = temp.File("Tin.md");
        AtomicFile.WriteAllText(path, "old");
        AtomicFile.WriteAllText(path, "new");
        Assert.Equal("new", File.ReadAllText(path));
        Assert.Equal(["Tin.md"], Directory.GetFiles(temp.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void A_failure_part_way_through_leaves_the_old_file_untouched()
    {
        using var temp = new TempFolder();
        var path = temp.File("Tin.md");
        AtomicFile.WriteAllText(path, "precious notes");

        Assert.Throws<InvalidOperationException>(() => AtomicFile.Write(path, stream =>
        {
            stream.Write("half of the new cont"u8);
            stream.Flush();
            throw new InvalidOperationException("simulated crash");
        }));

        Assert.Equal("precious notes", File.ReadAllText(path));
        Assert.Equal(["Tin.md"], Directory.GetFiles(temp.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void A_failure_on_first_save_leaves_no_file_at_all()
    {
        using var temp = new TempFolder();
        var path = temp.File("Tin.md");
        Assert.Throws<IOException>(() => AtomicFile.Write(path, _ => throw new IOException("disk full")));
        Assert.Empty(Directory.GetFiles(temp.Path));
    }

    [Fact]
    public void The_target_never_holds_partial_content_while_writing()
    {
        using var temp = new TempFolder();
        var path = temp.File("Tin.md");
        AtomicFile.WriteAllText(path, "old");
        AtomicFile.Write(path, stream =>
        {
            stream.Write("new "u8);
            Assert.Equal("old", File.ReadAllText(path));
            stream.Write("content"u8);
        });
        Assert.Equal("new content", File.ReadAllText(path));
    }

    [Fact]
    public void Writes_utf8_without_a_byte_order_mark()
    {
        using var temp = new TempFolder();
        var path = temp.File("Tin.md");
        AtomicFile.WriteAllText(path, "Γειά");
        Assert.NotEqual(0xEF, File.ReadAllBytes(path)[0]);
        Assert.Equal("Γειά", AtomicFile.ReadAllTextOrNull(path));
    }

    [Fact]
    public void Store_saves_and_reloads_the_document()
    {
        using var temp = new TempFolder();
        var store = new DocumentStore(temp.File("Tin.md"));
        var document = store.Load();
        document = document.ReplaceList(document.Lists[0] with { Items = [TinItem.Create("one"), TinItem.Create("two", done: true)] });
        store.Save(document);

        var reloaded = new DocumentStore(temp.File("Tin.md")).Load();
        Assert.Equal([("one", false), ("two", true)], reloaded.Lists[0].Items.Select(i => (i.Text, i.Done)));
    }

    [Fact]
    public void Backups_are_rolled_and_capped()
    {
        using var temp = new TempFolder();
        var clock = new FakeClock(new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero));
        var store = new DocumentStore(temp.File("Tin.md"), new BackupManager(clock, keep: 3, minInterval: TimeSpan.FromMinutes(10)));
        var document = store.Load();

        for (var i = 0; i < 6; i++)
        {
            document = document.ReplaceList(document.Lists[0] with { Items = document.Lists[0].Items.Add(TinItem.Create("item " + i)) });
            store.Save(document);
            clock.Now += TimeSpan.FromMinutes(11);
        }

        var backups = Directory.GetFiles(Path.Combine(temp.Path, "backups")).Order().ToList();
        Assert.Equal(3, backups.Count);
        // The newest backup is the file as it was before the last save.
        var newest = MarkdownSerializer.Parse(File.ReadAllText(backups[^1]));
        Assert.Equal(5, newest.Lists[0].Items.Count);
    }

    [Fact]
    public void Backups_are_not_taken_more_often_than_the_interval()
    {
        using var temp = new TempFolder();
        var clock = new FakeClock(new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero));
        var store = new DocumentStore(temp.File("Tin.md"), new BackupManager(clock));
        var document = store.Load();
        for (var i = 0; i < 5; i++)
        {
            document = document.ReplaceList(document.Lists[0] with { Items = document.Lists[0].Items.Add(TinItem.Create("item " + i)) });
            store.Save(document);
            clock.Now += TimeSpan.FromSeconds(30);
        }
        Assert.Single(Directory.GetFiles(Path.Combine(temp.Path, "backups")));
    }
}
