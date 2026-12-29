using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VibeCast.Infrastructure.AI;
using VibeCast.Application.Media;
using VibeCast.Infrastructure;
using VibeCast.Infrastructure.Data;
using VibeCast.Web;
using VibeCast.Web.Components;
using VibeCast.Web.Telemetry;
using VibeCast.Web.Security;
using VibeCast.Web.Health;
using VibeCast.Infrastructure.Authentication;
using Azure.Storage.Blobs;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options =>
{
    options.IncludeScopes = true;
    options.SingleLine = true;
    options.TimestampFormat = "HH:mm:ss ";
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddRazorPages();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = IdentityConstants.ApplicationScheme;
    options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
})
.AddIdentityCookies();

builder.Services.AddAuthorizationBuilder();
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequiredLength = 10;
    options.Password.RequireNonAlphanumeric = true;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<VibeCastDbContext>()
.AddSignInManager()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    if (builder.Environment.IsProduction())
    {
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    }
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/access-denied";
});

var access = AzureAccess.ForHost(
    builder.Environment, builder.Configuration);
builder.Services.AddVibeCastInfrastructure(
    builder.Configuration, access);
builder.AddServiceDefaults(
    VibeCastTelemetry.ActivitySourceName,
    VibeCastAiTelemetry.SourceName,
    access.Hosted ? access.Credential : null);

if (builder.Environment.IsDevelopment())
{
    builder.AddKeyedAzureBlobContainerClient("media");
    builder.AddKeyedAzureBlobContainerClient("data-protection");
    builder.AddVibeCastDataProtection();
}
else if (access.Hosted)
{
    string? media = builder.Configuration["MediaStorage:ServiceUri"];
    if (!AzureAccess.IsResourceEndpoint(media))
    {
        throw new InvalidOperationException(
            "Configure the media account endpoint.");
    }

    var blobs = new BlobServiceClient(
        new Uri(media!), access.Credential);
    builder.Services.AddKeyedSingleton(
        "media", blobs.GetBlobContainerClient("vibecast-media"));
    builder.AddHostedDataProtection(access.Credential, blobs.Uri);
    builder.Services.AddAntiforgery(options =>
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always);
    builder.Services.AddHealthChecks()
        .AddCheck<PolicyHealthCheck>("policy",
            timeout: TimeSpan.FromSeconds(5));
}

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    await app.EnsureDevelopmentContainersAsync();

    await using var scope = app.Services.CreateAsyncScope();
    var factory = scope.ServiceProvider
        .GetRequiredService<IDbContextFactory<VibeCastDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.MigrateAsync();
    await SeedData.InitializeAsync(scope.ServiceProvider);
}

if (!app.Environment.IsDevelopment() ||
    !string.IsNullOrEmpty(app.Configuration["HTTPS_PORTS"]))
{
    // Ingress terminates TLS. Internal HTTP probes need a real status.
    app.UseWhen(ctx => ctx.Request.Path != "/health" &&
        ctx.Request.Path != "/alive",
        branch => branch.UseHttpsRedirection());
}
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapDefaultEndpoints();
app.MapRazorPages();
app.MapGet("/media/{mediaAssetId:guid}/content",
    async (
        Guid mediaAssetId,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IMediaAssetService mediaAssetService,
        CancellationToken cancellationToken) =>
    {
        string? ownerId =
            user.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Results.Unauthorized();
        }

        MediaContent? media = await mediaAssetService.OpenMediaAsync(
            mediaAssetId,
            ownerId,
            cancellationToken);

        if (media is null)
        {
            return Results.NotFound();
        }

        httpContext.Response.Headers.CacheControl =
            "private, no-store";

        httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";

        bool inline = media.ContentType.ToLowerInvariant() is
            "image/png" or "image/jpeg" or
            "audio/wav" or "audio/mpeg" or "audio/mp4" or "video/mp4";

        return Results.Stream(
            media.Content,
            contentType: inline ? media.ContentType : "application/octet-stream",
            fileDownloadName: inline ? null : media.OriginalFileName,
            enableRangeProcessing: true);
    }).RequireAuthorization();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program;
