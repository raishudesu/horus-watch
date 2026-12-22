using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Models.GetModels;

public sealed class Handler(IProcessApiClient processApi) : IRequestHandler<Query, Response>
{
    public async Task<Response> Handle(Query query, CancellationToken cancellationToken)
    {
        var m = await processApi.GetModelsAsync(cancellationToken);
        return new Response(
            m.ActiveModel,
            m.SuggestedModel,
            new SpecsView(m.Specs.MemoryBytes, m.Specs.CpuCores),
            m.RuntimeAvailable,
            m.Models.Select(i => new ModelView(
                i.Tag, i.Description, i.DownloadBytes, i.MinMemoryBytes, i.FitsThisMachine, i.Installed, i.SizeBytes, i.Active, i.Suggested,
                i.Download is { } d ? new DownloadView(d.State, d.Status, d.CompletedBytes, d.TotalBytes, d.Error) : null)).ToList());
    }
}
