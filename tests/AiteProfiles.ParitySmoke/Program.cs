using AiteProfiles.Api;
using AiteProfiles.Application.Refresh;
using AiteProfiles.Application.Workers;
using AiteProfiles.Domain.Chrome;
using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using AiteProfiles.Runtime;
using System;
using System.Threading.Tasks;

var failures = 0;

await RunStepAsync("Contracts shape", () =>
{
    ContractsValidationHooks.ValidateContractsShape();
    return Task.CompletedTask;
});

await RunStepAsync("Chrome service delegation", () =>
{
    ChromeServiceValidationHooks.ValidateDelegationBehavior();
    return Task.CompletedTask;
});

await RunStepAsync("Chrome launcher arguments", () =>
{
    ChromeLauncherValidationHooks.ValidateCommandLineArgumentSemantics();
    return Task.CompletedTask;
});

await RunStepAsync("Profiles store smoke", () =>
{
    var snapshot = ProfilesStoreValidationHooks.RunInMemorySmokeValidation();
    if (snapshot.ProfilesCount <= 0)
    {
        throw new InvalidOperationException("ProfilesStore smoke snapshot has no profiles.");
    }

    if (snapshot.FavoritesCount <= 0)
    {
        throw new InvalidOperationException("ProfilesStore smoke snapshot has no persisted favorite.");
    }

    return Task.CompletedTask;
});

await RunStepAsync("API service semantics", () =>
{
    ApiServiceValidationHooks.ValidateResponseSemantics();
    return Task.CompletedTask;
});

await RunStepAsync("API transport contract", ApiTransportValidationHooks.ValidateTransportContractAsync);
await RunStepAsync("Refresh controller signals", RefreshControllerValidationHooks.ValidateRefreshSignalsAsync);
await RunStepAsync("Workers behavior", WorkersValidationHooks.ValidateWorkersAsync);
await RunStepAsync("Single-instance signal round-trip", SingleInstanceValidationHooks.ValidateShowAndStopRoundTripAsync);

Console.WriteLine();
if (failures == 0)
{
    Console.WriteLine("Parity smoke checks: PASS");
    return 0;
}

Console.WriteLine($"Parity smoke checks: FAIL ({failures} failing step(s))");
return 1;

async Task RunStepAsync(string name, Func<Task> action)
{
    Console.Write($"[SMOKE] {name} ... ");
    try
    {
        await action().ConfigureAwait(false);
        Console.WriteLine("OK");
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine("FAIL");
        Console.WriteLine($"  {ex.GetType().Name}: {ex.Message}");
    }
}
