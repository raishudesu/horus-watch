using FluentValidation;

namespace Horus.BackendApi.Features.Models.DownloadModel;

public sealed class Validator : AbstractValidator<Command>
{
    public Validator() => RuleFor(c => c.Tag).MustBeModelTag();
}
