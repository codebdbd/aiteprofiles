from __future__ import annotations

from dataclasses import replace

from PyQt6.QtCore import QAbstractTableModel, QModelIndex, QSortFilterProxyModel, Qt
from PyQt6.QtGui import QColor, QIcon

from ..style import FONT_EMAIL, FONT_NAME, FONT_PROFILE_NO, FONT_TIME
from ..profiles.store import Profile
from .formatting import fmt_dt_from_ts, fmt_size
from .profile_icons import make_profile_icon

ROLE_FAVORITE = Qt.ItemDataRole.UserRole + 2
ROLE_SORT = Qt.ItemDataRole.UserRole + 20
ROLE_STATS = Qt.ItemDataRole.UserRole + 21


class ProfileTableModel(QAbstractTableModel):
    COL_ICON = 0
    COL_NAME = 1
    COL_EMAIL = 2
    COLUMNS = 3
    HEADERS = ["", "Name", "Email"]

    def __init__(self, parent=None) -> None:
        super().__init__(parent)
        self._profiles: list[Profile] = []
        self._icon_cache: dict[str, QIcon] = {}

    def set_profiles(self, profiles: list[Profile]) -> None:
        self.beginResetModel()
        self._profiles = list(profiles)
        self._icon_cache.clear()
        self.endResetModel()

    def update_favorite(self, folder: str, path: str, value: bool) -> None:
        for i, profile in enumerate(self._profiles):
            if profile.folder == folder and profile.path == path:
                self._profiles[i] = replace(profile, is_favorite=value)
                left = self.index(i, 0)
                right = self.index(i, self.COLUMNS - 1)
                self.dataChanged.emit(left, right)
                break

    def warm_icons(self, start: int, limit: int) -> int:
        end = min(len(self._profiles), start + max(0, limit))
        warmed_rows: list[int] = []
        for row in range(start, end):
            profile = self._profiles[row]
            key = self._icon_key(profile)
            if key in self._icon_cache:
                continue
            self._icon_cache[key] = make_profile_icon(
                profile.folder,
                profile.name,
                profile.email,
                profile.path,
            )
            warmed_rows.append(row)
        for row in warmed_rows:
            index = self.index(row, self.COL_ICON)
            self.dataChanged.emit(index, index, [Qt.ItemDataRole.DecorationRole])
        return end

    def _icon_key(self, profile: Profile) -> str:
        return f"{profile.folder}::{profile.path}"

    def profile_at(self, row: int) -> Profile | None:
        """Return the profile at the given row index."""
        if 0 <= row < len(self._profiles):
            return self._profiles[row]
        return None

    def rowCount(self, parent=QModelIndex()) -> int:
        return 0 if parent.isValid() else len(self._profiles)

    def columnCount(self, parent=QModelIndex()) -> int:
        return 0 if parent.isValid() else self.COLUMNS

    def headerData(
        self,
        section: int,
        orientation: Qt.Orientation,
        role: int = Qt.ItemDataRole.DisplayRole,
    ):
        if orientation == Qt.Orientation.Horizontal and role == Qt.ItemDataRole.DisplayRole:
            if 0 <= section < len(self.HEADERS):
                return self.HEADERS[section]
            return ""
        return None

    def data(self, index: QModelIndex, role: int = Qt.ItemDataRole.DisplayRole):
        if not index.isValid():
            return None
        
        row = index.row()
        if row < 0 or row >= len(self._profiles):
            return None
            
        profile = self._profiles[row]
        col = index.column()

        if role == Qt.ItemDataRole.DecorationRole and col == self.COL_ICON:
            key = self._icon_key(profile)
            if key not in self._icon_cache:
                self._icon_cache[key] = make_profile_icon(
                    profile.folder, profile.name, profile.email, profile.path
                )
            return self._icon_cache[key]

        if role == Qt.ItemDataRole.DisplayRole:
            if col == self.COL_ICON:
                return ""
            if col == self.COL_NAME:
                primary = (profile.name or "").strip()
                last = fmt_dt_from_ts(profile.last_ts)
                lines = []
                if primary:
                    lines.append(primary)
                if last:
                    lines.append(last)
                return "\n".join(lines) if lines else last
            if col == self.COL_EMAIL:
                folder = profile.folder.strip()
                email = (profile.email or "").strip()
                parts = []
                if folder:
                    parts.append(folder)
                if email:
                    parts.append(email.split("@", 1)[0])
                return "\n".join(parts)

        if role == Qt.ItemDataRole.UserRole:
            if col == self.COL_NAME:
                return profile.folder
            if col == self.COL_EMAIL:
                return profile.email
        if role == Qt.ItemDataRole.UserRole + 1:
            return profile.path

        if role == ROLE_FAVORITE:
            return profile.is_favorite

        if role == Qt.ItemDataRole.ForegroundRole:
            if col == self.COL_NAME:
                color_hex = FONT_NAME.color if (profile.name or "").strip() else FONT_PROFILE_NO.color
                return QColor(color_hex)
            if col == self.COL_EMAIL:
                color_hex = FONT_PROFILE_NO.color if (profile.email or "").strip() else FONT_TIME.color
                return QColor(color_hex)

        if role == ROLE_STATS and col == self.COL_EMAIL:
            has_data = profile.passwords > 0 or profile.bookmarks > 0 or profile.disk_mb > 0
            if not has_data:
                return None
            return (
                profile.passwords if profile.passwords > 0 else 0,
                profile.bookmarks if profile.bookmarks > 0 else 0,
                fmt_size(profile.disk_mb) if profile.disk_mb > 0 else "",
            )

        if role == Qt.ItemDataRole.ToolTipRole and col == self.COL_EMAIL:
            parts = []
            if profile.email:
                parts.append(profile.email)
            last = fmt_dt_from_ts(profile.last_ts)
            if last:
                parts.append(last)
            return "\n".join(parts) if parts else None

        if role == ROLE_SORT:
            if col == self.COL_NAME:
                return ((profile.name or "").strip().lower(), profile.folder.strip().lower())
            if col == self.COL_EMAIL:
                return ((profile.email or "").strip().lower(), -profile.last_ts)

        return None


