using AiteProfiles.Domain.Profiles;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AiteProfiles.Application.Workers;

public sealed class AsyncFavoriteWorker
{
    private readonly ProfilesStore _store;
    private readonly ILogger _logger;

    public AsyncFavoriteWorker(ProfilesStore store, ILogger logger)
    {
        _store = store;
        _logger = logger;
    }

    public event Action? Done;
    public event Action<string>? Fail;

    public Task RunOnBackgroundAsync(CancellationToken cancellationToken = default) => Task.Run(() => Run(cancellationToken), cancellationToken);

    public void Run(CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            _store.PersistFavorites();
            Done?.Invoke();
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("AsyncFavoriteWorker cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AsyncFavoriteWorker failed to persist favorites");
            var message = FormatError(ex, "Unknown favorite persist error");
            Fail?.Invoke(message);
        }
    }

    private static string FormatError(Exception ex, string fallback)
    {
        var message = ex.Message?.Trim();
        if (string.IsNullOrWhiteSpace(message))
        {
            return fallback;
        }

        return $"{ex.GetType().Name}: {message}";
    }
}
