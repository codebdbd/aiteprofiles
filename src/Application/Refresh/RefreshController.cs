using AiteProfiles.Domain.Profiles;
using AiteProfiles.Application.Workers;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AiteProfiles.Application.Refresh;

public sealed class RefreshController : IDisposable
{
    private readonly ProfilesStore _store;
    private readonly ILogger<RefreshController> _logger;
    private readonly object _sync = new();
    private readonly SynchronizationContext? _signalsContext;

    private Task? _refreshTask;
    private RefreshWorker? _refreshWorker;
    private bool _refreshing;
    private bool _disposed;

    public RefreshController(ProfilesStore store, ILogger<RefreshController> logger)
    {
        _store = store;
        _logger = logger;
        _signalsContext = SynchronizationContext.Current;
    }

    public event Action<bool>? Refreshed;
    public event Action<string>? Failed;
    public event Action<bool>? BusyChanged;

    public bool Start(bool initial = false)
    {
        ThrowIfDisposed();

        lock (_sync)
        {
            if (_refreshing)
            {
                return false;
            }

            _refreshing = true;
            if (!initial)
            {
                EmitSignal(() => BusyChanged?.Invoke(true));
            }

            _refreshTask = Task.Run(() =>
            {
                try
                {
                    var worker = new RefreshWorker(_store, _logger, includeStats: true);
                    _refreshWorker = worker;
                    worker.Fail += message => EmitSignal(() => Failed?.Invoke(message));
                    worker.Run();
                    EmitSignal(() => Refreshed?.Invoke(initial));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Refresh task failed");
                    var message = ex.Message ?? "Unknown refresh error";
                    EmitSignal(() => Failed?.Invoke(message));
                }
                finally
                {
                    Cleanup(emitBusyChanged: !initial);
                }
            });
            return true;
        }
    }

    public bool IsRefreshing()
    {
        lock (_sync)
        {
            return _refreshing;
        }
    }

    public async Task ShutdownAsync(int waitMs = 3000)
    {
        ThrowIfDisposed();

        Task? task;
        lock (_sync)
        {
            task = _refreshTask;
        }

        if (task is not null)
        {
            try
            {
                await Task.WhenAny(task, Task.Delay(waitMs)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Refresh shutdown wait failed");
            }
        }

        Cleanup();
    }

    private void Cleanup(bool emitBusyChanged = true)
    {
        lock (_sync)
        {
            _refreshTask = null;
            _refreshWorker = null;
            _refreshing = false;
        }

        if (emitBusyChanged)
        {
            EmitSignal(() => BusyChanged?.Invoke(false));
        }
    }

    private void EmitSignal(Action action)
    {
        var context = _signalsContext;
        if (context is null || SynchronizationContext.Current == context)
        {
            action();
            return;
        }

        context.Post(static state =>
        {
            if (state is Action callback)
            {
                callback();
            }
        }, action);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Cleanup(emitBusyChanged: false);
    }
}
