# app/config.py
"""
Single source of application configuration.
All other modules import paths and constants from here.
"""
from __future__ import annotations

import os
from pathlib import Path

from .utils import resource_path

APP_VERSION = "1.0.0"
APP_NAME    = "Aite Chrome"
APP_ORGANIZATION = "Codebdbd"
ICON_SIZE   = 48

# Application data directory in AppData\Roaming
APP_DATA_DIR: Path = Path(os.environ.get("APPDATA", "~")) / "AiteChrome" / "Aite Chrome"

# HTTP API
HTTP_PORT = 28282
HTTP_ALLOWED_ORIGINS = {
    "http://127.0.0.1",
    f"http://127.0.0.1:{HTTP_PORT}",
    "http://localhost",
    f"http://localhost:{HTTP_PORT}",
}

# Named pipe / mutex for single-instance mode
PIPE_NAME    = r"\\.\pipe\AiteChrome"
MUTEX_NAME   = r"Global\AiteChrome_SingleInstance"

# Data files
LOG_FILE        = APP_DATA_DIR / "app.log"
TOKEN_FILE      = APP_DATA_DIR / "api_token.txt"
TOKEN_CRED_NAME = "AiteChrome.AiteChrome.ApiToken"

IMG_DIR = resource_path("img")
APP_ABOUT_URL = "https://github.com/codebdbd/intro/"

