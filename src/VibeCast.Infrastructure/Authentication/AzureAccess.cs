using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace VibeCast.Infrastructure.Authentication;

public sealed class AzureAccess
{
    private AzureAccess(TokenCredential credential, bool hosted)
    {
        Credential = credential;
        Hosted = hosted;
    }

    public TokenCredential Credential { get; }
    public bool Hosted { get; }

    public static AzureAccess ForHost(
        IHostEnvironment environment, IConfiguration settings)
    {
        if (environment.IsDevelopment() ||
            environment.IsEnvironment("Testing"))
        {
            return new AzureAccess(new DefaultAzureCredential(), false);
        }

        if (!environment.IsProduction())
        {
            throw new InvalidOperationException(
                "Configure an explicit identity for this environment.");
        }

        string? clientId = settings["AzureIdentity:ManagedIdentityClientId"];
        if (!Guid.TryParse(clientId, out Guid id) || id == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Supply the managed identity client ID.");
        }

        if (!string.IsNullOrWhiteSpace(settings["AZURE_CLIENT_SECRET"]))
        {
            throw new InvalidOperationException(
                "Remove the client secret from the hosted application.");
        }

        var identity = ManagedIdentityId.FromUserAssignedClientId(
            id.ToString("D"));
        return new AzureAccess(
            new ManagedIdentityCredential(identity), true);
    }

    public bool HasExpectedKey(string? apiKey) =>
        Hosted
            ? string.IsNullOrEmpty(apiKey)
            : !string.IsNullOrWhiteSpace(apiKey);

    public static bool IsResourceEndpoint(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        uri.AbsolutePath == "/" &&
        uri.UserInfo.Length == 0 &&
        uri.Query.Length == 0 &&
        uri.Fragment.Length == 0;
}
