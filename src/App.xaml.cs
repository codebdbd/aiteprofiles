using AiteProfiles.Api;
using AiteProfiles.Core.Configuration;
using AiteProfiles.Core.Diagnostics;
using AiteProfiles.Core.Win32;
using AiteProfiles.Domain.Chrome;
using AiteProfiles.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AiteProfiles;

public partial class App : Microsoft.UI.Xaml.Application
{
    public static IServiceProvider Services { get; private set; } = default!;

    private readonly ILogger<App> _logger;
    private SingleInstanceService? _singleInstanceService;
    private GlobalHotkeyService? _hotkeyService;
    private LocalHttpServer? _httpServer;
    private MainWindow? _mainWindow;
    private bool _shutdownDone;

    public App()
    {
        this.InitializeComponent();
        Services = Core.ServiceRegistry.BuildServices();
        _logger = Services.GetRequiredService<ILogger<App>>();
        StartupDiagnostics.Write("App.ctor");
        this.UnhandledException += HandleUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _ = args;

        try
        {
            StartupDiagnostics.Write("OnLaunched.begin");
            if (!InitializeStartup())
            {
                StartupDiagnostics.Write("OnLaunched.InitializeStartup.false");
                Exit();
                return;
            }

            _mainWindow = Services.GetRequiredService<MainWindow>();
            StartupDiagnostics.Write("OnLaunched.MainWindow.resolved");
            _mainWindow.ShowWindow();
            StartupDiagnostics.Write("OnLaunched.MainWindow.shown");
            _ = _mainWindow.DispatcherQueue.TryEnqueue(() => StartRuntimeServices(_mainWindow));
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("OnLaunched.catch", ex);
            _logger.LogCritical(ex, "Startup failed.");
            NativeMessageBox.ShowError(
                AppConfig.AppName,
                $"Application startup failed.{Environment.NewLine}{Environment.NewLine}{BuildExceptionText(ex)}");
            Exit();
        }
    }

    private bool InitializeStartup()
    {
        StartupDiagnostics.Write("InitializeStartup.begin");
        _singleInstanceService = Services.GetRequiredService<SingleInstanceService>();

        var acquired = AcquireSingleInstanceOrNotifyExisting();
        if (!acquired)
        {
            StartupDiagnostics.Write("InitializeStartup.singleInstance.false");
            return false;
        }

        var chrome = Services.GetRequiredService<ChromeService>();
        if (string.IsNullOrWhiteSpace(chrome.ChromeExe))
        {
            StartupDiagnostics.Write("InitializeStartup.chrome.missing");
            _logger.LogCritical("Google Chrome executable was not found.");
            NativeMessageBox.ShowError(
                AppConfig.AppName,
                "Google Chrome was not found on this computer.\n\nInstall Google Chrome and start the application again.\nDownload: https://www.google.com/chrome/");
            return false;
        }

        return true;
    }

    private void StartRuntimeServices(MainWindow window)
    {
        StartupDiagnostics.Write("StartRuntimeServices.begin");
        _ = window.DispatcherQueue.TryEnqueue(window.EnsureTrayBindings);
        StartPipeServer(window);
        _ = Task.Run(StartApiServerSafe);
        _ = Task.Run(() => StartHotkeyListenerSafe(window));
        this.UnhandledException += (_, _) => ShutdownServices();
    }

    private void StartApiServerSafe()
    {
        try
        {
            StartApiServer();
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("StartApiServerSafe.catch", ex);
            _logger.LogWarning(ex, "Deferred API server startup failed.");
        }
    }

    private void StartHotkeyListenerSafe(MainWindow window)
    {
        try
        {
            StartHotkeyListener(window);
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("StartHotkeyListenerSafe.catch", ex);
            _logger.LogWarning(ex, "Deferred hotkey startup failed.");
        }
    }

    private bool AcquireSingleInstanceOrNotifyExisting()
    {
        try
        {
            var acquired = _singleInstanceService!.AcquireMutex(AppConfig.MutexName);
            if (acquired)
            {
                return true;
            }

            _ = _singleInstanceService.SendShowSignal(AppConfig.PipeName);
            return false;
        }
        catch (MutexAcquireException ex)
        {
            StartupDiagnostics.Write("AcquireSingleInstanceOrNotifyExisting.catch", ex);
            _logger.LogCritical(ex, "Single-instance initialization failed.");
            NativeMessageBox.ShowError(
                AppConfig.AppName,
                $"Failed to initialize single-instance mode.{Environment.NewLine}{Environment.NewLine}{ex.Message}");
            return false;
        }
    }

