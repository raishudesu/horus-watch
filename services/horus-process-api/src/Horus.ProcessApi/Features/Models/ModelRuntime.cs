using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Horus.ProcessApi.Features.Models;

public sealed record InstalledModel(string Tag, long SizeBytes, DateTimeOffset ModifiedAt);

/// <summary>Overall pull progress, summed over the model's layers.</summary>
public sealed record PullProgress(string Status, long CompletedBytes, long TotalBytes);

/// <summary>Model files on the model host. Provider-neutral like <see cref="Inference.IInferenceProvider"/>.</summary>
public interface IModelRuntime
{
    Task<IReadOnlyList<InstalledModel>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Downloads (or updates) a model. Throws when the runtime reports an error, e.g. an unknown tag.</summary>
    IAsyncEnumerable<PullProgress> PullAsync(string tag, CancellationToken cancellationToken);

    /// <returns>False when the model was not installed.</returns>
    Task<bool> DeleteAsync(string tag, CancellationToken cancellationToken);
}

/// <summary>Ollama's model-management API (/api/tags, /api/pull, /api/delete).</summary>
public sealed class OllamaModelRuntime(HttpClient http) : IModelRuntime
{
    // Pulls take minutes, so the client has no timeout; quick calls get this one.
    private static readonly TimeSpan QuickCall = TimeSpan.FromSeconds(15);

    public async Task<IReadOnlyList<InstalledModel>> ListAsync(CancellationToken cancellationToken)
    {
        var tags = await Quick(ct => http.GetFromJsonAsync<TagsResponse>("api/tags", ct), cancellationToken);
        return tags?.Models?.Select(m => new InstalledModel(m.Name, m.Size, m.ModifiedAt)).ToList() ?? [];
    }

    public async IAsyncEnumerable<PullProgress> PullAsync(string tag, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/pull") { Content = JsonContent.Create(new { model = tag, stream = true }) };
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancellationToken));

        var layers = new Dictionary<string, (long Completed, long Total)>();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.Length == 0) continue;
            var update = JsonSerializer.Deserialize<PullLine>(line) ?? throw new JsonException("Empty pull update.");
            if (update.Error is { } error) throw new InvalidOperationException(error);
            if (update.Digest is { } digest && update.Total > 0) layers[digest] = (update.Completed, update.Total);
            yield return new PullProgress(update.Status ?? "", layers.Values.Sum(l => l.Completed), layers.Values.Sum(l => l.Total));
        }
    }

    public async Task<bool> DeleteAsync(string tag, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, "api/delete") { Content = JsonContent.Create(new { model = tag }) };
        using var response = await Quick(ct => http.SendAsync(request, ct), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    // A timeout surfaces as HttpRequestException, like any other unreachable host (503), not as a cancellation (500).
    private static async Task<T> Quick<T>(Func<CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(QuickCall);
        try
        {
            return await call(cts.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException("The model runtime timed out.", ex);
        }
    }

    private sealed record TagsResponse(List<TagModel>? Models);

    private sealed record TagModel(
        string Name,
        long Size,
        [property: JsonPropertyName("modified_at")] DateTimeOffset ModifiedAt);

    private sealed record PullLine(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("digest")] string? Digest,
        [property: JsonPropertyName("total")] long Total,
        [property: JsonPropertyName("completed")] long Completed,
        [property: JsonPropertyName("error")] string? Error);
}
