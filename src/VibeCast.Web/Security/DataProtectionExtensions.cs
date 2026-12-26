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
