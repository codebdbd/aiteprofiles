# app/utils.py
from __future__ import annotations

import ctypes
import json
import logging
import os
import sys
import tempfile
from pathlib import Path
from typing import Any

from PyQt6.QtCore import QSize
from PyQt6.QtGui import QColor, QIcon, QPainter, QPixmap
from PyQt6.QtWidgets import QWidget

LOGGER = logging.getLogger(__name__)
ICON_LOGGER = logging.getLogger("app.icons")

_SW_SHOW = 5


def bring_to_front(widget: QWidget) -> None:
    """Force a window to the top using native Win32 API."""
    try:
        hwnd = int(widget.winId())
        ctypes.windll.user32.ShowWindow(hwnd, _SW_SHOW)
        ctypes.windll.user32.SetForegroundWindow(hwnd)
    except Exception:
        LOGGER.debug("Win32 bring_to_front failed")


def is_window_active(widget: QWidget) -> bool:
    """Check if the given widget's window is the foreground window in Windows."""
    try:
        hwnd = int(widget.winId())
        return ctypes.windll.user32.GetForegroundWindow() == hwnd
    except Exception:
        return False


def colorize_icon(path: str | Path, color: QColor | str) -> QIcon:
    """Load an SVG icon and colorize it using the given color."""
    pixmap = QPixmap(str(path))
    if pixmap.isNull():
        return QIcon()

    if isinstance(color, str):
        color = QColor(color)

    painter = QPainter(pixmap)
    painter.setCompositionMode(QPainter.CompositionMode.CompositionMode_SourceIn)
    painter.fillRect(pixmap.rect(), color)
    painter.end()
    return QIcon(pixmap)


def resource_path(rel: str) -> Path:
    """
    Return the resource path.
    - In a packaged .exe (Nuitka): next to the executable file
    - When running from sources (python run.py): next to the app/ package
    - The _MEIPASS branch is kept for compatibility with legacy/PyInstaller builds
    """
    if getattr(sys, "frozen", False):
        base = Path(sys.executable).parent
    elif getattr(sys, "_MEIPASS", None):
        base = Path(getattr(sys, "_MEIPASS"))
    else:
        module_dir = Path(__file__).resolve().parent
        local_path = module_dir / rel
        if local_path.exists():
            return local_path
        parent_path = module_dir.parent / rel
        if parent_path.exists():
            return parent_path
        base = module_dir
    return base / rel


def atomic_write_text(path: str | Path, data: str, *, encoding: str = "utf-8") -> None:
    target = Path(path)
    target.parent.mkdir(parents=True, exist_ok=True)
    fd, tmp_name = tempfile.mkstemp(
        prefix=f".{target.name}.",
        suffix=".tmp",
        dir=str(target.parent),
    )
    try:
        with os.fdopen(fd, "w", encoding=encoding, newline="") as handle:
            handle.write(data)
            handle.flush()
            os.fsync(handle.fileno())
        os.replace(tmp_name, target)
    except Exception:
        try:
            os.remove(tmp_name)
        except OSError:
            pass
        raise


def atomic_write_json(path: str | Path, payload: Any) -> None:
    atomic_write_text(path, json.dumps(payload, ensure_ascii=False), encoding="utf-8")


def log_icon_diagnostics(
    icon_path: str | Path,
    *,
    owner: str,
    requested_size: QSize | tuple[int, int] | None = None,
) -> None:
    path = Path(icon_path)
    if not path.exists():
        ICON_LOGGER.warning("[%s] icon file is missing: %s", owner, path)
        return

    icon = QIcon(str(path))
    if icon.isNull():
        ICON_LOGGER.warning("[%s] QIcon is null for %s", owner, path)
        return

    if requested_size is None:
        size = QSize(24, 24)
    elif isinstance(requested_size, tuple):
        size = QSize(requested_size[0], requested_size[1])
    else:
        size = requested_size

    pixmap = icon.pixmap(size)
    if pixmap.isNull():
        ICON_LOGGER.warning(
            "[%s] QPixmap is null for %s at %sx%s",
            owner,
            path,
            size.width(),
            size.height(),
        )
