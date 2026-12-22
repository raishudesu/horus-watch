using MediatR;

namespace Horus.ProcessApi.Features.Models.DownloadModel;

public sealed record Command(string Tag) : IRequest<Response>;
