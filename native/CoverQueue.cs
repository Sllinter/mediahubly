namespace MediaHubly;

// The UI owns this queue. Workers return to its synchronization context before publishing.
internal sealed class CoverQueue<T>(int parallelism, long byteLimit,
    Func<string, CancellationToken, Task<(T Bitmap, long Bytes)>> load, Action<string, T> publish,
    Action<Action> onOwner) where T : class
{
    private readonly Dictionary<string, (T Bitmap, long Bytes, LinkedListNode<string> Node)> cache = new();
    private readonly LinkedList<string> recent = new();
    private readonly Dictionary<string, CancellationTokenSource> active = new();
    private readonly Queue<string> pending = new();
    private readonly HashSet<string> wanted = new();
    private readonly HashSet<string> failed = new();
    private long used;
    private bool stopped;

    public T? Get(string key)
    {
        if (!cache.TryGetValue(key, out var hit)) return null;
        recent.Remove(hit.Node);
        recent.AddFirst(hit.Node);
        return hit.Bitmap;
    }

    public void Plan(IEnumerable<string> keys)
    {
        if (stopped) return;
        wanted.Clear();
        pending.Clear();
        foreach (var key in keys)
            if (key.Length > 0 && wanted.Add(key) && !cache.ContainsKey(key) && !failed.Contains(key))
                pending.Enqueue(key);
        failed.IntersectWith(wanted);
        foreach (var pair in active.ToArray())
            if (!wanted.Contains(pair.Key)) pair.Value.Cancel();
        Pump();
    }

    private void Pump()
    {
        while (!stopped && active.Count < parallelism && pending.TryDequeue(out var key))
        {
            if (active.ContainsKey(key) || cache.ContainsKey(key)) continue;
            var cancel = new CancellationTokenSource();
            active.Add(key, cancel);
            _ = Fetch(key, cancel);
        }
    }

    private async Task Fetch(string key, CancellationTokenSource cancel)
    {
        (T Bitmap, long Bytes)? loaded = null;
        try
        {
            loaded = await Task.Run(() => load(key, cancel.Token), cancel.Token);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Library cover unavailable ({ex.GetType().Name})");
        }
        onOwner(() => Complete(key, cancel, loaded));
    }

    private void Complete(string key, CancellationTokenSource cancel, (T Bitmap, long Bytes)? loaded)
    {
        try
        {
            if (cancel.IsCancellationRequested || stopped || !wanted.Contains(key)) return;
            if (loaded is not { } result) { failed.Add(key); return; }
            while (recent.Last is { } last && (used + result.Bytes > byteLimit || cache.Count >= 128))
            {
                used -= cache[last.Value].Bytes;
                cache.Remove(last.Value);
                recent.RemoveLast();
            }
            cache[key] = (result.Bitmap, result.Bytes, recent.AddFirst(key));
            used += result.Bytes;
            publish(key, result.Bitmap);
        }
        finally
        {
            active.Remove(key);
            // A fast reversal may have requested a URL again while cancellation was in progress.
            if (cancel.IsCancellationRequested && wanted.Contains(key) && !stopped) pending.Enqueue(key);
            cancel.Dispose();
            Pump();
        }
    }

    public void Stop()
    {
        stopped = true;
        foreach (var cancel in active.Values.ToArray()) cancel.Cancel();
        pending.Clear();
        wanted.Clear();
        cache.Clear();
        recent.Clear();
        used = 0;
    }
}
