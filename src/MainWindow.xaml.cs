using AiteProfiles.Runtime;
using AiteProfiles.Core.Configuration;
using AiteProfiles.Core.Design;
using AiteProfiles.Core.Localization;
using AiteProfiles.Core.Win32;
using AiteProfiles.Views.Pages;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Storage;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using WinRT.Interop;

namespace AiteProfiles;

public sealed partial class MainWindow : Window
{
    private const int GwlExStyle = -20;
    private const uint MonitorDefaultToNearest = 0x00000002;
    private const uint WsExToolWindow = 0x00000080;
    private const uint WsExAppWindow = 0x00040000;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;
    private const uint SwpShowWindow = 0x0040;
    private const uint SwpHideWindow = 0x0080;
    private readonly TrayIconService _trayIconService;
    private readonly ILogger<MainWindow> _logger;
    private AppWindow? _appWindow;
    private bool _closeToTray;
    private bool _isShuttingDown;
    private bool _trayBindingsInitialized;
    private bool _trayPopupActive;
    private DispatcherQueueTimer? _focusMonitorTimer;
    private DateTimeOffset _lastSignalToggleAt = DateTimeOffset.MinValue;
    private const string WindowGeometryKeyPrefix = "window/geometry";
    private int _showAnimationToken;
    private bool _animationActive;
    private long _animationStartTime;
    private int _animationStartY;
    private int _animationTargetY;
    private int _animationX;
    private bool _isLoaded;

    public MainWindow(TrayIconService trayIconService, ILogger<MainWindow> logger)
    {
        _trayIconService = trayIconService;
        _logger = logger;

        this.InitializeComponent();
        if (this.Content is FrameworkElement root)
        {
            root.Loaded += (s, e) => _isLoaded = true;
        }

        this.Title = $"{AppConfig.AppName} {AppConfig.AppVersion}";
        TryEnableSystemBackdrop();

        this.Activated += HandleWindowActivated;
        this.Closed += HandleWindowClosed;
        this.VisibilityChanged += HandleVisibilityChanged;

        ConfigureWindowBehavior();
        RestoreWindowGeometry();
    }

    public void EnsureTrayBindings()
    {
        if (_trayBindingsInitialized)
        {
            return;
        }

        _trayBindingsInitialized = true;
        ConfigureTrayBindings();
    }

    public async void ShowWindow()
    {
        if (_isShuttingDown)
        {
            return;
        }

        // Wait for UI to be ready to avoid showing empty frame
        if (!_isLoaded)
        {
            var maxWait = 1000;
            var elapsed = 0;
            while (!_isLoaded && elapsed < maxWait)
            {
                await Task.Delay(20).ConfigureAwait(true);
                elapsed += 20;
            }
        }

        PositionPopup(preShowHidden: true);

        // Show window using Win32 for more control
        var hwnd = WindowNative.GetWindowHandle(this);
        _ = SetWindowPos(hwnd, 0, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpShowWindow);

        _appWindow?.Show();
        SetTrayPopupActive(_closeToTray);
        this.Activate();
        WindowActivationService.BringToFront(this);
        StartFocusMonitor();
        AnimatePopupIn();
    }

    public void HideWindow()
    {
        if (_isShuttingDown)
        {
            return;
        }

        _animationActive = false;
        StopFocusMonitor();
        SetTrayPopupActive(false);
        _appWindow?.Hide();
    }

    public void ToggleWindow()
    {
        if (_isShuttingDown)
        {
            return;
        }

        if (_appWindow?.IsVisible == true)
        {
            HideWindow();
        }
        else
        {
            ShowWindow();
        }
    }

    public void ToggleFromSignal()
    {
        if (_isShuttingDown)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if ((now - _lastSignalToggleAt) < DesignMetrics.SignalToggleDebounce)
        {
            return;
        }

        _lastSignalToggleAt = now;
        ToggleWindow();
    }

    public void ShowFromSignal()
    {
        if (_isShuttingDown)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if ((now - _lastSignalToggleAt) < DesignMetrics.SignalToggleDebounce)
        {
            return;
        }

        _lastSignalToggleAt = now;

        if (_appWindow?.IsVisible == true)
        {
            SetTrayPopupActive(_closeToTray);
            this.Activate();
            WindowActivationService.BringToFront(this);
            StartFocusMonitor();
            return;
        }

        ShowWindow();
    }

