from __future__ import annotations

from datetime import datetime


def fmt_dt_from_ts(ts: int) -> str:
    if not ts:
        return ""
    try:
        return datetime.fromtimestamp(ts).strftime("%d.%m %H:%M")
    except Exception:
        return ""


def fmt_size(mb: float) -> str:
    if mb >= 1024:
        return f"{mb / 1024:.1f} GB"
    return f"{mb:.0f} MB"
