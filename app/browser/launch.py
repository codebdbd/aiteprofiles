from __future__ import annotations

import os
import subprocess


_POPEN_KWARGS = {"stdout": subprocess.DEVNULL, "stderr": subprocess.DEVNULL}


def open_profile_in_chrome(chrome_exe: str | None, folder: str) -> None:
    if not chrome_exe:
        raise FileNotFoundError("chrome.exe not found.")
    subprocess.Popen([chrome_exe, f"--profile-directory={folder}", "--start-maximized"], **_POPEN_KWARGS)


def open_profile_in_incognito(chrome_exe: str | None, folder: str) -> None:
    if not chrome_exe:
        raise FileNotFoundError("chrome.exe not found.")
    subprocess.Popen([chrome_exe, "--incognito", f"--profile-directory={folder}", "--start-maximized"], **_POPEN_KWARGS)


def open_profile_picker(chrome_exe: str | None) -> None:
    if not chrome_exe:
        raise FileNotFoundError("chrome.exe not found.")
    subprocess.Popen([chrome_exe, "--profile-picker", "--start-maximized"], **_POPEN_KWARGS)


def open_gmail_compose(chrome_exe: str | None, folder: str) -> None:
    open_url_in_profile(chrome_exe, folder, "https://mail.google.com/mail/u/0/?view=cm&fs=1")


def open_gmail(chrome_exe: str | None, folder: str) -> None:
    open_url_in_profile(chrome_exe, folder, "https://mail.google.com/mail/u/0/")


def open_google_drive(chrome_exe: str | None, folder: str) -> None:
    open_url_in_profile(chrome_exe, folder, "https://drive.google.com/")


def open_gemini(chrome_exe: str | None, folder: str) -> None:
    open_url_in_profile(chrome_exe, folder, "https://gemini.google.com/app")


def open_google_account_settings(chrome_exe: str | None, folder: str) -> None:
    open_url_in_profile(chrome_exe, folder, "https://myaccount.google.com/")


def open_url_in_profile(chrome_exe: str | None, folder: str, url: str) -> None:
    if not chrome_exe:
        raise FileNotFoundError("chrome.exe not found.")
    subprocess.Popen(
        [
            chrome_exe,
            f"--profile-directory={folder}",
            "--start-maximized",
            url,
        ],
        **_POPEN_KWARGS,
    )


def open_folder(path: str) -> None:
    if not path or not os.path.isdir(path):
        raise FileNotFoundError(f"Directory not found: {path!r}")
    # os.startfile is Windows-only; this module targets Windows exclusively
    try:
        os.startfile(path)
    except OSError as exc:
        raise OSError(f"Cannot open folder {path!r}: {exc}") from exc

