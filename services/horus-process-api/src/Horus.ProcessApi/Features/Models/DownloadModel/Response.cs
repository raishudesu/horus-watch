namespace Horus.ProcessApi.Features.Models.DownloadModel;

/// <param name="Tag">Normalized, e.g. "mistral" becomes "mistral:latest".</param>
public sealed record Response(string Tag);
