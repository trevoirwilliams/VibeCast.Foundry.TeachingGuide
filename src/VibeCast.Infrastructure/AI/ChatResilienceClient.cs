using System.Runtime.CompilerServices;
using System.Threading.RateLimiting;
using Microsoft.Extensions.AI;

namespace VibeCast.Infrastructure.AI;

public sealed class ChatResilienceClient(
    IChatClient innerClient,
    TimeSpan timeout,
    RateLimiter limiter) : DelegatingChatClient(innerClient)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        using var budget = CreateBudget(cancellationToken);
        using var lease = await AcquireAsync(budget.Token);
        budget.Token.ThrowIfCancellationRequested();

        var response = await base.GetResponseAsync(
            messages, options, budget.Token);

        budget.Token.ThrowIfCancellationRequested();
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate>
        GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation]
            CancellationToken cancellationToken = default)
    {
        using var budget = CreateBudget(cancellationToken);
        using var lease = await AcquireAsync(budget.Token);
        budget.Token.ThrowIfCancellationRequested();

        await foreach (var update in base.GetStreamingResponseAsync(
            messages, options, budget.Token))
        {
            budget.Token.ThrowIfCancellationRequested();
            yield return update;
        }

        budget.Token.ThrowIfCancellationRequested();
    }

    private CancellationTokenSource CreateBudget(
        CancellationToken caller)
    {
        var budget = CancellationTokenSource
            .CreateLinkedTokenSource(caller);
        budget.CancelAfter(timeout);
        return budget;
    }

    private async Task<RateLimitLease> AcquireAsync(
        CancellationToken token)
    {
        var lease = await limiter.AcquireAsync(1, token);
        if (lease.IsAcquired)
        {
            return lease;
        }

        lease.Dispose();
        throw new InvalidOperationException(
            "No chat capacity is available.");
    }
}
