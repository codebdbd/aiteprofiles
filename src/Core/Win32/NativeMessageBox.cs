using System;
using System.Runtime.InteropServices;

namespace AiteProfiles.Core.Win32;

public static class NativeMessageBox
{
    private const uint MbOk = 0x00000000;
    private const uint MbIconError = 0x00000010;
    private const uint MbIconWarning = 0x00000030;
    private const uint MbTaskModal = 0x00002000;

    public static void ShowError(string title, string message)
    {
        _ = MessageBoxW(0, message, title, MbOk | MbIconError | MbTaskModal);
    }

    public static void ShowWarning(string title, string message)
    {
        _ = MessageBoxW(0, message, title, MbOk | MbIconWarning | MbTaskModal);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint hWnd, string text, string caption, uint type);
}
