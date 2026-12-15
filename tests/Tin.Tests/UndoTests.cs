using Tin.Core.Editing;
using Tin.Core.Model;

namespace Tin.Tests;

public class UndoTests
{
    private readonly DocumentEditor _editor = new(TinDocument.CreateDefault());

    private Guid ListId => _editor.Document.Lists[0].Id;
    private string[] Texts(int list = 0) => [.. _editor.Document.Lists[list].Items.Select(i => i.Text)];
    private Guid Add(string text) => _editor.AddItem(ListId, text)!.Value;

    [Fact]
    public void Undo_removes_an_added_item_and_redo_restores_it()
    {
        Add("a");
        Assert.True(_editor.Undo());
        Assert.Empty(Texts());
        Assert.True(_editor.Redo());
        Assert.Equal(["a"], Texts());
    }

    [Fact]
    public void Undo_restores_a_deleted_item_in_place_with_its_details()
    {
        var source = new ItemSource("App", "Title", "https://example.com", DateTimeOffset.UnixEpoch);
        Add("c");
        var b = _editor.AddItem(ListId, "b", source)!.Value;
        Add("a");

        Assert.True(_editor.DeleteItem(b));
        Assert.Equal(["a", "c"], Texts());
        Assert.True(_editor.Undo());

        Assert.Equal(["a", "b", "c"], Texts());
        var restored = _editor.Document.FindItem(b)!.Value.Item;
        Assert.Equal(source, restored.Source);
    }

    [Fact]
    public void Each_kind_of_change_can_be_undone()
    {
        var a = Add("a");
        var b = Add("b"); // b, a

        _editor.EditItem(a, "a edited");
        _editor.MoveItem(a, -1);
        _editor.ToggleDone(b);
        _editor.ClearDone(ListId);
        var second = _editor.AddList("Second");
        _editor.MoveItemToList(a, second);
        _editor.RenameList(second, "Renamed");
        _editor.DeleteList(second);

        Assert.Single(_editor.Document.Lists);
        Assert.True(_editor.Undo()); // delete list
        Assert.Equal("Renamed", _editor.Document.Lists[1].Name);
        Assert.True(_editor.Undo()); // rename
        Assert.Equal("Second", _editor.Document.Lists[1].Name);
        Assert.True(_editor.Undo()); // move to list
        Assert.Equal(["a edited"], Texts());
        Assert.True(_editor.Undo()); // add list
        Assert.Single(_editor.Document.Lists);
        Assert.True(_editor.Undo()); // clear done
        Assert.Equal(["a edited", "b"], Texts());
        Assert.True(_editor.Undo()); // toggle
        Assert.False(_editor.Document.FindItem(b)!.Value.Item.Done);
        Assert.True(_editor.Undo()); // move
        Assert.Equal(["b", "a edited"], Texts());
        Assert.True(_editor.Undo()); // edit
        Assert.Equal(["b", "a"], Texts());
        Assert.True(_editor.Undo());
        Assert.True(_editor.Undo());
        Assert.Empty(Texts());
        Assert.False(_editor.Undo());
    }

    [Fact]
    public void A_new_change_clears_redo()
    {
        Add("a");
        _editor.Undo();
        Add("b");
        Assert.False(_editor.Redo());
        Assert.Equal(["b"], Texts());
    }

    [Fact]
    public void Changes_that_do_nothing_are_not_undo_steps()
    {
        var a = Add("a");
        Assert.False(_editor.EditItem(a, "a"));
        Assert.False(_editor.MoveItem(a, -1));
        Assert.Equal(0, _editor.ClearDone(ListId));
        Assert.Null(_editor.AddItem(ListId, "   \n "));
        Assert.False(_editor.DeleteList(ListId));
        Assert.True(_editor.Undo());
        Assert.False(_editor.CanUndo);
    }

    [Fact]
    public void Editing_to_empty_deletes_and_can_be_undone()
    {
        var a = Add("a");
        Assert.True(_editor.EditItem(a, "  "));
        Assert.Empty(Texts());
        _editor.Undo();
        Assert.Equal(["a"], Texts());
    }

    [Fact]
    public void Moving_skips_items_in_the_other_section()
    {
        var c = Add("c");
        var done = Add("done");
        var a = Add("a"); // a, done, c
        _editor.ToggleDone(done);

        Assert.True(_editor.MoveItem(c, -1));
        Assert.Equal(["c", "a", "done"], Texts());
        Assert.True(_editor.MoveItemTo(a, 0));
        Assert.Equal(["a", "c", "done"], Texts());
        Assert.True(_editor.MoveItemTo(a, 5));
        Assert.Equal(["c", "a", "done"], Texts());
    }

    [Fact]
    public void Every_change_raises_changed_and_history_is_bounded()
    {
        var raised = 0;
        _editor.Changed += (_, e) => { if (e.Persist) raised++; };
        for (var i = 0; i < 250; i++) Add("item " + i);
        Assert.Equal(250, raised);

        var undone = 0;
        while (_editor.Undo()) undone++;
        Assert.Equal(200, undone);
        Assert.Equal(50, Texts().Length);
    }

    [Fact]
    public void List_names_are_kept_unique()
    {
        var first = _editor.AddList("Work");
        var second = _editor.AddList("work");
        Assert.Equal("work 2", _editor.Document.FindList(second)!.Name);
        Assert.False(_editor.RenameList(first, "Work"));
    }

    [Fact]
    public void UndoStack_round_trips_values()
    {
        var stack = new UndoStack<int>(capacity: 2);
        stack.Record(1);
        stack.Record(2);
        stack.Record(3);
        Assert.True(stack.TryUndo(4, out var v) && v == 3);
        Assert.True(stack.TryUndo(3, out v) && v == 2);
        Assert.False(stack.TryUndo(2, out _));
        Assert.True(stack.TryRedo(2, out v) && v == 3);
        Assert.True(stack.TryRedo(3, out v) && v == 4);
        Assert.False(stack.CanRedo);
    }
}
