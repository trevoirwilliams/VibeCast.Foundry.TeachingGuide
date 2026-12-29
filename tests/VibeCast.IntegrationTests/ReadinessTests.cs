using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VibeCast.Domain.Episodes;
using VibeCast.Infrastructure.Data;
using VibeCast.Web.Health;

namespace VibeCast.IntegrationTests;

[TestClass]
public sealed class ReadinessTests
{
    [TestMethod]
    public async Task PolicyTableFailure_DoesNotFailTheLivenessProbe()
    {
        await using var original = new VibeCastFactory();
        await using var host = original.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddHealthChecks().AddCheck<PolicyHealthCheck>(
                    "policy", timeout: TimeSpan.FromSeconds(5))));
        using var client = host.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("http://localhost")
            });

        // A fresh SQLite connection has no tables.
        await ExpectProbe(client, "/alive", HttpStatusCode.OK);
        await ExpectProbe(client, "/health",
            HttpStatusCode.ServiceUnavailable);

        var factory = host.Services
            .GetRequiredService<IDbContextFactory<VibeCastDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        var now = DateTimeOffset.UtcNow;
        db.EpisodeFormatPolicies.AddRange(
            Policy("expired", now.AddDays(-2), now.AddDays(-1)),
            Policy("future", now.AddDays(1)),
            Policy("special", now.AddDays(-1), tone: "Friendly"));
        await db.SaveChangesAsync();

        await ExpectProbe(client, "/health",
            HttpStatusCode.ServiceUnavailable);
        await ExpectProbe(client, "/alive", HttpStatusCode.OK);

        db.EpisodeFormatPolicies.Add(
            Policy("active", now.AddHours(-1)));
        await db.SaveChangesAsync();
        await ExpectProbe(client, "/health", HttpStatusCode.OK);
    }

    private static EpisodeFormatPolicy Policy(
        string version, DateTimeOffset start,
        DateTimeOffset? end = null, string? tone = null) =>
        EpisodeFormatPolicy.Create(version, tone, null, 20,
            "Allow time for questions.", "Keep the Q&A.", 0,
            start, end);

    private static async Task ExpectProbe(
        HttpClient client, string path, HttpStatusCode expected)
    {
        using var response = await client.GetAsync(path);
        Assert.AreEqual(expected, response.StatusCode, path);
        var body = await response.Content.ReadAsStringAsync();
        Assert.IsTrue(body is "Healthy" or "Unhealthy",
            "The public response should contain only the status.");
    }
}
