from __future__ import annotations

import logging
import os
from collections.abc import Callable

from PyQt6.QtCore import QCoreApplication
from PyQt6.QtGui import QAction, QIcon, QColor
from PyQt6.QtWidgets import QApplication, QMenu, QSystemTrayIcon

from ..config import APP_ABOUT_URL
from ..utils import colorize_icon
from ..style import ICON_COLOR

LOGGER = logging.getLogger(__name__)


def _tr(text: str) -> str:
    return QCoreApplication.translate("tray_menu", text)


def _guarded_callback(name: str, callback: Callable[[], None]) -> Callable[[], None]:
    def wrapped() -> None:
        try:
            callback()
        except Exception:
            LOGGER.exception("Tray callback %s failed", name)

    return wrapped


def create_tray_icon(
    *,
    app: QApplication,
    tray_icon_path: str,
    open_icon_path: str,
    close_icon_path: str,
    info_icon_path: str,
    tooltip: str,
    on_toggle: Callable[[], None],
    on_quit: Callable[[], None],
    on_about: Callable[[], None] | None = None,
) -> QSystemTrayIcon:
    tray_icon = QSystemTrayIcon(QIcon(tray_icon_path), app)
    tray_icon.setToolTip(tooltip)

    tray_menu = QMenu()
    color = QColor(ICON_COLOR)
    guarded_toggle = _guarded_callback("toggle", on_toggle)
    guarded_quit = _guarded_callback("quit", on_quit)
    if on_about is None:
        on_about = lambda: os.startfile(APP_ABOUT_URL)
    guarded_about = _guarded_callback("about", on_about)

    action_toggle = QAction(colorize_icon(open_icon_path, color), _tr("Open"), tray_icon)
    action_about = QAction(colorize_icon(info_icon_path, color), _tr("About"), tray_icon)
    action_exit = QAction(colorize_icon(close_icon_path, color), _tr("Close"), tray_icon)

    def on_tray_activated(reason) -> None:
        if reason in (
            QSystemTrayIcon.ActivationReason.Trigger,
            QSystemTrayIcon.ActivationReason.DoubleClick,
        ):
            guarded_toggle()

    action_toggle.triggered.connect(guarded_toggle)
    action_about.triggered.connect(guarded_about)
    action_exit.triggered.connect(guarded_quit)

    tray_menu.addAction(action_toggle)
    tray_menu.addAction(action_about)
    tray_menu.addSeparator()
    tray_menu.addAction(action_exit)

    tray_icon.setContextMenu(tray_menu)
    tray_icon.activated.connect(on_tray_activated)
    return tray_icon
