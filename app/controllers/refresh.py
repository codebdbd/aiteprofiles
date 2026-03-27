from __future__ import annotations

from PyQt6.QtCore import QObject, QThread, pyqtSignal

from ..profiles import ProfilesStore
from ..workers import RefreshWorker


class RefreshController(QObject):
    refreshed = pyqtSignal(bool)
    failed = pyqtSignal(str)
    busy_changed = pyqtSignal(bool)

    def __init__(self, store: ProfilesStore, parent: QObject | None = None) -> None:
        super().__init__(parent)
        self._store = store
        self._refresh_thread: QThread | None = None
        self._refresh_worker: RefreshWorker | None = None
        self._refreshing = False
        self._current_initial = False

    def start(self, *, initial: bool = False) -> bool:
        if self._refreshing:
            return False

        self._refreshing = True
        self._current_initial = initial
        self.busy_changed.emit(True)

        self._refresh_thread = QThread(self)
        self._refresh_worker = RefreshWorker(self._store, include_stats=not initial)
        self._refresh_worker.moveToThread(self._refresh_thread)
        self._refresh_thread.started.connect(self._refresh_worker.run)
        self._refresh_worker.done.connect(self._handle_done)
        self._refresh_worker.fail.connect(self._handle_fail)
        self._refresh_worker.done.connect(self._refresh_thread.quit)
        self._refresh_worker.fail.connect(self._refresh_thread.quit)
        self._refresh_thread.finished.connect(self._refresh_worker.deleteLater)
        self._refresh_thread.finished.connect(self._refresh_thread.deleteLater)
        self._refresh_thread.finished.connect(self._cleanup)
        self._refresh_thread.start()
        return True

    def is_refreshing(self) -> bool:
        return self._refreshing

    def shutdown(self, *, wait_ms: int = 3000) -> None:
        thread = self._refresh_thread
        if thread is None:
            return
        if thread.isRunning():
            thread.quit()
            thread.wait(wait_ms)
        self._cleanup()

    def _handle_done(self) -> None:
        initial = self._current_initial
        self.refreshed.emit(initial)

    def _handle_fail(self, msg: str) -> None:
        self.failed.emit(msg)

    def _cleanup(self) -> None:
        self._refresh_thread = None
        self._refresh_worker = None
        self._refreshing = False
        self._current_initial = False
        self.busy_changed.emit(False)
