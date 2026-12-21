using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;

namespace Horus.BuildingBlocks.Http;

public static class ResilienceExtensions
{
    /// <summary>
    /// Standard resilience pipeline (retry, circuit breaker, per-attempt and total timeouts) driven by configuration.
    /// Set <paramref name="retryUnsafeMethods"/> to false when POST/PUT/PATCH/DELETE calls are not safe to repeat.
    /// </summary>
    public static IHttpClientBuilder AddConfiguredResilience(
        this IHttpClientBuilder builder, Func<IServiceProvider, (int TimeoutSeconds, int MaxRetries)> settings, bool retryUnsafeMethods = true)
    {
        // The resilience pipeline owns timeouts; HttpClient's own 100s default must not cut it short.
        builder.ConfigureHttpClient(c => c.Timeout = Timeout.InfiniteTimeSpan);
        builder.AddStandardResilienceHandler().Configure((HttpStandardResilienceOptions o, IServiceProvider sp) =>
        {
            var (timeoutSeconds, maxRetries) = settings(sp);
            var attempt = TimeSpan.FromSeconds(timeoutSeconds);
            o.AttemptTimeout.Timeout = attempt;
            // Polly requires MaxRetryAttempts >= 1, so "0 retries" means "never handle".
            if (maxRetries > 0)
                o.Retry.MaxRetryAttempts = maxRetries;
            else
                o.Retry.ShouldHandle = _ => ValueTask.FromResult(false);
            if (!retryUnsafeMethods)
                o.Retry.DisableForUnsafeHttpMethods();
            o.Retry.ShouldRetryAfterHeader = true;
            // Room for every attempt plus backoff delays.
            o.TotalRequestTimeout.Timeout = attempt * (maxRetries + 1) + TimeSpan.FromSeconds(10 * maxRetries + 1);
            o.CircuitBreaker.SamplingDuration = attempt * 2;
        });
        return builder;
    }
}
