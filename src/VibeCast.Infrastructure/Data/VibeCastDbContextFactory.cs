using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace VibeCast.Infrastructure.Data;

public sealed class VibeCastDbContextFactory : IDesignTimeDbContextFactory<VibeCastDbContext>
{
    public VibeCastDbContext CreateDbContext(string[] args)
    {
        string connectionString = args.FirstOrDefault()
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__vibecast")
            ?? throw new InvalidOperationException(
                "Set ConnectionStrings__vibecast or pass a connection string after --.");

        DbContextOptions<VibeCastDbContext> options =
            new DbContextOptionsBuilder<VibeCastDbContext>()
                .UseNpgsql(connectionString)
                .Options;

        return new VibeCastDbContext(options);
    }
}
