using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Models.DeleteModel;

public sealed class Handler(IProcessApiClient processApi) : IRequestHandler<Command, PapiOutcome>
{
    public Task<PapiOutcome> Handle(Command command, CancellationToken cancellationToken) =>
        processApi.DeleteModelAsync(command.Tag.Trim(), cancellationToken);
}
