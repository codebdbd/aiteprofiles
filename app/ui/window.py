from __future__ import annotations

from contextlib import contextmanager
import time

from PyQt6.QtCore import QTimer, Qt, pyqtSlot, pyqtSignal
from PyQt6.QtWidgets import QApplication, QSystemTrayIcon, QWidget

from .actions import ProfileActions
from .profile_table import ProfileFilterModel, ProfileTableModel, ROLE_FAVORITE
from ..browser.contracts import BrowserLaunchActions
from ..controllers import IconWarmupController, RefreshController
from ..profiles import ProfilesStore
from ..utils import bring_to_front
from . import interactions, layout, refresh_view, selection, window_interaction_state, window_state


class ChromeProfilesUI(QWidget):
    COL_ICON = 0
    COL_NAME = 1
    COL_EMAIL = 2

    hidden = pyqtSignal()
    shown = pyqtSignal()

    def __init__(self, chrome: BrowserLaunchActions, store: ProfilesStore):
        super().__init__()
        self.chrome = chrome
        self.store = store
        self.actions = ProfileActions(self, self)

        self.setWindowTitle(self.tr("Chrome Profiles"))
        flags = self.windowFlags()
        flags &= ~Qt.WindowType.WindowMaximizeButtonHint
        flags &= ~Qt.WindowType.WindowFullscreenButtonHint
        flags |= Qt.WindowType.FramelessWindowHint
        self.setWindowFlags(flags)

        self.last_sort_col = self.COL_NAME
        self.last_sort_order = Qt.SortOrder.AscendingOrder

        self._last_launch_folder = ""
        self._last_launch_path = ""
        self._refresh = RefreshController(store, self)
        self._refresh.refreshed.connect(self._on_refresh_done)
        self._refresh.failed.connect(self._refresh_fail)
        self._refresh.busy_changed.connect(self._set_refresh_busy)
        self._prev_focus = None
        window_interaction_state.init_window_interaction_state(self)
        self._close_to_tray = False
        self._initial_load_done = False
        self._drag_active = False
        self._transient_ui_depth = 0
        self._last_pipe_toggle_at = 0.0
        self._pipe_toggle_debounce_s = 0.2
        self._tray_icon: QSystemTrayIcon | None = None
        self._tray_mode_enabled = False
        self._tray_popup_active = False

        self._source_model = ProfileTableModel(self)
        self._filter_model = ProfileFilterModel(self)
        self._filter_model.setSourceModel(self._source_model)
        self._icon_warmup = IconWarmupController(self._source_model, self)

        self._search_timer = QTimer(self)
        self._search_timer.setSingleShot(True)
        self._search_timer.setInterval(120)
        self._search_timer.timeout.connect(self._apply_filter_now)

        self.favorite_role = ROLE_FAVORITE
        layout.build_window(self)
        interactions.install_shortcuts(self)
        self._reload_model()
        self.apply_filter()

        QTimer.singleShot(0, self._initial_refresh)

    def _initial_refresh(self) -> None:
        self.refresh_async(_initial=True)

    def _reload_model(self) -> None:
        refresh_view.reload_model(self)

    def _update_best_ts(self, profiles) -> None:
        refresh_view.update_best_ts(self, profiles)

    def _on_search_changed(self, _=None) -> None:
        self._search_timer.start()

    def _apply_filter_now(self) -> None:
        self._filter_model.set_query(self.search.text())

    def apply_filter(self, _=None) -> None:
        self._search_timer.stop()
        self._apply_filter_now()

    def showEvent(self, event):
        super().showEvent(event)
        layout.lock_controls_bar(self)
        self.shown.emit()

    def hideEvent(self, event):
        super().hideEvent(event)
        self._drag_active = False
        self._set_tray_popup_active(False)
        self.hidden.emit()

    def closeEvent(self, event):
        if self._close_to_tray:
            event.ignore()
            self.hide()
            return
        self.save_window_geometry()
        super().closeEvent(event)

    def enable_tray_mode(self, enabled: bool = True) -> None:
        window_state.enable_tray_mode(self, enabled)

    def exit_app(self, _=False) -> None:
        if self._close_to_tray:
            self.hide()
            return
        self.close()
        app = QApplication.instance()
        if app is not None:
            app.quit()

    def set_tray_icon(self, tray_icon: QSystemTrayIcon | None) -> None:
        self._tray_icon = tray_icon

    def _apply_window_flags(self) -> None:
        flags = self.windowFlags()
        if self._tray_mode_enabled:
            flags |= Qt.WindowType.Tool
        else:
            flags &= ~Qt.WindowType.Tool
        if self._tray_popup_active:
            flags |= Qt.WindowType.WindowStaysOnTopHint
        else:
            flags &= ~Qt.WindowType.WindowStaysOnTopHint
        self.setWindowFlags(flags)

    def _set_tray_popup_active(self, active: bool) -> None:
        if self._tray_popup_active == active:
            return
        self._tray_popup_active = active
        was_visible = self.isVisible()
        self._apply_window_flags()
        if was_visible:
            self.show()

    def show_window(self) -> None:
        self._present_window()

    def hide_window(self) -> None:
        self._request_hide()

    def shutdown(self) -> None:
        self._search_timer.stop()
        self._icon_warmup.stop()
        self._refresh.shutdown()
        if self._tray_icon is not None:
            self._tray_icon.hide()

    def _present_window(self) -> None:
        self._set_tray_popup_active(self._tray_mode_enabled)
        self.position_right_with_bottom_offset(0)
        self.show()
        if self.isMinimized():
            self.setWindowState(self.windowState() & ~Qt.WindowState.WindowMinimized)
        self.raise_()
        self.activateWindow()
        bring_to_front(self)
        QTimer.singleShot(0, self.raise_)
        QTimer.singleShot(0, self.activateWindow)
        QTimer.singleShot(0, lambda: bring_to_front(self))

    def _request_hide(self) -> None:
        if not self.isVisible():
            return
        if self._transient_ui_depth > 0:
            return
        if self._drag_active:
            return
        if QApplication.activeModalWidget() or QApplication.activePopupWidget():
            return
        self._set_tray_popup_active(False)
        self.hide()

    @pyqtSlot()
    def _show_from_pipe(self) -> None:
        now = time.monotonic()
        if (now - self._last_pipe_toggle_at) < self._pipe_toggle_debounce_s:
            return
        self._last_pipe_toggle_at = now
        if self.isVisible() and not self.isMinimized():
            self._request_hide()
        else:
            self._present_window()

    def begin_transient_ui(self) -> None:
        self._transient_ui_depth += 1

    def end_transient_ui(self) -> None:
        if self._transient_ui_depth > 0:
            self._transient_ui_depth -= 1

    @contextmanager
    def transient_ui_guard(self):
        self.begin_transient_ui()
        try:
            yield
        finally:
            self.end_transient_ui()

    def position_near_taskbar(self, anchor_rect=None) -> None:
        window_state.position_near_taskbar(self, anchor_rect)

    def position_right_with_bottom_offset(self, bottom_offset: int = 0) -> None:
        window_state.position_right_with_bottom_offset(self, bottom_offset)

    def load_window_geometry(self) -> bool:
        return window_state.load_window_geometry(self)

    def save_window_geometry(self) -> None:
        window_state.save_window_geometry(self)

    def _lock_controls_bar(self) -> None:
        layout.lock_controls_bar(self)

    def auto_size_window(self) -> None:
        layout.auto_size_window(self)

    def current_from_table(self):
        return selection.current_from_table(self)

    def filtered_row_count(self) -> int:
        return selection.filtered_row_count(self)

    def current_table_row(self) -> int:
        return selection.current_table_row(self)

    def focus_table_row(self, row: int) -> None:
        selection.focus_table_row(self, row)

    def set_hover_row_from_pos(self, pos) -> None:
        selection.set_hover_row_from_pos(self, pos)

    def clear_hover_row(self) -> None:
        selection.clear_hover_row(self)

    def apply_table_sort(self) -> None:
        selection.apply_table_sort(self)

    def selected_folders_from_table(self) -> list[str]:
        return selection.selected_folders_from_table(self)

    def selected_profiles_from_table(self) -> list[tuple[str, str, str]]:
        return selection.selected_profiles_from_table(self)

    def selected_rows_count(self) -> int:
        return selection.selected_rows_count(self)

    def ensure_context_row_selected(self, pos) -> None:
        selection.ensure_context_row_selected(self, pos)

    def focus_search(self, _=False) -> None:
        selection.focus_search(self, _)

    def escape_action(self, _=False) -> None:
        selection.escape_action(self, _)

    def eventFilter(self, obj, event):
        if interactions.event_filter(self, obj, event):
            return True
        return super().eventFilter(obj, event)

    def on_header_clicked(self, col: int) -> None:
        interactions.on_header_clicked(self, col)

    def mousePressEvent(self, event):
        interactions.mouse_press(self, event)
        super().mousePressEvent(event)

    def mouseMoveEvent(self, event):
        if interactions.mouse_move(self, event):
            return
        super().mouseMoveEvent(event)

    def mouseReleaseEvent(self, event):
        if interactions.mouse_release(self, event):
            return
        super().mouseReleaseEvent(event)

    def refresh_async(self, _=False, *, _initial: bool = False) -> None:
        self._icon_warmup.stop()
        self._refresh.start(initial=_initial)

    def is_refreshing(self) -> bool:
        return self._refresh.is_refreshing()

    def _set_refresh_busy(self, busy: bool) -> None:
        refresh_view.set_refresh_busy(self, busy)

    def _on_refresh_done(self, initial: bool) -> None:
        refresh_view.on_refresh_done(self, initial)

    def _refresh_fail(self, msg: str) -> None:
        refresh_view.refresh_fail(self, msg)

    def copy_email(self, _=False):
        self.actions.copy_email()

    def open_selected_folder(self, _=False):
        self.actions.open_selected_folder()

    def open_selected_profile(self, _=False):
        self.actions.open_selected_profile()

    def open_selected_profiles(self, _=False):
        self.actions.launch_selected_profiles()

    def open_profile_picker(self, _=False):
        self.actions.open_profile_picker()

    def context_menu(self, pos):
        self.actions.context_menu(pos)

    def is_favorite(self, folder: str, path: str) -> bool:
        return self.store.is_favorite(folder, path)

    def set_favorite(self, folder: str, path: str, value: bool) -> None:
        key = (folder, path)
        self.store.mark_favorite(folder, path, value)
        self._source_model.update_favorite(folder, path, value)
        self._filter_model.invalidate()
        self.table.select_by_key(key)
