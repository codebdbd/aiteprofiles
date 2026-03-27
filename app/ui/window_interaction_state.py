from __future__ import annotations

from PyQt6.QtCore import QPoint, Qt
from PyQt6.QtWidgets import QApplication


def init_window_interaction_state(ui) -> None:
    ui._drag_active = False
    ui._drag_offset = QPoint()
    ui._drag_pressed = False
    ui._drag_start_pos = QPoint()
    ui._drag_frame_pos = QPoint()
    ui._resize_margin = 6
    ui._system_resizing = False
    ui._system_moving = False


def begin_pointer_interaction(ui, global_pos, event=None) -> bool:
    handle = ui.windowHandle()
    if handle is not None:
        try:
            if handle.startSystemMove():
                ui._system_moving = True
                ui._drag_pressed = False
                ui._drag_active = False
                if event is not None:
                    event.accept()
                return True
        except Exception:
            pass
    ui._system_moving = False
    ui._drag_pressed = True
    ui._drag_active = False
    ui._drag_start_pos = global_pos
    ui._drag_frame_pos = ui.frameGeometry().topLeft()
    ui._drag_offset = ui._drag_start_pos - ui._drag_frame_pos
    return False


def try_start_system_resize(ui, pos, event) -> bool:
    edge = None
    if pos.y() <= ui._resize_margin:
        edge = Qt.Edge.TopEdge
    elif pos.y() >= ui.height() - ui._resize_margin:
        edge = Qt.Edge.BottomEdge
    if edge is None:
        return False
    handle = ui.windowHandle()
    if handle is None or not handle.startSystemResize(edge):
        return False
    ui._system_resizing = True
    event.accept()
    return True


def update_drag(ui, global_pos, buttons, event) -> bool:
    if ui._system_resizing or ui._system_moving:
        return False
    if not ui._drag_pressed or not (buttons & Qt.MouseButton.LeftButton):
        return False
    if not ui._drag_active:
        delta = global_pos - ui._drag_start_pos
        if delta.manhattanLength() >= QApplication.startDragDistance():
            ui._drag_active = True
    if ui._drag_active:
        ui.move(global_pos - ui._drag_offset)
        event.accept()
        return True
    return False


def update_resize_cursor(ui, pos) -> None:
    if pos.y() <= ui._resize_margin or pos.y() >= ui.height() - ui._resize_margin:
        ui.setCursor(Qt.CursorShape.SizeVerCursor)
    else:
        ui.unsetCursor()


def finish_pointer_interaction(ui, event=None) -> bool:
    if ui._system_resizing:
        ui._system_resizing = False
        return False
    if ui._system_moving:
        ui._system_moving = False
        return False
    was_dragging = ui._drag_active
    ui._drag_pressed = False
    ui._drag_active = False
    if was_dragging and event is not None:
        event.accept()
        return True
    return was_dragging
