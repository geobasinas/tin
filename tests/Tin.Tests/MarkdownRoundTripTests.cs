using Tin.Core.Markdown;
using Tin.Core.Model;

namespace Tin.Tests;

public class MarkdownRoundTripTests
{
    private static TinDocument Doc(params TinList[] lists) => new([.. lists]);

    private static void AssertRoundTrips(TinDocument document)
    {
        var text = MarkdownSerializer.Serialize(document);
        var parsed = MarkdownSerializer.Parse(text);
        Assert.Equal(text, MarkdownSerializer.Serialize(parsed));
        Assert.Equal(document.Lists.Count, parsed.Lists.Count);
        for (var l = 0; l < document.Lists.Count; l++)
        {
            Assert.Equal(document.Lists[l].Name, parsed.Lists[l].Name);
            Assert.Equal(
                document.Lists[l].Items.Select(i => (i.Text, i.Done, i.Source)),
                parsed.Lists[l].Items.Select(i => (i.Text, i.Done, i.Source)));
        }
    }

    [Fact]
    public void Writes_task_list_checkboxes_under_list_headings()
    {
        var document = Doc(
            TinList.Create("Inbox", [TinItem.Create("Buy milk"), TinItem.Create("Done thing", done: true)]),
            TinList.Create("Project", [TinItem.Create("Ship it")]));

        Assert.Equal(
            "# Tin\n\n## Inbox\n\n- [ ] Buy milk\n- [x] Done thing\n\n## Project\n\n- [ ] Ship it\n",
            MarkdownSerializer.Serialize(document));
        AssertRoundTrips(document);
    }

    [Fact]
    public void Multi_line_items_keep_their_line_breaks_and_blank_lines()
    {
        AssertRoundTrips(Doc(TinList.Create("Inbox",
        [
            TinItem.Create("first\nsecond\n\nfourth after a blank line"),
            TinItem.Create("def f():\n    return 1\n\n\n  # indented"),
            TinItem.Create("after"),
        ])));
    }

    [Fact]
    public void Windows_line_endings_are_normalised()
    {
        var item = TinItem.Create("one\r\ntwo\rthree");
        Assert.Equal("one\ntwo\nthree", item.Text);
        var parsed = MarkdownSerializer.Parse("# Tin\r\n\r\n## Inbox\r\n\r\n- [ ] a\r\n  b\r\n- [x] c\r\n");
        Assert.Equal(["a\nb", "c"], parsed.Lists[0].Items.Select(i => i.Text));
    }

    [Fact]
    public void Source_details_round_trip_including_awkward_characters()
    {
        var source = new ItemSource(
            "Google Chrome",
            "Q&A -- \"quotes\" <tags> --> end",
            "https://example.com/a?b=1&c=--x",
            new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(2)));
        AssertRoundTrips(Doc(TinList.Create("Inbox",
        [
            TinItem.Create("captured", source: source),
            TinItem.Create("multi\nline", done: true, source: new ItemSource("Cursor", null, null, null)),
        ])));
    }

    [Fact]
    public void Text_that_looks_like_markdown_or_metadata_survives()
    {
        AssertRoundTrips(Doc(TinList.Create("Inbox",
        [
            TinItem.Create("- [ ] nested looking\n- [x] lines\n## not a heading"),
            TinItem.Create("## starts like a heading"),
            TinItem.Create("[x] brackets"),
            TinItem.Create("text\n<!-- tin app=\"fake\" -->"),
            TinItem.Create("<!-- tin app=\"fake\" -->"),
            TinItem.Create("  leading spaces kept"),
            TinItem.Create("unicode: Γιώργος 你好 🙂"),
        ])));
    }

    [Fact]
    public void Empty_lists_and_list_order_round_trip()
    {
        AssertRoundTrips(Doc(TinList.Create("B"), TinList.Create("A", [TinItem.Create("x")]), TinList.Create("C")));
    }

    [Fact]
    public void Empty_or_missing_content_gives_one_default_list()
    {
        var parsed = MarkdownSerializer.Parse("");
        Assert.Single(parsed.Lists);
        Assert.Equal(TinDocument.DefaultListName, parsed.Lists[0].Name);
        Assert.Empty(parsed.Lists[0].Items);
    }

    [Fact]
    public void Hand_written_markdown_is_understood()
    {
        var parsed = MarkdownSerializer.Parse("""
            - plain bullet
            * [X] star bullet, capital X
            loose paragraph

            ## Work
            + [ ] plus bullet
            	tab continuation
            ## work
            - [ ] same list, different case
            """.Replace("            ", ""));

        Assert.Equal(["Inbox", "Work"], parsed.Lists.Select(l => l.Name));
        Assert.Equal(
            [("plain bullet", false), ("star bullet, capital X", true), ("loose paragraph", false)],
            parsed.Lists[0].Items.Select(i => (i.Text, i.Done)));
        Assert.Equal(["plus bullet\ntab continuation", "same list, different case"], parsed.Lists[1].Items.Select(i => i.Text));
    }

    [Fact]
    public void Blank_lines_between_items_do_not_join_them()
    {
        var parsed = MarkdownSerializer.Parse("## Inbox\n\n- [ ] a\n\n- [ ] b\n\n\n- [ ] c\n");
        Assert.Equal(["a", "b", "c"], parsed.Lists[0].Items.Select(i => i.Text));
    }
}
