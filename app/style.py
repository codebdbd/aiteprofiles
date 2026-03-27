# app/style.py
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Optional

from PyQt6.QtGui import QFont

from .config import ICON_SIZE

CONTROL_H = 32          # Control height
ROW_H = ICON_SIZE + 32  # Row height
R0 = 0                  # Corner radius 0
R1 = 6                  # Corner radius 1
R2 = 8                  # Corner radius 2

# =========================
# Aite Chrome — Indigo Dark Palette
# =========================

# --- BACKGROUNDS AND SURFACES (Фоны и поверхности) ---
BG0     = "#0B0E14"  # Глубокий темный фон (основное окно)
BG1     = "#0F1219"  # Фон области таблицы
BG2     = "#161A23"  # Фон альтернативных строк/инпутов
PANEL   = "#12151C"  # Фон заголовков колонок
SURFACE = "rgba(255,255,255,0.03)" # Прозрачная подложка элементов
MENU_BG = "rgba(11,14,20,0.98)"    # Фон контекстного меню

# --- ACCENT (Акцентные цвета) ---
ACCENT  = "#5C7CFA"  # Основной синий акцент (индиго)
ACCENT2 = "#4263EB"  # Вторичный синий (более насыщенный)

# --- STATES (Состояния строк) ---
SEL_BG   = "#37373D"                  # Фон выделенной строки
SEL_FG   = "#FFFFFF"                  # Цвет текста в выделенной строке
HOVER_BG = "#1C202B"                  # Фон строки при наведении (как в меню)
FOCUS_BG = "rgba(255, 255, 255, 0.08)" # Фон элемента в фокусе

# --- BUTTONS (Кнопки управления) ---
BTN_HOVER_ACTION_BG = "rgba(92,124,250,0.15)" # Фон кнопки действия при наведении
BTN_HOVER_EXIT_BG   = "rgba(250,82,82,0.15)"   # Фон кнопки выхода при наведении

# --- BORDERS (Границы) ---
BORDER_SOFT   = "rgba(255,255,255,0.06)" # Мягкая граница (разделители)
BORDER_BRIGHT = "rgba(92,124,250,0.3)"   # Яркая граница (фокус/акцент)

# --- MENU (Контекстное меню) ---
MENU_HOVER_BG = "#1C202B" # Фон пункта меню при наведении

# --- ICONS (Иконки) ---
ICON_COLOR = "#7A828E"  # Единый серый цвет для всех иконок


# ══════════════════════════════════════════════════════════════════
#  FontConfig: a single place to define fonts for each UI element
# ══════════════════════════════════════════════════════════════════

@dataclass
class FontConfig:
    """
    Full font description for a single UI element.

    Fields:
        family          — font family name
        size_pt         — point size in pt (0 = keep inherited size)
        weight          — weight: QFont.Weight.Normal / Bold / Medium / Light / ...
        italic          — italic
        letter_spacing  — letter spacing in pixels (AbsoluteSpacing)
        color           — text color in the default state (hex / rgba)
        color_hover     — text color on hover (None = unchanged)
        color_active    — text color for the selected / active element (None = unchanged)
    """
    family:         str
    size_pt:        int
    weight:         QFont.Weight  = field(default_factory=lambda: QFont.Weight.Normal)
    italic:         bool          = False
    letter_spacing: float         = 0.0
    color:          str           = "#E1E4E8"
    color_hover:    Optional[str] = None
    color_active:   Optional[str] = None


def make_font(cfg: FontConfig) -> QFont:
    """Create a QFont from FontConfig. size_pt=0 keeps the inherited size."""
    f = QFont(cfg.family)
    if cfg.size_pt > 0:
        f.setPointSize(cfg.size_pt)
    f.setWeight(cfg.weight)
    f.setItalic(cfg.italic)
    if cfg.letter_spacing:
        f.setLetterSpacing(QFont.SpacingType.AbsoluteSpacing, cfg.letter_spacing)
    return f


# ══════════════════════════════════════════════════════════════════
#  All application fonts: edit them here
# ══════════════════════════════════════════════════════════════════

# Base application font (app.setFont)
FONT_APP = FontConfig(
    family  = "Segoe UI",
    size_pt = 11,
    color   = "#E1E4E8",
)

