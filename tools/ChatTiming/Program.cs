using System.Diagnostics;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.Extensions.AI;
using VibeCast.Infrastructure.AI;

// Six local requests, each asking the same limiter for one permit.
// The inner client waits 200 ms. It makes no network calls.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int requests = 6, rounds = 5;
var variants = new[] { (Permits: 2, Queue: 4), (Permits: 4, Queue: 4), (Permits: 4, Queue: 0) };
var results = new List<Burst>();
Console.WriteLine("round,permits,queueLimit,queuedAtSample,completed,rejected,providerCalls,lastMs,maxEntryMs");
for (var round = 0; round <= rounds; round++)
{
    // Discard a warm-up round and alternate which configuration goes first.
    foreach (var config in round % 2 == 0 ? variants : variants.Reverse())
    {
        var burst = await RunAsync(config.Permits, config.Queue);
        if (round == 0) continue;
        results.Add(burst);
        Console.WriteLine($"{round},{burst.Permits},{burst.Queue},{burst.Queued},{burst.Completed}," +
            $"{burst.Rejected},{burst.Calls},{burst.LastMs:F1},{burst.MaxEntryMs:F1}");
    }
}

foreach (var group in results.GroupBy(x => (x.Permits, x.Queue)))
{
    var last = group.Select(x => x.LastMs).Order().ToArray();
    var entry = group.Select(x => x.MaxEntryMs).Order().ToArray();
    Console.WriteLine($"Permits {group.Key.Permits}, queue {group.Key.Queue}. " +
        $"Completed {group.Sum(x => x.Completed)}/{rounds * requests}, " +
        $"rejected {group.Sum(x => x.Rejected)}, provider calls {group.Sum(x => x.Calls)}. " +
        $"Median last success {last[rounds / 2]:F1} ms. " +
        $"Median maximum entry delay {entry[rounds / 2]:F1} ms.");
}

static async Task<Burst> RunAsync(int permits, int queue)
{
    using var limiter = new ConcurrencyLimiter(new ConcurrencyLimiterOptions
    {
        PermitLimit = permits,
        QueueLimit = queue,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst
    });
    var provider = new DelayedClient(requests);
    using var client = new ChatResilienceClient(provider, TimeSpan.FromSeconds(60), limiter);
    var clock = Stopwatch.StartNew();
    var pending = Enumerable.Range(0, requests).Select(InvokeAsync).ToArray();
    var queued = limiter.GetStatistics()!.CurrentQueuedCount;
    var outcomes = await Task.WhenAll(pending);
    var completed = outcomes.Where(o => o.HasValue).Select(o => o.GetValueOrDefault()).ToArray();
    var stats = limiter.GetStatistics()!;
    if (completed.Length == 0 || provider.Calls != completed.Length ||
        stats.TotalFailedLeases != requests - completed.Length ||
        stats.CurrentAvailablePermits != permits || stats.CurrentQueuedCount != 0)
        throw new InvalidOperationException("Unexpected workload or permit accounting.");
    return new Burst(permits, queue, queued, completed.Length, requests - completed.Length,
        provider.Calls, completed.Max(), provider.EntryMs.Max());

    async Task<double?> InvokeAsync(int i)
    {
        var messages = new[] { new ChatMessage(ChatRole.User, i.ToString(CultureInfo.InvariantCulture)) };
        provider.Started[i] = Stopwatch.GetTimestamp();
        try
        {
            await client.GetResponseAsync(messages);
            return clock.Elapsed.TotalMilliseconds;
        }
        catch (InvalidOperationException ex) when (ex.Message == "No chat capacity is available.")
        {
            return null;
        }
    }
}

sealed record Burst(int Permits, int Queue, long Queued, int Completed, int Rejected,
    int Calls, double LastMs, double MaxEntryMs);

sealed class DelayedClient(int count) : IChatClient
{
    public long[] Started { get; } = new long[count];
    public double[] EntryMs { get; } = new double[count];
    private int calls;
    public int Calls => calls;

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var i = int.Parse(messages.Single().Text!, CultureInfo.InvariantCulture);
        EntryMs[i] = Stopwatch.GetElapsedTime(Started[i]).TotalMilliseconds;
        Interlocked.Increment(ref calls);
        await Task.Delay(200, cancellationToken);
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, "Complete"));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
