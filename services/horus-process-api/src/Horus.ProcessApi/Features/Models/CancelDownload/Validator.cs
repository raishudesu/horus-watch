using FluentValidation;

namespace Horus.ProcessApi.Features.Models.CancelDownload;

public sealed class Validator : AbstractValidator<Command>
{
    public Validator() => RuleFor(c => c.Tag).MustBeModelTag();
}
