from __future__ import annotations

import json
import logging
import os
import re
import shutil
import sqlite3
import tempfile
import time
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from pathlib import Path

LOGGER = logging.getLogger(__name__)

EMAIL_RE = re.compile(r"[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}", re.IGNORECASE)
DISK_SIZE_CACHE_TTL_SECONDS = 3600.0  # Кешируем размер диска на 1 час


def _chrome_user_data() -> str:
    return os.path.join(
        os.environ.get("LOCALAPPDATA", ""),
        "Google", "Chrome", "User Data",
    )


def safe_load_json(path: str):
    try:
        with open(path, "r", encoding="utf-8") as file:
            return json.load(file)
    except Exception as exc:
        LOGGER.debug("Cannot read %s: %s", path, exc)
        return None


def get_profile_names() -> dict[str, str]:
    local_state = os.path.join(_chrome_user_data(), "Local State")
    data = safe_load_json(local_state)
    if not data:
        return {}
    info_cache = data.get("profile", {}).get("info_cache", {})
    out: dict[str, str] = {}
    for folder, meta in info_cache.items():
        try:
            out[folder] = meta.get("name", "") or meta.get("user_name", "") or ""
        except Exception:
            pass
    return out


def get_profile_email(profile_path: str) -> str:
    candidates: list[str] = []

    for filename in ("Preferences", "Secure Preferences"):
        path = os.path.join(profile_path, filename)
        data = safe_load_json(path)
        if not data:
            continue

        account_info = data.get("account_info")
        if isinstance(account_info, list):
            for item in account_info:
                if isinstance(item, dict):
                    email = item.get("email") or item.get("user_name")
                    if isinstance(email, str) and EMAIL_RE.fullmatch(email.strip()):
                        candidates.append(email.strip())

        gaia_info = data.get("profile", {}).get("gaia_info")
        if isinstance(gaia_info, dict):
            email = gaia_info.get("email")
            if isinstance(email, str) and EMAIL_RE.fullmatch(email.strip()):
                candidates.append(email.strip())

        signin = data.get("signin", {})
        if isinstance(signin, dict):
            email = signin.get("allowed_username")
            if isinstance(email, str) and EMAIL_RE.fullmatch(email.strip()):
                candidates.append(email.strip())

    seen: set[str] = set()
    for email in candidates:
        if email not in seen:
            seen.add(email)
            return email
    return ""


def get_profile_signature(profile_path: str) -> str:
    parts: list[str] = []
    for filename in (
        "Preferences",
        "Secure Preferences",
        "Bookmarks",
        "AccountBookmarks",
        "Login Data",
        "Login Data For Account",
        "Google Profile Picture.png",
    ):
        path = os.path.join(profile_path, filename)
        try:
            stat = os.stat(path)
            parts.append(f"{int(stat.st_mtime)}:{stat.st_size}")
        except Exception:
            parts.append("0:0")
    return "|".join(parts)


def find_chrome_exe() -> str | None:
    candidates = [
        os.path.join(os.environ.get("PROGRAMFILES", ""), "Google", "Chrome", "Application", "chrome.exe"),
        os.path.join(os.environ.get("PROGRAMFILES(X86)", ""), "Google", "Chrome", "Application", "chrome.exe"),
        os.path.join(os.environ.get("LOCALAPPDATA", ""), "Google", "Chrome", "Application", "chrome.exe"),
    ]
    for path in candidates:
        if path and os.path.exists(path):
            return path
    return None


def get_last_launch_ts(profile_path: str) -> int:
    candidates = ["Current Session", "Current Tabs", "Last Session", "Last Tabs", "History"]
    latest = None
    for filename in candidates:
        path = os.path.join(profile_path, filename)
        if os.path.exists(path):
            try:
                timestamp = os.path.getmtime(path)
                latest = timestamp if (latest is None or timestamp > latest) else latest
            except Exception:
                pass
    return int(latest) if latest is not None else 0


def _temp_copy_dir(db_path: str) -> str:
    """Return a writable directory for temporary SQLite copies."""
    del db_path
    return tempfile.gettempdir()


def _read_login_db(db_path: str) -> int | None:
    if not os.path.exists(db_path):
        return 0
    tmp_path = ""
    fd, tmp_path = tempfile.mkstemp(
        suffix=".tmp",
        prefix="aite_ldb_",
        dir=_temp_copy_dir(db_path),
    )
    os.close(fd)
    try:
        shutil.copy2(db_path, tmp_path)
        conn = sqlite3.connect(tmp_path)
        try:
            cur = conn.execute("SELECT COUNT(*) FROM logins WHERE blacklisted_by_user = 0")
            return cur.fetchone()[0] or 0
        finally:
            conn.close()
    except sqlite3.DatabaseError as exc:
        LOGGER.debug("Cannot parse login db %s: %s", db_path, exc)
        return None
    except PermissionError as exc:
        LOGGER.warning("Cannot create temporary login db copy for %s: %s", db_path, exc)
        return None
    except Exception as exc:
        LOGGER.debug("Cannot read login db %s: %s", db_path, exc)
        return None
    finally:
        if tmp_path:
            try:
                os.remove(tmp_path)
            except Exception:
                pass


