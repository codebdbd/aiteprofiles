from __future__ import annotations

from typing import TYPE_CHECKING

from PyQt6.QtCore import QSize, Qt, QTimer
from PyQt6.QtGui import QColor, QFontMetrics, QIcon
from PyQt6.QtWidgets import (
    QAbstractItemView,
    QFrame,
    QHBoxLayout,
    QHeaderView,
    QLineEdit,
    QPushButton,
    QSizePolicy,
    QVBoxLayout,
    QWidget,
)

from ..config import ICON_SIZE, IMG_DIR
from ..style import CONTROL_H, TEXT4, ACCENT2, ICON_COLOR
from .widgets import ProfilesTable, RowDelegate, colorize_icon
from ..utils import log_icon_diagnostics
from .. import style as _style

if TYPE_CHECKING:
    from . import ChromeProfilesUI


def build_window(ui: "ChromeProfilesUI") -> None:
    root = QVBoxLayout(ui)
    controls = QHBoxLayout()
    controls.setContentsMargins(0, 0, 0, 0)
    controls.setSpacing(8)
    ui._root_layout = root
    ui._controls_layout = controls
    ui.controls_bar = QWidget()
    ui.controls_bar.setLayout(controls)
    ui.controls_bar.setSizePolicy(QSizePolicy.Policy.Expanding, QSizePolicy.Policy.Fixed)

    icon_size = QSize(max(16, CONTROL_H - 8), max(16, CONTROL_H - 8))


    ui.btn_refresh = QPushButton()
    ui.btn_refresh.setObjectName("TopControl")
    ui.btn_refresh.setProperty("kind", "action")
    ui.btn_refresh.clicked.connect(ui.refresh_async)
    ui.btn_refresh.setIcon(colorize_icon(str(IMG_DIR / "refresh.svg"), QColor(ICON_COLOR)))
    ui.btn_refresh.setIconSize(icon_size)
    ui.btn_refresh.setToolTip(ui.tr("Refresh profiles"))
    log_icon_diagnostics(IMG_DIR / "refresh.svg", owner="ui.btn_refresh", requested_size=icon_size)

    ui.btn_exit = QPushButton()
    ui.btn_exit.setObjectName("TopControl")
    ui.btn_exit.setProperty("kind", "exit")
    ui.btn_exit.clicked.connect(ui.exit_app)
    ui.btn_exit.setIcon(colorize_icon(str(IMG_DIR / "close.svg"), QColor(ICON_COLOR)))
    ui.btn_exit.setIconSize(icon_size)
    ui.btn_exit.setToolTip(ui.tr("Hide"))
    log_icon_diagnostics(IMG_DIR / "close.svg", owner="ui.btn_exit", requested_size=icon_size)

    ui.search = QLineEdit()
    ui.search.setObjectName("TopControl")
    ui.search.setPlaceholderText(ui.tr("Search by profile, name, or email..."))
    ui.search.textChanged.connect(ui._on_search_changed)

    ui.frame = QFrame()
    ui.frame.setObjectName("TableFrame")
    ui.frame.setSizePolicy(QSizePolicy.Policy.Expanding, QSizePolicy.Policy.Expanding)
    frame_layout = QVBoxLayout(ui.frame)
    frame_layout.setContentsMargins(0, 0, 0, 0)
    frame_layout.setSpacing(0)

    ui.table = ProfilesTable()
    ui.table.setModel(ui._filter_model)
    ui.table.openRequested.connect(ui.open_selected_profile)
    ui.table.openMultipleRequested.connect(ui.open_selected_profiles)
    ui.table.doubleClicked.connect(lambda _: ui.open_selected_profile())

    ui.table.setSelectionBehavior(QAbstractItemView.SelectionBehavior.SelectRows)
    ui.table.setSelectionMode(QAbstractItemView.SelectionMode.ExtendedSelection)
    ui.table.setEditTriggers(QAbstractItemView.EditTrigger.NoEditTriggers)
    ui.table.setAlternatingRowColors(True)
    ui.table.setShowGrid(False)
    ui.table.setFocusPolicy(Qt.FocusPolicy.StrongFocus)
    ui.table.setTabKeyNavigation(False)
    ui.table.setIconSize(QSize(ICON_SIZE, ICON_SIZE))
    ui.table.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
    ui.table.verticalHeader().setDefaultSectionSize(_style.ROW_H)
    ui.table.verticalHeader().setVisible(False)
    ui.table.setSortingEnabled(True)
    ui.table.setCursor(Qt.CursorShape.PointingHandCursor)

    header = ui.table.horizontalHeader()
    header.setSectionsMovable(False)
    header.setStretchLastSection(True)
    header.setSectionsClickable(True)
    header.setDefaultAlignment(Qt.AlignmentFlag.AlignLeft | Qt.AlignmentFlag.AlignVCenter)
    header.setSectionResizeMode(ui.COL_ICON, QHeaderView.ResizeMode.Fixed)
    header.setSectionResizeMode(ui.COL_NAME, QHeaderView.ResizeMode.Fixed)
    header.setSectionResizeMode(ui.COL_EMAIL, QHeaderView.ResizeMode.Stretch)
    ui.table.setColumnWidth(ui.COL_ICON, ICON_SIZE + 16)

    muted = QColor(TEXT4)
    for col in range(ui._source_model.columnCount()):
        ui._source_model.setHeaderData(
            col, Qt.Orientation.Horizontal, muted, Qt.ItemDataRole.ForegroundRole
        )

    ui.delegate = RowDelegate(
        ui.table,
        text_cols=[ui.COL_NAME, ui.COL_EMAIL],
        icon_col=ui.COL_ICON,
        accent_column=ui.COL_NAME,
        favorite_column=ui.COL_NAME,
        favorite_role=int(ui.favorite_role),
        favorite_background=QColor(ACCENT2).darker(250),
    )
    ui.table.setItemDelegate(ui.delegate)
    ui.table.setMouseTracking(True)
    ui.table.viewport().setMouseTracking(True)
    ui.table.viewport().installEventFilter(ui)
    ui.table.setContextMenuPolicy(Qt.ContextMenuPolicy.CustomContextMenu)
    ui.table.customContextMenuRequested.connect(ui.context_menu)
    header.sectionClicked.connect(ui.on_header_clicked)
    ui.table.horizontalScrollBar().setDisabled(True)

    frame_layout.addWidget(ui.table)
    controls.addWidget(ui.search, 1)
    controls.addWidget(ui.btn_refresh)
    controls.addWidget(ui.btn_exit)
    root.addWidget(ui.controls_bar, 0)
    lock_controls_bar(ui)
    root.addWidget(ui.frame, 1)

    for button in (ui.btn_refresh, ui.btn_exit):
        button.setAutoDefault(False)
        button.setDefault(False)

    ui.setMinimumWidth(400)
    ui.resize(460, ui.height())
    ui.apply_table_sort()

    ui._autosave_timer = QTimer(ui)
    ui._autosave_timer.setInterval(30_000)
    ui._autosave_timer.timeout.connect(ui.save_window_geometry)
    ui._autosave_timer.start()

    ui.setTabOrder(ui.search, ui.btn_refresh)
    ui.setTabOrder(ui.btn_refresh, ui.btn_exit)
    ui.setTabOrder(ui.btn_exit, ui.table)
    ui.setTabOrder(ui.table, ui.search)

    for widget in (ui.search, ui.btn_refresh, ui.btn_exit):
        widget.installEventFilter(ui)

    ui.table.setFocus()


