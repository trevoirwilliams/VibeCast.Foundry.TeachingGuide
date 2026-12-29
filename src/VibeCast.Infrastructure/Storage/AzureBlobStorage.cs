using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using VibeCast.Application.Abstractions.Storage;
using VibeCast.Application.Common;

namespace VibeCast.Infrastructure.Storage;

public sealed class AzureBlobStorage(
    BlobContainerClient container,
    ILogger<AzureBlobStorage> logger) : IBlobStorage
{
    public async Task<StoredBlob> SaveAsync(
        Stream content,
        string ownerId,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        var displayName = Path.GetFileName(
            originalFileName.Replace('\\', '/'));
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        var suffix = Path.GetExtension(displayName).ToLowerInvariant();
        var ownerKey = OwnerPath.BuildOwnerKey(ownerId);
        var file = $"{Guid.NewGuid():N}{suffix}";
        var key = $"owners/{ownerKey}/media/{file}";
        var blob = container.GetBlobClient(key);

        var options = new BlobUploadOptions
        {
            Conditions = new BlobRequestConditions
            {
                IfNoneMatch = ETag.All
            },
            HttpHeaders = new BlobHttpHeaders
            {
                ContentType = contentType
            },
            Metadata = new Dictionary<string, string>
            {
                ["ownerKey"] = ownerKey,
                ["storagePurpose"] = "media"
            }
        };

        try
        {
            var written = await blob.UploadAsync(
                content, options, cancellationToken);
            try
            {
                var version = new BlobRequestConditions
                {
                    IfMatch = written.Value.ETag
                };
                var properties = await blob.GetPropertiesAsync(
                    version, cancellationToken);
                return new StoredBlob(key, displayName, contentType,
                    properties.Value.ContentLength);
            }
            catch
            {
                await RemoveUnconfirmedUploadAsync(
                    blob, written.Value.ETag);
                throw;
            }
        }
        catch (RequestFailedException error)
        {
            throw StorageFailure("store", error);
        }
    }

    private async Task RemoveUnconfirmedUploadAsync(
        BlobClient blob, ETag version)
    {
        using var cleanup = new CancellationTokenSource(
            TimeSpan.FromSeconds(10));
        try
        {
            await blob.DeleteIfExistsAsync(
                conditions: new BlobRequestConditions
                {
                    IfMatch = version
                },
                cancellationToken: cleanup.Token);
        }
        catch (Exception error)
        {
            // Preserve the original error. Reconcile orphans separately.
            logger.LogWarning(
                "Media cleanup failed with {ErrorType}.",
                error.GetType().Name);
        }
    }

    public async Task<Stream> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var blob = container.GetBlobClient(storageKey);
            return await blob.OpenReadAsync(
                new BlobOpenReadOptions(allowModifications: false),
                cancellationToken);
        }
        catch (RequestFailedException error)
        {
            throw StorageFailure("open", error);
        }
    }

    public async Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var blob = container.GetBlobClient(storageKey);
            var result = await blob.DeleteIfExistsAsync(
                DeleteSnapshotsOption.IncludeSnapshots,
                cancellationToken: cancellationToken);
            if (result.Value)
            {
                logger.LogInformation("Deleted the media blob.");
            }
            else
            {
                logger.LogInformation("Media blob was already absent.");
            }
        }
        catch (RequestFailedException error)
        {
            throw StorageFailure("delete", error);
        }
    }

    private SafeApplicationException StorageFailure(
        string operation, RequestFailedException error)
    {
        logger.LogError("Media {Operation} failed with HTTP {Status}.",
            operation, error.Status);
        return new SafeApplicationException(
            $"VibeCast could not {operation} the media file.", error);
    }
}
