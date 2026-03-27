from __future__ import annotations

from PyQt6.QtCore import QItemSelectionModel, Qt


def current_from_table(ui):
    idx = ui.table.currentIndex()
    if not idx.isValid():
        return None
    row = idx.row()
    filter_model = ui._filter_model
    folder = filter_model.data(filter_model.index(row, ui.COL_NAME), Qt.ItemDataRole.UserRole) or ""
    path = (
        filter_model.data(
            filter_model.index(row, ui.COL_NAME),
            Qt.ItemDataRole.UserRole + 1,
        )
        or ""
    )
    email = filter_model.data(filter_model.index(row, ui.COL_EMAIL), Qt.ItemDataRole.UserRole) or ""
    return folder.strip(), path, email.strip()


def focus_search(ui, _=False) -> None:
    ui.search.setFocus()
    ui.search.selectAll()


def escape_action(ui, _=False) -> None:
    if ui.search.hasFocus() and ui.search.text():
        ui.search.clear()
        return
    ui.table.setFocus()


def selected_folders_from_table(ui) -> list[str]:
    profiles = selected_profiles_from_table(ui)
    return [folder for folder, _, _ in profiles]


def selected_profiles_from_table(ui) -> list[tuple[str, str, str]]:
    selection = ui.table.selectionModel()
    if selection is None:
        return []
    selected_rows = selection.selectedRows()
    if not selected_rows:
        return []
    profiles: list[tuple[str, str, str]] = []
    for index in sorted(selected_rows, key=lambda item: item.row()):
        idx = ui._filter_model.index(index.row(), ui.COL_NAME)
        folder = (ui._filter_model.data(idx, Qt.ItemDataRole.UserRole) or "").strip()
        path = (ui._filter_model.data(idx, Qt.ItemDataRole.UserRole + 1) or "").strip()
        email = (ui._filter_model.data(ui._filter_model.index(index.row(), ui.COL_EMAIL), Qt.ItemDataRole.UserRole) or "").strip()
        if folder:
            profiles.append((folder, path, email))
    return profiles


def selected_rows_count(ui) -> int:
    selection = ui.table.selectionModel()
    return len(selection.selectedRows()) if selection else 0


def ensure_context_row_selected(ui, pos) -> None:
    index = ui.table.indexAt(pos)
    if not index.isValid():
        return
    selection = ui.table.selectionModel()
    model = ui.table.model()
    if selection is None or model is None:
        return
    if not selection.isRowSelected(index.row(), index.parent()):
        target = model.index(index.row(), ui.COL_NAME)
        selection.setCurrentIndex(
            target,
            QItemSelectionModel.SelectionFlag.ClearAndSelect
            | QItemSelectionModel.SelectionFlag.Rows
            | QItemSelectionModel.SelectionFlag.Current,
        )
    else:
        selection.setCurrentIndex(
            model.index(index.row(), ui.COL_NAME),
            QItemSelectionModel.SelectionFlag.NoUpdate,
        )


def filtered_row_count(ui) -> int:
    return ui._filter_model.rowCount()


def current_table_row(ui) -> int:
    idx = ui.table.currentIndex()
    return idx.row() if idx.isValid() else 0


def focus_table_row(ui, row: int) -> None:
    if ui._filter_model.rowCount() <= 0:
        return
    target_row = row if row >= 0 else 0
    ui.table.setFocus()
    ui.table.setCurrentIndex(ui._filter_model.index(target_row, ui.COL_NAME))


def set_hover_row_from_pos(ui, pos) -> None:
    index = ui.table.indexAt(pos)
    ui.delegate.set_hover_row(index.row() if index.isValid() else -1)


def clear_hover_row(ui) -> None:
    ui.delegate.set_hover_row(-1)


def apply_table_sort(ui) -> None:
    ui._filter_model.sort(ui.last_sort_col, ui.last_sort_order)

