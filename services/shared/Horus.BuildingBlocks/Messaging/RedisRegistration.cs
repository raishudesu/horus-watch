using FluentValidation;
using Horus.BuildingBlocks.Validation;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Horus.BuildingBlocks.Messaging;

public sealed class RedisOptions
{
    public const string Section = "Redis";

    /// <summary>Bound from ConnectionStrings:Redis, e.g. "horus-redis:6379".</summary>
    public string ConnectionString { get; set; } = "";
}

public sealed class RedisOptionsValidator : AbstractValidator<RedisOptions>
{
    public RedisOptionsValidator() =>
        RuleFor(o => o.ConnectionString).NotEmpty().WithName("ConnectionStrings:Redis").WithMessage("ConnectionStrings:Redis is required");
}

/// <summary>Redis pub/sub between PAPI (publisher) and XAPI (subscriber) via <see cref="IEventPublisher"/> / <see cref="IEventStream"/>. Nothing is stored in Redis.</summary>
public static class RedisRegistration
{
    /// <summary>PAPI publishes <c>{"id":…,"status":…}</c> here when an investigation leaves Pending.</summary>
    public const string InvestigationSettledChannel = "horus:investigations:settled";

    /// <summary>PAPI publishes model download progress here while it pulls a model.</summary>
    public const string ModelDownloadChannel = "horus:models:download";

    public static WebApplicationBuilder AddRedis(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatedOptions<RedisOptions, RedisOptionsValidator>(RedisOptions.Section)
            .Configure<IConfiguration>((o, config) => o.ConnectionString = config.GetConnectionString("Redis") ?? "");

        // Connects on first use and keeps reconnecting, so a Redis outage never stops the service from starting.
        builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var options = ConfigurationOptions.Parse(sp.GetRequiredService<IOptions<RedisOptions>>().Value.ConnectionString);
            options.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(options);
        });
        builder.Services.AddSingleton<RedisEvents>();
        builder.Services.AddSingleton<IEventPublisher>(sp => sp.GetRequiredService<RedisEvents>());
        builder.Services.AddSingleton<IEventStream>(sp => sp.GetRequiredService<RedisEvents>());
        return builder;
    }
}
