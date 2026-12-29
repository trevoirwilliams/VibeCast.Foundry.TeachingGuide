using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VibeCast.Application.Abstractions.Storage;
using VibeCast.Application.Common;
using VibeCast.Application.Media;
using VibeCast.Domain.Media;
using VibeCast.Infrastructure.Data;
using VibeCast.Infrastructure.Media;

namespace VibeCast.Application.Tests;

[TestClass]
public sealed partial class KnowledgeSourceTests
{
    [TestMethod]
    public async Task PromotionAndWithdrawal_LeaveTheOriginalAlone()
    {
        await using var fixture = await Fixture.OpenAsync();
        var id = fixture.Document.Id;
        var service = fixture.Service;

        Assert.IsEmpty(await service.ListKnowledgeSourcesAsync("owner"));
        await service.SetKnowledgeSourceAsync(id, true, "owner");
        Assert.AreEqual(id, (await service.ListKnowledgeSourcesAsync("owner")).Single().Id);
        Assert.IsEmpty(await service.ListKnowledgeSourcesAsync("other"));
        Assert.AreEqual("approved text", fixture.Storage.Copy);

        await service.SetKnowledgeSourceAsync(id, false, "owner");
        Assert.IsEmpty(await service.ListKnowledgeSourcesAsync("owner"));
        Assert.IsNull(fixture.Storage.Copy);
        Assert.IsTrue((await service.ListAsync("owner")).Any(a => a.Id == id && !a.IsKnowledgeSource));
        Assert.IsFalse(fixture.Storage.OriginalDeleted);
    }

    [TestMethod]
    public async Task ForeignOrUnsupportedAsset_NeverReachesStorage()
    {
        await using var fixture = await Fixture.OpenAsync();
        await Assert.ThrowsExactlyAsync<SafeApplicationException>(() =>
            fixture.Service.SetKnowledgeSourceAsync(fixture.Document.Id, true, "other"));
        await Assert.ThrowsExactlyAsync<SafeApplicationException>(() =>
            fixture.Service.SetKnowledgeSourceAsync(fixture.Image.Id, true, "owner"));
        Assert.AreEqual(0, fixture.Storage.Reads);
        Assert.IsNull(fixture.Storage.Copy);
    }

    [TestMethod]
    public async Task FailedCopy_LeavesDocumentUnapproved()
    {
        await using var fixture = await Fixture.OpenAsync();
        fixture.Storage.FailSave = true;
        await Assert.ThrowsExactlyAsync<SafeApplicationException>(() =>
            fixture.Service.SetKnowledgeSourceAsync(fixture.Document.Id, true, "owner"));
        Assert.IsEmpty(await fixture.Service.ListKnowledgeSourcesAsync("owner"));
    }

    [TestMethod]
    public async Task FailedApprovalWrite_RemovesTheNewCopy()
    {
        await using var fixture = await Fixture.OpenAsync();
        await using var db = fixture.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER refuse_approval BEFORE UPDATE OF IsKnowledgeSource ON MediaAssets
            BEGIN SELECT RAISE(ABORT, 'Approval unavailable'); END;
            """);

        await Assert.ThrowsExactlyAsync<DbUpdateException>(() =>
            fixture.Service.SetKnowledgeSourceAsync(fixture.Document.Id, true, "owner"));
        Assert.AreEqual(1, fixture.Storage.Reads);
        Assert.IsNull(fixture.Storage.Copy);
        Assert.IsFalse(fixture.Storage.OriginalDeleted);
        Assert.IsEmpty(await fixture.Service.ListKnowledgeSourcesAsync("owner"));
    }

    [TestMethod]
    public async Task FailedCleanup_DoesNotRestoreApproval()
    {
        await using var fixture = await Fixture.OpenAsync();
        var id = fixture.Document.Id;
        await fixture.Service.SetKnowledgeSourceAsync(id, true, "owner");
        fixture.Storage.FailDelete = true;
        await Assert.ThrowsExactlyAsync<SafeApplicationException>(() =>
            fixture.Service.SetKnowledgeSourceAsync(id, false, "owner"));
        Assert.IsEmpty(await fixture.Service.ListKnowledgeSourcesAsync("owner"));
        Assert.IsNotNull(fixture.Storage.Copy);
        fixture.Storage.FailDelete = false;
        await fixture.Service.SetKnowledgeSourceAsync(id, false, "owner");
        Assert.IsNull(fixture.Storage.Copy);
    }

    private sealed class Fixture : IDbContextFactory<VibeCastDbContext>, IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        public MemoryStorage Storage { get; } = new();
        public MediaAsset Document { get; } = Asset("control.txt", "text/plain");
        public MediaAsset Image { get; } = Asset("photo.png", "image/png");
        public EfMediaAssetService Service => new(this, Storage, Storage,
            new MediaUploadValidator(), new ArtworkAnalysisValidator(),
            NullLogger<EfMediaAssetService>.Instance);

        public static async Task<Fixture> OpenAsync()
        {
            var fixture = new Fixture();
            await fixture.connection.OpenAsync();
            await using var db = fixture.CreateDbContext();
            await db.Database.EnsureCreatedAsync();
            db.MediaAssets.AddRange(fixture.Document, fixture.Image);
            await db.SaveChangesAsync();
            return fixture;
        }

        private static MediaAsset Asset(string name, string type)
        {
            var asset = MediaAsset.Create(null, "owner", name, $"private/{name}", type, 13);
            asset.MarkValidated();
            return asset;
        }

        public VibeCastDbContext CreateDbContext() =>
            new(new DbContextOptionsBuilder<VibeCastDbContext>().UseSqlite(connection).Options);

        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }

    private sealed class MemoryStorage : IBlobStorage, IKnowledgeSourceStorage
    {
        public bool FailSave { get; set; }
        public bool FailDelete { get; set; }
        public bool OriginalDeleted { get; private set; }
        public string? Copy { get; private set; }
        public int Reads { get; private set; }

        public Task<Stream> OpenReadAsync(string storageKey, CancellationToken token)
        {
            Reads++;
            return Task.FromResult<Stream>(new MemoryStream("approved text"u8.ToArray()));
        }

        public Task<StoredBlob> SaveAsync(Stream content, string ownerId, string name,
            string type, CancellationToken token) => throw new NotSupportedException();

        public Task DeleteAsync(string storageKey, CancellationToken token)
        {
            OriginalDeleted = true;
            return Task.CompletedTask;
        }

        public async Task<StoredKnowledgeSource> SaveAsync(Guid id, string owner,
            string name, string type, Stream content, CancellationToken token)
        {
            if (FailSave) throw new SafeApplicationException("Copy failed.");
            using var reader = new StreamReader(content, leaveOpen: true);
            Copy = await reader.ReadToEndAsync(token);
            return new StoredKnowledgeSource(id.ToString("N"), new Uri($"https://storage.invalid/{id:N}.txt"));
        }

        public Uri GetUri(Guid id, string owner, string name) =>
            new($"https://storage.invalid/{id:N}.txt");

        public Task DeleteAsync(Guid id, string owner, string name, CancellationToken token)
        {
            if (FailDelete) throw new IOException("Cleanup failed.");
            Copy = null;
            return Task.CompletedTask;
        }
    }
}
