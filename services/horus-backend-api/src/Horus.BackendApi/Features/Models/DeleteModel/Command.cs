using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Models.DeleteModel;

public sealed record Command(string Tag) : IRequest<PapiOutcome>;
