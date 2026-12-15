using System.Collections.Immutable;
using Tin.Core.Model;

namespace Tin.Core.Storage;

/// <summary>
/// Three-way merge used when the notes file was changed by another program.
/// The result is what is on disk ("theirs") with the changes made in Tin since the last sync applied on top.
/// </summary>
public static class DocumentMerger
{
    private readonly record struct Key(string Text, bool Done);

    public static TinDocument Merge(TinDocument @base, TinDocument mine, TinDocument theirs)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var baseLists = ByName(@base, comparer);
        var mineLists = ByName(mine, comparer);
        var result = ImmutableList.CreateBuilder<TinList>();

        foreach (var their in theirs.Lists)
        {
            baseLists.TryGetValue(their.Name, out var baseList);
            mineLists.TryGetValue(their.Name, out var mineList);
            // A list renamed in Tin keeps its id, so it is still the same list.
            if (mineList is null && baseList is not null) mineList = mine.Lists.Find(l => l.Id == baseList.Id);
            if (baseList is not null && mineList is null) continue; // deleted in Tin

            // Tin renamed a list to a name that was also created on disk: one name, so one list.
            var existing = mineList is null ? -1 : result.FindIndex(l => l.Id == mineList.Id);
            if (existing >= 0)
            {
                result[existing] = result[existing] with { Items = result[existing].Items.AddRange(their.Items) };
                continue;
            }
            result.Add(MergeList(baseList, mineList, their));
        }

        foreach (var my in mine.Lists)
        {
            if (result.Any(l => l.Id == my.Id || comparer.Equals(l.Name, my.Name))) continue;
            if (!baseLists.ContainsKey(my.Name)) result.Add(my); // created in Tin
        }

        if (result.Count == 0) result.Add(mine.Lists.FirstOrDefault() ?? TinList.Create(TinDocument.DefaultListName));
        return new TinDocument(result.ToImmutable());
    }

    private static TinList MergeList(TinList? baseList, TinList? mineList, TinList their)
    {
        if (mineList is null) return their;
        var baseItems = baseList?.Items ?? ImmutableList<TinItem>.Empty;

        // Items Tin removed (or changed) since the base, and items it added (or changed to).
        var removed = Counts(baseItems);
        var addedBudget = Counts(mineList.Items);
        foreach (var item in mineList.Items) Decrement(removed, K(item));
        foreach (var item in baseItems) Decrement(addedBudget, K(item));

        var merged = new List<TinItem>();
        var unusedMine = mineList.Items.ToList();
        foreach (var item in their.Items)
        {
            if (Decrement(removed, K(item))) continue;
            // Keep Tin's identity for items it already knows, so selection and source details survive.
            var known = unusedMine.FindIndex(i => K(i) == K(item));
            if (known >= 0)
            {
                var my = unusedMine[known];
                // Pinning does not change an item's key, so a pin or unpin made in Tin is carried over here.
                var pinnedInTin = baseItems.Find(b => K(b) == K(item)) is { } old && old.Pinned != my.Pinned;
                merged.Add(item with { Id = my.Id, Source = item.Source ?? my.Source, Pinned = pinnedInTin ? my.Pinned : item.Pinned });
                unusedMine.RemoveAt(known);
            }
            else merged.Add(item);
        }

        for (var i = 0; i < mineList.Items.Count; i++)
        {
            var item = mineList.Items[i];
            if (merged.Any(m => m.Id == item.Id)) continue;
            if (!Decrement(addedBudget, K(item))) continue;
            merged.Insert(Math.Min(i, merged.Count), item);
        }

        var renamedInTin = baseList is not null && !string.Equals(baseList.Name, mineList.Name, StringComparison.OrdinalIgnoreCase);
        return new TinList(mineList.Id, renamedInTin ? mineList.Name : their.Name, merged.ToImmutableList());
    }

    private static Key K(TinItem item) => new(item.Text, item.Done);

    private static Dictionary<string, TinList> ByName(TinDocument document, StringComparer comparer)
    {
        var map = new Dictionary<string, TinList>(comparer);
        foreach (var list in document.Lists) map.TryAdd(list.Name, list);
        return map;
    }

    private static Dictionary<Key, int> Counts(IEnumerable<TinItem> items)
    {
        var counts = new Dictionary<Key, int>();
        foreach (var item in items) counts[K(item)] = counts.GetValueOrDefault(K(item)) + 1;
        return counts;
    }

    private static bool Decrement(Dictionary<Key, int> counts, Key key)
    {
        if (!counts.TryGetValue(key, out var n) || n == 0) return false;
        counts[key] = n - 1;
        return true;
    }
}
