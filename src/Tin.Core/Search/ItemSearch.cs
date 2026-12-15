using Tin.Core.Model;

namespace Tin.Core.Search;

public readonly record struct SearchHit(TinList List, TinItem Item);

public static class ItemSearch
{
    /// <summary>Items in any list whose text or source details contain every word of the query.</summary>
    public static IReadOnlyList<SearchHit> Find(TinDocument document, string query)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var hits = new List<SearchHit>();
        if (terms.Length == 0) return hits;
        foreach (var list in document.Lists)
            foreach (var item in list.Items.OrderBy(i => i.Done))
                if (terms.All(t => Contains(item, t))) hits.Add(new SearchHit(list, item));
        return hits;
    }

    private static bool Contains(TinItem item, string term) =>
        Has(item.Text, term) || Has(item.Source?.App, term) || Has(item.Source?.Title, term) || Has(item.Source?.Url, term);

    private static bool Has(string? value, string term) =>
        value is not null && value.Contains(term, StringComparison.OrdinalIgnoreCase);
}
