from __future__ import annotations

from typing import Protocol

from PyQt6.QtWidgets import QFrame, QLineEdit, QPushButton, QWidget

from .widgets import ProfilesTable, RowDelegate


class InteractionContext(Protocol):
    search: QLineEdit
    btn_refresh: QPushButton
    btn_exit: QPushButton
    controls_bar: QWidget
    frame: QFrame
    table: ProfilesTable
    delegate: RowDelegate

    def childAt(self, pos): ...

    def refresh_async(self, _=False, *, _initial: bool = False) -> None: ...

    def focus_search(self, _=False) -> None: ...

    def copy_email(self, _=False) -> None: ...

    def open_selected_folder(self, _=False) -> None: ...

    def escape_action(self, _=False) -> None: ...

    def filtered_row_count(self) -> int: ...

    def focus_table_row(self, row: int) -> None: ...

    def current_table_row(self) -> int: ...

    def set_hover_row_from_pos(self, pos) -> None: ...

    def clear_hover_row(self) -> None: ...

    def apply_table_sort(self) -> None: ...
