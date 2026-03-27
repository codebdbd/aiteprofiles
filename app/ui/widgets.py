from __future__ import annotations

from typing import Sequence

from PyQt6.QtCore import QRect, QSize, Qt, pyqtSignal
from PyQt6.QtGui import QColor, QFontMetrics, QIcon, QKeyEvent, QPainterPath
from PyQt6.QtWidgets import QAbstractItemView, QStyle, QStyledItemDelegate, QTableView

from ..config import ICON_SIZE, IMG_DIR
from ..utils import log_icon_diagnostics, colorize_icon
from ..style import (
    FOCUS_BG,
    HOVER_BG,
    ROW_H,
    SEL_BG,
    SEL_FG,
    ACCENT,
    TEXT3,
    ICON_COLOR,
    FONT_NAME,
    FONT_TIME,
    FONT_PROFILE_NO,
    FONT_EMAIL,
    FONT_INFO,
    make_font,
)


def _get_role_stats():
    from .profile_table import ROLE_STATS

    return ROLE_STATS


class RowDelegate(QStyledItemDelegate):
    def __init__(
        self,
        table: QTableView,
        *,
        text_cols: Sequence[int],
        icon_col: int,
        accent_column: int | None = None,
        num_col: int | None = None,
        num_color: QColor | None = None,
        favorite_column: int | None = None,
        favorite_role: int | None = None,
        favorite_background: QColor | None = None,
    ) -> None:
        super().__init__(table)
        self._table = table
        self._text_cols = set(text_cols)
        self._icon_col = icon_col
        self._accent_column = accent_column
        self._num_col = num_col
        self._num_color = num_color or QColor(TEXT3)
        self._hover_row = -1
        self._selection_background = QColor(SEL_BG)
        self._selection_foreground = QColor(SEL_FG)
        self._hover_background = QColor(HOVER_BG)
        self._focus_background = QColor(FOCUS_BG)
        self._favorite_color = QColor(favorite_background) if favorite_background is not None else None
        self._text_padding = 8
        self._icon_padding = 4
        self._icon_left_padding = 8
        self._favorite_column = favorite_column
        self._favorite_role = favorite_role
        self._stats_icon_cache: dict[str, QIcon] = {}

    def _get_stats_icon(self, name: str) -> QIcon:
        if name not in self._stats_icon_cache:
            log_icon_diagnostics(IMG_DIR / name, owner=f"stats.{name}", requested_size=(12, 12))
            self._stats_icon_cache[name] = colorize_icon(str(IMG_DIR / name), QColor(ICON_COLOR))
        return self._stats_icon_cache[name]

    def set_hover_row(self, row: int) -> None:
        if row != self._hover_row:
            self._hover_row = row
            self._table.viewport().update()

    def sizeHint(self, option, index) -> QSize:
        column = index.column()
        if column == self._icon_col:
            return QSize(ICON_SIZE + self._icon_padding * 2 + self._icon_left_padding, ROW_H)
        text = index.data(Qt.ItemDataRole.DisplayRole) or ""
        if column == 1:
            cfg_primary, cfg_secondary = FONT_NAME, FONT_TIME
        else:
            cfg_primary, cfg_secondary = FONT_PROFILE_NO, FONT_EMAIL
        lines = text.splitlines() or [""]
        fm_primary = QFontMetrics(make_font(cfg_primary))
        fm_secondary = QFontMetrics(make_font(cfg_secondary))
        width = max(
            (fm_primary if i == 0 else fm_secondary).horizontalAdvance(line)
            for i, line in enumerate(lines)
        ) if lines else 0
        return QSize(width + self._text_padding * 2, ROW_H)

    def paint(self, painter, option, index) -> None:
        row = index.row()
        column = index.column()

        selection_model = self._table.selectionModel()
        parent_index = index.parent()
        is_selected = (
            selection_model.isRowSelected(row, parent_index)
            if selection_model is not None
            else bool(option.state & QStyle.StateFlag.State_Selected)
        )
        current_index = self._table.currentIndex()
        is_focus = (
            self._table.hasFocus()
            and current_index.isValid()
            and current_index.row() == row
            and not is_selected
        )
        is_hover = (row == self._hover_row) and not is_selected
        is_favorite = self._is_favorite(index)

        if is_selected:
            painter.fillRect(option.rect, self._selection_background)
        elif is_focus:
            painter.fillRect(option.rect, self._focus_background)
        elif is_hover:
            painter.fillRect(option.rect, self._hover_background)

        if column == self._icon_col:
            if is_favorite and self._favorite_color is not None:
                painter.save()
                painter.fillRect(
                    QRect(option.rect.left(), option.rect.top(), 3, option.rect.height()),
                    self._favorite_color,
                )
                painter.restore()

            icon = index.data(Qt.ItemDataRole.DecorationRole)
            if isinstance(icon, QIcon) and not icon.isNull():
                rect = option.rect.adjusted(self._icon_left_padding, 8, 0, -8)
                side = (
                    ICON_SIZE
                    if rect.width() >= ICON_SIZE and rect.height() >= ICON_SIZE
                    else max(1, min(rect.width(), rect.height()))
                )
                pixmap = icon.pixmap(QSize(side, side))
                x_pos = rect.x() + (rect.width() - side) // 2
                y_pos = rect.y() + (rect.height() - side) // 2
                painter.save()
                path = QPainterPath()
                path.addRoundedRect(x_pos, y_pos, side, side, 8, 8)
                painter.setClipPath(path)
                painter.drawPixmap(x_pos, y_pos, pixmap)
                painter.restore()
            return

        if column in self._text_cols:
            rect = option.rect.adjusted(self._text_padding, 0, -self._text_padding, 0)
            painter.save()
            display = index.data(Qt.ItemDataRole.DisplayRole) or ""
            lines = display.splitlines() or [""]

            if column == 1:
                cfg_primary = FONT_NAME
                cfg_secondary = FONT_TIME
            else:
                cfg_primary = FONT_PROFILE_NO
                cfg_secondary = FONT_EMAIL

            base_font = make_font(cfg_primary)
            secondary_font = make_font(cfg_secondary)
            normal_primary_pen = QColor(cfg_primary.color)
            normal_secondary_pen = QColor(cfg_secondary.color)

            if (is_selected or is_hover) and column == self._accent_column:
                active_color = cfg_primary.color_active or cfg_primary.color_hover
                primary_pen = QColor(active_color) if active_color else QColor(cfg_primary.color)
                secondary_pen = QColor(cfg_secondary.color_hover or cfg_secondary.color)
            elif is_hover:
                primary_pen = QColor(cfg_primary.color_hover or cfg_primary.color)
                secondary_pen = QColor(cfg_secondary.color_hover or cfg_secondary.color)
            else:
                primary_pen = normal_primary_pen
                secondary_pen = normal_secondary_pen

            primary_metrics = QFontMetrics(base_font)
            secondary_metrics = QFontMetrics(secondary_font)

            stats = index.data(_get_role_stats()) if column == 2 else None

            stats_font = make_font(FONT_INFO)
            stats_metrics = QFontMetrics(stats_font)
            stats_line_h = (stats_metrics.lineSpacing() + 4) if stats else 0

            line_heights = [
                primary_metrics.lineSpacing() if i == 0 else secondary_metrics.lineSpacing()
                for i in range(len(lines))
            ]
            text_height = sum(line_heights)
            total_height = text_height + stats_line_h
            y_pos = rect.y() + max(0, (rect.height() - total_height) // 2)

            for i, line in enumerate(lines):
                if i == 0:
                    painter.setFont(base_font)
                    painter.setPen(primary_pen)
                    height = primary_metrics.lineSpacing()
                else:
                    painter.setFont(secondary_font)
                    painter.setPen(secondary_pen)
                    height = secondary_metrics.lineSpacing()
                painter.drawText(
                    QRect(rect.x(), y_pos, rect.width(), height),
                    Qt.AlignmentFlag.AlignLeft | Qt.AlignmentFlag.AlignVCenter,
                    line,
                )
                y_pos += height

            if stats:
                passwords, bookmarks, disk_str = stats
                icon_size = 12
                gap = 3
                sep = 10
                stats_y = y_pos + 2
                x = rect.x()

                items = []
                if passwords > 0:
                    items.append(("pass.svg", str(passwords)))
                if bookmarks > 0:
                    items.append(("favorites.svg", str(bookmarks)))
                if disk_str:
                    items.append(("storage.svg", disk_str))

                painter.setFont(stats_font)
                painter.setPen(QColor(TEXT3))
                for icon_name, text in items:
                    icon = self._get_stats_icon(icon_name)
                    if not icon.isNull():
                        px = icon.pixmap(QSize(icon_size, icon_size))
                        icon_y = stats_y + (stats_metrics.lineSpacing() - icon_size) // 2
                        painter.drawPixmap(x, icon_y, px)
                        x += icon_size + gap
                    tw = stats_metrics.horizontalAdvance(text)
                    painter.drawText(
                        QRect(x, stats_y, tw, stats_metrics.lineSpacing()),
                        Qt.AlignmentFlag.AlignLeft | Qt.AlignmentFlag.AlignVCenter,
                        text,
                    )
                    x += tw + sep

            painter.restore()
            return

        super().paint(painter, option, index)

    def _is_favorite(self, index) -> bool:
        if self._favorite_role is None:
            return False
        return bool(index.data(self._favorite_role))


class ProfilesTable(QTableView):
    openRequested = pyqtSignal()
    openMultipleRequested = pyqtSignal()

    def keyPressEvent(self, event: QKeyEvent) -> None:
        if event.key() in (Qt.Key.Key_Return, Qt.Key.Key_Enter):
            event.accept()
            selection = self.selectionModel()
            count = len(selection.selectedRows()) if selection else 0
            if count > 1:
                self.openMultipleRequested.emit()
            else:
                self.openRequested.emit()
            return
        super().keyPressEvent(event)

    def select_by_key(self, key: tuple[str, str]) -> bool:
        model = self.model()
        if model is None:
            return False
        for row in range(model.rowCount()):
            idx = model.index(row, 1)
            folder = model.data(idx, Qt.ItemDataRole.UserRole)
            path = model.data(idx, Qt.ItemDataRole.UserRole + 1)
            if (folder, path) == key:
                self.setCurrentIndex(idx)
                self.scrollTo(idx, QAbstractItemView.ScrollHint.PositionAtCenter)
                return True
        return False