def lock_controls_bar(ui: "ChromeProfilesUI") -> None:
    bar_height = ui.controls_bar.sizeHint().height()
    ui.controls_bar.setFixedHeight(bar_height)
    min_table = ui.table.horizontalHeader().height() + _style.ROW_H + ui.frame.frameWidth() * 2
    min_height = (
        bar_height
        + min_table
        + ui._root_layout.contentsMargins().top()
        + ui._root_layout.contentsMargins().bottom()
    )
    if ui.minimumHeight() < min_height:
        ui.setMinimumHeight(min_height)


def auto_size_window(ui: "ChromeProfilesUI") -> None:
    from ..style import FONT_EMAIL, FONT_NAME, make_font
    from .formatting import fmt_dt_from_ts

    fm_name = QFontMetrics(make_font(FONT_NAME))
    fm_email = QFontMetrics(make_font(FONT_EMAIL))
    max_name = 0
    max_email = 0

    for profile in ui.store.snapshot_profiles():
        primary = (profile.name or "").strip()
        folder = profile.folder.strip()
        for line in ([primary, folder] if primary else [folder]):
            if line:
                max_name = max(max_name, fm_name.horizontalAdvance(line))
        email = (profile.email or "").strip()
        local = email.split("@", 1)[0] if email else ""
        date = fmt_dt_from_ts(profile.last_ts)
        for line in [local, date]:
            if line:
                max_email = max(max_email, fm_email.horizontalAdvance(line))

    icon_col = ICON_SIZE + 16
    name_col = max(180, max_name + 36)
    email_col = max(140, max_email + 36)

    ui.table.setColumnWidth(ui.COL_ICON, icon_col)
    ui.table.setColumnWidth(ui.COL_NAME, name_col)
    ui.table.setColumnWidth(ui.COL_EMAIL, email_col)

    width = (
        icon_col
        + name_col
        + email_col
        + ui.table.verticalScrollBar().sizeHint().width()
        + ui.frame.frameWidth() * 2
        + ui._root_layout.contentsMargins().left()
        + ui._root_layout.contentsMargins().right()
    )
    ui.resize(width, ui.height())



