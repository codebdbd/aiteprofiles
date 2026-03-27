from __future__ import annotations

import logging
import threading
import time
from typing import Any, cast

from PyQt6.QtCore import QMetaObject, Qt as QtCoreQt


LOGGER = logging.getLogger(__name__)
_MUTEX_HANDLE = None


class MutexAcquireError(RuntimeError):
    pass


def acquire_mutex(mutex_name: str) -> bool:
    """Acquire a named Windows mutex. Returns False when another instance already owns it."""
    global _MUTEX_HANDLE
    import ctypes
    import ctypes.wintypes

    ERROR_ALREADY_EXISTS = 183

    _MUTEX_HANDLE = ctypes.windll.kernel32.CreateMutexW(
        None,
        True,
        mutex_name,
    )
    if not _MUTEX_HANDLE:
        raise MutexAcquireError(f"CreateMutexW failed for {mutex_name!r}")
    last_error = ctypes.windll.kernel32.GetLastError()
    return last_error != ERROR_ALREADY_EXISTS


def send_show_signal(pipe_name: str) -> bool:
    try:
        import win32file

        handle = cast(
            int,
            win32file.CreateFile(
                pipe_name,
                win32file.GENERIC_WRITE,
                0,
                None,
                win32file.OPEN_EXISTING,
                0,
                None,
            ),
        )
        win32file.WriteFile(handle, b"show")
        win32file.CloseHandle(handle)
        return True
    except Exception as exc:
        LOGGER.debug("Failed to send show signal via %s: %s", pipe_name, exc)
        return False


def request_pipe_stop(pipe_name: str) -> None:
    try:
        import win32file

        handle = cast(
            int,
            win32file.CreateFile(
                pipe_name,
                win32file.GENERIC_WRITE,
                0,
                None,
                win32file.OPEN_EXISTING,
                0,
                None,
            ),
        )
        try:
            win32file.WriteFile(handle, b"stop")
        finally:
            win32file.CloseHandle(handle)
    except Exception as exc:
        LOGGER.debug("Failed to request pipe stop via %s: %s", pipe_name, exc)


def start_pipe_server(window, stop_event: threading.Event, *, pipe_name: str) -> threading.Thread:
    """Listen for named-pipe show signals in a background thread and forward them to the UI."""
    import win32file
    import win32pipe

    reconnect_delay = 0.1

    def listen() -> None:
        while not stop_event.is_set():
            pipe = None
            try:
                pipe = cast(
                    int,
                    win32pipe.CreateNamedPipe(
                        pipe_name,
                        win32pipe.PIPE_ACCESS_INBOUND,
                        win32pipe.PIPE_TYPE_BYTE | win32pipe.PIPE_WAIT,
                        1,
                        64,
                        64,
                        0,
                        cast(Any, None),
                    ),
                )
                win32pipe.ConnectNamedPipe(pipe, cast(Any, None))
                _, data = win32file.ReadFile(pipe, 64)
                if data == b"show":
                    QMetaObject.invokeMethod(
                        window,
                        "_show_from_pipe",
                        QtCoreQt.ConnectionType.QueuedConnection,
                    )
                elif data == b"stop":
                    LOGGER.debug("Pipe listener received stop request on %s", pipe_name)
                    return
            except Exception as exc:
                if stop_event.is_set():
                    return
                LOGGER.warning("Named pipe listener error on %s: %s", pipe_name, exc)
                time.sleep(reconnect_delay)
            finally:
                if pipe:
                    try:
                        win32file.CloseHandle(pipe)
                    except Exception:
                        pass

    thread = threading.Thread(target=listen, daemon=True, name="single-instance-pipe")
    thread.start()
    return thread
