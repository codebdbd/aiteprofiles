using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AiteProfiles.Runtime;

public static class SingleInstanceValidationHooks
{
    public static async Task ValidateShowAndStopRoundTripAsync()
    {
        var pipeName = $@"\\.\pipe\AiteProfiles_Test_{Guid.NewGuid():N}";
        var showCount = 0;

        using var service = new SingleInstanceService(NullLogger<SingleInstanceService>.Instance);

        var listenerTask = service.StartPipeServerAsync(
            onShowSignal: () => Interlocked.Increment(ref showCount),
            pipeName: pipeName);

        var showSent = service.SendShowSignal(pipeName);
        if (!showSent)
        {
            throw new InvalidOperationException("SendShowSignal returned false in validation hook.");
        }

        await Task.Delay(100).ConfigureAwait(false);
        if (Volatile.Read(ref showCount) <= 0)
        {
            throw new InvalidOperationException("Show signal was not observed by pipe listener.");
        }

        service.RequestPipeStop(pipeName);
        await service.StopPipeServerAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        await listenerTask.ConfigureAwait(false);
    }
}
