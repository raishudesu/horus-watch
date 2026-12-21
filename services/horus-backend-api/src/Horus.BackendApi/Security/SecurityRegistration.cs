using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using FluentValidation;
using Horus.BuildingBlocks.Validation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Horus.BackendApi.Security;

/// <summary>
/// One operator account from configuration. XAPI issues and validates its own HS256 tokens.
/// shortcut: single shared account; move to per-user accounts or an identity provider before more than one person uses HORUS.
/// </summary>
public sealed class AuthOptions
{
    public const string Section = "Auth";

    /// <summary>False turns sign-in off: every endpoint is open. Only for local or trusted networks.</summary>
    public bool Enabled { get; set; } = true;

    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    /// <summary>HMAC key for signing tokens. Rotating it signs everyone out.</summary>
    public string SigningKey { get; set; } = "";
    public int TokenLifetimeMinutes { get; set; } = 480;
}

public sealed class AuthOptionsValidator : AbstractValidator<AuthOptions>
{
    public AuthOptionsValidator()
    {
        When(o => o.Enabled, () =>
        {
            RuleFor(o => o.Username).NotEmpty();
            RuleFor(o => o.Password).MinimumLength(12);
            // HS256 needs at least 256 bits of key.
            RuleFor(o => o.SigningKey).Must(k => Encoding.UTF8.GetByteCount(k) >= 32).WithMessage("must be at least 32 bytes.");
            RuleFor(o => o.TokenLifetimeMinutes).InclusiveBetween(5, 1440);
        });
    }
}

public static class SecurityRegistration
{
    public const string LoginPolicy = "login";
    public const string SubmitPolicy = "submit";
    internal const string Issuer = "horus-backend-api";
    internal const string Audience = "horus-web-app";

    /// <summary>JWT bearer on every endpoint unless it opts out with AllowAnonymous, plus rate limits.</summary>
    public static WebApplicationBuilder AddSecurity(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatedOptions<AuthOptions, AuthOptionsValidator>(AuthOptions.Section);
        builder.Services.AddSingleton<TokenIssuer>();

        var authEnabled = builder.Configuration.GetValue($"{AuthOptions.Section}:{nameof(AuthOptions.Enabled)}", true);
        builder.Services.AddAuthorization();
        if (!authEnabled)
        {
            builder.Services.AddAuthentication();
            AddRateLimits(builder);
            return builder;
        }

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>>((jwt, auth) =>
            {
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = Issuer,
                    ValidAudience = Audience,
                    IssuerSigningKey = SigningKey(auth.Value),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        AddRateLimits(builder);
        return builder;
    }

    private static void AddRateLimits(WebApplicationBuilder builder)
    {
        var loginPerMinute = builder.Configuration.GetValue("RateLimits:LoginPerMinute", 5);
        var submitPerMinute = builder.Configuration.GetValue("RateLimits:SubmitPerMinute", 10);
        builder.Services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Login by client IP: slows password guessing.
            o.AddPolicy(LoginPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => Window(loginPerMinute)));
            // Submissions by user: each one queues a model run.
            o.AddPolicy(SubmitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => Window(submitPerMinute)));
            o.OnRejected = (ctx, ct) =>
            {
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    ctx.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                return ctx.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = ctx.HttpContext,
                    ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Title = "Too many requests. Try again in a minute." },
                });
            };
        });
    }

    /// <summary>Call after UseCors so preflight requests are answered before authorization.</summary>
    public static WebApplication UseSecurity(this WebApplication app)
    {
        // Read configuration, not IOptions: resolving options here would run their validation before startup's own check.
        if (!app.Configuration.GetValue($"{AuthOptions.Section}:{nameof(AuthOptions.Enabled)}", true))
            app.Logger.LogWarning("Authentication is DISABLED (Auth:Enabled=false): every endpoint is open to anyone who can reach XAPI");
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        return app;
    }

    internal static SymmetricSecurityKey SigningKey(AuthOptions o) => new(Encoding.UTF8.GetBytes(o.SigningKey));

    private static FixedWindowRateLimiterOptions Window(int permits) =>
        new() { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 };
}

/// <summary>Checks the operator credentials and signs access tokens.</summary>
public sealed class TokenIssuer(IOptions<AuthOptions> options, TimeProvider clock)
{
    private readonly JsonWebTokenHandler _handler = new();

    /// <returns>Null when the credentials do not match.</returns>
    public (string Token, DateTimeOffset ExpiresAt)? TryIssue(string username, string password)
    {
        var o = options.Value;
        // Non-short-circuit & and fixed-time compares: timing does not reveal which part was wrong.
        if (!(SameSecret(username, o.Username) & SameSecret(password, o.Password)))
            return null;

        var now = clock.GetUtcNow();
        var expiresAt = now.AddMinutes(o.TokenLifetimeMinutes);
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = SecurityRegistration.Issuer,
            Audience = SecurityRegistration.Audience,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, o.Username)]),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(SecurityRegistration.SigningKey(o), SecurityAlgorithms.HmacSha256),
        });
        return (token, expiresAt);
    }

    // Hashing first gives equal-length inputs, so FixedTimeEquals does not leak the length either.
    private static bool SameSecret(string given, string expected) =>
        System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(given)),
            System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}
