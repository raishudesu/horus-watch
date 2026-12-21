using System.Text.Json;
using System.Text.Json.Serialization;
using Horus.ProcessApi.Inference;

namespace Horus.ProcessApi.Features.Investigations;

/// <summary>Analysis contract v1. Rule findings are deterministic; <see cref="Model"/> is an unverified hypothesis.</summary>
public sealed record Analysis(
    string ContractVersion,
    RiskLevel RiskLevel,
    IReadOnlyList<Indicator> Indicators,
    IReadOnlyList<Finding> Findings,
    ModelAssessment? Model,
    string? ModelError)
{
    public const string CurrentContractVersion = "1.0";

    /// <summary>Serializer for the jsonb column: camelCase, enums as strings.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
}

public enum IndicatorType { Url, Domain, Email, Phone }

public sealed record Indicator(IndicatorType Type, string Value, string Normalized);

/// <param name="Code">Stable rule id, e.g. "url.shortener".</param>
/// <param name="Evidence">The exact text that triggered the rule.</param>
public sealed record Finding(string Code, RiskLevel Severity, string Description, string Evidence);
