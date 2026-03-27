# app/main.py
import logging
import os
import sys
import threading
import traceback
from typing import Callable

from PyQt6.QtCore import QCoreApplication, QLibraryInfo
from PyQt6.QtWidgets import QApplication, QMessageBox, QSystemTrayIcon

from .api.api_service import ProfilesApiService
from .api.api_transport import AiteHttpServer
from .browser import ChromeService
from .config import (
    APP_DATA_DIR, APP_NAME, APP_ORGANIZATION, APP_VERSION,
    HTTP_PORT, IMG_DIR,
    LOG_FILE, MUTEX_NAME, PIPE_NAME, TOKEN_CRED_NAME, TOKEN_FILE,
)
from .profiles import ProfilesStore
from .runtime.hotkey_service import register_show_hotkey
from .runtime.single_instance import (
    MutexAcquireError,
    acquire_mutex,
    request_pipe_stop,
    send_show_signal,
    start_pipe_server,
)
from .runtime.token_service import load_or_create_api_token
from .runtime.tray_menu import create_tray_icon
from .style import COLD_QSS, FONT_APP, make_font
from .ui import ChromeProfilesUI


def _tr(text: str) -> str:
    return QCoreApplication.translate("main", text)


def _log_qt_icon_environment(app: QApplication) -> None:
    logger = logging.getLogger("app.icons")
    logger.debug(
        "Qt icon environment: plugins=%s library_paths=%s",
        QLibraryInfo.path(QLibraryInfo.LibraryPath.PluginsPath),
        app.libraryPaths(),
    )


def _setup_logging() -> None:
    APP_DATA_DIR.mkdir(parents=True, exist_ok=True)
    _level_name = os.environ.get("LOG_LEVEL", "WARNING").upper()
    _level = getattr(logging, _level_name, logging.WARNING)
    handlers: list[logging.Handler] = [logging.StreamHandler(sys.stdout)]
    file_handler_error: OSError | None = None
    try:
        handlers.insert(0, logging.FileHandler(LOG_FILE, encoding="utf-8"))
    except OSError as exc:
        file_handler_error = exc
    logging.basicConfig(
        level=_level,
        format="%(asctime)s [%(levelname)s] %(name)s: %(message)s",
        handlers=handlers,
    )
    if file_handler_error is not None:
        logging.getLogger(__name__).warning(
            "Log file %s is unavailable; continuing with stdout logging only: %s",
            LOG_FILE,
            file_handler_error,
        )


def _acquire_mutex() -> bool:
    return acquire_mutex(MUTEX_NAME)


def _send_show_signal() -> bool:
    return send_show_signal(PIPE_NAME)


def _start_pipe_server(window: ChromeProfilesUI, stop_event: threading.Event) -> threading.Thread:
    return start_pipe_server(window, stop_event, pipe_name=PIPE_NAME)


def _load_or_create_api_token() -> str:
    return load_or_create_api_token(
        app_data_dir=APP_DATA_DIR,
        token_file=TOKEN_FILE,
        target_name=TOKEN_CRED_NAME,
        app_name=APP_NAME,
    )


def _token_is_persisted(target_name: str) -> bool:
    from .runtime.token_service import cred_read_token

    return cred_read_token(target_name) is not None


def _build_window(
    chrome: ChromeService,
    store: ProfilesStore,
    tray_available: bool,
) -> ChromeProfilesUI:
    window = ChromeProfilesUI(chrome, store)
    window.setWindowTitle(f"{APP_NAME} {APP_VERSION}")
    window.enable_tray_mode(tray_available)
    window.position_right_with_bottom_offset(0)
    window.show_window()
    return window


def _install_tray_icon(window: ChromeProfilesUI, app: QApplication) -> QSystemTrayIcon:
    def toggle_window() -> None:
        if window.isVisible():
            window.hide_window()
        else:
            window.show_window()

    def on_quit() -> None:
        app.quit()

    tray_icon = create_tray_icon(
        app=app,
        tray_icon_path=str(IMG_DIR / "tray.ico"),
        open_icon_path=str(IMG_DIR / "open.svg"),
        close_icon_path=str(IMG_DIR / "close.svg"),
        info_icon_path=str(IMG_DIR / "info.svg"),
        tooltip=f"{APP_NAME} {APP_VERSION}",
        on_toggle=toggle_window,
        on_quit=on_quit,
    )
    window.set_tray_icon(tray_icon)
    tray_icon.show()
    return tray_icon


