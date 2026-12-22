using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Models.DownloadModel;

public sealed record Command(string Tag) : IRequest<PapiOutcome>;