class ProfileFilterModel(QSortFilterProxyModel):
    def __init__(self, parent=None) -> None:
        super().__init__(parent)
        self._query = ""
        self.setSortRole(ROLE_SORT)

    def set_query(self, query: str) -> None:
        normalized = query.lower().strip()
        if normalized != self._query:
            self._query = normalized
            self.invalidateFilter()

    def filterAcceptsRow(self, source_row: int, source_parent: QModelIndex) -> bool:
        if not self._query:
            return True
        model = self.sourceModel()
        if not isinstance(model, ProfileTableModel):
            return super().filterAcceptsRow(source_row, source_parent)
        
        profile = model.profile_at(source_row)
        if not profile:
            return False
        return self._query in profile.search_key

    def lessThan(self, left: QModelIndex, right: QModelIndex) -> bool:
        model = self.sourceModel()
        if not isinstance(model, ProfileTableModel):
            return super().lessThan(left, right)

        icon_col = model.COL_ICON
        if left.column() == icon_col or right.column() == icon_col:
            return False

        l_fav = bool(model.data(left, ROLE_FAVORITE))
        r_fav = bool(model.data(right, ROLE_FAVORITE))

        if l_fav != r_fav:
            # For ascending order, favorites should come first (be "less than" non-favorites)
            if self.sortOrder() == Qt.SortOrder.AscendingOrder:
                return l_fav
            else:
                return r_fav

        l_key = model.data(left, ROLE_SORT)
        r_key = model.data(right, ROLE_SORT)
        
        if l_key is not None and r_key is not None:
            try:
                # Use type comparison that satisfies static analyzers
                return bool(l_key < r_key)
            except (TypeError, ValueError):
                pass
        
        return str(l_key or "") < str(r_key or "")
