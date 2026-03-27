from __future__ import annotations

from typing import TYPE_CHECKING

from PyQt6.QtCore import QByteArray, QSettings
from PyQt6.QtGui import QCursor, QGuiApplication

if TYPE_CHECKING:
    from .window import ChromeProfilesUI


def enable_tray_mode(ui: "ChromeProfilesUI", enabled: bool = True) -> None:
    ui._close_to_tray = enabled
    ui._tray_mode_enabled = enabled
    was_visible = ui.isVisible()
    ui._set_tray_popup_active(False)
    ui._apply_window_flags()
    if was_visible:
        ui._present_window()


def position_near_taskbar(ui: "ChromeProfilesUI", anchor_rect=None) -> None:
    screen = None
    if anchor_rect is not None and hasattr(anchor_rect, "isValid") and anchor_rect.isValid():
        screen = QGuiApplication.screenAt(anchor_rect.center())
    if screen is None:
        screen = QGuiApplication.screenAt(QCursor.pos()) or QGuiApplication.primaryScreen()
    if screen is None:
        return
    available = screen.availableGeometry()
    size = ui.frameGeometry().size()
    margin = 8
    if anchor_rect is not None and hasattr(anchor_rect, "isValid") and anchor_rect.isValid():
        x = anchor_rect.right() - size.width() + 1
        y = anchor_rect.top() - size.height() - margin
    else:
        x = available.x() + available.width() - size.width() - margin
        y = available.y() + available.height() - size.height() - margin
    max_x = available.x() + available.width() - size.width() - margin
    max_y = available.y() + available.height() - size.height() - margin
    ui.move(
        max(available.x() + margin, min(x, max_x)),
        max(available.y() + margin, min(y, max_y)),
    )


def position_right_with_bottom_offset(ui: "ChromeProfilesUI", bottom_offset: int = 0) -> None:
    screen = QGuiApplication.screenAt(QCursor.pos()) or QGuiApplication.primaryScreen()
    if screen is None:
        return
    available = screen.availableGeometry()
    size = ui.frameGeometry().size()
    x = available.x() + available.width() - size.width()
    y = available.y() + available.height() - size.height() - bottom_offset
    y = max(available.y(), min(y, available.y() + available.height() - size.height()))
    ui.move(x, y)


def load_window_geometry(ui: "ChromeProfilesUI") -> bool:
    settings = QSettings()
    data = settings.value("window/geometry")
    if isinstance(data, QByteArray):
        try:
            return ui.restoreGeometry(data)
        except Exception:
            return False
    if isinstance(data, (bytes, bytearray)):
        try:
            return ui.restoreGeometry(QByteArray(data))
        except Exception:
            return False
    return False


def save_window_geometry(ui: "ChromeProfilesUI") -> None:
    QSettings().setValue("window/geometry", ui.saveGeometry())
