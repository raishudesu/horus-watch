using System.Text.RegularExpressions;
using FluentValidation;

namespace Horus.ProcessApi.Features.Models;

/// <param name="DownloadBytes">Approximate download size of the default (Q4) build.</param>
/// <param name="MinMemoryBytes">Memory to run it with room for the prompt; below this it swaps or fails to load.</param>
/// <param name="MinCores">Below this, CPU-only analysis gets too slow to be useful.</param>
public sealed record CatalogModel(string Tag, string Description, long DownloadBytes, long MinMemoryBytes, int MinCores);

/// <summary>Machine the model runs on, as far as PAPI can see it. GPUs are not detected: the suggestion assumes CPU.</summary>
public sealed record SystemSpecs(long MemoryBytes, int CpuCores);

public static partial class ModelCatalog
{
    private const long GB = 1L << 30;

    /// <summary>Known to follow HORUS's JSON schema. Ordered by preference: the suggestion takes the first that fits.</summary>
    public static readonly IReadOnlyList<CatalogModel> Models =
    [
        new("qwen3:8b", "Most capable here. Slow on CPU.", (long)(5.2 * GB), 10 * GB, 8),
        new("qwen3:4b", "Default. Tested against the HORUS evaluation set.", (long)(2.5 * GB), 6 * GB, 4),
        new("gemma3:4b", "Alternative 4B model. Not yet evaluated for HORUS.", (long)(3.3 * GB), 6 * GB, 4),
        new("llama3.2:3b", "Smaller alternative. Not yet evaluated for HORUS.", (long)(2.0 * GB), 4 * GB, 2),
        new("qwen3:1.7b", "Fastest, least accurate. For low-memory machines.", (long)(1.4 * GB), 3 * GB, 2),
    ];

    public static CatalogModel Suggest(SystemSpecs specs) =>
        Models.FirstOrDefault(m => Fits(m, specs)) ?? Models[^1];

    public static bool Fits(CatalogModel model, SystemSpecs specs) =>
        model.MinMemoryBytes <= specs.MemoryBytes && model.MinCores <= specs.CpuCores;

    /// <summary>Ollama lists untagged names as ":latest", so compare normalized tags.</summary>
    public static string Normalize(string tag) => tag.Trim().Contains(':') ? tag.Trim() : tag.Trim() + ":latest";

    /// <summary>Ollama model reference: name (optionally with namespace or host path) and optional tag.</summary>
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._/-]{0,150}(:[A-Za-z0-9._-]{1,64})?$")]
    public static partial Regex TagPattern();

    public static IRuleBuilderOptions<T, string> MustBeModelTag<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches(TagPattern()).WithMessage("must be a model reference like qwen3:4b");

    /// <summary>Memory available to the model runtime: this machine's, capped by the runtime's configured limit.</summary>
    public static SystemSpecs ReadSpecs(long? runtimeMemoryLimit)
    {
        // Container-aware: the host's (or Docker VM's) memory unless PAPI itself is limited.
        var memory = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        if (runtimeMemoryLimit is { } limit && limit < memory) memory = limit;
        return new SystemSpecs(memory, Environment.ProcessorCount);
    }
}
