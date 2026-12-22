using System.Text.RegularExpressions;
using FluentValidation;

namespace Horus.BackendApi.Features.Models;

// XAPI's copy of PAPI's enum; travels as a string.
public enum ModelDownloadState { Downloading, Completed, Failed, Cancelled }

public static partial class ModelTag
{
    /// <summary>Ollama model reference (same rule as PAPI): name, optional namespace or host path, optional tag.</summary>
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._/-]{0,150}(:[A-Za-z0-9._-]{1,64})?$")]
    private static partial Regex Pattern();

    public static IRuleBuilderOptions<T, string> MustBeModelTag<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches(Pattern()).WithMessage("Enter a model like qwen3:4b.");

    /// <summary>A 404/409 from PAPI as-is (its title is written for the operator); anything else as <paramref name="success"/>.</summary>
    public static IResult ToResult(this ProcessApi.PapiOutcome outcome, IResult success) =>
        outcome.Succeeded ? success : TypedResults.Problem(statusCode: outcome.StatusCode, title: outcome.Title);
}
