using System.Collections.Concurrent;
using MediaHubly;

internal static class CoverTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static async Task Run()
    {
        foreach (int screen in new[] { 360, 639, 768, 1280, 1536, 2560 })
        {
            var layout = new LibraryLayout(screen);
            double width = Math.Min(screen, 1920) - layout.Inset * 2;
            foreach (int count in new[] { 0, 1, 15, 68, 10000 })
            foreach (int viewport in new[] { 640, 1392 })
            foreach (bool forward in new[] { true, false })
            foreach (double offset in new[] { -750, 0, 250, 1380, 13400, layout.Height(width, count) - viewport })
            {
                int[] order = layout.CoverOrder(width, count, offset, viewport, forward).ToArray();
                var range = layout.Visible(width, count, offset, viewport);
                Check(order.Distinct().Count() == order.Length && order.All(i => i >= 0 && i < count), "Invalid plan");
                for (int i = range.Start; i < range.End; i++)
                    Check(order.Contains(i), "A mounted tile is missing from its loading plan");
                Check(order.Length <= layout.Capacity(width, viewport) + 8 * layout.Columns, "Unbounded prefetch");
            }
            double row = layout.RowHeight(width) + layout.Gap;
            int[] down = layout.CoverOrder(width, 10000, 20.1 * row, row * 2, true).ToArray();
            int[] up = layout.CoverOrder(width, 10000, 20.1 * row, row * 2, false).ToArray();
            Check(down[0] == 20 * layout.Columns && up[0] == down[0], "Visible rows first");
            Check(down[layout.Columns * 3] == 23 * layout.Columns && up[layout.Columns * 3] == 19 * layout.Columns, "Direction priority");
            Check(down.Contains(30 * layout.Columns) && up.Contains(12 * layout.Columns), "8 rows ahead");
        }
        // Serialize UI callbacks as on the MAUI dispatcher, while allowing simultaneous worker tasks.
        var scheduler = new ConcurrentExclusiveSchedulerPair();
        await Task.Factory.StartNew(QueueTest, CancellationToken.None, TaskCreationOptions.None, scheduler.ExclusiveScheduler).Unwrap();
        scheduler.Complete();
        await StoreTest();
        Console.WriteLine("OK · cover order, reversal, cancellation, deduplication, bounded memory, disk cache");
    }

    private static async Task QueueTest()
    {
        int busy = 0, peak = 0;
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new ConcurrentDictionary<string, int>();
        var results = new List<string>();
        async Task<(string, long)> Load(string key, CancellationToken token)
        {
            calls.AddOrUpdate(key, 1, (_, n) => n + 1);
            int jobs = Interlocked.Increment(ref busy);
            Interlocked.CompareExchange(ref peak, jobs, jobs - 1);
            try
            {
                if (key.StartsWith("old")) await gate.Task; // Even uncancellable work must not overwrite a reused card.
                await Task.Delay(2, token);
                return (key, 1);
            }
            finally { Interlocked.Decrement(ref busy); }
        }
        static async Task Until(Func<bool> check)
        {
            for (int i = 0; i < 500 && !check(); i++) await Task.Delay(5);
            Check(check(), "Cover test timed out");
        }
        var queue = new CoverQueue<string>(2, 3, Load, (key, _) => results.Add(key), action => action());
        queue.Plan(["old1", "old2", "skipped"]);
        await Until(() => busy == 2);
        queue.Plan(["a", "b", "a"]);
        queue.Plan(["a", "b", "c"]);
        gate.SetResult();
        await Until(() => results.Count == 3);
        Check(results.All(k => k is "a" or "b" or "c") && !calls.ContainsKey("skipped"), "Stale results");
        Check(peak == 2 && calls["a"] == 1, "Concurrency or duplicate");
        Check(queue.Get("a") == "a", "Expected cache hit");
        queue.Plan(["a", "d"]);
        await Until(() => results.Count == 4);
        Check(queue.Get("a") == "a" && (queue.Get("b") == null || queue.Get("c") == null), "LRU eviction");
        Check(calls["a"] == 1, "Warm cache fetched again");
        queue.Stop();
        queue.Plan(["ignored"]);
        Check(queue.Get("a") == null && !calls.ContainsKey("ignored"), "Page lifetime");
    }

    private sealed class Stub : HttpMessageHandler
    {
        public int Count;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Count++;
            return Task.FromResult(new HttpResponseMessage { Content = new ByteArrayContent([1, 2, 3]) });
        }
    }

    private static async Task StoreTest()
    {
        var stub = new Stub();
        using var client = new HttpClient(stub);
        var folder = Directory.CreateTempSubdirectory("library-test-");
        try
        {
            const string url = "https://test.invalid/poster";
            var store = new CoverStore(folder.FullName, client);
            await store.ReadAsync(url, default);
            var copy = await new CoverStore(folder.FullName, client).ReadAsync(url, default);
            Check(stub.Count == 1 && copy.Length == 3, "Missing disk hit");
            var file = folder.GetFiles("*.cover").Single();
            file.LastWriteTimeUtc = DateTime.UtcNow.AddDays(-8);
            await store.ReadAsync(url, default);
            Check(stub.Count == 2, "Disk expiration");
        }
        finally
        {
            foreach (var file in folder.GetFiles("*.cover")) file.Delete();
            folder.Delete();
        }
    }
}
