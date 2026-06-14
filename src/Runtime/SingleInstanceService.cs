using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AiteProfiles.Runtime;

public sealed class SingleInstanceService : IDisposable
{
    private readonly ILogger<SingleInstanceService> _logger;
    private Mutex? _mutex;
    private bool _ownsMutex;
    private CancellationTokenSource? _pipeCts;
    private Task? _pipeTask;
    private string? _activePipeName;
    private bool _disposed;

    public SingleInstanceService(ILogger<SingleInstanceService> logger)
    {
        _logger = logger;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
    }

    private void OnProcessExit(object? sender, EventArgs e)
    {
        Dispose();
    }

    public bool AcquireMutex(string mutexName)
    {
        ThrowIfDisposed();
        try
        {
            _mutex?.Dispose();
            _mutex = new Mutex(initiallyOwned: true, name: mutexName, createdNew: out var createdNew);
            _ownsMutex = createdNew;
            return createdNew;
        }
        catch (Exception ex)
        {
            throw new MutexAcquireException($"CreateMutex failed for '{mutexName}'", ex);
        }
    }

    public bool SendShowSignal(string pipeName)
    {
        ThrowIfDisposed();
        try
        {
            SendPipeCommand(pipeName, "show");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to send show signal via {PipeName}", pipeName);
            return false;
        }
    }

    public void RequestPipeStop(string pipeName)
    {
        ThrowIfDisposed();
        try
        {
            SendPipeCommand(pipeName, "stop");
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to request pipe stop via {PipeName}", pipeName);
        }
    }

    public Task StartPipeServerAsync(Action onShowSignal, string pipeName, CancellationToken stopToken = default)
    {
        ThrowIfDisposed();
        if (_pipeTask is not null && !_pipeTask.IsCompleted)
        {
            return _pipeTask;
        }

        _activePipeName = pipeName;
        _pipeCts?.Dispose();
        _pipeCts = CancellationTokenSource.CreateLinkedTokenSource(stopToken);
        _pipeTask = Task.Run(() => PipeListenLoopAsync(onShowSignal, pipeName, _pipeCts.Token), CancellationToken.None);
        return _pipeTask;
    }

    public async Task StopPipeServerAsync(TimeSpan? timeout = null)
    {
        ThrowIfDisposed();
        var task = _pipeTask;
        if (task is null)
        {
            return;
        }

        _pipeCts?.Cancel();
        if (!string.IsNullOrWhiteSpace(_activePipeName))
        {
            RequestPipeStop(_activePipeName);
        }

        var waitFor = timeout ?? TimeSpan.FromSeconds(1);
        var completed = await Task.WhenAny(task, Task.Delay(waitFor)).ConfigureAwait(false);
        if (completed != task)
        {
            _logger.LogDebug("Pipe server stop timed out after {TimeoutMs} ms", waitFor.TotalMilliseconds);
        }
    }

    private async Task PipeListenLoopAsync(Action onShowSignal, string pipeName, CancellationToken stopToken)
    {
        const int reconnectDelayMs = 100;
        var normalizedPipeName = NormalizePipeName(pipeName);

        while (!stopToken.IsCancellationRequested)
        {
            NamedPipeServerStream? server = null;
            try
            {
                server = new NamedPipeServerStream(
                    normalizedPipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    inBufferSize: 64,
                    outBufferSize: 64);

                await server.WaitForConnectionAsync(stopToken).ConfigureAwait(false);

                var buffer = new byte[64];
                var read = await server.ReadAsync(buffer.AsMemory(0, buffer.Length), stopToken).ConfigureAwait(false);
                var command = Encoding.ASCII.GetString(buffer, 0, Math.Max(0, read));

                if (string.Equals(command, "show", StringComparison.Ordinal))
                {
                    onShowSignal();
                }
                else if (string.Equals(command, "stop", StringComparison.Ordinal))
                {
                    _logger.LogDebug("Pipe listener received stop request on {PipeName}", pipeName);
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                if (stopToken.IsCancellationRequested)
                {
                    return;
                }

                _logger.LogWarning(ex, "Named pipe listener error on {PipeName}", pipeName);
                try
                {
                    await Task.Delay(reconnectDelayMs, stopToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
            finally
            {
                server?.Dispose();
            }
        }
    }

    private static void SendPipeCommand(string pipeName, string command)
    {
        var normalizedPipeName = NormalizePipeName(pipeName);
        using var client = new NamedPipeClientStream(".", normalizedPipeName, PipeDirection.Out, PipeOptions.None);
        client.Connect(500);
        var bytes = Encoding.ASCII.GetBytes(command);
        client.Write(bytes, 0, bytes.Length);
        client.Flush();
    }

    private static string NormalizePipeName(string pipeName)
    {
        const string Prefix = @"\\.\pipe\";
        if (pipeName.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return pipeName[Prefix.Length..];
        }

        return pipeName;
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
        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        try
        {
            _pipeCts?.Cancel();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to cancel pipe token source during dispose.");
        }

        _pipeCts?.Dispose();
        _pipeCts = null;
        _pipeTask = null;
        _activePipeName = null;

        if (_mutex is not null)
        {
            try
            {
                if (_ownsMutex)
                {
                    _mutex.ReleaseMutex();
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Failed to release single-instance mutex.");
            }

            _mutex.Dispose();
            _mutex = null;
            _ownsMutex = false;
        }
    }
}

public sealed class MutexAcquireException : Exception
{
    public MutexAcquireException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
