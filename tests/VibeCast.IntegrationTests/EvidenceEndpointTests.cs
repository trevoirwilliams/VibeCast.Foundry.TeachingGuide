using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace VibeCast.IntegrationTests;

[TestClass]
public sealed class EvidenceEndpointTests
{
    [TestMethod]
    public async Task EvidenceLink_RechecksTheSignedInOwner()
    {
        await using var factory = new VibeCastFactory();
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost")
            });
        var id = await factory.AddEvidenceAsync();
        string path = $"/media/{id:D}/content";

        using var anonymous = await client.GetAsync(path);
        Assert.AreEqual(HttpStatusCode.Unauthorized,
            anonymous.StatusCode);

        using var guest = await OpenAs(client, path, "guest");
        Assert.AreEqual(HttpStatusCode.NotFound, guest.StatusCode);
        Assert.IsEmpty(factory.Storage.Reads);

        using var owner = await OpenAs(client, path, "owner");
        Assert.AreEqual(HttpStatusCode.OK, owner.StatusCode);
        Assert.AreEqual("VCLOG17",
            await owner.Content.ReadAsStringAsync());
        Assert.AreEqual("private/control.txt",
            factory.Storage.Reads.Single());
        Assert.IsTrue(owner.Headers.CacheControl?.Private == true);
        Assert.IsTrue(owner.Headers.CacheControl?.NoStore == true);
        Assert.AreEqual("nosniff",
            owner.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.AreEqual("application/octet-stream",
            owner.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual("attachment",
            owner.Content.Headers.ContentDisposition?.DispositionType);
    }

    private static async Task<HttpResponseMessage> OpenAs(
        HttpClient client, string path, string actor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-Test-Actor", actor);
        return await client.SendAsync(request);
    }
}
