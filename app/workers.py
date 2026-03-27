# app/workers.py
from __future__ import annotations

import logging
import traceback

from PyQt6.QtCore import QObject, pyqtSignal

from .profiles import ProfilesStore

LOGGER = logging.getLogger(__name__)


class RefreshWorker(QObject):
    """Background worker that refreshes the profiles store."""

    done = pyqtSignal()
    fail = pyqtSignal(str)

    def __init__(self, store: ProfilesStore, *, include_stats: bool = True) -> None:
        super().__init__()
        self._store = store
        self._include_stats = include_stats

    def run(self) -> None:
        try:
            self._store.refresh(include_stats=self._include_stats)
            self.done.emit()
        except Exception:  # noqa: BLE001
            info = traceback.format_exc()
            LOGGER.error("RefreshWorker failed to refresh profiles: %s", info)
            lines = [line.strip() for line in info.splitlines() if line.strip()]
            self.fail.emit(lines[-1] if lines else "Unknown refresh error")

