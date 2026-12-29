using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VibeCast.Application.Episodes;
using VibeCast.Application.Validation;
using VibeCast.Infrastructure.AI;

namespace VibeCast.Application.Tests;

[TestClass]
public sealed class FoundryEpisodePlanningWithToolServiceTests
{
    [TestMethod]
    public async Task GenerateAsync_Throws_WhenModelSkipsFormatGuidanceTool()
    {
        // Arrange: a chat client that returns immediately without invoking any tool.
        var fakeChatClient = new FakePlanChatClient();
        var fakePolicyProvider = new FakeFormatPolicyProvider();

        var service = new FoundryEpisodePlanningWithToolService(
            fakeChatClient,
            new EpisodePlanValidator(),
            new EpisodeFormatGuidanceValidator(),
            fakePolicyProvider,
            NullLogger<FoundryEpisodePlanningWithToolService>.Instance);

        var request = new GenerateEpisodePlanRequest(
            EpisodeId: Guid.NewGuid(),
            Title: "AI Reliability",
            Description: null,
            TargetAudience: "Enterprise .NET engineers",
            Objective: "Help teams ship AI features safely.",
            Tone: "Professional",
            Language: "English (United States)",
            PlannedPublishDate: null);

        // Act & Assert: the service must throw because the guidance tool was never called.
        try
        {
            await service.GenerateAsync(request);
            Assert.Fail("Expected InvalidOperationException when model skips format guidance tool.");
        }
        catch (InvalidOperationException exception)
        {
            StringAssert.Contains(
                exception.Message,
                "without retrieving current episode-format guidance");
        }
    }

    [TestMethod]
    public async Task GenerateAsync_RepairsInvalidPlanOnce_AndReturnsValidatedPlan()
    {
        using var chat = new RepairablePlanChatClient(5, 6);
        var policy = new FakeFormatPolicyProvider();
        var service = CreatePlanner(chat, policy);

        var result = await service.GenerateAsync(Brief());

        Assert.IsTrue(result.RepairAttempted);
        Assert.AreEqual("policy-v1", result.FormatPolicyVersion);
        Assert.AreEqual(20, result.Plan.TargetDurationMinutes);
        Assert.AreEqual(3, result.Plan.Segments.Length);
        Assert.AreEqual(20, result.Plan.Segments.Sum(
            segment => segment.DurationMinutes));
        Assert.AreEqual(2, chat.Calls);
        Assert.AreEqual(2, chat.ToolCalls);
        Assert.AreEqual(1, policy.Reads);
        Assert.IsTrue(chat.SawDurationError);
    }

    [TestMethod]
    public async Task GenerateAsync_Throws_WhenRepairStillViolatesValidation()
    {
        using var chat = new RepairablePlanChatClient(5, 5);
        var policy = new FakeFormatPolicyProvider();
        var service = CreatePlanner(chat, policy);

        var error = await Assert
            .ThrowsExactlyAsync<EpisodePlanValidationException>(
                () => service.GenerateAsync(Brief()));

        Assert.AreEqual("Segments.TotalDuration",
            error.Failures.Single().PropertyName);
        Assert.IsTrue(error.RepairAttempted);
        Assert.AreEqual(2, chat.Calls);
        Assert.AreEqual(2, chat.ToolCalls);
        Assert.AreEqual(1, policy.Reads);
    }

    [TestMethod]
    public async Task ValidFirstPlan_DoesNotRequireRepair()
    {
        using var chat = new RepairablePlanChatClient(6);
        var policy = new FakeFormatPolicyProvider();
        var result = await CreatePlanner(chat, policy)
            .GenerateAsync(Brief());

        Assert.IsFalse(result.RepairAttempted);
        Assert.IsNull(result.RepairPromptVersion);
        Assert.AreEqual(1, chat.Calls);
        Assert.AreEqual(1, chat.ToolCalls);
        Assert.AreEqual(1, policy.Reads);
    }

