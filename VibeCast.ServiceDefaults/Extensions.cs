using Azure.Core;
using Azure.Monitor.OpenTelemetry.Exporter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Http.Resilience;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

public static class Extensions
{
    public static TBuilder AddServiceDefaults<TBuilder>(
        this TBuilder builder, string appSource, string aiSource,
        TokenCredential? monitorCredential = null)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler(options =>
                options.Retry.DisableForUnsafeHttpMethods());
            http.AddServiceDiscovery();
        });

        builder.Logging.AddOpenTelemetry(options =>
        {
            options.IncludeFormattedMessage = false;
            options.IncludeScopes = false;
        });

        var telemetry = builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics
                .AddMeter(aiSource)
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation())
            .WithTracing(traces => traces
                .AddSource(appSource, aiSource)
                .AddAspNetCoreInstrumentation(options =>
                    options.Filter = context =>
                        context.Request.Path != "/health" &&
                        context.Request.Path != "/alive")
                .AddHttpClientInstrumentation());

        var endpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        if (monitorCredential is not null)
        {
            string? insights = builder.Configuration[
                "APPLICATIONINSIGHTS_CONNECTION_STRING"];
            ArgumentException.ThrowIfNullOrWhiteSpace(insights);
            telemetry.UseAzureMonitorExporter(options =>
            {
                options.ConnectionString = insights;
                options.Credential = monitorCredential;
                options.DisableOfflineStorage = true;
            });
        }
        else if (!string.IsNullOrWhiteSpace(endpoint))
        {
            telemetry.UseOtlpExporter();
        }
        else if (Uri.TryCreate(builder.Configuration["OpenTelemetry:OtlpEndpoint"],
                     UriKind.Absolute, out var existing))
        {
            telemetry.WithTracing(t => t.AddOtlpExporter(o => o.Endpoint = existing))
                     .WithMetrics(m => m.AddOtlpExporter(o => o.Endpoint = existing));
        }

        return builder;
    }

    public static void MapDefaultEndpoints(this WebApplication app)
    {
        app.MapHealthChecks("/health");
        app.MapHealthChecks("/alive", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("live")
        });
    }
}
