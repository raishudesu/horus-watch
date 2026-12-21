using FluentValidation;

namespace Horus.BackendApi.Features.Auth.Login;

public sealed class Validator : AbstractValidator<Command>
{
    public Validator()
    {
        RuleFor(c => c.Username).NotEmpty().MaximumLength(200);
        RuleFor(c => c.Password).NotEmpty().MaximumLength(200);
    }
}
