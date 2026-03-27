from __future__ import annotations

import json
import logging
import threading
from dataclasses import dataclass, replace
from pathlib import Path

from ..browser import ProfileRow
from ..browser.contracts import ProfileScanner
from ..browser.scan import profile_sort_key
from ..config import APP_DATA_DIR
from ..utils import atomic_write_json

LOGGER = logging.getLogger(__name__)


@dataclass(frozen=True)
class Profile:
    folder: str
    name: str
    email: str
    last_ts: int
    path: str
    is_favorite: bool = False
    passwords: int = -1
    bookmarks: int = -1
    disk_mb: float = -1.0
    search_key: str = ""


class ProfilesStore:
    def __init__(self, chrome: ProfileScanner, *, data_dir: Path | None = None) -> None:
        self._data_dir = data_dir or APP_DATA_DIR
        self._data_dir.mkdir(parents=True, exist_ok=True)
        self._favorites_file = self._data_dir / "favorites.json"
        self._cache_file = self._data_dir / "profiles_cache.json"
        self.chrome = chrome
        self._lock = threading.RLock()
        self._profiles: list[Profile] = []
        self._favorites: set[str] = set()
        self._load_favorites()
        self._restore_profiles_from_cache()

    def snapshot_profiles(self) -> list[Profile]:
        with self._lock:
            return [replace(profile) for profile in self._profiles]

    def profiles_for_api(self) -> list[dict]:
        with self._lock:
            return [
                {
                    "folder": profile.folder,
                    "name": profile.name,
                    "email": profile.email,
                    "path": profile.path,
                    "passwords": profile.passwords,
                    "bookmarks": profile.bookmarks,
                    "disk_mb": profile.disk_mb,
                    "last_ts": profile.last_ts,
                    "favorite": profile.is_favorite,
                }
                for profile in self._profiles
            ]

    def find_profile(
        self, *, folder: str = "", name: str = "", email: str = ""
    ) -> Profile | None:
        folder = folder.strip()
        name = name.strip().lower()
        email = email.strip().lower()
        with self._lock:
            if folder:
                for profile in self._profiles:
                    if profile.folder == folder:
                        return replace(profile)
                return None
            if name:
                for profile in self._profiles:
                    if (profile.name or "").strip().lower() == name:
                        return replace(profile)
                return None
            if email:
                for profile in self._profiles:
                    if (profile.email or "").strip().lower() == email:
                        return replace(profile)
                return None
            return None

    def refresh(self, *, include_stats: bool = True) -> None:
        cache = self._load_cache()
        cached = cache.get("profiles", {}) if isinstance(cache, dict) else {}
        rows: list[ProfileRow] = self.chrome.scan_profiles(
            cached,
            include_stats=include_stats,
        )
        self._replace_profiles(rows)
        self._save_cache(rows)

    def mark_favorite(self, folder: str, path: str, value: bool) -> None:
        key = self._favorite_key(folder, path)
        changed = False
        favorites_snapshot: set[str] | None = None
        with self._lock:
            if value and key not in self._favorites:
                self._favorites.add(key)
                changed = True
            elif not value and key in self._favorites:
                self._favorites.discard(key)
                changed = True
            if changed:
                self._profiles = [
                    replace(profile, is_favorite=value)
                    if (profile.folder == folder and profile.path == path)
                    else profile
                    for profile in self._profiles
                ]
                favorites_snapshot = set(self._favorites)
        if changed:
            self._save_favorites(favorites_snapshot)

    def is_favorite(self, folder: str, path: str) -> bool:
        with self._lock:
            return self._favorite_key(folder, path) in self._favorites

    def _make_search_key(self, folder: str, name: str, email: str, path: str) -> str:
        return f"{folder} {name} {email} {path}".lower().strip()

    def _favorite_key(self, folder: str, path: str) -> str:
        return f"{folder}::{path}"

    def _load_favorites(self) -> None:
        try:
            if self._favorites_file.exists():
                data = json.loads(self._favorites_file.read_text(encoding="utf-8"))
                if isinstance(data, list):
                    with self._lock:
                        self._favorites = {str(item) for item in data}
                    return
                if isinstance(data, dict):
                    LOGGER.info("Migrating favorites from dict to set format")
                    migrated = {
                        f"{folder}::{path}"
                        for folder, path in data.items()
                        if isinstance(folder, str) and isinstance(path, str)
                    }
                    with self._lock:
                        self._favorites = migrated
                    self._save_favorites(migrated)
                    return
        except Exception as exc:
            LOGGER.warning("Failed to load favorites: %s", exc)
        with self._lock:
            self._favorites = set()

    def _save_favorites(self, favorites: set[str] | None = None) -> None:
        if favorites is None:
            with self._lock:
                data = sorted(self._favorites)
        else:
            data = sorted(favorites)
        try:
            atomic_write_json(self._favorites_file, data)
        except Exception as exc:
            LOGGER.error("Failed to save favorites: %s", exc)

    def _load_cache(self) -> dict:
        try:
            if self._cache_file.exists():
                data = json.loads(self._cache_file.read_text(encoding="utf-8"))
                if isinstance(data, dict):
                    return data
        except Exception as exc:
            LOGGER.warning("Failed to load cache: %s", exc)
        return {}

    def _restore_profiles_from_cache(self) -> None:
        cache = self._load_cache()
        profiles = cache.get("profiles", {}) if isinstance(cache, dict) else {}
        if not isinstance(profiles, dict) or not profiles:
            return
        rows: list[ProfileRow] = []
        for item in profiles.values():
            if not isinstance(item, dict):
                continue
            folder = str(item.get("folder", "") or "").strip()
            path = str(item.get("path", "") or "").strip()
            if not folder or not path:
                continue
            try:
                last_ts = int(item.get("last_ts", 0) or 0)
            except (TypeError, ValueError):
                last_ts = 0
            try:
                passwords = int(item.get("passwords", -1) or -1)
            except (TypeError, ValueError):
                passwords = -1
            try:
                bookmarks = int(item.get("bookmarks", -1) or -1)
            except (TypeError, ValueError):
                bookmarks = -1
            try:
                disk_mb = float(item.get("disk_mb", -1.0) or -1.0)
            except (TypeError, ValueError):
                disk_mb = -1.0
            try:
                disk_mb_ts = float(item.get("disk_mb_ts", 0.0) or 0.0)
            except (TypeError, ValueError):
                disk_mb_ts = 0.0
            rows.append(
                ProfileRow(
                    folder=folder,
                    name=str(item.get("name", "") or ""),
                    email=str(item.get("email", "") or ""),
                    last_ts=last_ts,
                    path=path,
                    sig=str(item.get("sig", "") or ""),
                    passwords=passwords,
                    bookmarks=bookmarks,
                    disk_mb=disk_mb,
                    disk_mb_ts=disk_mb_ts,
                )
            )
        if rows:
            rows.sort(key=profile_sort_key)
            self._replace_profiles(rows)

    def _replace_profiles(self, rows: list[ProfileRow]) -> None:
        with self._lock:
            favorites = set(self._favorites)
            self._profiles = [
                Profile(
                    row.folder,
                    row.name,
                    row.email,
                    row.last_ts,
                    row.path,
                    self._favorite_key(row.folder, row.path) in favorites,
                    row.passwords,
                    row.bookmarks,
                    row.disk_mb,
                    self._make_search_key(row.folder, row.name, row.email, row.path),
                )
                for row in rows
            ]

    def _save_cache(self, rows: list[ProfileRow]) -> None:
        profiles: dict[str, dict] = {}
        for row in rows:
            key = f"{row.folder}::{row.path}"
            profiles[key] = {
                "folder": row.folder,
                "name": row.name,
                "email": row.email,
                "last_ts": row.last_ts,
                "path": row.path,
                "sig": row.sig,
                "passwords": row.passwords,
                "bookmarks": row.bookmarks,
                "disk_mb": row.disk_mb,
                "disk_mb_ts": row.disk_mb_ts,
            }
        try:
            atomic_write_json(self._cache_file, {"profiles": profiles})
        except Exception as exc:
            LOGGER.error("Failed to save cache: %s", exc)