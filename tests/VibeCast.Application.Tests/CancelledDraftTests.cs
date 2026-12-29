using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace VibeCast.Application.Tests;

public sealed partial class KnowledgeSourceTests
{
    [TestMethod]
    public async Task CancelledDraft_StopsBeforeRetrieval()
    {
        await using var fixture = await Fixture.OpenAsync();
        var id = fixture.Document.Id;
        await fixture.Service.SetKnowledgeSourceAsync(
            id, true, "owner");

        using var search = new SearchHandler(id);
        using var chat = new DraftClient();
        var writer = Writer(fixture, search, chat);
        using var caller = new CancellationTokenSource();
        caller.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => writer.GenerateAsync(
                new("Why is my audio buffer still in memory?", [id]),
                "owner", caller.Token));

        Assert.AreEqual(0, search.Calls);
        Assert.AreEqual(0, chat.Calls);
    }
}
