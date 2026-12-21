using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Investigations.SearchInvestigations;

public sealed class Handler(IProcessApiClient processApi) : IRequestHandler<Query, Response>
{
    public async Task<Response> Handle(Query query, CancellationToken cancellationToken)
    {
        var result = await processApi.SearchInvestigationsAsync(query.Term, query.Channel, query.Limit, cancellationToken);
        return new Response(result.Items.Select(i => new Item(i.Id, i.Channel, i.Status, i.RiskLevel, i.Preview, i.CreatedAt)).ToList());
    }
}
