using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VibeCast.Infrastructure.Options;
using VibeCast.Infrastructure.Storage;

namespace VibeCast.Application.Tests;

[TestClass]
public sealed class LocalBlobStorageTests
{
    [TestMethod]
    public async Task OpenReadAsync_RejectsSiblingPrefixPathTraversal()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), $"vibecast-storage-{Guid.NewGuid():N}");
        var rootDirectory = Path.Combine(baseDirectory, "root");
        var siblingDirectory = Path.Combine(baseDirectory, "root2");

        Directory.CreateDirectory(rootDirectory);
        Directory.CreateDirectory(siblingDirectory);

        var siblingFilePath = Path.Combine(siblingDirectory, "malicious.txt");
        await File.WriteAllTextAsync(siblingFilePath, "outside root");

        var storage = new LocalBlobStorage(Options.Create(new BlobStorageOptions
        {
            RootPath = rootDirectory
        }));

        var traversalKey = $"..{Path.DirectorySeparatorChar}root2{Path.DirectorySeparatorChar}malicious.txt";

        try
        {
            await storage.OpenReadAsync(traversalKey);
            Assert.Fail("Expected the storage root check to reject sibling-prefix traversal.");
        }
        catch (InvalidOperationException exception)
        {
            StringAssert.Contains(exception.Message, "outside the configured storage root");
        }
        finally
        {
            if (Directory.Exists(baseDirectory))
            {
                Directory.Delete(baseDirectory, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task SaveAsync_RemovesPartialFileAfterCopyFails()
    {
        var root = Path.Combine(Path.GetTempPath(), $"vibecast-storage-{Guid.NewGuid():N}");
        var storage = new LocalBlobStorage(Options.Create(new BlobStorageOptions
        {
            RootPath = root
        }));
        await using var content = new FailingCopyStream();

        try
        {
            await Assert.ThrowsExactlyAsync<IOException>(
                () => storage.SaveAsync(content, "owner", "artwork.png", "image/png"));

            Assert.AreEqual(0, Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private sealed class FailingCopyStream : MemoryStream
    {
        public override async Task CopyToAsync(
            Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            await destination.WriteAsync(new byte[] { 0x89, 0x50 }, cancellationToken);
            throw new IOException("Simulated upload interruption.");
        }
    }
}
