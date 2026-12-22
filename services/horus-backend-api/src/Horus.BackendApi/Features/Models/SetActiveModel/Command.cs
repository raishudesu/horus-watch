using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Models.SetActiveModel;

public sealed record Command(string Tag) : IRequest<PapiOutcome>;
