using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Investigations.CreateInvestigation;

public sealed class Handler(IProcessApiClient processApi) : IRequestHandler<Command, Response>
{
    public async Task<Response> Handle(Command command, CancellationToken cancellationToken)
    {
        var created = await processApi.CreateInvestigationAsync(new PapiCreateInvestigation(command.Channel, command.Content), cancellationToken);
        return new Response(created.Id, created.Status, created.RiskLevel);
    }
}
