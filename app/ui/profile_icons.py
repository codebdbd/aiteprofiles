from __future__ import annotations

import hashlib
import os
import re

from PyQt6.QtCore import Qt
from PyQt6.QtGui import QColor, QIcon, QPainter, QPixmap

from ..config import ICON_SIZE
from ..style import FONT_ICON_LABEL, ICON_COLOR, make_font


def stable_color(seed: str) -> QColor:
    return QColor(ICON_COLOR)


def load_chrome_profile_picture_icon(profile_path: str) -> QIcon | None:
    pic = os.path.join(profile_path, "Google Profile Picture.png")
    if not os.path.exists(pic):
        return None
    pixmap = QPixmap(pic)
    if pixmap.isNull():
        return None
    pixmap = pixmap.scaled(
        ICON_SIZE,
        ICON_SIZE,
        Qt.AspectRatioMode.KeepAspectRatioByExpanding,
        Qt.TransformationMode.SmoothTransformation,
    )
    x_pos = max(0, (pixmap.width() - ICON_SIZE) // 2)
    y_pos = max(0, (pixmap.height() - ICON_SIZE) // 2)
    return QIcon(pixmap.copy(x_pos, y_pos, ICON_SIZE, ICON_SIZE))


def make_profile_icon(folder: str, name: str, email: str, profile_path: str) -> QIcon:
    real_icon = load_chrome_profile_picture_icon(profile_path)
    if real_icon:
        return real_icon
    match = re.search(r"Profile\s+(\d+)", folder)
    if folder == "Default":
        label = "D"
    elif match:
        label = match.group(1)[:2]
    else:
        source = (name or email or folder).strip()
        label = source[0].upper() if source else "?"
    background = stable_color(folder + "|" + (name or "") + "|" + (email or ""))
    pixmap = QPixmap(ICON_SIZE, ICON_SIZE)
    pixmap.fill(Qt.GlobalColor.transparent)
    painter = QPainter(pixmap)
    painter.setRenderHint(QPainter.RenderHint.Antialiasing, False)
    painter.fillRect(0, 0, ICON_SIZE, ICON_SIZE, background)
    painter.setPen(Qt.GlobalColor.white)
    painter.setFont(make_font(FONT_ICON_LABEL))
    painter.drawText(pixmap.rect(), Qt.AlignmentFlag.AlignCenter, label)
    painter.end()
    return QIcon(pixmap)
