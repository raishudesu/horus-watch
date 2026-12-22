using FluentValidation;

namespace Horus.BackendApi.Features.Models.SetActiveModel;

public sealed class Validator : AbstractValidator<Command>
{
    public Validator() => RuleFor(c => c.Tag).MustBeModelTag();
}
