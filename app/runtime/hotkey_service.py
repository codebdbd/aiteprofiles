import logging
import threading

from PyQt6.QtCore import QMetaObject, Qt as QtCoreQt


LOGGER = logging.getLogger(__name__)


def register_show_hotkey(app, window) -> None:
    import ctypes
    import ctypes.wintypes

    WM_HOTKEY = 0x0312
    WM_QUIT = 0x0012
    MOD_ALT = 0x0001
    HOTKEY_ID = 1
    VK_4 = 0x34
    listener_tid: list[int] = []

    def listener() -> None:
        listener_tid.append(ctypes.windll.kernel32.GetCurrentThreadId())
        ok = ctypes.windll.user32.RegisterHotKey(None, HOTKEY_ID, MOD_ALT, VK_4)
        if not ok:
            LOGGER.warning(
                "RegisterHotKey Alt+4 failed, error=%d",
                ctypes.windll.kernel32.GetLastError(),
            )
            return
        msg = ctypes.wintypes.MSG()
        while True:
            result = ctypes.windll.user32.GetMessageW(ctypes.byref(msg), None, 0, 0)
            if result == 0 or result == -1:
                break
            if msg.message == WM_HOTKEY and msg.wParam == HOTKEY_ID:
                QMetaObject.invokeMethod(
                    window,
                    "_show_from_pipe",
                    QtCoreQt.ConnectionType.QueuedConnection,
                )
        ctypes.windll.user32.UnregisterHotKey(None, HOTKEY_ID)

    threading.Thread(target=listener, daemon=True, name="hotkey-listener").start()

    def stop_hotkey() -> None:
        if listener_tid:
            ctypes.windll.user32.PostThreadMessageW(listener_tid[0], WM_QUIT, 0, 0)

    app.aboutToQuit.connect(stop_hotkey)
