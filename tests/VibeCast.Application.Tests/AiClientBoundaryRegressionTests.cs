using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VibeCast.Application.Episodes;
using VibeCast.Infrastructure;
using VibeCast.Infrastructure.AI;
using VibeCast.Infrastructure.Options;

namespace VibeCast.Application.Tests;

[TestClass]
public sealed class AiClientBoundaryRegressionTests
{
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void FoundryOptions_RejectMissingKey_ForKeyAuthenticatedCheckpoint(string? apiKey)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Foundry:ProjectEndpoint"] = "https://example.openai.azure.com/",
                ["Foundry:ChatModelDeployment"] = "example-deployment",
                ["Foundry:ApiKey"] = apiKey
            })
            .Build();

        using ServiceProvider provider = new ServiceCollection()
            .AddVibeCastInfrastructure(configuration)
            .BuildServiceProvider();

        try
        {
            _ = provider.GetRequiredService<IOptions<FoundryOptions>>().Value;
            Assert.Fail("Expected options validation to reject the missing API key.");
        }
        catch (OptionsValidationException exception)
        {
            StringAssert.Contains(exception.Message, "Foundry:ApiKey is required");
        }
    }

    [TestMethod]
    public async Task StreamAsync_HonorsConsumerCancellation_WhenInvocationTokenIsOmitted()
    {
        var client = new StreamingChatClient();
        var generator = new FoundryEpisodeConceptGenerator(
            client, NullLogger<FoundryEpisodeConceptGenerator>.Instance);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        try
        {
            await foreach (string chunk in generator.StreamAsync(CreateRequest())
                .WithCancellation(cancellation.Token))
            {
                Assert.Fail("A canceled consumer must not receive a chunk.");
            }

            Assert.Fail("Expected OperationCanceledException.");
        }
        catch (OperationCanceledException)
        {
            Assert.AreEqual(cancellation.Token, client.LastCancellationToken);
        }
    }

    [TestMethod]
    public async Task StreamAsync_PreservesTextOrder_AndSkipsEmptyUpdates()
    {
        var generator = new FoundryEpisodeConceptGenerator(
            new StreamingChatClient(),
            NullLogger<FoundryEpisodeConceptGenerator>.Instance);
        var chunks = new List<string>();
        await foreach (string chunk in generator.StreamAsync(CreateRequest()))
        {
            chunks.Add(chunk);
        }

        CollectionAssert.AreEqual(new[] { "Working title: ", "Reliable AI" }, chunks);
    }

    private static GenerateEpisodeConceptRequest CreateRequest() => new(
        "AI Reliability", null, "Engineers", "Explain cancellation",
        "Professional and direct", "English (United States)");

    private sealed class StreamingChatClient : IChatClient
    {
        public CancellationToken LastCancellationToken { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("This fake only supports streaming.");

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastCancellationToken = cancellationToken;
            cancellationToken.ThrowIfCancellationRequested();
            await Task.CompletedTask;
            yield return new ChatResponseUpdate(ChatRole.Assistant, "Working title: ");
            yield return new ChatResponseUpdate(ChatRole.Assistant, string.Empty);
            yield return new ChatResponseUpdate(ChatRole.Assistant, "Reliable AI");
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}

