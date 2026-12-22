using System.Collections.Concurrent;
using Horus.BuildingBlocks.Messaging;

namespace Horus.ProcessApi.Features.Models;

public enum DownloadState { Downloading, Completed, Failed, Cancelled }

/// <summary>Published on <see cref="RedisRegistration.ModelDownloadChannel"/> and listed by GetModels while running.</summary>
/// <param name="Status">The runtime's own step text, e.g. "pulling manifest".</param>
public sealed record ModelDownload(string Tag, DownloadState State, string Status, long CompletedBytes, long TotalBytes, string? Error);

/// <summary>
/// Runs model pulls in the background, one per tag, and publishes their progress.
/// shortcut: state is in memory, so a PAPI restart drops running pulls (Ollama resumes them on the next pull) and a
/// second PAPI instance does not see them; move to Redis or the database before running more than one PAPI.
/// </summary>
public sealed class ModelDownloads(
    IServiceScopeFactory scopes, IEventPublisher events, IHostApplicationLifetime lifetime, TimeProvider clock, ILogger<ModelDownloads> logger)
{
    // Ollama reports many times a second; the UI needs a few updates a second at most.
    private static readonly TimeSpan PublishEvery = TimeSpan.FromMilliseconds(250);

    private readonly ConcurrentDictionary<string, ModelDownload> _running = new();
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _cancels = new();

    public IReadOnlyCollection<ModelDownload> Running => _running.Values.ToList();

    /// <returns>False when this tag is already downloading.</returns>
    public bool Start(string tag)
    {
        if (!_running.TryAdd(tag, new ModelDownload(tag, DownloadState.Downloading, "starting", 0, 0, null)))
            return false;
        var cts = CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping);
        _cancels[tag] = cts;
        _ = Task.Run(() => RunAsync(tag, cts));
        return true;
    }

    /// <summary>
    /// Stops a running download. Ollama keeps the layers fetched so far, so downloading the tag again resumes;
    /// it prunes unused partial layers when it restarts.
    /// </summary>
    /// <returns>False when this tag is not downloading.</returns>
    public bool Cancel(string tag)
    {
        if (!_cancels.TryGetValue(tag, out var cts)) return false;
        try
        {
            cts.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false; // finished in the meantime
        }
    }

    private async Task RunAsync(string tag, CancellationTokenSource cts)
    {
        try
        {
            await PullAsync(tag, cts.Token);
        }
        finally
        {
            // Only this run's entry: a new download of the same tag may already have registered its own.
            _cancels.TryRemove(new KeyValuePair<string, CancellationTokenSource>(tag, cts));
            cts.Dispose();
        }
    }

    private async Task PullAsync(string tag, CancellationToken cancellationToken)
    {
        var lastPublished = DateTimeOffset.MinValue;
        var lastStatus = "";
        ModelDownload final;
        try
        {
            using var scope = scopes.CreateScope();
            var runtime = scope.ServiceProvider.GetRequiredService<IModelRuntime>();
            await foreach (var p in runtime.PullAsync(tag, cancellationToken))
            {
                var current = new ModelDownload(tag, DownloadState.Downloading, p.Status, p.CompletedBytes, p.TotalBytes, null);
                _running[tag] = current;
                var now = clock.GetUtcNow();
                if (p.Status != lastStatus || now - lastPublished >= PublishEvery)
                {
                    await PublishAsync(current);
                    (lastPublished, lastStatus) = (now, p.Status);
                }
            }
            final = _running[tag] with { State = DownloadState.Completed, Status = "success" };
        }
        catch (OperationCanceledException) when (lifetime.ApplicationStopping.IsCancellationRequested)
        {
            _running.TryRemove(tag, out _);
            return;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            final = _running[tag] with { State = DownloadState.Cancelled, Status = "cancelled" };
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Download of model {Model} failed", tag);
            final = _running[tag] with { State = DownloadState.Failed, Status = "failed", Error = ErrorText(ex) };
        }

        _running.TryRemove(tag, out _);
        await PublishAsync(final);
    }

    private static string ErrorText(Exception ex) => ex switch
    {
        InvalidOperationException => ex.Message, // the runtime's own message, e.g. "pull model manifest: file does not exist"
        HttpRequestException => "The model runtime could not be reached.",
        _ => "The download failed unexpectedly.",
    };

    // Progress is best effort: a lost event only delays the UI until the next one or a reload.
    private async Task PublishAsync(ModelDownload download)
    {
        try
        {
            await events.PublishAsync(RedisRegistration.ModelDownloadChannel, download);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not publish download progress for {Model}", download.Tag);
        }
    }
}
