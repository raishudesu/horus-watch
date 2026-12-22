using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Models.CancelDownload;

public sealed class Handler(IProcessApiClient processApi) : IRequestHandler<Command, PapiOutcome>
{
    public Task<PapiOutcome> Handle(Command command, CancellationToken cancellationToken) =>
        processApi.CancelModelDownloadAsync(command.Tag.Trim(), cancellationToken);
}
