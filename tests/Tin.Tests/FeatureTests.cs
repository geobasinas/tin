using Tin.Core.Editing;
using Tin.Core.Markdown;
using Tin.Core.Model;
using Tin.Core.Storage;
using Tin.Core.Text;

namespace Tin.Tests;

public class FeatureTests
{
    [Fact]
    public void Pinned_items_round_trip_and_show_first()
    {
        var document = new TinDocument([TinList.Create("Inbox",
        [
            TinItem.Create("plain"),
            TinItem.Create("pinned", pinned: true),
            TinItem.Create("pinned with source", source: new ItemSource("App", null, null, null), pinned: true),
            TinItem.Create("done", done: true),
        ])]);

        var text = MarkdownSerializer.Serialize(document);
        Assert.Contains("- [ ] pinned\n  <!-- tin pinned=\"true\" -->\n", text);
        var parsed = MarkdownSerializer.Parse(text);

        Assert.Equal(text, MarkdownSerializer.Serialize(parsed));
        Assert.Equal([false, true, true, false], parsed.Lists[0].Items.Select(i => i.Pinned));
        Assert.Equal("App", parsed.Lists[0].Items[2].Source!.App);
        Assert.Equal(["pinned", "pinned with source", "plain"], parsed.Lists[0].Active.Select(i => i.Text));
    }

    [Fact]
    public void Pinning_is_undoable_and_moves_stay_within_the_pinned_group()
    {
        var editor = new DocumentEditor(TinDocument.CreateDefault());
        var list = editor.Document.Lists[0].Id;
        var c = editor.AddItem(list, "c")!.Value;
        var b = editor.AddItem(list, "b")!.Value;
        editor.AddItem(list, "a"); // a, b, c

        Assert.True(editor.TogglePinned(c));
        Assert.Equal(["c", "a", "b"], editor.Document.Lists[0].Active.Select(i => i.Text));
        Assert.False(editor.MoveItem(c, -1));
        Assert.True(editor.MoveItem(b, -1));
        Assert.Equal(["c", "b", "a"], editor.Document.Lists[0].Active.Select(i => i.Text));
        editor.Undo();
        editor.Undo();
        Assert.False(editor.Document.FindItem(c)!.Value.Item.Pinned);
    }

    [Fact]
    public void Changes_to_several_items_are_one_undo_step()
    {
        var editor = new DocumentEditor(TinDocument.CreateDefault());
        var list = editor.Document.Lists[0].Id;
        var ids = new[] { "c", "b", "a" }.Select(t => editor.AddItem(list, t)!.Value).ToArray();
        var other = editor.AddList("Other");

        Assert.Equal(2, editor.SetDone([ids[0], ids[1]], true));
        Assert.Equal(0, editor.SetDone([ids[0], ids[1]], true));
        editor.Undo();
        Assert.All(editor.Document.Lists[0].Items, i => Assert.False(i.Done));

        Assert.Equal(2, editor.DeleteItems([ids[0], ids[2]]));
        Assert.Equal(["b"], editor.Document.Lists[0].Items.Select(i => i.Text));
        editor.Undo();
        Assert.Equal(["a", "b", "c"], editor.Document.Lists[0].Items.Select(i => i.Text));

        Assert.Equal(2, editor.MoveItemsToList([ids[2], ids[1]], other));
        Assert.Equal(["a", "b"], editor.Document.FindList(other)!.Items.Select(i => i.Text));
        editor.Undo();
        Assert.Empty(editor.Document.FindList(other)!.Items);
        Assert.Equal(2, editor.SetPinned([ids[0], ids[1]], true));
    }

