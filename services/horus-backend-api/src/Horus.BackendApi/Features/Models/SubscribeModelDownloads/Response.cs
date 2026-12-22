namespace Horus.BackendApi.Features.Models.SubscribeModelDownloads;

/// <param name="Status">The model runtime's step text, e.g. "pulling manifest".</param>
/// <param name="Error">Set when <paramref name="State"/> is Failed.</param>
public sealed record Response(string Tag, ModelDownloadState State, string Status, long CompletedBytes, long TotalBytes, string? Error);