def get_passwords_count(profile_path: str) -> int:
    total = 0
    failed = False
    for db_name in ("Login Data", "Login Data For Account"):
        count = _read_login_db(os.path.join(profile_path, db_name))
        if count is None:
            failed = True
            continue
        total += count
    return -1 if failed else total


def _count_bookmarks(root: dict) -> int:
    stack = [root]
    count = 0
    while stack:
        node = stack.pop()
        if node.get("type") == "url":
            count += 1
        else:
            stack.extend(node.get("children", []))
    return count


def _read_bookmarks_file(bookmarks_path: str) -> int | None:
    if not os.path.exists(bookmarks_path):
        return 0
    try:
        with open(bookmarks_path, "r", encoding="utf-8") as file:
            data = json.load(file)
        roots = data.get("roots", {})
        total = 0
        for root in roots.values():
            if isinstance(root, dict) and "children" in root:
                total += _count_bookmarks(root)
        return total
    except Exception as exc:
        LOGGER.debug("Cannot read bookmarks %s: %s", bookmarks_path, exc)
        return None


def get_bookmarks_count(profile_path: str) -> int:
    total = 0
    failed = False
    for bookmarks_name in ("Bookmarks", "AccountBookmarks"):
        count = _read_bookmarks_file(os.path.join(profile_path, bookmarks_name))
        if count is None:
            failed = True
            continue
        total += count
    return -1 if failed else total


def get_disk_size_mb(profile_path: str) -> float:
    """Вычисляет общий размер профиля. Оптимизировано для большого количества мелких файлов."""
    total = 0
    try:
        stack = [profile_path]
        while stack:
            path = stack.pop()
            try:
                with os.scandir(path) as it:
                    for entry in it:
                        try:
                            if entry.is_file(follow_symlinks=False):
                                total += entry.stat(follow_symlinks=False).st_size
                            elif entry.is_dir(follow_symlinks=False):
                                stack.append(entry.path)
                        except (OSError, PermissionError):
                            continue
            except (OSError, PermissionError):
                continue
    except Exception as exc:
        LOGGER.debug("Cannot get disk size for %s: %s", profile_path, exc)
    return round(total / (1024 * 1024), 1)


@dataclass(frozen=True)
class ProfileRow:
    folder: str
    name: str
    email: str
    last_ts: int
    path: str
    sig: str = ""
    passwords: int = -1
    bookmarks: int = -1
    disk_mb: float = -1.0
    disk_mb_ts: float = 0.0


def profile_sort_key(row: ProfileRow) -> tuple[int, int]:
    """Sort Default first, then numbered Profile folders."""
    if row.folder == "Default":
        return 0, 0
    match = re.search(r"Profile\s+(\d+)", row.folder)
    return 1, int(match.group(1)) if match else 9999


def scan_profiles(
    cache: dict[str, dict] | None = None,
    *,
    include_stats: bool = True,
) -> list[ProfileRow]:
    chrome_user_data = _chrome_user_data()
    if not os.path.isdir(chrome_user_data):
        return []

    names = get_profile_names()
    candidates: list[tuple[str, str]] = []
    for folder in os.listdir(chrome_user_data):
        if folder == "Default" or folder.startswith("Profile"):
            full = os.path.join(chrome_user_data, folder)
            if os.path.isdir(full):
                candidates.append((folder, full))

    def build_row(item: tuple[str, str]) -> ProfileRow:
        folder, full = item
        try:
            key = f"{folder}::{full}"
            cached = cache.get(key) if cache else None
            sig = get_profile_signature(full)
            name = names.get(folder, "") or (cached.get("name", "") if cached else "")

            if cached and cached.get("sig") == sig:
                email = cached.get("email", "") or ""
                passwords = int(cached.get("passwords", -1))
                bookmarks = int(cached.get("bookmarks", -1))
            else:
                email = get_profile_email(full)
                passwords = -1
                bookmarks = -1

            if include_stats:
                passwords = get_passwords_count(full)
                bookmarks = get_bookmarks_count(full)

            disk_mb = -1.0
            disk_mb_ts = 0.0
            if cached:
                try:
                    disk_mb = float(cached.get("disk_mb", -1.0))
                except (TypeError, ValueError):
                    disk_mb = -1.0
                try:
                    disk_mb_ts = float(cached.get("disk_mb_ts", 0.0))
                except (TypeError, ValueError):
                    disk_mb_ts = 0.0

            if include_stats:
                now = time.time()
                should_refresh_disk = disk_mb < 0 or (now - disk_mb_ts) >= DISK_SIZE_CACHE_TTL_SECONDS
                if should_refresh_disk:
                    disk_mb = get_disk_size_mb(full)
                    disk_mb_ts = now

            ts = get_last_launch_ts(full)
            return ProfileRow(folder, name, email, ts, full, sig, passwords, bookmarks, disk_mb, disk_mb_ts)
        except Exception as exc:
            LOGGER.warning("Failed to scan profile %r: %s", folder, exc)
            return ProfileRow(folder, names.get(folder, ""), "", 0, full)

    max_workers = min(8, len(candidates)) or 1
    if len(candidates) <= 1:
        rows = [build_row(item) for item in candidates]
    else:
        with ThreadPoolExecutor(max_workers=max_workers, thread_name_prefix="profile-scan") as executor:
            rows = list(executor.map(build_row, candidates))

    rows.sort(key=profile_sort_key)
    return rows
