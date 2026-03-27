from __future__ import annotations

import logging
from pathlib import Path


LOGGER = logging.getLogger(__name__)


def cred_read_token(target_name: str) -> str | None:
    import win32cred

    try:
        cred = win32cred.CredRead(target_name, win32cred.CRED_TYPE_GENERIC, 0)
    except Exception as exc:
        LOGGER.debug("Cannot read API token from Credential Manager: %s", exc)
        return None
    blob = cred.get("CredentialBlob")
    if isinstance(blob, bytes):
        token = blob.decode("utf-16-le").rstrip("\x00")
    elif isinstance(blob, str):
        token = blob.rstrip("\x00")
    else:
        token = ""
    return token.strip() or None


def cred_write_token(target_name: str, token: str, *, app_name: str) -> bool:
    import win32cred

    try:
        persist_value = getattr(
            win32cred,
            "CRED_PERSIST_ENTERPRISE",
            getattr(win32cred, "CRED_PERSIST_LOCAL_MACHINE", 2),
        )
        win32cred.CredWrite(
            {
                "Type": win32cred.CRED_TYPE_GENERIC,
                "TargetName": target_name,
                "UserName": app_name,
                "CredentialBlob": token,
                # Persist for the signed-in Windows user rather than machine-wide.
                "Persist": persist_value,
                "Comment": "n8n integration token for Aite Chrome",
            },
            0,
        )
        return True
    except Exception as exc:
        LOGGER.warning("Cannot save API token to Credential Manager: %s", exc)
        return False


def cred_read_legacy_file_token(token_file: Path) -> str | None:
    try:
        if token_file.exists():
            token = token_file.read_text(encoding="utf-8").strip()
            return token or None
    except Exception as exc:
        LOGGER.warning("Cannot read legacy api_token.txt: %s", exc)
    return None


def cred_delete_legacy_file(token_file: Path) -> None:
    try:
        if token_file.exists():
            token_file.unlink()
            LOGGER.info("Migrated legacy API token file to Windows Credential Manager and removed %s", token_file)
    except Exception as exc:
        LOGGER.warning("Cannot remove legacy api_token.txt after migration: %s", exc)


def load_or_create_api_token(
    *,
    app_data_dir: Path,
    token_file: Path,
    target_name: str,
    app_name: str,
) -> str:
    """Load token from Credential Manager, migrating from the legacy file if needed."""
    import uuid

    token = cred_read_token(target_name)
    if token:
        return token

    legacy_token = cred_read_legacy_file_token(token_file)
    if legacy_token:
        if cred_write_token(target_name, legacy_token, app_name=app_name):
            cred_delete_legacy_file(token_file)
        return legacy_token

    token = str(uuid.uuid4())
    app_data_dir.mkdir(parents=True, exist_ok=True)
    if cred_write_token(target_name, token, app_name=app_name):
        LOGGER.info("n8n API token saved to Windows Credential Manager under %s", target_name)
    else:
        LOGGER.warning("Falling back to in-memory API token for this session because Credential Manager is unavailable")
    return token
