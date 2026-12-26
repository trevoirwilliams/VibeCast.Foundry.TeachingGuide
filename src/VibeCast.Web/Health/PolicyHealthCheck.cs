using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using VibeCast.Infrastructure.Data;

namespace VibeCast.Web.Health;

public sealed class PolicyHealthCheck(
    IDbContextFactory<VibeCastDbContext> factory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await factory.CreateDbContextAsync(cancellationToken);
        var defaults = await db.EpisodeFormatPolicies
            .AsNoTracking()
            .Where(p => p.IsActive && p.Tone == null &&
                p.AudienceKeyword == null && p.TargetDurationMinutes > 0)
            .Select(p => new { p.EffectiveFromUtc, p.EffectiveToUtc })
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        bool ready = defaults.Any(p => p.EffectiveFromUtc <= now &&
            (p.EffectiveToUtc == null || p.EffectiveToUtc >= now));
        return ready
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("No current default policy.");
    }
}
