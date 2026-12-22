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

    /// <summary>Memory the model runtime may use, in Docker notation ("8g", "512m"). Caps the model suggestion. Optional.</summary>
    public string? MemoryLimit { get; set; }

    /// <summary>Default model reference, e.g. "qwen3:4b", used until an operator picks another one.</summary>
    public string ModelTag => $"{Model}:{ModelVersion}";

    /// <returns>Null when unset or not in Docker's byte notation.</returns>
    public static long? ParseBytes(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim().ToLowerInvariant().TrimEnd('b');
        var unit = v.Length > 0 && char.IsLetter(v[^1]) ? v[^1] : ' ';
        var multiplier = unit switch { ' ' => 1L, 'k' => 1L << 10, 'm' => 1L << 20, 'g' => 1L << 30, 't' => 1L << 40, _ => 0 };
        var number = unit == ' ' ? v : v[..^1];
        return multiplier > 0 && double.TryParse(number, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var n) && n > 0
            ? (long)(n * multiplier)
            : null;
    }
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
        RuleFor(o => o.MemoryLimit).Must(v => string.IsNullOrWhiteSpace(v) || AiOptions.ParseBytes(v) is not null)
            .WithMessage("must be a size like 8g or 512m");
    }
}
