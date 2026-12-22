using MediatR;

namespace Horus.ProcessApi.Features.Models.DownloadModel;

/// <summary>Starts the download in the background. Starting one that is already running is a no-op.</summary>
public sealed class Handler(ModelDownloads downloads) : IRequestHandler<Command, Response>
{
    public Task<Response> Handle(Command command, CancellationToken cancellationToken)
    {
        var tag = ModelCatalog.Normalize(command.Tag);
        downloads.Start(tag);
        return Task.FromResult(new Response(tag));
    }
}
