using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Models.DownloadModel;

public sealed class Handler(IProcessApiClient processApi) : IRequestHandler<Command, PapiOutcome>
{
    public Task<PapiOutcome> Handle(Command command, CancellationToken cancellationToken) =>
        processApi.DownloadModelAsync(command.Tag.Trim(), cancellationToken);
}