# Search field: entered text
FONT_SEARCH = FontConfig(
    family  = "Segoe UI",
    size_pt = 11,
    color   = "#FFFFFF",
)

# Search field: placeholder
FONT_SEARCH_PLACEHOLDER = FontConfig(
    family  = "Segoe UI",
    size_pt = 11,
    color   = "#5C6370",
)

# Table column headers
FONT_HEADER = FontConfig(
    family  = "Segoe UI",
    size_pt = 11,
    weight  = QFont.Weight.Normal,
    color   = "#7A828E",
)

# ── NAME COLUMN ────────────────────────────────────────────────

# Profile name (line 1, Name column)
FONT_NAME = FontConfig(
    family       = "Segoe UI",
    size_pt      = 11,
    weight       = QFont.Weight.Medium,
    color        = "#FFFFFF",
    color_hover  = "#FFFFFF",
    color_active = "#FFFFFF",
)

# Last launch time (line 2, Name column)
FONT_TIME = FontConfig(
    family       = "Segoe UI",
    size_pt      = 10,
    weight       = QFont.Weight.Normal,
    color        = "#6B7280",
    color_hover  = "#9CA3AF",
    color_active = "#9CA3AF",
)

# ── EMAIL COLUMN ───────────────────────────────────────────────

# Profile number / "Default" (line 1, Email column)
FONT_PROFILE_NO = FontConfig(
    family       = "Segoe UI",
    size_pt      = 10,
    weight       = QFont.Weight.Normal,
    color        = "#8E949E",
    color_hover  = "#E1E4E8",
    color_active = "#FFFFFF",
)

# Email address (line 2, Email column)
FONT_EMAIL = FontConfig(
    family       = "Segoe UI",
    size_pt      = 11,
    weight       = QFont.Weight.Normal,
    color        = "#8E949E",
    color_hover  = "#E1E4E8",
    color_active = "#E1E4E8",
)

# Info line: passwords / bookmarks / disk (line 3, Email column)
# color_hover/active are intentionally None so the row does not react to hover
FONT_INFO = FontConfig(
    family  = "Segoe UI",
    size_pt = 9,
    weight  = QFont.Weight.Normal,
    color   = "#545B66",
)

# ── MISC ──────────────────────────────────────────────────────

# Letter inside the avatar icon (QPainter fallback when no profile photo exists)
FONT_ICON_LABEL = FontConfig(
    family  = "Segoe UI",
    size_pt = 11,
    weight  = QFont.Weight.Bold,
    color   = "#FFFFFF",
)

# Context menu
FONT_MENU = FontConfig(
    family       = "Segoe UI",
    size_pt      = 11,
    color        = "#B0B8C4",
    color_hover  = "#FFFFFF",
    color_active = "#FFFFFF",
)


# Constants for QSS and widgets (derived from FontConfig)
TEXT  = FONT_APP.color     # primary text color
TEXT3 = FONT_INFO.color    # muted color (disabled, info line)
TEXT4 = FONT_HEADER.color  # column headers


# ══════════════════════════════════════════════════════════════════
#  QSS is built from FontConfig
# ══════════════════════════════════════════════════════════════════

_WEIGHT_MAP = {
    QFont.Weight.Thin:       100,
    QFont.Weight.ExtraLight: 200,
    QFont.Weight.Light:      300,
    QFont.Weight.Normal:     400,
    QFont.Weight.Medium:     500,
    QFont.Weight.DemiBold:   600,
    QFont.Weight.Bold:       700,
    QFont.Weight.ExtraBold:  800,
    QFont.Weight.Black:      900,
}

def _qss_font(cfg: FontConfig) -> str:
    """Generate a QSS font-property string from FontConfig."""
    parts = []
    if cfg.size_pt > 0:
        parts.append(f"font-size:{cfg.size_pt}pt;")
    w = _WEIGHT_MAP.get(cfg.weight, 400)
    parts.append(f"font-weight:{w};")
    if cfg.letter_spacing:
        parts.append(f"letter-spacing:{cfg.letter_spacing}px;")
    return "".join(parts)


