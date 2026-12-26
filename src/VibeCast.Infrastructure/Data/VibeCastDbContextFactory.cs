using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace VibeCast.Infrastructure.Data;

public sealed class VibeCastDbContextFactory
    : IDesignTimeDbContextFactory<VibeCastDbContext>
{
    public VibeCastDbContext CreateDbContext(string[] args)
    {
        string? connectionString = Environment.GetEnvironmentVariable(
            "ConnectionStrings__vibecast");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set ConnectionStrings__vibecast for EF Core.");
        }

        DbContextOptions<VibeCastDbContext> options =
            new DbContextOptionsBuilder<VibeCastDbContext>()
                .UseNpgsql(connectionString)
                .Options;

        return new VibeCastDbContext(options);
    }
}
