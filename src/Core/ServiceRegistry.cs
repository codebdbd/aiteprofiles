using AiteProfiles.Core.Diagnostics;
using AiteProfiles.Application.Refresh;
using AiteProfiles.Api;
using AiteProfiles.Domain.Chrome;
using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using AiteProfiles.Runtime;
using AiteProfiles.Services;
using AiteProfiles.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;

namespace AiteProfiles.Core;

public static class ServiceRegistry
{
    public static IServiceProvider BuildServices()
    {
        StartupDiagnostics.RotateLogs();
        var services = new ServiceCollection();

        services.AddLogging(builder =>
        {
            builder.AddDebug();
            builder.AddProvider(new FileLoggerProvider());
        });

        services.AddSingleton<IMessageService, MessageService>();
        services.AddSingleton<SnippetService>();
        services.AddSingleton<QuickLinkSelectionService>();
        services.AddSingleton<RotationStateService>();

        services.AddSingleton<IProfileScanner, ChromeProfileScanner>();
        services.AddSingleton<ChromeLauncher>();
        services.AddSingleton<ChromeService>();
        services.AddSingleton<IBrowserLaunchActions>(sp => sp.GetRequiredService<ChromeService>());
        services.AddSingleton<IApiBrowserActions>(sp => sp.GetRequiredService<ChromeService>());

        services.AddSingleton<ProfilesStore>(sp =>
            new ProfilesStore(
                sp.GetRequiredService<IProfileScanner>(),
                sp.GetRequiredService<ILogger<ProfilesStore>>()));

        services.AddSingleton<ProfilesApiService>();
        services.AddSingleton<LocalHttpServer>();
        services.AddSingleton<ITokenService, CredentialTokenService>();
        services.AddSingleton<SingleInstanceService>();
        services.AddSingleton<GlobalHotkeyService>();
        services.AddSingleton<RefreshController>();
        services.AddSingleton<TrayIconService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<TerminalViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }
}