    public void QuitApplication()
    {
        _isShuttingDown = true;
        _closeToTray = false;
        _trayIconService.Hide();
        if (Microsoft.UI.Xaml.Application.Current is App app)
        {
            app.RequestShutdown();
            return;
        }

        _trayIconService.Dispose();
        this.Close();
    }

    private void ConfigureWindowBehavior()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        // Force off-screen and hide immediately
        _ = SetWindowPos(hwnd, 0, -10000, -10000, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpHideWindow);

        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        _appWindow = AppWindow.GetFromWindowId(windowId);
        if (_appWindow is not null)
        {
            _appWindow.Closing += HandleAppWindowClosing;
            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
            }

            _appWindow.TitleBar.ExtendsContentIntoTitleBar = true;
            _appWindow.TitleBar.ButtonBackgroundColor = DesignMetrics.TransparentColor;
            _appWindow.TitleBar.ButtonInactiveBackgroundColor = DesignMetrics.TransparentColor;
        }

        this.ExtendsContentIntoTitleBar = true;
        ApplyContentSizedWidth();
    }

    private void TryEnableSystemBackdrop()
    {
        try
        {
            this.SystemBackdrop = new MicaBackdrop() { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt };
        }
        catch (Exception ex)
        {
            this.SystemBackdrop = null;
            _logger.LogDebug(ex, "System backdrop is unavailable; fallback to custom background.");
        }
    }

    private void ConfigureTrayOnlyWindowStyles(nint hwnd)
    {
        if (hwnd == 0)
        {
            return;
        }

        try
        {
            var exStyle = GetWindowExStyle(hwnd);
            var updated = (exStyle | WsExToolWindow) & ~WsExAppWindow;
            if (updated == exStyle)
            {
                return;
            }

            SetWindowExStyle(hwnd, updated);
            _ = SetWindowPos(
                hwnd,
                0,
                0,
                0,
                0,
                0,
                SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to configure tray-only window styles.");
        }
    }

    private void ConfigureTrayBindings()
    {
        var tooltip = $"{AppConfig.AppName} {AppConfig.AppVersion}";
        var trayPath = ResolveTrayIconPath();
        var hwnd = WindowNative.GetWindowHandle(this);
        var trayCreated = _trayIconService.CreateAndShow(
            ownerHwnd: hwnd,
            trayIconPath: trayPath,
            tooltip: tooltip,
            onOpenOrShow: ToggleWindow,
            onHide: HideWindow,
            onQuit: QuitApplication,
            aboutUrl: AppConfig.AppAboutUrl);
        if (!trayCreated)
        {
            _closeToTray = false;
            _logger.LogWarning("System tray is unavailable; running without tray integration. trayPath={TrayPath}", trayPath);
            NativeMessageBox.ShowWarning(
                AppConfig.AppName,
                AppText.Format("MainWindow.TrayUnavailable", trayPath, AppConfig.ResolveResourcePath("tray.ico")));
        }
    }

    private static string ResolveTrayIconPath()
    {
        var rootCandidate = AppConfig.ResolveResourcePath("tray.ico");
        if (File.Exists(rootCandidate))
        {
            return rootCandidate;
        }

        var imgCandidate = Path.Combine(AppConfig.ImgDir, "tray.ico");
        if (File.Exists(imgCandidate))
        {
            return imgCandidate;
        }

        // Return root candidate so diagnostics show the primary expected location.
        return rootCandidate;
    }

    private void HandleAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        _ = sender;
        if (_isShuttingDown || !_closeToTray)
        {
            return;
        }

        args.Cancel = true;
        SetTrayPopupActive(false);
        HideWindow();
    }

    private void HandleWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        _ = sender;
        if (_isShuttingDown)
        {
            return;
        }

        if (args.WindowActivationState != WindowActivationState.Deactivated &&
            _closeToTray &&
            _appWindow?.IsVisible == true)
        {
            StartFocusMonitor();
        }

        _trayIconService.Show();
    }

    private void HandleVisibilityChanged(object sender, WindowVisibilityChangedEventArgs args)
    {
        _ = sender;
        _ = args;
        if (_isShuttingDown)
        {
            return;
        }

        // Keep tray icon visible regardless of window visibility.
        _trayIconService.Show();
    }

    private void HandleWindowClosed(object sender, WindowEventArgs args)
    {
        _ = sender;
        _ = args;
        _isShuttingDown = true;
        SaveWindowGeometry();
        SetTrayPopupActive(false);
        _trayIconService.Hide();
        _trayIconService.Dispose();

        try
        {
            if (_appWindow is not null)
            {
                _appWindow.Closing -= HandleAppWindowClosing;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to detach window closing handler.");
        }
    }

    public void SaveWindowGeometry()
    {
        if (_appWindow is null)
        {
            return;
        }

        try
        {
            var settings = ApplicationData.Current.LocalSettings;
            settings.Values[$"{WindowGeometryKeyPrefix}/x"] = _appWindow.Position.X;
            settings.Values[$"{WindowGeometryKeyPrefix}/y"] = _appWindow.Position.Y;
            settings.Values[$"{WindowGeometryKeyPrefix}/w"] = _appWindow.Size.Width;
            settings.Values[$"{WindowGeometryKeyPrefix}/h"] = _appWindow.Size.Height;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to save window geometry.");
        }
    }

    private void RestoreWindowGeometry()
    {
        if (_appWindow is null)
        {
            return;
        }

        try
        {
            var settings = ApplicationData.Current.LocalSettings;
            if (!settings.Values.TryGetValue($"{WindowGeometryKeyPrefix}/x", out var xObj) ||
                !settings.Values.TryGetValue($"{WindowGeometryKeyPrefix}/y", out var yObj) ||
                !settings.Values.TryGetValue($"{WindowGeometryKeyPrefix}/w", out var wObj) ||
                !settings.Values.TryGetValue($"{WindowGeometryKeyPrefix}/h", out var hObj))
            {
                return;
            }

            if (xObj is int x && yObj is int y && hObj is int h && h > 200)
            {
                var targetHeight = Math.Max(h, GetPanelMinHeight());
                _appWindow.Resize(new Windows.Graphics.SizeInt32(GetPanelWidth(), targetHeight));
                _ = x;
                _ = y;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to restore window geometry.");
        }
    }

    private void ApplyContentSizedWidth()
    {
        if (_appWindow is null)
        {
            return;
        }

        try
        {
            var height = Math.Max(_appWindow.Size.Height, GetPanelMinHeight());
            _appWindow.Resize(new Windows.Graphics.SizeInt32(GetPanelWidth(), height));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to apply content-sized window width.");
        }
    }

    private static int GetPanelWidth()
    {
        if (Microsoft.UI.Xaml.Application.Current.Resources.TryGetValue("PanelWidth", out var resource))
        {
            return resource switch
            {
                int value => value,
                _ => 640,
            };
        }

        return 640;
    }

    private static int GetPanelMinHeight()
    {
        if (Microsoft.UI.Xaml.Application.Current.Resources.TryGetValue("PanelMinHeight", out var resource))
        {
            return resource switch
            {
                int value => value,
                _ => 420,
            };
        }

        return 420;
    }

    private void PositionPopup(bool preShowHidden)
    {
        if (_appWindow is null)
        {
            return;
        }

        try
        {
            var (work, monitorBottom) = GetMonitorGeometry();
            var width = _appWindow.Size.Width;
            var height = _appWindow.Size.Height;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            var x = work.Left + Math.Max(0, (work.Right - work.Left - width) / 2);
            var targetY = work.Bottom - height - DesignMetrics.PopupBottomMargin;
            // Ensure hidden position is actually off-screen (below the monitor edge)
            var hiddenY = Math.Max(work.Bottom + DesignMetrics.PopupHiddenOffset, monitorBottom + 1);
            var y = preShowHidden ? hiddenY : targetY;
            _appWindow.Move(new Windows.Graphics.PointInt32(x, y));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to position popup window.");
        }
    }

    private void AnimatePopupIn()
    {
        if (_appWindow is null)
        {
            return;
        }

        var token = ++_showAnimationToken;
        try
        {
            var (work, monitorBottom) = GetMonitorGeometry();
            var width = _appWindow.Size.Width;
            var height = _appWindow.Size.Height;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            var x = work.Left + Math.Max(0, (work.Right - work.Left - width) / 2);
            var startY = Math.Max(work.Bottom + DesignMetrics.PopupHiddenOffset, monitorBottom + 1);
            var targetY = work.Bottom - height - DesignMetrics.PopupBottomMargin;
            if (startY <= targetY)
            {
                _appWindow.Move(new Windows.Graphics.PointInt32(x, targetY));
                return;
            }

            _animationX = x;
            _animationStartY = startY;
            _animationTargetY = targetY;
            _animationStartTime = System.Diagnostics.Stopwatch.GetTimestamp();
            _animationActive = true;
            _showAnimationToken = token;

            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnAnimationRendering;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to animate popup window.");
        }
    }

    private void OnAnimationRendering(object? sender, object e)
    {
        if (!_animationActive || _appWindow is null || _isShuttingDown)
        {
            _animationActive = false;
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnAnimationRendering;
            return;
        }

        var elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - _animationStartTime) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        var t = Math.Clamp(elapsedMs / DesignMetrics.PopupAnimationDurationMs, 0.0, 1.0);
        var eased = 1.0 - Math.Pow(1.0 - t, 3.0);
        var y = _animationStartY - (int)Math.Round((_animationStartY - _animationTargetY) * eased);

        try
        {
            _appWindow.Move(new Windows.Graphics.PointInt32(_animationX, y));
        }
        catch
        {
            _animationActive = false;
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnAnimationRendering;
            return;
        }

        if (t >= 1.0)
        {
            _animationActive = false;
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnAnimationRendering;
            try
            {
                _appWindow.Move(new Windows.Graphics.PointInt32(_animationX, _animationTargetY));
            }
            catch
            {
                // best effort
            }
        }
    }

    private (RectInt workArea, int monitorBottom) GetMonitorGeometry()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        var info = new MonitorInfoEx();
        info.cbSize = Marshal.SizeOf<MonitorInfoEx>();
        if (monitor != 0 && GetMonitorInfo(monitor, ref info))
        {
            return (info.rcWork, info.rcMonitor.Bottom);
        }

        var fallback = new RectInt
        {
            Left = 0,
            Top = 0,
            Right = 1920,
            Bottom = 1080,
        };
        return (fallback, 1080);
    }

    private void SetTrayPopupActive(bool active)
    {
        _trayPopupActive = active;
        if (_appWindow?.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = _trayPopupActive;
        }
    }

    private void StartFocusMonitor()
    {
        if (_isShuttingDown || !_closeToTray)
        {
            return;
        }

        _focusMonitorTimer ??= DispatcherQueue.CreateTimer();
        _focusMonitorTimer.Interval = DesignMetrics.FocusMonitorInterval;
        _focusMonitorTimer.IsRepeating = true;
        _focusMonitorTimer.Tick -= HandleFocusMonitorTick;
        _focusMonitorTimer.Tick += HandleFocusMonitorTick;
        if (!_focusMonitorTimer.IsRunning)
        {
            _focusMonitorTimer.Start();
        }
    }

    private void StopFocusMonitor()
    {
        if (_focusMonitorTimer?.IsRunning == true)
        {
            _focusMonitorTimer.Stop();
        }
    }

    private void HandleFocusMonitorTick(DispatcherQueueTimer sender, object args)
    {
        _ = sender;
        _ = args;

        if (_isShuttingDown || !_closeToTray || _appWindow?.IsVisible != true)
        {
            StopFocusMonitor();
            return;
        }

        var hwnd = WindowNative.GetWindowHandle(this);
        if (hwnd == 0)
        {
            return;
        }

        var foreground = GetForegroundWindow();
        if (foreground != 0 && foreground != hwnd)
        {
            HideWindow();
        }
    }

    private static uint GetWindowExStyle(nint hwnd)
    {
        if (nint.Size == 8)
        {
            return unchecked((uint)GetWindowLongPtr64(hwnd, GwlExStyle).ToInt64());
        }

        return unchecked((uint)GetWindowLong32(hwnd, GwlExStyle));
    }

    private static void SetWindowExStyle(nint hwnd, uint style)
    {
        if (nint.Size == 8)
        {
            _ = SetWindowLongPtr64(hwnd, GwlExStyle, (nint)(long)style);
            return;
        }

        _ = SetWindowLong32(hwnd, GwlExStyle, unchecked((int)style));
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong32(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern nint GetWindowLongPtr64(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern int SetWindowLong32(nint hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern nint SetWindowLongPtr64(nint hWnd, int nIndex, nint dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        nint hWnd,
        nint hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint hMonitor, ref MonitorInfoEx lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct RectInt
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int cbSize;
        public RectInt rcMonitor;
        public RectInt rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }
}
