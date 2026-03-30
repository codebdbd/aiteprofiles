using Microsoft.UI.Xaml;
using System;
using System.Runtime.InteropServices;
using WinRT.Interop;

namespace AiteProfiles.Core.Win32;

public static class WindowActivationService
{
    private const int SwShow = 5;

    public static void BringToFront(Window window)
    {
        try
        {
            var hwnd = WindowNative.GetWindowHandle(window);
            _ = ShowWindow(hwnd, SwShow);
            _ = SetForegroundWindow(hwnd);
        }
        catch
        {
            // best-effort parity with Python bring_to_front
        }
    }

    public static bool IsWindowActive(Window window)
    {
        try
        {
            var hwnd = WindowNative.GetWindowHandle(window);
            return GetForegroundWindow() == hwnd;
        }
        catch
        {
            return false;
        }
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
}
