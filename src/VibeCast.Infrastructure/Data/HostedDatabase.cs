using Azure.Core;
using Microsoft.Azure.PostgreSQL.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace VibeCast.Infrastructure.Data;

public static class HostedDatabase
{
    public static void AddHostedDatabase(
        this IServiceCollection services, string connectionString,
        TokenCredential credential)
    {
        var settings = new NpgsqlConnectionStringBuilder(
            connectionString);
        if (settings.SslMode != SslMode.VerifyFull ||
            !string.IsNullOrEmpty(settings.Password) ||
            !string.IsNullOrEmpty(settings.Passfile) ||
            !string.IsNullOrEmpty(settings.Username) ||
            string.IsNullOrWhiteSpace(settings.Host) ||
            settings.Database != "vibecast")
        {
            throw new InvalidOperationException(
                "Use the vibecast database and SSL Mode=VerifyFull. " +
                "The managed identity supplies the login.");
        }

        services.AddSingleton<NpgsqlDataSource>(_ =>
        {
            var source = new NpgsqlDataSourceBuilder(connectionString);
            source.UseEntraAuthentication(credential);
            return source.Build();
        });

        services.AddDbContextFactory<VibeCastDbContext>(
            (sp, options) => options.UseNpgsql(
                sp.GetRequiredService<NpgsqlDataSource>()));
    }
}
