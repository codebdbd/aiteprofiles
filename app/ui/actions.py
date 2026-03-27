from __future__ import annotations

import logging

from typing import TYPE_CHECKING

from PyQt6.QtCore import QTimer, Qt
from PyQt6.QtGui import QAction, QIcon
from PyQt6.QtWidgets import QApplication, QMessageBox, QMenu, QWidget


from ..config import IMG_DIR
from ..utils import log_icon_diagnostics, colorize_icon
from ..style import ICON_COLOR
from .action_context import ActionContext

if TYPE_CHECKING:
    from . import ChromeProfilesUI

LOGGER = logging.getLogger(__name__)


class ProfileActions:
    def __init__(self, ui: QWidget, context: ActionContext) -> None:
        self._ui = ui
        self._context = context
        self._favorite_target = False
        color = ICON_COLOR
        self._action_open_chrome = QAction(colorize_icon(IMG_DIR / "open.svg", color), "", ui)
        self._action_launch = QAction(colorize_icon(IMG_DIR / "open.svg", color), "", ui)
        self._action_open_incognito = QAction(colorize_icon(IMG_DIR / "incognito.svg", color), "", ui)
        self._action_favorite = QAction(ui)
        self._action_gemini = QAction(colorize_icon(IMG_DIR / "gemini.svg", color), "", ui)
        self._action_gmail = QAction(colorize_icon(IMG_DIR / "gmail.svg", color), "", ui)
        self._action_drive = QAction(colorize_icon(IMG_DIR / "drive.svg", color), "", ui)
        self._action_account_settings = QAction(colorize_icon(IMG_DIR / "person_edit.svg", color), "", ui)
        self._action_compose_email = QAction(colorize_icon(IMG_DIR / "mail.svg", color), "", ui)
        self._action_copy_email = QAction(colorize_icon(IMG_DIR / "email.svg", color), "", ui)
        self._action_open_folder = QAction(colorize_icon(IMG_DIR / "folder.svg", color), "", ui)

        self._action_add_profile = QAction(colorize_icon(IMG_DIR / "add.svg", color), "", ui)
        for name in (
            "open.svg",
            "incognito.svg",
            "gemini.svg",
            "gmail.svg",
            "drive.svg",
            "person_edit.svg",
            "mail.svg",
            "email.svg",
            "folder.svg",

            "add.svg",
        ):
            log_icon_diagnostics(IMG_DIR / name, owner=f"actions.{name}", requested_size=(16, 16))
        self._connect_actions()

    def _connect_actions(self) -> None:
        self._action_open_chrome.triggered.connect(self.open_selected_profile)
        self._action_launch.triggered.connect(self.launch_selected_profiles)
        self._action_open_incognito.triggered.connect(self.open_selected_profile_incognito)
        self._action_favorite.triggered.connect(self._trigger_favorite_action)
        self._action_gemini.triggered.connect(self.open_gemini)
        self._action_gmail.triggered.connect(self.open_gmail)
        self._action_drive.triggered.connect(self.open_google_drive)
        self._action_account_settings.triggered.connect(self.open_google_account_settings)
        self._action_compose_email.triggered.connect(self.compose_email)
        self._action_copy_email.triggered.connect(self.copy_email)
        self._action_open_folder.triggered.connect(self.open_selected_folder)

        self._action_add_profile.triggered.connect(self.open_profile_picker)

    def _run_modal(self, fn):
        with self._ui.transient_ui_guard():
            return fn()

    def _hide_panel(self) -> None:
        if self._ui.isVisible():
            QTimer.singleShot(0, self._ui.hide)

    def _show_information(self, title: str, text: str) -> None:
        self._run_modal(lambda: QMessageBox.information(self._ui, title, text))

    def _show_critical(self, title: str, text: str) -> None:
        self._run_modal(lambda: QMessageBox.critical(self._ui, title, text))

    def copy_email(self, _=False) -> None:
        if self._context.is_refreshing():
            return
        cur = self._context.current_from_table()
        if not cur:
            return
        _, _, email = cur
        if not email:
            self._show_information(
                self._context.tr("Email"),
                self._context.tr("This profile has no email address."),
            )
            return
        QApplication.clipboard().setText(email)

    def open_selected_folder(self, _=False) -> None:
        errors = self._run_for_selected_profiles(
            lambda _folder, path, _email: self._context.chrome.open_folder(path)
        )
        if errors:
            self._show_critical(self._context.tr("Failed to Open Folder"), "\n".join(errors))
            return
        self._hide_panel()

    def open_selected_profile(self, _=False) -> None:
        errors = self._run_for_selected_profiles(
            lambda folder, _path, _email: self._context.chrome.open_profile_in_chrome(folder)
        )
        if errors:
            self._show_critical(self._context.tr("Failed to Open Profile"), "\n".join(errors))
            return
        self._hide_panel()

    def open_selected_profile_incognito(self, _=False) -> None:
        errors = self._run_for_selected_profiles(
            lambda folder, _path, _email: self._context.chrome.open_profile_in_incognito(folder)
        )
        if errors:
            self._show_critical(self._context.tr("Failed to Open Profile"), "\n".join(errors))
            return
        self._hide_panel()

    def launch_selected_profiles(self, _=False) -> None:
        errors = self._run_for_selected_profiles(
            lambda folder, _path, _email: self._context.chrome.open_profile_in_chrome(folder)
        )
        if errors:
            self._show_critical(
                self._context.tr("Failed to Open Profiles"),
                "\n".join(errors),
            )
            return
        self._hide_panel()

    def open_gemini(self, _=False) -> None:
        self._open_google_service(lambda folder: self._context.chrome.open_gemini(folder))

    def open_gmail(self, _=False) -> None:
        self._open_google_service(lambda folder: self._context.chrome.open_gmail(folder))

    def open_google_drive(self, _=False) -> None:
        self._open_google_service(lambda folder: self._context.chrome.open_google_drive(folder))

    def open_google_account_settings(self, _=False) -> None:
        self._open_google_service(
            lambda folder: self._context.chrome.open_google_account_settings(folder)
        )

    def compose_email(self, _=False) -> None:
        errors = self._run_for_selected_profiles(
            lambda folder, _path, _email: self._context.chrome.open_gmail_compose(folder)
        )
        if errors:
            self._show_critical(self._context.tr("Failed to Open Profile"), "\n".join(errors))
            return
        self._hide_panel()

    def _open_google_service(self, action) -> None:
        errors = self._run_for_selected_profiles(
            lambda folder, _path, _email: action(folder)
        )
        if errors:
            self._show_critical(self._context.tr("Failed to Open Profile"), "\n".join(errors))
            return
        self._hide_panel()

    def _run_for_selected_profiles(self, action) -> list[str]:
        if self._context.is_refreshing():
            return []
        profiles = self._selected_profiles()
        if not profiles:
            return []
        errors: list[str] = []
        for folder, path, email in profiles:
            try:
                action(folder, path, email)
            except Exception as exc:
                LOGGER.error("Failed to process profile %r: %s", folder, exc)
                errors.append(f"{folder}: {exc}")
        return errors

    def _selected_profiles(self) -> list[tuple[str, str, str]]:
        selected = self._context.selected_profiles_from_table()
        if selected:
            return selected
        cur = self._context.current_from_table()
        return [cur] if cur else []

    def open_profile_picker(self, _=False) -> None:
        if self._context.is_refreshing():
            return
        try:
            self._context.chrome.open_profile_picker()
        except Exception as exc:
            self._show_critical(self._context.tr("Chrome"), str(exc))
            return
        self._hide_panel()

    def _refresh_action_texts(self) -> None:
        self._action_open_chrome.setText(self._context.tr("Open"))
        self._action_launch.setText(self._context.tr("Open Selected"))
        self._action_open_incognito.setText(self._context.tr("Open Incognito"))
        self._action_gemini.setText(self._context.tr("Gemini"))
        self._action_gmail.setText(self._context.tr("Gmail"))
        self._action_drive.setText(self._context.tr("Google Drive"))
        self._action_account_settings.setText(self._context.tr("Account Settings"))
        self._action_compose_email.setText(self._context.tr("Compose Email"))
        self._action_copy_email.setText(self._context.tr("Copy Email"))
        self._action_open_folder.setText(self._context.tr("Profile Folder"))

        self._action_add_profile.setText(self._context.tr("Create Profile"))

    def _set_single_selection_action_states(self) -> None:
        cur = self._context.current_from_table()
        has_row = bool(cur and cur[0])
        has_email = bool(cur and cur[2])
        for action in (
            self._action_open_chrome,
            self._action_open_incognito,
            self._action_favorite,
            self._action_gemini,
            self._action_gmail,
            self._action_drive,
            self._action_account_settings,
            self._action_compose_email,
            self._action_open_folder,

        ):
            action.setEnabled(has_row)
        self._action_copy_email.setEnabled(has_email)

    def _build_single_selection_menu(self, menu: QMenu, has_favorite_action: bool) -> None:
        self._set_single_selection_action_states()
        menu.addAction(self._action_open_chrome)
        menu.addAction(self._action_open_incognito)
        if has_favorite_action:
            menu.addAction(self._action_favorite)

        menu.addSeparator()
        menu.addAction(self._action_gemini)
        menu.addAction(self._action_gmail)
        menu.addAction(self._action_drive)
        menu.addAction(self._action_account_settings)

        menu.addSeparator()
        menu.addAction(self._action_compose_email)
        menu.addAction(self._action_copy_email)

        menu.addSeparator()
        menu.addAction(self._action_open_folder)

        menu.addAction(self._action_add_profile)

    def _build_multi_selection_menu(self, menu: QMenu) -> None:
        has_favorite_action = self._prepare_multi_favorite_action()
        self._action_launch.setEnabled(True)
        self._action_open_incognito.setEnabled(True)
        self._action_gemini.setEnabled(True)
        self._action_gmail.setEnabled(True)
        self._action_drive.setEnabled(True)
        self._action_account_settings.setEnabled(True)
        self._action_compose_email.setEnabled(True)
        self._action_open_folder.setEnabled(True)
        menu.addAction(self._action_launch)
        menu.addAction(self._action_open_incognito)
        if has_favorite_action:
            menu.addAction(self._action_favorite)

        menu.addSeparator()
        menu.addAction(self._action_gemini)
        menu.addAction(self._action_gmail)
        menu.addAction(self._action_drive)
        menu.addAction(self._action_account_settings)

        menu.addSeparator()
        menu.addAction(self._action_compose_email)
        menu.addAction(self._action_open_folder)

    def _prepare_multi_favorite_action(self) -> bool:
        profiles = self._context.selected_profiles_from_table()
        if not profiles:
            return False
        all_favorites = all(
            self._context.is_favorite(folder, path)
            for folder, path, _email in profiles
        )
        self._favorite_target = not all_favorites
        icon_name = "heart_minus.svg" if all_favorites else "heart_plus.svg"
        text = (
            self._context.tr("Remove from Favorites")
            if all_favorites
            else self._context.tr("Add to Favorites")
        )
        self._action_favorite.setIcon(QIcon(str(IMG_DIR / icon_name)))
        self._action_favorite.setText(text)
        return True

    def _trigger_favorite_action(self) -> None:
        self._toggle_favorite(self._favorite_target)

    def _toggle_favorite(self, make_favorite: bool) -> None:
        if self._context.is_refreshing():
            return
        profiles = self._selected_profiles()
        if not profiles:
            return
        errors: list[str] = []
        for folder, path, _email in profiles:
            try:
                self._context.set_favorite(folder, path, make_favorite)
            except Exception as exc:
                LOGGER.error("Failed to update favorite for %r: %s", folder, exc)
                errors.append(f"{folder}: {exc}")
        if errors:
            self._show_critical(self._context.tr("Favorites"), "\n".join(errors))
            return

    def _build_global_only_menu(self, menu: QMenu) -> None:
        self._action_add_profile.setEnabled(True)
        menu.addAction(self._action_add_profile)

    def _prepare_favorite_action(self) -> bool:
        cur = self._context.current_from_table()
        if not cur:
            return False
        folder, path, _ = cur
        is_fav = self._context.is_favorite(folder, path)
        self._favorite_target = not is_fav
        icon_name = "heart_minus.svg" if is_fav else "heart_plus.svg"
        text = (
            self._context.tr("Remove from Favorites")
            if is_fav
            else self._context.tr("Add to Favorites")
        )
        self._action_favorite.setIcon(QIcon(str(IMG_DIR / icon_name)))
        self._action_favorite.setText(text)
        return True

    def context_menu(self, pos) -> None:
        if self._context.is_refreshing():
            return
        self._context.ensure_context_row_selected(pos)
        table = self._context.table
        menu = QMenu(self._ui)
        menu.setAttribute(Qt.WidgetAttribute.WA_DeleteOnClose)
        self._refresh_action_texts()
        has_favorite_action = self._prepare_favorite_action()
        selected_count = self._context.selected_rows_count()

        if selected_count > 1:
            self._build_multi_selection_menu(menu)
        else:
            cur = self._context.current_from_table()
            if cur:
                self._build_single_selection_menu(menu, has_favorite_action)
            else:
                self._build_global_only_menu(menu)

        self._run_modal(lambda: menu.exec(table.viewport().mapToGlobal(pos)))

