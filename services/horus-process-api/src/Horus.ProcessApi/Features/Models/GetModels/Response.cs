namespace Horus.ProcessApi.Features.Models.GetModels;

/// <param name="RuntimeAvailable">False when the model host could not be reached: installed models are then unknown.</param>
/// <param name="Models">The catalog first (in preference order), then other installed models.</param>
public sealed record Response(string ActiveModel, string SuggestedModel, SystemSpecs Specs, bool RuntimeAvailable, IReadOnlyList<ModelItem> Models);

/// <param name="Description">Null for models outside the catalog.</param>
/// <param name="FitsThisMachine">Null when unknown (outside the catalog).</param>
/// <param name="SizeBytes">Size on disk when installed.</param>
/// <param name="Download">Set while a download runs.</param>
public sealed record ModelItem(
    string Tag,
    string? Description,
    long? DownloadBytes,
    long? MinMemoryBytes,
    bool? FitsThisMachine,
    bool Installed,
    long? SizeBytes,
    bool Active,
    bool Suggested,
    ModelDownload? Download);
