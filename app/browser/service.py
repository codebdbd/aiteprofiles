from __future__ import annotations

from . import launch
from .scan import ProfileRow, find_chrome_exe, scan_profiles


class ChromeService:
    def __init__(self) -> None:
        self.chrome_exe = find_chrome_exe()

    def scan_profiles(
        self,
        cache: dict[str, dict] | None = None,
        *,
        include_stats: bool = True,
    ) -> list[ProfileRow]:
        return scan_profiles(cache, include_stats=include_stats)

    def open_profile_in_chrome(self, folder: str) -> None:
        launch.open_profile_in_chrome(self.chrome_exe, folder)

    def open_profile_in_incognito(self, folder: str) -> None:
        launch.open_profile_in_incognito(self.chrome_exe, folder)

    def open_profile_picker(self) -> None:
        launch.open_profile_picker(self.chrome_exe)

    def open_gmail_compose(self, folder: str) -> None:
        launch.open_gmail_compose(self.chrome_exe, folder)

    def open_gmail(self, folder: str) -> None:
        launch.open_gmail(self.chrome_exe, folder)

    def open_google_drive(self, folder: str) -> None:
        launch.open_google_drive(self.chrome_exe, folder)

    def open_gemini(self, folder: str) -> None:
        launch.open_gemini(self.chrome_exe, folder)

    def open_google_account_settings(self, folder: str) -> None:
        launch.open_google_account_settings(self.chrome_exe, folder)

    def open_folder(self, path: str) -> None:
        launch.open_folder(path)
