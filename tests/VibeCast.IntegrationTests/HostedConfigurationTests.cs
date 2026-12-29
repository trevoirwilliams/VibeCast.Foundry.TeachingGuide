using Azure.AI.ContentUnderstanding;
using Azure.AI.OpenAI;
using Azure.AI.Speech.Transcription;
using Azure.Identity;
using Azure.Search.Documents.KnowledgeBases;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VibeCast.Infrastructure;
using VibeCast.Infrastructure.Authentication;
using VibeCast.Web.Security;

namespace VibeCast.IntegrationTests;

[TestClass]
public sealed class HostedConfigurationTests
{
    private const string IdKey = "AzureIdentity:ManagedIdentityClientId";
    private const string Identity = "11111111-1111-4111-8111-111111111111";
    private const string Database =
        "Host=pg.invalid;Database=vibecast;SSL Mode=VerifyFull";
    private const string Storage = "https://media.invalid/";
    private const string Ring = Storage + "vibecast-data-protection/keys.xml";
    private const string Versionless =
        "https://lab.vault.azure.net/keys/data-protection";

    private static WebApplicationBuilder Host(
        string environment = "Production")
    {
        var host = WebApplication.CreateSlimBuilder(
            new WebApplicationOptions { EnvironmentName = environment });
        host.Configuration.Sources.Clear();
        host.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                [IdKey] = Identity,
                ["ConnectionStrings:vibecast"] = Database,
                ["Foundry:ProjectEndpoint"] = "https://chat.invalid/",
                ["Foundry:ChatModelDeployment"] = "chat",
                ["Foundry:ImageModelDeployment"] = "art",
                ["Speech:Endpoint"] = "https://speech.invalid/",
                ["ContentUnderstanding:Endpoint"] = "https://docs.invalid/",
                ["KnowledgeStorage:SearchEndpoint"] = "https://search.invalid/",
                ["KnowledgeStorage:ServiceUri"] = "https://knowledge.invalid/",
                ["KnowledgeStorage:SourcePathField"] = "path",
                ["DataProtection:BlobUri"] = Ring,
                ["DataProtection:KeyVaultKeyIdentifier"] = Versionless
            });
        return host;
    }

    [TestMethod]
    public async Task HostedClientsResolveWithoutKeysOrProviderCalls()
    {
        var host = Host();
        var access = AzureAccess.ForHost(host.Environment, host.Configuration);
        Assert.IsInstanceOfType<ManagedIdentityCredential>(access.Credential);
        host.Services.AddVibeCastInfrastructure(host.Configuration, access);
        host.AddHostedDataProtection(access.Credential, new Uri(Storage));
        await using var app = host.Build();
        var services = app.Services;

        Assert.IsNotNull(services.GetRequiredService<AzureOpenAIClient>());
        Assert.IsNotNull(services.GetRequiredService<TranscriptionClient>());
        Assert.IsNotNull(services.GetRequiredService<ContentUnderstandingClient>());
        Assert.IsNotNull(services.GetRequiredService<KnowledgeBaseRetrievalClient>());
        var knowledge = services.GetRequiredService<BlobContainerClient>();
        Assert.AreEqual("vibecast-knowledge", knowledge.Name);
    }

    [TestMethod]
    [DataRow(IdKey, null)]
    [DataRow(IdKey, "id-vibecast")]
    [DataRow(IdKey, "00000000-0000-0000-0000-000000000000")]
    [DataRow("AZURE_CLIENT_SECRET", "unexpected-local-value")]
    public void BadIdentityDoesNotFallBackToADeveloper(
        string setting, string? value)
    {
        var host = Host();
        host.Configuration[setting] = value;
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            AzureAccess.ForHost(host.Environment, host.Configuration));
    }

    [TestMethod]
    public void UnconfiguredEnvironmentCannotInheritDevelopment()
    {
        var host = Host("Staging");
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            AzureAccess.ForHost(host.Environment, host.Configuration));
    }

    [TestMethod]
    [DataRow("Foundry:ApiKey", "local")]
    [DataRow("Foundry:ProjectEndpoint", "https://chat.invalid/api/projects/lab")]
    [DataRow("Speech:ApiKey", "local")]
    [DataRow("ContentUnderstanding:ApiKey", "local")]
    [DataRow("KnowledgeStorage:ServiceUri", "https://store.invalid/?sig=sample")]
    public async Task RejectsWrongEndpointOrLocalKey(
        string setting, string value)
    {
        var host = Host();
        host.Configuration[setting] = value;
        var access = AzureAccess.ForHost(host.Environment, host.Configuration);
        host.Services.AddVibeCastInfrastructure(host.Configuration, access);
        await using var app = host.Build();
        var validator = app.Services.GetRequiredService<IStartupValidator>();
        Assert.ThrowsExactly<OptionsValidationException>(validator.Validate);
    }

    [TestMethod]
    [DataRow(Database + ";Password=unused")]
    [DataRow(Database + ";Username=admin")]
    [DataRow("Host=pg.invalid;Database=vibecast;SSL Mode=Require")]
    public void HostedDatabaseRequiresTlsAndIdentity(string value)
    {
        var host = Host();
        host.Configuration["ConnectionStrings:vibecast"] = value;
        var access = AzureAccess.ForHost(host.Environment, host.Configuration);
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            host.Services.AddVibeCastInfrastructure(host.Configuration, access));
    }

    [TestMethod]
    [DataRow("DataProtection:BlobUri", Storage + "vibecast-media/keys.xml")]
    [DataRow("DataProtection:BlobUri", Ring + "?sig=sample")]
    [DataRow("DataProtection:KeyVaultKeyIdentifier", Versionless + "/old")]
    public void RefusesMisplacedRingOrVersionedKey(
        string setting, string value)
    {
        var host = Host();
        host.Configuration[setting] = value;
        var access = AzureAccess.ForHost(host.Environment, host.Configuration);
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            host.AddHostedDataProtection(access.Credential, new Uri(Storage)));
    }
}
