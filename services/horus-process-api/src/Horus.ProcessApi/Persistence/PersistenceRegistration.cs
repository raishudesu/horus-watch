using Dapper;
using FluentValidation;
using Horus.ProcessApi.Features.Investigations;
using Horus.BuildingBlocks.Hosting;
using Horus.BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Horus.ProcessApi.Persistence;

public sealed class DatabaseOptions
{
    public const string Section = "Database";

    /// <summary>Bound from ConnectionStrings:PostgreSQL.</summary>
    public string ConnectionString { get; set; } = "";

    /// <summary>Apply pending EF Core migrations at startup. Convenient for single-instance deployments.</summary>
    public bool MigrateOnStartup { get; set; }
}

public sealed class DatabaseOptionsValidator : AbstractValidator<DatabaseOptions>
{
    public DatabaseOptionsValidator() =>
        RuleFor(o => o.ConnectionString).NotEmpty().WithName("ConnectionStrings:PostgreSQL").WithMessage("ConnectionStrings:PostgreSQL is required");
}

public static class PersistenceRegistration
{
    public static WebApplicationBuilder AddPersistence(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatedOptions<DatabaseOptions, DatabaseOptionsValidator>(DatabaseOptions.Section)
            .Configure<IConfiguration>((o, config) => o.ConnectionString = config.GetConnectionString("PostgreSQL") ?? "");

        // One pooled data source shared by EF Core (writes) and Dapper (reads).
        builder.Services.AddSingleton(sp =>
            new NpgsqlDataSourceBuilder(sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString).Build());

        builder.Services.AddDbContext<HorusDbContext>((sp, o) => o
            .UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>(), npgsql => npgsql.EnableRetryOnFailure())
            .UseSnakeCaseNamingConvention());

        DefaultTypeMap.MatchNamesWithUnderscores = true;

        builder.Services.AddHealthChecks().AddDbContextCheck<HorusDbContext>("postgresql", tags: [HorusHostingExtensions.ReadyTag]);
        return builder;
    }

    public static async Task MigrateDatabaseIfEnabledAsync(this WebApplication app)
    {
        // Resolving options here validates them before touching the database.
        if (!app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value.MigrateOnStartup) return;

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HorusDbContext>();
        // EnableRetryOnFailure covers the database still starting up.
        await db.Database.MigrateAsync();
    }
}
