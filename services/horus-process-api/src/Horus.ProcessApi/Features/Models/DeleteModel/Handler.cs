using Horus.ProcessApi.Inference;
using MediatR;

namespace Horus.ProcessApi.Features.Models.DeleteModel;

/// <summary>Frees disk on the model host. The active model and running downloads are protected.</summary>
public sealed class Handler(IModelRuntime runtime, IActiveModel activeModel, ModelDownloads downloads) : IRequestHandler<Command, Result>
{
    public async Task<Result> Handle(Command command, CancellationToken cancellationToken)
    {
        var tag = ModelCatalog.Normalize(command.Tag);
        if (tag == await activeModel.GetAsync(cancellationToken)) return Result.Active;
        if (downloads.Running.Any(d => d.Tag == tag)) return Result.Downloading;
        return await runtime.DeleteAsync(tag, cancellationToken) ? Result.Deleted : Result.NotFound;
    }
}
