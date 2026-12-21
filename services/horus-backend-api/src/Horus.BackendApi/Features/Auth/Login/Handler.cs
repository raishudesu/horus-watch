using Horus.BackendApi.Security;
using MediatR;

namespace Horus.BackendApi.Features.Auth.Login;

public sealed class Handler(TokenIssuer issuer, ILogger<Handler> logger) : IRequestHandler<Command, Response?>
{
    public Task<Response?> Handle(Command command, CancellationToken cancellationToken)
    {
        if (issuer.TryIssue(command.Username, command.Password) is not { } issued)
        {
            // Never log the submitted password.
            logger.LogWarning("Failed login for {Username}", command.Username);
            return Task.FromResult<Response?>(null);
        }
        return Task.FromResult<Response?>(new Response(issued.Token, "Bearer", issued.ExpiresAt));
    }
}