    private void StartPipeServer(MainWindow window)
    {
        _ = _singleInstanceService!.StartPipeServerAsync(
            onShowSignal: () => window.DispatcherQueue.TryEnqueue(window.ShowFromSignal),
            pipeName: AppConfig.PipeName);
    }

    private void StartHotkeyListener(MainWindow window)
    {
        _hotkeyService = Services.GetRequiredService<GlobalHotkeyService>();
        var started = _hotkeyService.StartShowHotkeyListener(
            onShowRequested: () => window.DispatcherQueue.TryEnqueue(window.ToggleFromSignal));
        if (!started)
        {
            _logger.LogWarning("Global hotkey {Hotkey} is unavailable.", AppConfig.GlobalShowHotkeyDisplay);
            NativeMessageBox.ShowWarning(
                AppConfig.AppName,
                $"Global hotkey {AppConfig.GlobalShowHotkeyDisplay} could not be registered.\nIt may already be in use by another application.");
        }
    }

    private void StartApiServer()
    {
        var tokenService = Services.GetRequiredService<ITokenService>();
        if (tokenService.ReadToken(AppConfig.TokenCredName) is null)
        {
            _logger.LogWarning(
                "Credential Manager token is not persisted. API token may rotate every startup.");
            NativeMessageBox.ShowWarning(
                AppConfig.AppName,
                "Windows Credential Manager is unavailable.\n\nThe API token will be regenerated on every restart, which will break existing n8n integrations.\n\nMake sure the application is not running as a system service.");
        }

        _httpServer = Services.GetRequiredService<LocalHttpServer>();
        var started = _httpServer.Start();
        if (!started)
        {
            _logger.LogWarning(
                "Failed to start HTTP integration on port {Port}.",
                AppConfig.HttpPort);
            NativeMessageBox.ShowWarning(
                AppConfig.AppName,
                $"Failed to start the n8n HTTP integration on port {AppConfig.HttpPort}.\nCheck whether the port is already in use by another application.\nThe token is stored in Windows Credential Manager: {AppConfig.TokenCredName}");
            return;
        }

        _logger.LogInformation(
            "n8n integration endpoint: http://127.0.0.1:{Port}, token storage: Windows Credential Manager ({CredName})",
            _httpServer.Port ?? AppConfig.HttpPort,
            AppConfig.TokenCredName);
    }

    private void ShutdownServices()
    {
        if (_shutdownDone)
        {
            return;
        }

        _shutdownDone = true;

        try
        {
            var mainViewModel = Services.GetService<ViewModels.MainViewModel>();
            if (mainViewModel != null)
            {
                // Trigger the only data refresh/scan allowed - right before closing.
                // This ensures next startup has updated data in cache.
                _ = mainViewModel.RefreshCommand.ExecuteAsync(null);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Final refresh before shutdown failed.");
        }

        try
        {
            _mainWindow?.SaveWindowGeometry();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to save window geometry during shutdown.");
        }

        try
        {
            _httpServer?.Stop();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "HTTP server stop failed.");
        }

        try
        {
            _hotkeyService?.Stop();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Hotkey listener stop failed.");
        }

        try
        {
            _singleInstanceService?.RequestPipeStop(AppConfig.PipeName);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Pipe server stop failed.");
        }

        try
        {
            _hotkeyService?.Dispose();
            _singleInstanceService?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Runtime service dispose failed.");
        }
    }

    public void RequestShutdown()
    {
        ShutdownServices();
        Exit();
    }

    private void HandleUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        _ = sender;
        StartupDiagnostics.Write("UnhandledException", e.Exception);
        _logger.LogCritical(e.Exception, "Unhandled application exception.");
        e.Handled = true;
        NativeMessageBox.ShowError("Application Error", BuildExceptionText(e.Exception));
        ShutdownServices();
        Exit();
    }

    private static string BuildExceptionText(Exception ex)
    {
        var lines = new List<string>();
        var current = ex;
        var depth = 0;
        while (current is not null && depth < 6)
        {
            lines.Add($"[{depth}] {current.GetType().Name}: {current.Message}");
            current = current.InnerException;
            depth++;
        }

        return string.Join(Environment.NewLine, lines);
    }
}
