from __future__ import annotations

from ..browser.contracts import ApiBrowserActions
from ..profiles import ProfilesStore


class ProfilesApiService:
    """HTTP-facing operations built on top of store/chrome services."""

    def __init__(self, store: ProfilesStore, chrome: ApiBrowserActions) -> None:
        self._store = store
        self._chrome = chrome

    def get_profiles_list(self) -> list[dict]:
        return self._store.profiles_for_api()

    def open_profile_by_data(self, data: object) -> dict:
        payload = self._validate_payload(data)
        if payload is None:
            return {"status": "invalid", "message": "Invalid payload"}
        target = self._resolve_folder(payload)
        incognito = self._parse_incognito(payload.get("incognito", False))
        if not target:
            return {"status": "not_found", "message": "Profile not found"}
        try:
            if incognito:
                self._chrome.open_profile_in_incognito(target)
            else:
                self._chrome.open_profile_in_chrome(target)
            return {"status": "ok", "folder": target}
        except Exception as exc:  # noqa: BLE001
            return {"status": "error", "message": str(exc)}

    def compose_email_by_data(self, data: object) -> dict:
        payload = self._validate_payload(data)
        if payload is None:
            return {"status": "invalid", "message": "Invalid payload"}
        target = self._resolve_folder(payload)
        if not target:
            return {"status": "not_found", "message": "Profile not found"}
        try:
            self._chrome.open_gmail_compose(target)
            return {"status": "ok", "folder": target}
        except Exception as exc:  # noqa: BLE001
            return {"status": "error", "message": str(exc)}

    def _resolve_folder(self, data: dict) -> str | None:
        folder = str(data.get("folder", "")).strip()
        name = str(data.get("name", "")).strip()
        email = str(data.get("email", "")).strip()
        profile = self._store.find_profile(folder=folder, name=name, email=email)
        return profile.folder if profile else None

    def _validate_payload(self, data: object) -> dict | None:
        return data if isinstance(data, dict) else None

    def _parse_incognito(self, value: object) -> bool:
        if isinstance(value, bool):
            return value
        if isinstance(value, str):
            return value.strip().lower() in {"1", "true", "yes", "on"}
        return False

