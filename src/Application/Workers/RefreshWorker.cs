using AiteProfiles.Domain.Profiles;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AiteProfiles.Application.Workers;

public sealed class RefreshWorker
{
    private readonly ProfilesStore _store;
    private readonly ILogger _logger;
    private readonly bool _includeStats;

    public RefreshWorker(ProfilesStore store, ILogger logger, bool includeStats = true)
    {
        _store = store;
        _logger = logger;
        _includeStats = includeStats;
    }

    public event Action? Done;
    public event Action<string>? Fail;

    public Task RunOnBackgroundAsync(CancellationToken cancellationToken = default) => Task.Run(() => Run(cancellationToken), cancellationToken);

    public void Run(CancellationToken cancellationToken = default)
    {
        try
        {
            _store.Refresh(includeStats: _includeStats, cancellationToken: cancellationToken);
            Done?.Invoke();
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("RefreshWorker cancelled (includeStats={IncludeStats})", _includeStats);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RefreshWorker failed to refresh profiles");
            var message = FormatError(ex, "Unknown refresh error");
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
