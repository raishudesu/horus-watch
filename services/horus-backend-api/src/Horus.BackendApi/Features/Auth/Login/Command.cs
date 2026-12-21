using MediatR;

namespace Horus.BackendApi.Features.Auth.Login;

/// <returns>Null when the credentials are wrong.</returns>
public sealed record Command(string Username, string Password) : IRequest<Response?>;
