using FluentValidation;

namespace Horus.ProcessApi.Features.Models.SetActiveModel;

public sealed class Validator : AbstractValidator<Command>
{
    public Validator() => RuleFor(c => c.Tag).MustBeModelTag();
}
