using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using VibeCast.Application.Media;
using VibeCast.Infrastructure;
using VibeCast.Infrastructure.Data;
using VibeCast.Web;
using VibeCast.Web.Components;
using VibeCast.Web.Telemetry;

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
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/access-denied";
});

builder.Services.AddVibeCastInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks();

var otlpEndpoint = builder.Configuration["OpenTelemetry:OtlpEndpoint"];
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(
        serviceName: VibeCastTelemetry.ServiceName,
        serviceVersion: typeof(Program).Assembly.GetName().Version?.ToString() ?? "1.0.0"))
    .WithTracing(tracing =>
    {
        tracing
            .AddSource(VibeCastTelemetry.ActivitySourceName)
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation();

        if (Uri.TryCreate(otlpEndpoint, UriKind.Absolute, out var endpoint))
        {
            tracing.AddOtlpExporter(options => options.Endpoint = endpoint);
        }
    })
    .WithMetrics(metrics =>
    {
        metrics
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation();

        if (Uri.TryCreate(otlpEndpoint, UriKind.Absolute, out var endpoint))
        {
            metrics.AddOtlpExporter(options => options.Endpoint = endpoint);
        }
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(
    builder.Configuration.GetConnectionString("VibeCast")?.Replace("Data Source=", string.Empty, StringComparison.OrdinalIgnoreCase)
        ?? ".vibecast/vibecast.db"))!);

await using (var scope = app.Services.CreateAsyncScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<VibeCastDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.MigrateAsync();

    if (app.Environment.IsDevelopment())
    {
        await SeedData.InitializeAsync(scope.ServiceProvider);
    }
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapHealthChecks("/health");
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
            "image/png" or "image/jpeg" or "image/webp" or "image/gif" or
            "audio/wav" or "audio/mpeg" or "audio/mp4";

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
