using System.Runtime.CompilerServices;
using System.Threading.RateLimiting;
using Microsoft.Extensions.AI;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VibeCast.Infrastructure.AI;

namespace VibeCast.Application.Tests;

[TestClass]
public sealed class ChatResilienceClientTests
{
    [TestMethod]
    public async Task DelayedProviderObservesTheDeadline()
    {
        using var limiter = CreateLimiter();
        var provider = new WaitingChatClient();
        using var client = new ChatResilienceClient(
            provider, TimeSpan.FromSeconds(1), limiter);

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await client.GetResponseAsync(Array.Empty<ChatMessage>())
                .WaitAsync(TimeSpan.FromSeconds(5));
        });
        Assert.AreEqual(1, provider.Calls);
        Assert.IsTrue(provider.Token.IsCancellationRequested);
    }

    [TestMethod]
    public async Task ExhaustedLimiterDoesNotInvokeTheProvider()
    {
        using var limiter = CreateLimiter();
        using var heldPermit = limiter.AttemptAcquire(1);
        Assert.IsTrue(heldPermit.IsAcquired);
        var provider = new WaitingChatClient();
        using var client = new ChatResilienceClient(
            provider, TimeSpan.FromSeconds(1), limiter);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await client.GetResponseAsync(Array.Empty<ChatMessage>())
                .WaitAsync(TimeSpan.FromSeconds(5));
        });
        Assert.AreEqual(0, provider.Calls);
    }

    [TestMethod]
    public async Task CallerCancellation_ReturnsThePermit()
    {
        using var limiter = CreateLimiter();
        var provider = new WaitingChatClient();
        using var client = new ChatResilienceClient(
            provider, TimeSpan.FromSeconds(30), limiter);
        using var caller = new CancellationTokenSource();

        var pending = client.GetResponseAsync(
            Array.Empty<ChatMessage>(), cancellationToken: caller.Token);
        await provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        caller.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => pending.WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.IsTrue(provider.Token.IsCancellationRequested);
        using var next = limiter.AttemptAcquire(1);
        Assert.IsTrue(next.IsAcquired);
    }

    [TestMethod]
    public async Task CancelledWaiter_NeverReachesProvider()
    {
        using var limiter = new ConcurrencyLimiter(
            new ConcurrencyLimiterOptions
            {
                PermitLimit = 1,
                QueueLimit = 1,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst
            });
        using var held = limiter.AttemptAcquire(1);
        Assert.IsTrue(held.IsAcquired);
        var provider = new WaitingChatClient();
        using var client = new ChatResilienceClient(
            provider, TimeSpan.FromSeconds(30), limiter);
        using var caller = new CancellationTokenSource();

        var waiting = client.GetResponseAsync(
            Array.Empty<ChatMessage>(), cancellationToken: caller.Token);
        Assert.AreEqual(1L, limiter.GetStatistics()!.CurrentQueuedCount);
        caller.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => waiting.WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.AreEqual(0, provider.Calls);
        Assert.AreEqual(0L, limiter.GetStatistics()!.CurrentQueuedCount);
    }

    [TestMethod]
    public async Task DisposingTheStream_ReleasesItsPermit()
    {
        using var limiter = CreateLimiter();
        var provider = new WaitingChatClient();
        using var client = new ChatResilienceClient(
            provider, TimeSpan.FromSeconds(30), limiter);

        await using (var stream = client
            .GetStreamingResponseAsync(Array.Empty<ChatMessage>())
            .GetAsyncEnumerator())
        {
            Assert.IsTrue(await stream.MoveNextAsync());
            using var competing = limiter.AttemptAcquire(1);
            Assert.IsFalse(competing.IsAcquired);
        }

        using var next = limiter.AttemptAcquire(1);
        Assert.IsTrue(next.IsAcquired);
    }

    private static ConcurrencyLimiter CreateLimiter() =>
        new(new ConcurrencyLimiterOptions
        {
            PermitLimit = 1,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        });

    private sealed class WaitingChatClient : IChatClient
    {
        public TaskCompletionSource Started { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        public int Calls { get; private set; }
        public CancellationToken Token { get; private set; }

        public async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            Token = cancellationToken;
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "Unexpected"));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield return new ChatResponseUpdate(ChatRole.Assistant, "first");
            cancellationToken.ThrowIfCancellationRequested();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "second");
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}
