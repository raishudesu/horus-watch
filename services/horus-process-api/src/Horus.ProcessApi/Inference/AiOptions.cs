using FluentValidation;
using Horus.BuildingBlocks.Validation;

namespace Horus.ProcessApi.Inference;

public sealed class AiOptions
{
    public const string Section = "AI";

    public string Provider { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "";
    public string ModelVersion { get; set; } = "";
    public int TimeoutSeconds { get; set; }
    public int MaxRetries { get; set; }

    /// <summary>Optional bearer token, for a model host behind an authenticating reverse proxy.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Runtime model reference, e.g. "qwen3:4b".</summary>
    public string ModelTag => $"{Model}:{ModelVersion}";
}

public sealed class AiOptionsValidator : AbstractValidator<AiOptions>
{
    public static readonly string[] SupportedProviders = ["ollama"];

    public AiOptionsValidator()
    {
        RuleFor(o => o.Provider).NotEmpty().Must(p => SupportedProviders.Contains(p))
            .WithMessage($"must be one of: {string.Join(", ", SupportedProviders)}");
        RuleFor(o => o.BaseUrl).MustBeAbsoluteHttpUrl();
        RuleFor(o => o.Model).Matches("^[a-z0-9._/-]+$").WithMessage("must be a lowercase model name, e.g. qwen3");
        RuleFor(o => o.ModelVersion).Matches("^[A-Za-z0-9._-]+$").WithMessage("must be a model tag, e.g. 4b");
        RuleFor(o => o.TimeoutSeconds).InclusiveBetween(1, 600);
        RuleFor(o => o.MaxRetries).InclusiveBetween(0, 5);
    }
}
