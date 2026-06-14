using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using AiteProfiles.Core.Localization;

namespace AiteProfiles.Runtime;

public sealed class TrayIconService : IDisposable
{
    private const uint WmApp = 0x8000;
    private const uint TrayCallbackMessage = WmApp + 77;
    private const uint WmCommand = 0x0111;
    private const uint WmLButtonUp = 0x0202;
    private const uint WmLButtonDblClk = 0x0203;
    private const uint WmRButtonUp = 0x0205;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint MfString = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint TpmLeftAlign = 0x0000;
    private const uint TpmBottomAlign = 0x0020;
    private const uint TpmRightButton = 0x0002;
    private const int GwlId = -12;
    private const int OpenMenuId = 1001;
    private const int HideMenuId = 1002;
    private const int AboutMenuId = 1003;
    private const int QuitMenuId = 1004;
    private const int TrayIconId = 1;
    private const int IdiApplication = 32512;

    private readonly ILogger<TrayIconService> _logger;
    private readonly SubclassProc _subclassProc;
    private readonly UIntPtr _subclassId = (UIntPtr)1;

    private nint _ownerHwnd;
    private nint _menuHandle;
    private nint _iconHandle;
    private Action? _onOpenOrShow;
    private Action? _onHide;
    private Action? _onQuit;
    private Action? _onAbout;
    private bool _subclassAttached;
    private bool _disposed;

    public TrayIconService(ILogger<TrayIconService> logger)
    {
        _logger = logger;
        _subclassProc = HandleWindowMessage;
    }

    public bool IsCreated { get; private set; }
    public bool IsVisible { get; private set; }
    public string? TrayIconPath { get; private set; }
    public string? Tooltip { get; private set; }

