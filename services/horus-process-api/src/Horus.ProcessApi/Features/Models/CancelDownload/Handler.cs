using MediatR;

namespace Horus.ProcessApi.Features.Models.CancelDownload;

/// <summary>The download stops shortly after and publishes a Cancelled event.</summary>
public sealed class Handler(ModelDownloads downloads) : IRequestHandler<Command, bool>
{
    public Task<bool> Handle(Command command, CancellationToken cancellationToken) =>
        Task.FromResult(downloads.Cancel(ModelCatalog.Normalize(command.Tag)));
}
