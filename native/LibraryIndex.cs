namespace MediaHubly;

// One snapshot per visit to the library. The full item stays available for details and editing.
internal readonly record struct LibraryEntry<T>(T Item, string Type, string Title, string Badge, DateTime Added, double Rating, string Cover = "");

internal sealed class LibraryIndex<T>
{
    public static readonly string[] Orders = ["DATA ADICIONADO", "DATA ANTIGA", "MELHOR AVALIAÇÃO", "PIOR AVALIAÇÃO", "A-Z", "Z-A"];
    private readonly LibraryEntry<T>[] entries;
    private readonly Lazy<int[]>[] orders;
    private readonly int[] original;

    public LibraryIndex(LibraryEntry<T>[] newestFirst)
    {
        entries = newestFirst;
        original = Enumerable.Range(0, entries.Length).ToArray();
        orders = [
            new(() => original),
            new(() => original.OrderBy(i => entries[i].Added).ToArray()),
            new(() => original.OrderByDescending(i => entries[i].Rating).ToArray()),
            new(() => original.OrderBy(i => entries[i].Rating).ToArray()),
            new(() => original.OrderBy(i => entries[i].Title, StringComparer.CurrentCultureIgnoreCase).ToArray()),
            new(() => original.OrderByDescending(i => entries[i].Title, StringComparer.CurrentCultureIgnoreCase).ToArray())
        ];
    }

    public LibraryEntry<T> this[int index] => entries[index];
    public int[] All => original;

    // Cache only the six sort permutations. User-entered queries are never retained here.
    public int[] Query(string type, string filter, string search, string order, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        int[] sorted = orders[Math.Max(0, Array.IndexOf(Orders, order))].Value;
        if (type.Length == 0 && filter == "Todos" && search.Length == 0) return sorted;
        var choice = filter.ToUpperInvariant();
        var matches = new List<int>();
        foreach (int i in sorted)
        {
            token.ThrowIfCancellationRequested();
            ref readonly var item = ref entries[i];
            if ((type.Length == 0 || item.Type == type) && LibraryRules.MatchesBadge(item.Badge, choice)
                && (search.Length == 0 || item.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)))
                matches.Add(i);
        }
        return matches.ToArray();
    }
}
