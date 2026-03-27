from __future__ import annotations

from typing import Any

from PyQt6.QtCore import QEvent, Qt
from PyQt6.QtGui import QKeySequence, QMouseEvent, QShortcut
from PyQt6.QtWidgets import QWidget

from . import window_interaction_state
from .interaction_context import InteractionContext


def install_shortcuts(ui: InteractionContext) -> None:
    def sc(seq: str | Qt.Key, fn: Any) -> None:
        shortcut = QShortcut(QKeySequence(seq) if isinstance(seq, str) else QKeySequence(seq), ui)
        shortcut.setContext(Qt.ShortcutContext.WidgetWithChildrenShortcut)
        shortcut.activated.connect(fn)

    sc("F5", ui.refresh_async)
    sc("Ctrl+F", ui.focus_search)
    sc("Ctrl+C", ui.copy_email)
    sc("Ctrl+O", ui.open_selected_folder)
    sc(Qt.Key.Key_Escape, ui.escape_action)


def event_filter(ui: InteractionContext, obj: object, event: object) -> bool:
    if isinstance(obj, QWidget) and obj.window() is not ui:
        return False

    if obj == ui.table.viewport():
        if event.type() == QEvent.Type.MouseMove:
            ui.set_hover_row_from_pos(event.position().toPoint())
        elif event.type() == QEvent.Type.Leave:
            ui.clear_hover_row()
        return False

    if event.type() == QEvent.Type.KeyPress:
        key = event.key()
        if obj == ui.search and key == Qt.Key.Key_Down and ui.filtered_row_count() > 0:
            ui.focus_table_row(ui.current_table_row())
            return True
        if obj is ui.btn_refresh and key in (Qt.Key.Key_Up, Qt.Key.Key_Down):
            if ui.filtered_row_count() > 0:
                ui.focus_table_row(ui.current_table_row())
                return True

    return False


def on_header_clicked(ui: InteractionContext, col: int) -> None:
    header = ui.table.horizontalHeader()
    if col == ui.COL_ICON:
        header.setSortIndicator(ui.last_sort_col, ui.last_sort_order)
        return
    if col == ui.last_sort_col:
        ui.last_sort_order = (
            Qt.SortOrder.DescendingOrder
            if ui.last_sort_order == Qt.SortOrder.AscendingOrder
            else Qt.SortOrder.AscendingOrder
        )
    else:
        ui.last_sort_col = col
        ui.last_sort_order = Qt.SortOrder.AscendingOrder
    header.setSortIndicator(ui.last_sort_col, ui.last_sort_order)
    ui.apply_table_sort()


def mouse_press(ui: InteractionContext, event: object) -> None:
    if not isinstance(event, QMouseEvent):
        return
    if event.button() != Qt.MouseButton.LeftButton:
        return
    local_pos = event.position().toPoint()
    if window_interaction_state.try_start_system_resize(ui, local_pos, event):
        return
    if _is_pointer_over_interactive_child(ui, local_pos):
        return
    window_interaction_state.begin_pointer_interaction(ui, event.globalPosition().toPoint(), event)


def mouse_move(ui: InteractionContext, event: object) -> bool:
    if not isinstance(event, QMouseEvent):
        return False
    local_pos = event.position().toPoint()
    if window_interaction_state.update_drag(ui, event.globalPosition().toPoint(), event.buttons(), event):
        return True
    window_interaction_state.update_resize_cursor(ui, local_pos)
    return False


def mouse_release(ui: InteractionContext, event: object) -> bool:
    if not isinstance(event, QMouseEvent):
        return False
    return window_interaction_state.finish_pointer_interaction(ui, event)


def _is_pointer_over_interactive_child(ui: InteractionContext, pos) -> bool:
    widget = ui.childAt(pos)
    if widget is None:
        return False
    if widget is ui or widget is ui.controls_bar:
        return False
    if ui.controls_bar.isAncestorOf(widget):
        return widget in (ui.search, ui.btn_refresh, ui.btn_exit)
    return (
        widget is ui.table
        or widget is ui.frame
        or ui.table.isAncestorOf(widget)
        or ui.frame.isAncestorOf(widget)
    )
