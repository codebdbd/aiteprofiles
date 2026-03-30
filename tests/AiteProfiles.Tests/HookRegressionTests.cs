using AiteProfiles.Api;
using AiteProfiles.Application.Refresh;
using AiteProfiles.Application.Workers;
using AiteProfiles.Domain.Chrome;
using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using AiteProfiles.Runtime;
using Xunit;

namespace AiteProfiles.Tests;

public sealed class HookRegressionTests
{
    [Fact]
    public void ContractsShape_IsValid()
    {
        ContractsValidationHooks.ValidateContractsShape();
    }

    [Fact]
    public void ChromeService_Delegation_IsValid()
    {
        ChromeServiceValidationHooks.ValidateDelegationBehavior();
    }

    [Fact]
    public void ChromeLauncher_Arguments_AreValid()
    {
        ChromeLauncherValidationHooks.ValidateCommandLineArgumentSemantics();
    }

    [Fact]
    public void ProfilesStore_Smoke_IsValid()
    {
        var snapshot = ProfilesStoreValidationHooks.RunInMemorySmokeValidation();
        Assert.True(snapshot.ProfilesCount > 0);
        Assert.True(snapshot.FavoritesCount >= 0);
    }

    [Fact]
    public void ApiService_Semantics_AreValid()
    {
        ApiServiceValidationHooks.ValidateResponseSemantics();
    }

    [Fact]
    public async Task ApiTransport_Contract_IsValid()
    {
        await ApiTransportValidationHooks.ValidateTransportContractAsync();
    }

    [Fact]
    public async Task RefreshController_Signals_AreValid()
    {
        await RefreshControllerValidationHooks.ValidateRefreshSignalsAsync();
    }

    [Fact]
    public async Task Workers_Behavior_IsValid()
    {
        await WorkersValidationHooks.ValidateWorkersAsync();
    }

    [Fact]
    public async Task SingleInstance_RoundTrip_IsValid()
    {
        await SingleInstanceValidationHooks.ValidateShowAndStopRoundTripAsync();
    }
}
