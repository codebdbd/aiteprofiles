from __future__ import annotations

from PyQt6.QtCore import QObject, QTimer

from ..ui.profile_table import ProfileTableModel


class IconWarmupController(QObject):
    def __init__(
        self,
        model: ProfileTableModel,
        parent: QObject | None = None,
        *,
        chunk_size: int = 8,
    ) -> None:
        super().__init__(parent)
        self._model = model
        self._chunk_size = chunk_size
        self._next_row = 0
        self._timer = QTimer(self)
        self._timer.setSingleShot(True)
        self._timer.timeout.connect(self._warm_next_batch)

    def stop(self) -> None:
        self._timer.stop()

    def restart(self) -> None:
        self.stop()
        self._next_row = 0
        if self._model.rowCount() > 0:
            self._timer.start(0)

    def _warm_next_batch(self) -> None:
        self._next_row = self._model.warm_icons(self._next_row, self._chunk_size)
        if self._next_row < self._model.rowCount():
            self._timer.start(0)
