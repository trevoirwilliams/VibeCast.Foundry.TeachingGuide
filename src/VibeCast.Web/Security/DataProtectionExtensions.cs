using Azure.Core;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.DataProtection;
using VibeCast.Infrastructure.Options;

namespace VibeCast.Web.Security;

public static class DataProtectionExtensions
{
    private const string ContainerClientKey = "data-protection";

    public static void AddVibeCastDataProtection(
        this WebApplicationBuilder builder)
    {
        var options = builder.Configuration
            .GetSection(DataProtectionStorageOptions.SectionName)
            .Get<DataProtectionStorageOptions>()
            ?? new DataProtectionStorageOptions();
        ArgumentException.ThrowIfNullOrWhiteSpace(
            options.ApplicationName);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.BlobName);

        builder.Services.AddDataProtection()
            .SetApplicationName(options.ApplicationName)
            .PersistKeysToAzureBlobStorage(sp =>
            {
                var container = sp
                    .GetRequiredKeyedService<BlobContainerClient>(
                        ContainerClientKey);
                return container.GetBlobClient(options.BlobName);
            });
    }

    public static void AddHostedDataProtection(
        this WebApplicationBuilder builder,
        TokenCredential credential, Uri storageEndpoint)
    {
        var options = builder.Configuration
            .GetSection(DataProtectionStorageOptions.SectionName)
            .Get<DataProtectionStorageOptions>()
            ?? throw new InvalidOperationException(
                "Configure Data Protection.");
        ArgumentException.ThrowIfNullOrWhiteSpace(
            options.ApplicationName);

        var ring = new Uri(storageEndpoint,
            "vibecast-data-protection/keys.xml");
        if (ring.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(options.BlobUri, ring.AbsoluteUri,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Use the dedicated key ring blob without credentials.");
        }

        var key = new Uri(options.KeyVaultKeyIdentifier,
            UriKind.Absolute);
        if (key.Scheme != Uri.UriSchemeHttps ||
            !key.Host.EndsWith(".vault.azure.net",
                StringComparison.OrdinalIgnoreCase) ||
            !key.IsDefaultPort || key.UserInfo.Length > 0 ||
            key.AbsolutePath != "/keys/data-protection" ||
            key.Query.Length > 0 || key.Fragment.Length > 0)
        {
            throw new InvalidOperationException(
                "Supply the versionless data-protection key URI.");
        }

        builder.Services.AddDataProtection()
            .SetApplicationName(options.ApplicationName)
            .PersistKeysToAzureBlobStorage(ring, credential)
            .ProtectKeysWithAzureKeyVault(key, credential);
    }

    public static async Task EnsureDevelopmentContainersAsync(
        this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            return;
        }

        foreach (var name in new[] { "media", ContainerClientKey })
        {
            var container = app.Services
                .GetRequiredKeyedService<BlobContainerClient>(name);
            await container.CreateIfNotExistsAsync();
        }
    }
}
