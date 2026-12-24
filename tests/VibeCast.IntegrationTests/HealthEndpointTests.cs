using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace VibeCast.IntegrationTests;

[TestClass]
public sealed class HealthEndpointTests
{
    [TestMethod]
    public async Task HealthEndpoint_ReturnsSuccess()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Foundry:ProjectEndpoint"] = "https://example.openai.azure.com/",
                        ["Foundry:ChatModelDeployment"] = "test-deployment",
                        ["Foundry:ImageModelDeployment"] = "test-image-deployment",
                        ["Speech:Endpoint"] = "https://speech.example.invalid/",
                        ["Speech:ApiKey"] = "local-test-only",
                        ["ContentUnderstanding:Endpoint"] = "https://documents.example.invalid/",
                        ["ContentUnderstanding:ApiKey"] = "local-test-only",
                        ["KnowledgeStorage:ServiceUri"] = "https://example.blob.core.windows.net/",
                        ["KnowledgeStorage:SearchEndpoint"] = "https://example.search.windows.net/",
                        ["KnowledgeStorage:SourcePathField"] = "blob_url"
                    });
                });
            });

        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");

        response.EnsureSuccessStatusCode();
    }
}
