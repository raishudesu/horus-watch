using MediatR;

namespace Horus.ProcessApi.Features.Models.SetActiveModel;

/// <returns>Null when the model is not installed.</returns>
public sealed record Command(string Tag) : IRequest<Response?>;
