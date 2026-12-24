using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using MediaHubly;

internal static class LibraryPerformance
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        const string tmdb = "https://image.tmdb.org/t/p/";
        const string rawg = "https://media.rawg.io/media/";
        Check(LibraryRules.Thumbnail(tmdb + "original/a.jpg") == tmdb + "w500/a.jpg", "TMDB");
        Check(LibraryRules.Thumbnail(rawg + "games/a.jpg") == rawg + "resize/420/-/games/a.jpg", "RAWG");
        foreach (var url in new[] { tmdb + "w342/a.jpg", rawg + "resize/420/-/a.jpg", "", "https://example.org/media/x.png" })
            Check(LibraryRules.Thumbnail(url) == url, "Unchanged thumbnail");
        var snapshot = new LibraryIndex<int>([
            new(1, "movie", "Beta", "ASSISTIDO", new(2025, 1, 1), 2),
            new(2, "book", "Alfa", "LIDO", new(2024, 5, 3), 9),
            new(3, "movie", "Gama", "WISHLIST", new(2024, 1, 1), 7)
        ]);
        int[][] expected = [[0,1,2],[2,1,0],[1,2,0],[0,2,1],[1,0,2],[2,0,1]];
        for (int i = 0; i < expected.Length; i++)
        {
            string order = LibraryIndex<int>.Orders[i];
            var sorted = snapshot.Query("", "Todos", "", order);
            Check(sorted.SequenceEqual(expected[i]), order);
            Check(ReferenceEquals(sorted, snapshot.Query("", "Todos", "", order)), "Repeated order");
            Check(snapshot.Query("movie", "Finalizado", "bEt", order).SequenceEqual(new[] { 0 }), "Combined filters");
            Check(snapshot.Query("book", "Wishlist", "", order).Length == 0, "Empty list");
        }
        try
        {
            snapshot.Query("", "Todos", "", "A-Z", new CancellationToken(true));
            throw new InvalidOperationException("Cancellation ignored");
        }
        catch (OperationCanceledException) { }

        // Model the actual old and new viewport allocation decisions without native UI or network.
        foreach (var (screen, viewport) in new[] { (390, 800), (1366, 768), (2560, 1392) })
        {
            var layout = new LibraryLayout(screen);
            var width = Math.Min(1920, screen) - layout.Inset * 2;
            const int count = 10000;
            int capacity = layout.Capacity(width, viewport);
            var allocated = new bool[capacity];
            var lastFrame = new int[capacity];
            int oldStart = 0, oldEnd = 0, oldCreated = 0, frame = 0;
            double bottom = layout.Height(width, count + 1) - viewport;
            for (int direction = 1; direction >= -1; direction -= 2)
            {
                for (double pos = 0; pos < bottom; pos += 100)
                {
                    frame++;
                    var (start, end) = layout.Visible(width, count + 1, direction == 1 ? pos : bottom - pos, viewport);
                    for (int i = start; i < Math.Min(count, end); i++)
                    {
                        if (i < oldStart || i >= oldEnd) oldCreated++;
                        int key = LibraryLayout.Slot(i, capacity);
                        Check(lastFrame[key] != frame, "Duplicate slot");
                        lastFrame[key] = frame;
                        allocated[key] = true;
                    }
                    oldStart = start;
                    oldEnd = end;
                }
            }
            int created = allocated.Count(b => b);
            Check(created <= capacity && created < 100, "Unbounded pool");
            Console.WriteLine($"Simulation {screen}x{viewport}: {oldCreated} old card creations, {created} pooled");
        }
        Benchmark();
    }

    static void Benchmark()
    {
        // Synthetic data with the same JSON access and rating conversion as 2.2.0.
        var rows = Enumerable.Range(0, 10000).Select(i => new JsonObject
        {
            ["title"] = $"Filme {i}", ["user_rating"] = i % 11, ["status"] = i % 3 == 0 ? "Assistido" : "Wishlist"
        }).ToArray();
        double Rating(JsonObject row) => double.Parse(row["user_rating"]!.ToString(), CultureInfo.InvariantCulture);
        var index = new LibraryIndex<JsonObject>(rows.Select(r => new LibraryEntry<JsonObject>(
            r, "movie", r["title"]!.ToString(), LibraryRules.Badge(r["status"]!.ToString()), default, Rating(r))).ToArray());
        JsonObject[] Before() => rows.Where(r => r["title"]!.ToString().Contains("Filme", StringComparison.CurrentCultureIgnoreCase)
            && r["status"]!.ToString().ToUpperInvariant() == "ASSISTIDO").OrderByDescending(Rating).ToArray();
        int[] After() => index.Query("", "Finalizado", "Filme", "MELHOR AVALIAÇÃO");
        Check(Before().SequenceEqual(After().Select(i => index[i].Item)), "Results changed");
        static void Measure(string name, Func<int> query)
        {
            for (int i = 0; i < 4; i++) query();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long time = Stopwatch.GetTimestamp();
            for (int i = 0; i < 40; i++) Check(query() == 3334, "Filtered count");
            TimeSpan elapsed = Stopwatch.GetElapsedTime(time);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            Console.WriteLine($"{name} (40 warmed queries): {elapsed.TotalMilliseconds:F1} ms, {allocated / 1024} KiB allocated");
        }
        Measure("JSON + sort", () => Before().Length);
        Measure("Index + cached order", () => After().Length);
    }
}
