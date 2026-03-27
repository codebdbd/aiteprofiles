from __future__ import annotations

from PyQt6.QtCore import Qt
from PyQt6.QtWidgets import QApplication, QMessageBox

from ..profiles import Profile


def reload_model(ui) -> None:
    profiles = ui.store.snapshot_profiles()
    ui._source_model.set_profiles(profiles)
    update_best_ts(ui, profiles)
    ui._icon_warmup.restart()


def update_best_ts(ui, profiles: list[Profile]) -> None:
    ui._last_launch_folder = ""
    ui._last_launch_path = ""
    best_ts = -1
    for profile in profiles:
        if profile.last_ts > best_ts:
            best_ts = profile.last_ts
            ui._last_launch_folder = profile.folder
            ui._last_launch_path = profile.path


def set_refresh_busy(ui, busy: bool) -> None:
    if busy:
        ui._prev_focus = QApplication.focusWidget()
        QApplication.setOverrideCursor(Qt.CursorShape.WaitCursor)
        ui.btn_refresh.setEnabled(False)
        ui.btn_exit.setEnabled(False)
        return
    try:
        QApplication.restoreOverrideCursor()
    except Exception:
        pass
    if ui._prev_focus is not None:
        try:
            ui._prev_focus.setFocus()
        except Exception:
            pass
    ui._prev_focus = None
    ui.btn_refresh.setEnabled(True)
    ui.btn_exit.setEnabled(True)


def on_refresh_done(ui, initial: bool) -> None:
    reload_model(ui)
    ui.apply_filter()
    if initial and not ui._initial_load_done:
        ui._initial_load_done = True
        if ui.isVisible():
            ui.auto_size_window()
            if ui._filter_model.rowCount() > 0:
                ui.table.setCurrentIndex(ui._filter_model.index(0, ui.COL_NAME))
                ui.table.setFocus()


def refresh_fail(ui, msg: str) -> None:
    with ui.transient_ui_guard():
        QMessageBox.critical(ui, ui.tr("Refresh Failed"), msg)
