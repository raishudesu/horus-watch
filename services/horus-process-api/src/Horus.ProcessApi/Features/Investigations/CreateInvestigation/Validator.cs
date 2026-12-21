using FluentValidation;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

public sealed class Validator : AbstractValidator<Command>
{
    public const int MaxContentLength = 20_000;

    public Validator()
    {
        RuleFor(c => c.Channel).IsInEnum();
        RuleFor(c => c.Content).NotEmpty().MaximumLength(MaxContentLength);
    }
}
