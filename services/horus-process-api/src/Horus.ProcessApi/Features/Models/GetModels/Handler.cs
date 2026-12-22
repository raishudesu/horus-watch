using Horus.ProcessApi.Inference;
using MediatR;
using Microsoft.Extensions.Options;

namespace Horus.ProcessApi.Features.Models.GetModels;

public sealed class Handler(IModelRuntime runtime, IActiveModel activeModel, ModelDownloads downloads, IOptions<AiOptions> ai, ILogger<Handler> logger)
    : IRequestHandler<Query, Response>
{
    public async Task<Response> Handle(Query query, CancellationToken cancellationToken)
    {
        var specs = ModelCatalog.ReadSpecs(AiOptions.ParseBytes(ai.Value.MemoryLimit));
        var suggested = ModelCatalog.Suggest(specs).Tag;
        var active = await activeModel.GetAsync(cancellationToken);
        var running = downloads.Running.ToDictionary(d => d.Tag);

        IReadOnlyList<InstalledModel> installed = [];
        var available = true;
        try
        {
            installed = await runtime.ListAsync(cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            // The settings screen must still open, to show that the runtime is down.
            logger.LogWarning(ex, "Model runtime unreachable while listing models");
            available = false;
        }

        var sizes = installed.ToDictionary(m => m.Tag, m => m.SizeBytes);
        var others = installed.Select(m => m.Tag).Append(active).Concat(running.Keys)
            .Where(t => ModelCatalog.Models.All(c => c.Tag != t)).Distinct().Order(StringComparer.Ordinal);

        var items = ModelCatalog.Models
            .Select(c => Item(c.Tag, c.Description, c.DownloadBytes, c.MinMemoryBytes, ModelCatalog.Fits(c, specs)))
            .Concat(others.Select(t => Item(t, null, null, null, null)))
            .ToList();
        return new Response(active, suggested, specs, available, items);

        ModelItem Item(string tag, string? description, long? download, long? memory, bool? fits) => new(
            tag, description, download, memory, fits,
            sizes.ContainsKey(tag), sizes.TryGetValue(tag, out var size) ? size : null,
            tag == active, tag == suggested, running.GetValueOrDefault(tag));
    }
}
