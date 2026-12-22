using MediatR;

namespace Horus.BackendApi.Features.Models.GetModels;

public sealed record Query : IRequest<Response>;
