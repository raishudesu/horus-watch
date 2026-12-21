using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using FluentValidation;
using Horus.BuildingBlocks.Validation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Horus.BuildingBlocks.Hosting;

public static partial class HorusHostingExtensions
{
    public const string ReadyTag = "ready";

    /// <summary>Cross-cutting services shared by every HORUS .NET API. Feature types are scanned from <paramref name="featureAssembly"/>.</summary>
    public static WebApplicationBuilder AddHorusDefaults(this WebApplicationBuilder builder, Assembly featureAssembly)
    {
        builder.Services.AddSerilog((services, log) =>
        {
            log.ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext();
            // TraceId/SpanId come from Activity.Current on every event (W3C trace context).
            if (builder.Environment.IsDevelopment())
                log.WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {TraceId} {Message:lj}{NewLine}{Exception}");
            else
                log.WriteTo.Console(new RenderedCompactJsonFormatter());
        });

        builder.Services.AddMediatR(c =>
        {
            c.RegisterServicesFromAssembly(featureAssembly);
            c.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        builder.Services.AddValidatorsFromAssembly(featureAssembly, includeInternalTypes: true);

        builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
            c.ProblemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? c.HttpContext.TraceIdentifier);
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();
        builder.Services.AddSingleton(TimeProvider.System);
        return builder;
    }

    /// <summary>Exception handling and request logging middleware.</summary>
    public static WebApplication UseHorusDefaults(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseSerilogRequestLogging(o =>
        {
            o.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0} ms";
            o.GetLevel = (ctx, _, ex) =>
                ex is not null || ctx.Response.StatusCode >= 500 ? LogEventLevel.Error
                : ctx.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose
                : LogEventLevel.Information;
        });
        app.Lifetime.ApplicationStarted.Register(() => LogBrowserUrl(app));
        return app;
    }

    /// <summary>
    /// Logs the URL to open in a browser. Inside Docker the server only knows its container port (8080),
    /// so Hosting:PublicUrl (set by Compose from the published host port) wins when present.
    /// </summary>
    private static void LogBrowserUrl(WebApplication app)
    {
        var url = app.Configuration["Hosting:PublicUrl"] is { Length: > 0 } configured
            ? configured.TrimEnd('/')
            : app.Urls.Select(u => WildcardHost().Replace(u, "//localhost")).FirstOrDefault();
        if (url is null) return; // in-memory test server: nothing is listening

        var service = app.Environment.ApplicationName;
        if (app.Configuration.GetValue<bool>("ApiDocs:Enabled"))
            app.Logger.LogInformation("{Service} is up at {Url} (API docs: {Url}/api-docs)", service, url, url);
        else
            app.Logger.LogInformation("{Service} is up at {Url}", service, url);
    }

    [GeneratedRegex(@"//(\[::\]|0\.0\.0\.0|\+|\*)(?=[:/]|$)")]
    private static partial Regex WildcardHost();

    /// <summary>Discovered feature endpoints under /api/v1, health endpoints and, when ApiDocs:Enabled, OpenAPI + Scalar.</summary>
    public static WebApplication MapHorusEndpoints(this WebApplication app, Assembly featureAssembly)
    {
        Endpoints.EndpointRegistrationExtensions.MapDiscoveredEndpoints(app, featureAssembly);

        // Liveness: process is up. Readiness: checks tagged "ready" (critical dependencies).
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains(ReadyTag) }).AllowAnonymous();

        if (app.Configuration.GetValue<bool>("ApiDocs:Enabled"))
        {
            app.MapOpenApi().AllowAnonymous();
            app.MapScalarApiReference("/api-docs").AllowAnonymous();
        }
        return app;
    }
}
