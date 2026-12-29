var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume();
var database = postgres.AddDatabase("vibecast");

var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator(emulator => emulator
        .WithDataVolume()
        .WithBlobPort(10000)
        .WithQueuePort(10001)
        .WithTablePort(10002));

var media = storage.AddBlobContainer(
    "media", "vibecast-media");
var keys = storage.AddBlobContainer(
    "data-protection", "vibecast-data-protection");

var web = builder.AddDockerfile("vibecast-web", "..")
    .WithHttpEndpoint(port: 8080, targetPort: 8080, name: "http")
    .WithHttpHealthCheck("/health")
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithOtlpExporter()
    .WithReference(database)
    .WithReference(media)
    .WithReference(keys)
    .WaitFor(database)
    .WaitFor(storage);

var useAzure = bool.TryParse(builder.Configuration["UseAzure"],
    out var enabled) && enabled;

void Supply(string setting, string parameter, string localValue,
    bool secret = false)
{
    if (useAzure)
    {
        var value = builder.AddParameter(parameter, secret: secret);
        web.WithEnvironment(setting, value);
    }
    else
    {
        web.WithEnvironment(setting, localValue);
    }
}

// Reserved .invalid names let us check local persistence without
// connecting the container to an Azure subscription.
Supply("Foundry__ProjectEndpoint", "foundry-project-endpoint",
    "https://chat.invalid/");
Supply("Foundry__ChatModelDeployment", "foundry-chat-model-deployment",
    "offline-chat");
Supply("Foundry__ImageModelDeployment", "foundry-image-model-deployment",
    "offline-image");
Supply("Foundry__ApiKey", "foundry-api-key", "offline", secret: true);
Supply("Speech__Endpoint", "speech-endpoint", "https://speech.invalid/");
Supply("Speech__ApiKey", "speech-api-key", "offline", secret: true);
Supply("ContentUnderstanding__Endpoint",
    "content-understanding-endpoint", "https://documents.invalid/");
Supply("ContentUnderstanding__ApiKey",
    "content-understanding-api-key", "offline", secret: true);
Supply("KnowledgeStorage__ServiceUri",
    "knowledge-storage-service-uri", "https://storage.invalid/");
Supply("KnowledgeStorage__ContainerName",
    "knowledge-container-name", "vibecast-knowledge");
Supply("KnowledgeStorage__SearchEndpoint",
    "knowledge-search-endpoint", "https://search.invalid/");
Supply("KnowledgeStorage__KnowledgeBaseName",
    "knowledge-base-name", "offline-kb");
Supply("KnowledgeStorage__KnowledgeSourceName",
    "knowledge-source-name", "offline-source");
Supply("KnowledgeStorage__SourcePathField",
    "knowledge-source-path-field", "offline_path");

if (useAzure)
{
    web.WithEnvironment("AZURE_TENANT_ID",
            builder.AddParameter("azure-tenant-id"))
        .WithEnvironment("AZURE_CLIENT_ID",
            builder.AddParameter("azure-client-id"))
        .WithEnvironment("AZURE_CLIENT_SECRET",
            builder.AddParameter("azure-client-secret", secret: true));
}

builder.Build().Run();