    public bool CreateAndShow(
        nint ownerHwnd,
        string trayIconPath,
        string tooltip,
        Action onOpenOrShow,
        Action onHide,
        Action onQuit,
        Action? onAbout = null,
        string? aboutUrl = null)
    {
        if (_disposed)
        {
            return false;
        }

        DisposeNativeHandles();

        if (ownerHwnd == 0)
        {
            _logger.LogWarning("Tray owner window handle is invalid.");
            return false;
        }

        TrayIconPath = trayIconPath;
        Tooltip = tooltip;
        _ownerHwnd = ownerHwnd;
        _onOpenOrShow = GuardedCallback("open/show", onOpenOrShow);
        _onHide = GuardedCallback("hide", onHide);
        _onQuit = GuardedCallback("quit", onQuit);
        _onAbout = GuardedCallback("about", onAbout ?? (() =>
        {
            if (!string.IsNullOrWhiteSpace(aboutUrl))
            {
                OpenExternal(aboutUrl);
            }
        }));

        try
        {
            if (!string.IsNullOrWhiteSpace(trayIconPath) && File.Exists(trayIconPath))
            {
                _iconHandle = LoadImageW(0, trayIconPath, 1, 0, 0, 0x00000010);
            }
            else
            {
                _logger.LogWarning("Tray icon file is missing: {TrayIconPath}. Falling back to system icon.", trayIconPath);
            }

            if (_iconHandle == 0)
            {
                _iconHandle = LoadIconW(0, (nint)IdiApplication);
                if (_iconHandle == 0)
                {
                    _logger.LogWarning("Failed to load tray icon from {TrayIconPath} and fallback system icon.", trayIconPath);
                    return false;
                }
            }

            if (!SetWindowSubclass(_ownerHwnd, _subclassProc, _subclassId, UIntPtr.Zero))
            {
                _logger.LogWarning("SetWindowSubclass failed for tray owner window.");
                return false;
            }

            _subclassAttached = true;
            _menuHandle = CreatePopupMenu();
            if (_menuHandle == 0)
            {
                _logger.LogWarning("CreatePopupMenu failed for tray menu.");
                return false;
            }

            _ = AppendMenuW(_menuHandle, MfString, OpenMenuId, AppText.Get("Tray.Open"));
            _ = AppendMenuW(_menuHandle, MfString, HideMenuId, AppText.Get("Tray.Hide"));
            _ = AppendMenuW(_menuHandle, MfString, AboutMenuId, AppText.Get("Tray.About"));
            _ = AppendMenuW(_menuHandle, MfSeparator, 0, null);
            _ = AppendMenuW(_menuHandle, MfString, QuitMenuId, AppText.Get("Tray.Close"));

            var notifyData = CreateNotifyIconData(tooltip);
            var added = Shell_NotifyIconW(NimAdd, ref notifyData);
            if (!added)
            {
                _logger.LogWarning("Shell_NotifyIcon(NIM_ADD) failed.");
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to create tray icon.");
            DisposeNativeHandles();
            return false;
        }

        IsCreated = true;
        IsVisible = true;
        return true;
    }

    public void Show()
    {
        if (_disposed)
        {
            return;
        }

        if (!IsCreated || IsVisible)
        {
            return;
        }

        var notifyData = CreateNotifyIconData(Tooltip ?? string.Empty);
        _ = Shell_NotifyIconW(NimAdd, ref notifyData);
        IsVisible = true;
    }

    public void Hide()
    {
        if (_disposed)
        {
            return;
        }

        if (!IsCreated || !IsVisible)
        {
            return;
        }

        var notifyData = CreateNotifyIconData(Tooltip ?? string.Empty);
        _ = Shell_NotifyIconW(NimDelete, ref notifyData);
        IsVisible = false;
    }

    public void InvokeOpenOrShowAction()
    {
        if (_disposed)
        {
            return;
        }

        _onOpenOrShow?.Invoke();
    }

    public void InvokeHideAction()
    {
        if (_disposed)
        {
            return;
        }

        _onHide?.Invoke();
    }

    public void InvokeQuitAction()
    {
        if (_disposed)
        {
            return;
        }

        _onQuit?.Invoke();
    }

    public void InvokeAboutAction()
    {
        if (_disposed)
        {
            return;
        }

        _onAbout?.Invoke();
    }

    private nint HandleWindowMessage(
        nint hWnd,
        uint msg,
        nuint wParam,
        nint lParam,
        nuint uIdSubclass,
        nuint dwRefData)
    {
        _ = uIdSubclass;
        _ = dwRefData;

        if (msg == TrayCallbackMessage && unchecked((uint)lParam.ToInt64()) is WmLButtonUp or WmLButtonDblClk)
        {
            _onOpenOrShow?.Invoke();
            return 0;
        }

        if (msg == TrayCallbackMessage && unchecked((uint)lParam.ToInt64()) == WmRButtonUp)
        {
            ShowContextMenu(hWnd);
            return 0;
        }

        if (msg == WmCommand)
        {
            var command = unchecked((uint)(wParam & 0xFFFF));
            switch (command)
            {
                case OpenMenuId:
                    _onOpenOrShow?.Invoke();
                    return 0;
                case HideMenuId:
                    _onHide?.Invoke();
                    return 0;
                case AboutMenuId:
                    _onAbout?.Invoke();
                    return 0;
                case QuitMenuId:
                    _onQuit?.Invoke();
                    return 0;
            }
        }

        return DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    private void ShowContextMenu(nint hWnd)
    {
        if (_menuHandle == 0)
        {
            return;
        }

        _ = GetCursorPos(out var point);
        _ = SetForegroundWindow(hWnd);
        _ = TrackPopupMenu(
            _menuHandle,
            TpmLeftAlign | TpmBottomAlign | TpmRightButton,
            point.X,
            point.Y,
            0,
            hWnd,
            0);
    }

    private NotifyIconData CreateNotifyIconData(string tooltip)
    {
        var data = new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
            hWnd = _ownerHwnd,
            uID = TrayIconId,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = TrayCallbackMessage,
            hIcon = _iconHandle,
            szTip = TruncateTooltip(tooltip),
        };

        return data;
    }

    private static string TruncateTooltip(string tooltip)
    {
        if (tooltip.Length <= 127)
        {
            return tooltip;
        }

        return tooltip[..127];
    }

    private Action GuardedCallback(string name, Action callback)
    {
        return () =>
        {
            try
            {
                callback();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Tray callback {Name} failed", name);
            }
        };
    }

    private static void OpenExternal(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"External process start failed: {ex.GetType().Name}");
        }
    }

    private void DisposeNativeHandles()
    {
        try
        {
            if (_ownerHwnd != 0 && IsCreated)
            {
                var notifyData = CreateNotifyIconData(Tooltip ?? string.Empty);
                _ = Shell_NotifyIconW(NimDelete, ref notifyData);
            }
        }
        catch
        {
            // best effort
        }

        if (_subclassAttached && _ownerHwnd != 0)
        {
            _ = RemoveWindowSubclass(_ownerHwnd, _subclassProc, _subclassId);
            _subclassAttached = false;
        }

        if (_menuHandle != 0)
        {
            _ = DestroyMenu(_menuHandle);
            _menuHandle = 0;
        }

        if (_iconHandle != 0)
        {
            _ = DestroyIcon(_iconHandle);
            _iconHandle = 0;
        }

        IsCreated = false;
        IsVisible = false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisposeNativeHandles();
        TrayIconPath = null;
        Tooltip = null;
        _onOpenOrShow = null;
        _onHide = null;
        _onQuit = null;
        _onAbout = null;
        _ownerHwnd = 0;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize;
        public nint hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public nint hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public nint hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint SubclassProc(
        nint hWnd,
        uint msg,
        nuint wParam,
        nint lParam,
        nuint uIdSubclass,
        nuint dwRefData);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern nint LoadImageW(nint hInst, string name, uint type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern nint LoadIconW(nint hInstance, nint lpIconName);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIconW(uint message, ref NotifyIconData notifyData);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, UIntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hWnd, uint msg, nuint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenuW(nint hMenu, uint flags, int itemId, string? itemText);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(nint hMenu);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(nint hIcon);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(nint hMenu, uint flags, int x, int y, int reserved, nint hWnd, nint rect);
}
