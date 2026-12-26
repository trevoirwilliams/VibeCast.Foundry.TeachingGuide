using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VibeCast.Application.Abstractions.Storage;
using VibeCast.Domain.Media;
using VibeCast.Infrastructure.Data;

namespace VibeCast.IntegrationTests;

internal sealed class VibeCastFactory : WebApplicationFactory<Program>
{
    public RecordingStorage Storage { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:vibecast",
            "Host=localhost;Database=vibecast;Username=test");
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Foundry:ProjectEndpoint"] = "https://chat.invalid/",
                ["Foundry:ChatModelDeployment"] = "test-chat",
                ["Foundry:ImageModelDeployment"] = "test-image",
                ["Foundry:ApiKey"] = "local-test-only",
                ["Speech:Endpoint"] = "https://speech.invalid/",
                ["Speech:ApiKey"] = "local-test-only",
                ["ContentUnderstanding:Endpoint"] = "https://documents.invalid/",
                ["ContentUnderstanding:ApiKey"] = "local-test-only",
                ["KnowledgeStorage:KnowledgeBaseName"] = "test-kb",
                ["KnowledgeStorage:KnowledgeSourceName"] = "test-source",
                ["KnowledgeStorage:ServiceUri"] = "https://storage.invalid/",
                ["KnowledgeStorage:SearchEndpoint"] = "https://search.invalid/",
                ["KnowledgeStorage:SourcePathField"] = "blob_url",
                ["OTEL_EXPORTER_OTLP_ENDPOINT"] = "",
                ["OpenTelemetry:OtlpEndpoint"] = ""
            }));

        builder.ConfigureTestServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.RemoveAll<IDbContextFactory<VibeCastDbContext>>();
            services.RemoveAll<DbContextOptions<VibeCastDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<VibeCastDbContext>>();
            services.AddSingleton(_ =>
            {
                var connection = new SqliteConnection("Data Source=:memory:");
                connection.Open();
                return connection;
            });
            services.AddDbContextFactory<VibeCastDbContext>((sp, options) =>
                options.UseSqlite(sp.GetRequiredService<SqliteConnection>()));

            services.RemoveAll<IBlobStorage>();
            services.AddSingleton<IBlobStorage>(Storage);

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestIdentity.Name;
                options.DefaultChallengeScheme = TestIdentity.Name;
            }).AddScheme<AuthenticationSchemeOptions, TestIdentity>(
                TestIdentity.Name, _ => { });
        });
    }

    public async Task<Guid> AddEvidenceAsync()
    {
        var factory = Services
            .GetRequiredService<IDbContextFactory<VibeCastDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        var asset = MediaAsset.Create(null, "owner", "control.txt",
            "private/control.txt", "text/plain", 7);
        asset.MarkValidated();
        asset.SetKnowledgeSource(true);
        db.MediaAssets.Add(asset);
        await db.SaveChangesAsync();
        return asset.Id;
    }
}

// This scheme exists only in the in-process test host.
internal sealed class TestIdentity(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(
        options, logger, encoder)
{
    public const string Name = "VibeCastTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string actor = Request.Headers["X-Test-Actor"].ToString();
        if (actor is not ("owner" or "guest"))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, actor)], Name);

        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity), Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

internal sealed class RecordingStorage : IBlobStorage
{
    public List<string> Reads { get; } = [];

    public Task<Stream> OpenReadAsync(string key, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Reads.Add(key);
        return Task.FromResult<Stream>(
            new MemoryStream("VCLOG17"u8.ToArray()));
    }

    public Task<StoredBlob> SaveAsync(Stream content, string ownerId, string name,
        string type, CancellationToken token) =>
        throw new NotSupportedException();

    public Task DeleteAsync(string key, CancellationToken token) =>
        throw new NotSupportedException();
}
