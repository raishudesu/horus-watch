using MediatR;

namespace Horus.ProcessApi.Features.Models.DeleteModel;

public sealed record Command(string Tag) : IRequest<Result>;

public enum Result { Deleted, NotFound, Active, Downloading }
