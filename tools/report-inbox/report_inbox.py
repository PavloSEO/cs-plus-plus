#!/usr/bin/env python3
"""Report inbox for the Castle Story++ launcher ("Report a problem").

POST /api/cs-reports with a zip body (Content-Type: application/zip) -> 201, body = report id.
No auth: the size, the zip check and a per-address rate limit keep it small; reports are deleted after KEEP_DAYS.
Behind nginx (it passes X-Real-IP). Standard library only.
"""
import os
import secrets
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

DIR = os.environ.get("REPORTS_DIR", "/var/lib/cs-reports")
PORT = int(os.environ.get("REPORTS_PORT", "8787"))
MAX_BYTES = 20 * 1024 * 1024
KEEP_DAYS = float(os.environ.get("REPORTS_KEEP_DAYS", "3"))
PER_HOUR = int(os.environ.get("REPORTS_PER_HOUR", "6"))
MAX_TOTAL = 2 * 1024 * 1024 * 1024  # the inbox never grows past 2 GB

_hits: dict[str, list[float]] = {}
_lock = threading.Lock()


def allowed(address: str) -> bool:
    now = time.time()
    with _lock:
        recent = [t for t in _hits.get(address, []) if now - t < 3600]
        if len(recent) >= PER_HOUR:
            _hits[address] = recent
            return False
        recent.append(now)
        _hits[address] = recent
        return True


def total_size() -> int:
    return sum(e.stat().st_size for e in os.scandir(DIR) if e.is_file())


def clean_forever() -> None:
    while True:
        cutoff = time.time() - KEEP_DAYS * 86400
        for entry in os.scandir(DIR):
            if entry.is_file() and entry.stat().st_mtime < cutoff:
                os.remove(entry.path)
        with _lock:
            for address in [a for a, t in _hits.items() if not t or time.time() - t[-1] > 3600]:
                del _hits[address]
        time.sleep(3600)


class Handler(BaseHTTPRequestHandler):
    def answer(self, code: int, text: str) -> None:
        body = text.encode()
        self.send_response(code)
        self.send_header("Content-Type", "text/plain; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_POST(self) -> None:
        if self.path.rstrip("/") != "/api/cs-reports":
            return self.answer(404, "not found")
        address = self.headers.get("X-Real-IP") or self.client_address[0]
        length = int(self.headers.get("Content-Length") or 0)
        if length <= 0 or length > MAX_BYTES:
            return self.answer(413, "too big or empty")
        if not allowed(address):
            return self.answer(429, "too many reports, try again in an hour")
        data = self.rfile.read(length)
        if not data.startswith(b"PK\x03\x04"):
            return self.answer(400, "not a zip")
        if total_size() + len(data) > MAX_TOTAL:
            return self.answer(507, "the inbox is full")
        report_id = time.strftime("%Y%m%d-%H%M%S-") + secrets.token_hex(4)
        path = os.path.join(DIR, report_id + ".zip")
        with open(path + ".part", "wb") as f:
            f.write(data)
        os.replace(path + ".part", path)
        self.log_message("report %s from %s, %d bytes", report_id, address, len(data))
        return self.answer(201, report_id)

    def do_GET(self) -> None:
        self.answer(405, "POST a zip")


if __name__ == "__main__":
    os.makedirs(DIR, exist_ok=True)
    threading.Thread(target=clean_forever, daemon=True).start()
    ThreadingHTTPServer(("127.0.0.1", PORT), Handler).serve_forever()
