using FluentValidation;

namespace Horus.ProcessApi.Features.Investigations.SearchInvestigations;

public sealed class Validator : AbstractValidator<Query>
{
    public Validator()
    {
        RuleFor(q => q.Term).MaximumLength(200);
        RuleFor(q => q.Channel).IsInEnum();
        RuleFor(q => q.Limit).InclusiveBetween(1, 100);
    }
}
