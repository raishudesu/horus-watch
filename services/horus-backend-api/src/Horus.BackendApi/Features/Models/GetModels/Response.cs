namespace Horus.BackendApi.Features.Models.GetModels;

/// <summary>Model settings screen. Sizes are bytes; the UI formats them.</summary>
/// <param name="RuntimeAvailable">False when the model host is unreachable: installed models are then unknown.</param>
public sealed record Response(
    string ActiveModel,
    string SuggestedModel,
    SpecsView Specs,
    bool RuntimeAvailable,
    IReadOnlyList<ModelView> Models);

/// <summary>Memory and cores of the machine the model runs on (no GPU detection).</summary>
public sealed record SpecsView(long MemoryBytes, int CpuCores);

/// <param name="Description">Null outside the built-in catalog.</param>
/// <param name="FitsThisMachine">Null when unknown (outside the catalog).</param>
public sealed record ModelView(
    string Tag,
    string? Description,
    long? DownloadBytes,
    long? MinMemoryBytes,
    bool? FitsThisMachine,
    bool Installed,
    long? SizeBytes,
    bool Active,
    bool Suggested,
    DownloadView? Download);

public sealed record DownloadView(ModelDownloadState State, string Status, long CompletedBytes, long TotalBytes, string? Error);