    [Fact]
    public void Attachments_are_copied_next_to_the_notes_and_linked()
    {
        using var temp = new TempFolder();
        var notes = temp.File("Tin.md");
        var source = Path.Combine(temp.Path, "src");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "my report (v2).pdf"), "pdf");
        File.WriteAllText(Path.Combine(source, "shot.PNG"), "png");

        var file = AttachmentStore.ImportFile(notes, Path.Combine(source, "my report (v2).pdf"));
        var again = AttachmentStore.ImportFile(notes, Path.Combine(source, "my report (v2).pdf"));
        var image = AttachmentStore.ImportFile(notes, Path.Combine(source, "shot.PNG"));
        var pasted = AttachmentStore.SaveImage(notes, [1, 2, 3], ".png", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        var folder = AttachmentStore.ImportFile(notes, source);

        Assert.Equal("[my report (v2).pdf](attachments/my-report--v2-.pdf)", file);
        Assert.Equal("[my report (v2).pdf](attachments/my-report--v2--2.pdf)", again);
        Assert.Equal("![shot.PNG](attachments/shot.PNG)", image);
        Assert.Equal("![image](attachments/image-20260102-030405.png)", pasted);
        Assert.StartsWith("[src](file:///", folder);
        Assert.Equal(4, Directory.GetFiles(Path.Combine(temp.Path, "attachments")).Length);

        var segments = LinkFinder.Split("see " + image + " and " + file);
        Assert.Equal(["see ", "shot.PNG", " and ", "my report (v2).pdf"], segments.Select(s => s.Text));
        Assert.True(segments[1].IsImage);
        Assert.False(segments[3].IsImage);
        Assert.Equal(Path.Combine(temp.Path, "attachments", "shot.PNG"), AttachmentStore.Resolve(notes, segments[1].Attachment!));
        Assert.Equal(source, AttachmentStore.Resolve(notes, LinkFinder.FirstAttachment(folder)!));
    }

    [Fact]
    public void A_pin_made_in_Tin_survives_a_merge_with_an_external_edit()
    {
        var a = TinItem.Create("a");
        var b = TinItem.Create("b", pinned: true);
        var @base = new TinDocument([TinList.Create("Inbox", [a, b])]);
        var mine = @base.ReplaceList(@base.Lists[0] with { Items = [a with { Pinned = true }, b with { Pinned = false }] });
        var theirs = MarkdownSerializer.Parse(MarkdownSerializer.Serialize(@base).Replace("- [ ] a", "- [ ] new\n- [ ] a"));

        var merged = DocumentMerger.Merge(@base, mine, theirs).Lists[0].Items;

        Assert.Equal(["new", "a", "b"], merged.Select(i => i.Text));
        Assert.Equal([false, true, false], merged.Select(i => i.Pinned));
    }

    [Fact]
    public void Link_targets_keep_parentheses_and_are_decoded_once()
    {
        var wiki = LinkFinder.Split("[Tin](https://en.wikipedia.org/wiki/Tin_(element)) ok");
        Assert.Equal("https://en.wikipedia.org/wiki/Tin_(element)", wiki[0].Link!.ToString());
        Assert.Equal(" ok", wiki[1].Text);

        using var temp = new TempFolder();
        var notes = temp.File("Tin.md");
        var folder = Path.Combine(temp.Path, "100%20 done");
        Directory.CreateDirectory(folder);
        Assert.Equal(folder, AttachmentStore.Resolve(notes, LinkFinder.FirstAttachment(AttachmentStore.ImportFile(notes, folder))!));
        Assert.Equal(Path.Combine(temp.Path, "attachments", "a b.png"), AttachmentStore.Resolve(notes, "attachments/a%20b.png"));
        Assert.Equal(@"C:\attachments\a.png", AttachmentStore.Resolve(@"C:\Tin.md", "attachments/a.png"));
    }

    [Fact]
    public void Links_cannot_resolve_outside_the_notes_folder_and_web_links_stay_web_links()
    {
        using var temp = new TempFolder();
        var notes = temp.File("Tin.md");
        Assert.Null(AttachmentStore.Resolve(notes, "../secret.txt"));
        Assert.Null(AttachmentStore.Resolve(notes, "https://example.com/x.png"));
        var web = LinkFinder.Split("[docs](https://example.com/docs)");
        Assert.Equal("https://example.com/docs", web[0].Link!.ToString());
        Assert.Null(web[0].Attachment);
    }
}
