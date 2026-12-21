using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Horus.BuildingBlocks.Validation;

/// <summary>Bridges FluentValidation into the Options pattern; failures name the configuration key.</summary>
public sealed class FluentValidateOptions<T>(string section, IValidator<T> validator) : IValidateOptions<T> where T : class
{
    public ValidateOptionsResult Validate(string? name, T options)
    {
        var result = validator.Validate(options);
        return result.IsValid
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(result.Errors.Select(e => $"{section}:{e.PropertyName}: {e.ErrorMessage}"));
    }
}

public static class OptionsValidationExtensions
{
    /// <summary>Binds <paramref name="section"/>, validates with <typeparamref name="TValidator"/> and fails startup when invalid.</summary>
    public static OptionsBuilder<T> AddValidatedOptions<T, TValidator>(this IServiceCollection services, string section)
        where T : class
        where TValidator : IValidator<T>, new()
    {
        services.AddSingleton<IValidateOptions<T>>(new FluentValidateOptions<T>(section, new TValidator()));
        return services.AddOptions<T>().BindConfiguration(section).ValidateOnStart();
    }

    public static IRuleBuilderOptions<T, string> MustBeAbsoluteHttpUrl<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(v => Uri.TryCreate(v, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            .WithMessage("must be an absolute http(s) URL");
}
