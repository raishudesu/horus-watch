using MediatR;

namespace Horus.ProcessApi.Features.Models.GetModels;

public sealed record Query : IRequest<Response>;
