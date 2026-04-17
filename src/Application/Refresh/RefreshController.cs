using AiteProfiles.Domain.Profiles;
using AiteProfiles.Application.Workers;
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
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
    private CancellationTokenSource? _cts;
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
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            if (!initial)
            {
                EmitSignal(() => BusyChanged?.Invoke(true));
            }

            _refreshTask = Task.Run(() =>
            {
                var refreshStopwatch = Stopwatch.StartNew();
                try
                {
                    bool RunPass(bool stats)
                    {
                        if (token.IsCancellationRequested) return false;

                        var passStopwatch = Stopwatch.StartNew();
                        var success = true;
                        var worker = new RefreshWorker(_store, _logger, includeStats: stats);
                        _refreshWorker = worker;

                        worker.Fail += message =>
                        {
                            success = false;
                            EmitSignal(() => Failed?.Invoke(message));
                        };

                        worker.Run(token);
                        passStopwatch.Stop();

                        if (success && !token.IsCancellationRequested)
                        {
                            _logger.LogInformation(
                                "Profile refresh pass completed (includeStats={IncludeStats}, initial={Initial}, elapsedMs={ElapsedMs})",
                                stats,
                                initial,
                                passStopwatch.ElapsedMilliseconds);
                            EmitSignal(() => Refreshed?.Invoke(initial));
                            return true;
                        }

                        _logger.LogWarning(
                            "Profile refresh pass failed (includeStats={IncludeStats}, initial={Initial}, elapsedMs={ElapsedMs})",
                            stats,
                            initial,
                            passStopwatch.ElapsedMilliseconds);
                        return false;
                    }

                    // Phase 1: Fast scan (No heavy stats)
                    if (RunPass(false) && !token.IsCancellationRequested)
                    {
                        // Phase 2: Heavy scan (Passwords, Bookmarks, Disk)
                        RunPass(true);
                    }
                }
                catch (OperationCanceledException)
                {
                    _logger.LogInformation("Refresh task cancelled");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Refresh task failed");
                    var message = ex.Message ?? "Unknown refresh error";
                    EmitSignal(() => Failed?.Invoke(message));
                }
                finally
                {
                    refreshStopwatch.Stop();
                    _logger.LogInformation(
                        "Profile refresh pipeline finished (initial={Initial}, elapsedMs={ElapsedMs})",
                        initial,
                        refreshStopwatch.ElapsedMilliseconds);
                    Cleanup(emitBusyChanged: !initial);
                }
            }, token);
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
            _cts?.Cancel();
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

            if (_cts != null)
            {
                _cts.Dispose();
                _cts = null;
            }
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
