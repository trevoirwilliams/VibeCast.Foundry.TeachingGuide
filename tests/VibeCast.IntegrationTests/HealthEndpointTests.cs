using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace VibeCast.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class HealthEndpointTests
{
    private const string ConnectionKey = "ConnectionStrings__VibeCast";
    private string? _previousConnection;

    [TestInitialize]
    public void ConfigureConnectionBeforeHostCreation()
    {
        _previousConnection = Environment.GetEnvironmentVariable(ConnectionKey);
        Environment.SetEnvironmentVariable(ConnectionKey,
            "Host=localhost;Database=vibecast_test_not_used;Username=postgres");
    }

    [TestCleanup]
    public void RestoreConnection()
    {
        Environment.SetEnvironmentVariable(ConnectionKey, _previousConnection);
    }

    [TestMethod]
    public async Task HealthEndpoint_ReturnsSuccess()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Foundry:ProjectEndpoint"] = "https://example.openai.azure.com/",
                        ["Foundry:ChatModelDeployment"] = "test-chat-deployment",
                        ["Foundry:ImageModelDeployment"] = "test-image-deployment",
                        ["Speech:Endpoint"] = "https://example.speech.azure.com/",
                        ["Speech:ApiKey"] = "test-speech-key",
                        ["ContentUnderstanding:Endpoint"] = "https://example.services.ai.azure.com/",
                        ["ContentUnderstanding:ApiKey"] = "test-content-understanding-key",
                        ["KnowledgeStorage:ServiceUri"] = "https://example.blob.core.windows.net/",
                        ["KnowledgeStorage:SearchEndpoint"] = "https://example.search.windows.net/"
                    });
                });
            });

        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");

        response.EnsureSuccessStatusCode();
    }
}
