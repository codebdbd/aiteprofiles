using Microsoft.Extensions.Logging;
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace AiteProfiles.Runtime;

public sealed class GlobalHotkeyService : IDisposable
{
    private const uint WmHotKey = 0x0312;
    private const uint WmQuit = 0x0012;
    private const uint ModAlt = 0x0001;
    private const uint ModNoRepeat = 0x4000;
    private const uint Vk4 = 0x34;
    private const int HotkeyId = 1;

    private readonly ILogger<GlobalHotkeyService> _logger;
    private readonly object _sync = new();
    private Thread? _listenerThread;
    private uint? _listenerThreadId;
    private volatile bool _stopRequested;
    private bool _disposed;

    public GlobalHotkeyService(ILogger<GlobalHotkeyService> logger)
    {
        _logger = logger;
    }

    public bool StartShowHotkeyListener(Action onShowRequested)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_sync)
        {
            if (_listenerThread is not null && _listenerThread.IsAlive)
            {
                return false;
            }

            _stopRequested = false;
            _listenerThreadId = null;
            var started = new ManualResetEventSlim(false);
            var registrationDone = new ManualResetEventSlim(false);
            var registrationOk = false;
            var registrationError = 0;

            _listenerThread = new Thread(() =>
            {
                _listenerThreadId = GetCurrentThreadId();
                EnsureMessageQueue();
                started.Set();

                registrationOk = RegisterHotKey(IntPtr.Zero, HotkeyId, ModAlt | ModNoRepeat, Vk4);
                if (!registrationOk)
                {
                    registrationError = Marshal.GetLastWin32Error();
                    _logger.LogWarning("RegisterHotKey Alt+4 failed, error={ErrorCode}", registrationError);
                    registrationDone.Set();
                    return;
                }
                registrationDone.Set();

                try
                {
                    while (!_stopRequested)
                    {
                        var result = GetMessage(out var msg, IntPtr.Zero, 0, 0);
                        if (result == 0 || result == -1)
                        {
                            break;
                        }

                        if (msg.message == WmHotKey && msg.wParam == (UIntPtr)HotkeyId)
                        {
                            onShowRequested();
                        }
                    }
                }
                finally
                {
                    UnregisterHotKey(IntPtr.Zero, HotkeyId);
                }
            })
            {
                IsBackground = true,
                Name = "hotkey-listener",
            };

            _listenerThread.Start();
            started.Wait(TimeSpan.FromSeconds(1));
            registrationDone.Wait(TimeSpan.FromSeconds(1));
            if (!registrationOk)
            {
                _stopRequested = true;
                return false;
            }

            return _listenerThread.IsAlive;
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            _stopRequested = true;
            if (_listenerThreadId is uint threadId)
            {
                PostThreadMessage(threadId, WmQuit, UIntPtr.Zero, IntPtr.Zero);
            }

            if (_listenerThread is not null && _listenerThread.IsAlive)
            {
                _listenerThread.Join(TimeSpan.FromSeconds(1));
            }

            _listenerThread = null;
            _listenerThreadId = null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr hwnd;
        public uint message;
        public UIntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public Point pt;
        public uint lPrivate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int x;
        public int y;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PeekMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    private static void EnsureMessageQueue()
    {
        _ = PeekMessage(out _, IntPtr.Zero, 0, 0, 0);
    }
}