def _start_services(
    window: ChromeProfilesUI,
    api_service: ProfilesApiService,
    app: QApplication,
) -> tuple[threading.Event, threading.Thread, AiteHttpServer]:
    pipe_stop = threading.Event()
    pipe_thread = _start_pipe_server(window, pipe_stop)

    api_token = _load_or_create_api_token()
    if not _token_is_persisted(TOKEN_CRED_NAME):
        QMessageBox.warning(
            None,
            APP_NAME,
            _tr(
                "Windows Credential Manager is unavailable.\n\n"
                "The API token will be regenerated on every restart, "
                "which will break existing n8n integrations.\n\n"
                "Make sure the application is not running as a system service."
            ),
        )

    http_server = AiteHttpServer(api_service, api_token)
    if http_server.start(HTTP_PORT):
        logging.info(
            "n8n integration endpoint: http://127.0.0.1:%d, token storage: Windows Credential Manager (%s)",
            http_server.port or HTTP_PORT,
            TOKEN_CRED_NAME,
        )
    else:
        QMessageBox.warning(
            None,
            APP_NAME,
            _tr(
                "Failed to start the n8n HTTP integration on port {port}.\n"
                "Check whether the port is already in use by another application.\n"
                "The token is stored in Windows Credential Manager: {token_name}"
            ).format(port=HTTP_PORT, token_name=TOKEN_CRED_NAME),
        )

    register_show_hotkey(app, window)
    return pipe_stop, pipe_thread, http_server


def _make_shutdown_handler(
    window: ChromeProfilesUI,
    http_server: AiteHttpServer,
    pipe_stop: threading.Event,
    pipe_thread: threading.Thread,
) -> Callable[[], None]:
    done = False

    def shutdown() -> None:
        nonlocal done
        if done:
            return
        done = True
        window.shutdown()
        window.save_window_geometry()
        http_server.stop()
        pipe_stop.set()
        request_pipe_stop(PIPE_NAME)
        pipe_thread.join(timeout=1.0)

    return shutdown


def qt_excepthook(exc_type, exc_value, exc_tb) -> None:
    msg = "".join(traceback.format_exception(exc_type, exc_value, exc_tb))
    logging.critical("Unhandled exception: %s", msg)
    QMessageBox.critical(None, _tr("Application Error"), msg)
    app = QApplication.instance()
    if app is not None:
        app.quit()


def main() -> int:
    _setup_logging()
    sys.excepthook = qt_excepthook

    app = QApplication(sys.argv)
    app.setOrganizationName(APP_ORGANIZATION)
    app.setApplicationName(APP_NAME)
    app.setApplicationVersion(APP_VERSION)
    app.setStyle("Fusion")
    app.setFont(make_font(FONT_APP))
    app.setStyleSheet(COLD_QSS)
    app.setQuitOnLastWindowClosed(False)

    try:
        if not _acquire_mutex():
            _send_show_signal()
            return 0
    except MutexAcquireError as exc:
        logging.critical("Single-instance initialization failed: %s", exc)
        QMessageBox.critical(None, APP_NAME, _tr("Failed to initialize single-instance mode.\n\n{error}").format(error=exc))
        return 1

    _log_qt_icon_environment(app)

    chrome = ChromeService()
    if not chrome.chrome_exe:
        QMessageBox.critical(
            None,
            APP_NAME,
            _tr(
                "Google Chrome was not found on this computer.\n\n"
                "Install Google Chrome and start the application again.\n"
                "Download: https://www.google.com/chrome/"
            ),
        )
        return 1

    tray_available = QSystemTrayIcon.isSystemTrayAvailable()
    if not tray_available:
        logging.warning("System tray is not available; running without tray integration")

    store = ProfilesStore(chrome)
    api_service = ProfilesApiService(store, chrome)
    window = _build_window(chrome, store, tray_available)
    pipe_stop, pipe_thread, http_server = _start_services(window, api_service, app)
    shutdown_services = _make_shutdown_handler(window, http_server, pipe_stop, pipe_thread)
    app.aboutToQuit.connect(shutdown_services)

    if tray_available:
        _install_tray_icon(window, app)

    return app.exec()


if __name__ == "__main__":
    raise SystemExit(main())