COLD_QSS = f"""
QWidget{{background:{BG0};color:{TEXT};}}

/* Input fields and control buttons */
QLineEdit#TopControl,QPushButton#TopControl{{border:1px solid {BORDER_SOFT};border-radius:0px;min-height:{CONTROL_H}px;max-height:{CONTROL_H}px;padding:0px 12px;}}
QLineEdit#TopControl{{background:rgba(255,255,255,0.03);padding:0px 10px;color:{FONT_SEARCH.color};{_qss_font(FONT_SEARCH)}selection-background-color:{ACCENT};selection-color:{BG0};}}
QLineEdit#TopControl::placeholder{{color:{FONT_SEARCH_PLACEHOLDER.color};}}
QLineEdit#TopControl:focus{{border:1px solid {BORDER_BRIGHT};}}

QPushButton#TopControl{{background:rgba(255,255,255,0.04);color:{TEXT};}}
QPushButton#TopControl:hover{{background:rgba(255,255,255,0.06);}}
QPushButton#TopControl[kind="action"]:hover{{background:{BTN_HOVER_ACTION_BG};border:1px solid {BORDER_BRIGHT};}}
QPushButton#TopControl[kind="exit"]:hover{{background:{BTN_HOVER_EXIT_BG};border:1px solid rgba(239,68,68,0.3);}}
QPushButton#TopControl:pressed{{background:rgba(255,255,255,0.02);}}
QPushButton#TopControl:disabled{{background:rgba(255,255,255,0.02);color:{TEXT3};border:1px solid rgba(255,255,255,0.05);}}

/* Table */
QFrame#TableFrame{{background:transparent;border:1px solid {BORDER_SOFT};border-radius:0px;padding:0px;}}

QTableView{{background:{BG1};alternate-background-color:{BG2};border:0px;outline:0;padding:0px;}}
QTableView::viewport{{background:transparent;padding:0px;}}
QTableView::item{{padding:0px;margin:0px;border:0px;color:{TEXT};border-radius:0px;}}
QTableView::item:hover{{background-color:{HOVER_BG};}}
QTableView::item:focus{{background-color:{FOCUS_BG};border:0px;outline:none;}}
QTableView::item:selected{{background-color:{SEL_BG};color:{SEL_FG};}}

QHeaderView::section{{background:{PANEL};color:{FONT_HEADER.color};border:0px;border-bottom:1px solid {BORDER_SOFT};padding:0px 10px;border-radius:{R0}px;min-height:{CONTROL_H}px;text-align:left;{_qss_font(FONT_HEADER)}}}
QHeaderView::down-arrow,QHeaderView::up-arrow{{margin-right:6px;}}

/* Context menu */
QMenu{{
    background:{MENU_BG};
    border:1px solid {BORDER_SOFT};
    color:{FONT_MENU.color};
    border-radius:2px;
    padding:4px;
    {_qss_font(FONT_MENU)}
}}
QMenu::item{{
    padding: 8px 16px; /* Отступы по 16 пикселей слева и справа */
    margin: 0px;
    border-radius: 2px;
}}
QMenu::item:selected{{
    background: {MENU_HOVER_BG};
    color: {FONT_MENU.color_hover};
}}
QMenu::icon{{
    margin-left: 16px; /* Иконка в 16 пикселях от края */
}}
QMenu::separator{{
    height: 1px;
    background: rgba(255, 255, 255, 0.1);
    margin: 6px 8px;
}}

/* Scrollbar */
QScrollBar:vertical{{background:transparent;border:none;width:6px;margin:0px;}}
QScrollBar::handle:vertical{{background:rgba(255,255,255,0.1);border-radius:3px;min-height:28px;}}
QScrollBar::handle:vertical:hover{{background:rgba(92,124,250,0.45);}}
QScrollBar::add-line:vertical,QScrollBar::sub-line:vertical{{background:transparent;border:none;height:0px;}}
QScrollBar::add-page:vertical,QScrollBar::sub-page:vertical{{background:transparent;border:none;}}

QScrollBar:horizontal{{background:transparent;border:none;height:6px;margin:0px;}}
QScrollBar::handle:horizontal{{background:rgba(255,255,255,0.1);border-radius:3px;min-width:28px;}}
QScrollBar::handle:horizontal:hover{{background:rgba(92,124,250,0.45);}}
QScrollBar::add-line:horizontal,QScrollBar::sub-line:horizontal{{background:transparent;border:none;width:0px;}}
QScrollBar::add-page:horizontal,QScrollBar::sub-page:horizontal{{background:transparent;border:none;}}
"""
