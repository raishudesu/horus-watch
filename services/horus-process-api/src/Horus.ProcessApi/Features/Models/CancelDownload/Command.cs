using MediatR;

namespace Horus.ProcessApi.Features.Models.CancelDownload;

/// <returns>False when the tag is not downloading.</returns>
public sealed record Command(string Tag) : IRequest<bool>;
