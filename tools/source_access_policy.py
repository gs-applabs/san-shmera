"""Offline request decision policy for future approved ingestion adapters.

No network calls. Authentication challenges and anti-robot restrictions stop
automation; this module never changes IP, identities or credentials.
"""
from datetime import datetime, timezone
from email.utils import parsedate_to_datetime
from dataclasses import dataclass

MAX_RETRY_SECONDS = 3600
MAX_RETRIES = 3

@dataclass(frozen=True)
class Decision:
    action: str
    seconds: int = 0
    reason: str = ""

def decide(status: int, attempt: int, *, retry_after: str | None = None,
           challenge: bool = False, authorized: bool = False,
           now: datetime | None = None) -> Decision:
    if attempt < 0:
        raise ValueError("attempt must be nonnegative")
    if not authorized:
        return Decision("stop", reason="source access not approved")
    if challenge or status in (401, 403, 407, 451):
        return Decision("stop", reason="access restriction; use an authorized source or manual review")
    if status == 304:
        return Decision("cache", reason="not modified")
    if status == 200:
        return Decision("inspect", reason="validate payload and rights before staging")
    if 300 <= status < 400:
        return Decision("stop", reason="redirect target requires separate validation")
    if status in (429, 500, 502, 503, 504):
        if attempt >= MAX_RETRIES:
            return Decision("stop", reason="retry budget exhausted")
        delay = 30 * (2 ** attempt)
        if retry_after is not None:
            value = retry_after.strip()
            try:
                if value.isascii() and value.isdigit():
                    requested = int(value)
                else:
                    date = parsedate_to_datetime(value)
                    if date.tzinfo is None:
                        return Decision("stop", reason="invalid Retry-After")
                    reference = now if now is not None else datetime.now(timezone.utc)
                    requested = max(0, int((date-reference).total_seconds()) + 1)
                delay = max(delay, requested)
            except (TypeError, ValueError, OverflowError):
                return Decision("stop", reason="invalid Retry-After")
        if delay > MAX_RETRY_SECONDS:
            return Decision("stop", reason="provider delay exceeds automatic retry window")
        return Decision("retry", delay, "bounded retry; respect provider delay")
    return Decision("stop", reason="unsupported response; inspect source")
