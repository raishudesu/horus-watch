namespace Horus.BackendApi.Features.Auth.Login;

public sealed record Response(string AccessToken, string TokenType, DateTimeOffset ExpiresAt);
