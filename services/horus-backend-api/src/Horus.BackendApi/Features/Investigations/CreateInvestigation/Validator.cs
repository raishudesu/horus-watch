using FluentValidation;

namespace Horus.BackendApi.Features.Investigations.CreateInvestigation;

/// <summary>Rejects bad input at the edge, before any call to PAPI. PAPI re-validates at its own boundary.</summary>
public sealed class Validator : AbstractValidator<Command>
{
    public const int MaxContentLength = 20_000;

    public Validator()
    {
        RuleFor(c => c.Channel).IsInEnum();
        RuleFor(c => c.Content).NotEmpty().MaximumLength(MaxContentLength);
    }
}