    [TestMethod]
    public async Task Repair_CannotSkipItsOwnGuidanceRequest()
    {
        using var chat = new RepairablePlanChatClient(5, 6)
        {
            SkipToolOnRepair = true
        };
        var policy = new FakeFormatPolicyProvider();
        var service = CreatePlanner(chat, policy);

        var failure = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.GenerateAsync(Brief()));

        StringAssert.Contains(failure.Message,
            "without retrieving current episode-format guidance");
        Assert.AreEqual(2, chat.Calls);
        Assert.AreEqual(1, chat.ToolCalls);
        Assert.AreEqual(1, policy.Reads);
    }

    private static GenerateEpisodePlanRequest Brief() =>
        new(Guid.NewGuid(), "A slow request", null,
            ".NET developers", "Diagnose latency.", "Practical",
            "English", null);

    private static FoundryEpisodePlanningWithToolService CreatePlanner(
        IChatClient chat, IEpisodeFormatPolicyProvider policy) =>
        new(chat,
            new EpisodePlanValidator(),
            new EpisodeFormatGuidanceValidator(),
            policy,
            NullLogger<FoundryEpisodePlanningWithToolService>.Instance);

    private static EpisodePlan Plan(int closingMinutes) =>
        new("How to investigate a slow request.", 20,
        [
            new(1, "Opening", "Set the scene.", 7,
                ["Reproduce the delay", "Choose a request"]),
            new(2, "Trace", "Locate the wait.", 7,
                ["Open the trace", "Inspect the spans"]),
            new(3, "Close", "Check the result.", closingMinutes,
                ["Repeat the request", "Compare durations"])
        ],
        ["Keep the request ID.", "Avoid sensitive logs."],
        ["One anonymized trace."],
        ["Timeline diagram."],
        ["Avoid implying a service guarantee."]);

    private sealed class RepairablePlanChatClient(
        params int[] endings) : IChatClient
    {
        public int Calls { get; private set; }
        public int ToolCalls { get; private set; }
        public bool SawDurationError { get; private set; }
        public bool SkipToolOnRepair { get; init; }

        public async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            if (Calls > endings.Length)
            {
                Assert.Fail("Unexpected extra plan request.");
            }

            if (Calls == 2)
            {
                SawDurationError = messages.Any(message =>
                    message.Text.Contains("Segments.TotalDuration",
                        StringComparison.Ordinal));
            }

            if (Calls == 1 || !SkipToolOnRepair)
            {
                var tool = options!.Tools!.OfType<AIFunction>().Single();
                Assert.AreEqual(EpisodeFormatGuidanceTool.Name,
                    tool.Name);
                await tool.InvokeAsync(
                    new AIFunctionArguments(), cancellationToken);
                ToolCalls++;
            }

            var plan = Plan(endings[Calls - 1]);
            string json = JsonSerializer.Serialize(plan,
                JsonSerializerOptions.Web);
            return new ChatResponse(new ChatMessage(
                ChatRole.Assistant, json))
            {
                FinishReason = ChatFinishReason.Stop
            };
        }

        public IAsyncEnumerable<ChatResponseUpdate>
            GetStreamingResponseAsync(
                IEnumerable<ChatMessage> messages,
                ChatOptions? options = null,
                CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type type, object? key = null) => null;
        public void Dispose() { }
    }

    // Returns a plain ChatResponse without invoking any registered tool.
    private sealed class FakePlanChatClient : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                new ChatResponse(
                    new ChatMessage(ChatRole.Assistant, string.Empty)));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    private sealed class FakeFormatPolicyProvider : IEpisodeFormatPolicyProvider
    {
        public int Reads { get; private set; }

        public Task<EpisodeFormatGuidance> GetCurrentAsync(
            EpisodeFormatGuidanceContext context,
            CancellationToken cancellationToken = default)
        {
            Reads++;
            return Task.FromResult(
                new EpisodeFormatGuidance(
                    PolicyVersion: "policy-v1",
                    TargetDurationMinutes: 20,
                    PacingGuidance: "Steady pace throughout.",
                    Rationale: "Default policy for testing."));
        }
    }
}
