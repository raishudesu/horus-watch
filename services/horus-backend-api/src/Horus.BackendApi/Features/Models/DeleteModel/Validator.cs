using FluentValidation;

namespace Horus.BackendApi.Features.Models.DeleteModel;

public sealed class Validator : AbstractValidator<Command>
{
    public Validator() => RuleFor(c => c.Tag).MustBeModelTag();
}
