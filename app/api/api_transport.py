from __future__ import annotations

import json
import logging
import threading
from http.server import BaseHTTPRequestHandler, HTTPServer

from .api_service import ProfilesApiService
from ..config import HTTP_ALLOWED_ORIGINS, HTTP_PORT

LOGGER = logging.getLogger(__name__)

MAX_BODY_BYTES = 64 * 1024  # 64 KB


class AiteHttpServer:
    def __init__(self, api_service: ProfilesApiService, token: str) -> None:
        self._api_service = api_service
        self._token = token
        self._server: HTTPServer | None = None
        self._port: int | None = None
        self._thread: threading.Thread | None = None

    @property
    def port(self) -> int | None:
        return self._port

    def start(self, port: int = HTTP_PORT) -> bool:
        if self._server is not None:
            LOGGER.warning("HTTP server is already running on port %s", self._port)
            return False
        api_service = self._api_service
        token = self._token

        class Handler(BaseHTTPRequestHandler):
            def log_message(self, format, *args):
                pass

            def _origin_header(self) -> str:
                origin = self.headers.get("Origin", "")
                return origin if origin in HTTP_ALLOWED_ORIGINS else "http://127.0.0.1"

            def _send_json(self, code: int, data) -> None:
                body = json.dumps(data, ensure_ascii=False).encode("utf-8")
                self.send_response(code)
                self.send_header("Content-Type", "application/json; charset=utf-8")
                self.send_header("Content-Length", str(len(body)))
                self.send_header("Access-Control-Allow-Origin", self._origin_header())
                self.end_headers()
                self.wfile.write(body)

            def _check_token(self) -> bool:
                return self.headers.get("X-Token", "") == token

            def do_OPTIONS(self):
                self.send_response(204)
                self.send_header("Access-Control-Allow-Origin", self._origin_header())
                self.send_header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
                self.send_header("Access-Control-Allow-Headers", "Content-Type, X-Token")
                self.end_headers()

            def do_GET(self):
                if self.path == "/health":
                    self._send_json(200, {"status": "ok"})
                elif self.path == "/profiles":
                    if not self._check_token():
                        self._send_json(401, {"status": "error", "message": "Unauthorized"})
                        return
                    try:
                        self._send_json(200, api_service.get_profiles_list())
                    except Exception as exc:
                        self._send_json(500, {"status": "error", "message": str(exc)})
                else:
                    self._send_json(404, {"status": "error", "message": "Not found"})

            def _read_json_body(self):
                length_header = self.headers.get("Content-Length")
                try:
                    length = int(length_header or 0)
                except ValueError as exc:
                    raise ValueError("Invalid Content-Length") from exc
                if length <= 0:
                    raise ValueError("Empty body")
                if length > MAX_BODY_BYTES:
                    raise ValueError(f"Request body too large (max {MAX_BODY_BYTES} bytes)")
                body = self.rfile.read(length)
                return json.loads(body.decode("utf-8"))

            def _handle_post(self, handler_fn) -> None:
                if not self._check_token():
                    self._send_json(401, {"status": "error", "message": "Unauthorized"})
                    return
                try:
                    data = self._read_json_body()
                except json.JSONDecodeError as exc:
                    self._send_json(400, {"status": "error", "message": f"Invalid JSON: {exc}"})
                    return
                except ValueError as exc:
                    self._send_json(400, {"status": "error", "message": str(exc)})
                    return
                except Exception as exc:
                    self._send_json(400, {"status": "error", "message": f"Invalid JSON: {exc}"})
                    return
                if not isinstance(data, dict):
                    self._send_json(400, {"status": "invalid", "message": "Invalid payload"})
                    return
                try:
                    result = handler_fn(data)
                except Exception as exc:
                    self._send_json(500, {"status": "error", "message": str(exc)})
                    return
                
                if result.get("status") == "ok":
                    code = 200
                elif result.get("status") == "not_found":
                    code = 404
                elif result.get("status") == "invalid":
                    code = 400
                else:
                    code = 500
                self._send_json(code, result)

            def do_POST(self):
                if self.path == "/open_profile":
                    self._handle_post(api_service.open_profile_by_data)
                elif self.path == "/compose_email":
                    self._handle_post(api_service.compose_email_by_data)
                else:
                    self._send_json(404, {"status": "error", "message": "Not found"})

        try:
            server = HTTPServer(("127.0.0.1", port), Handler)
        except OSError as exc:
            LOGGER.error("HTTP server failed to start on port %d: %s", port, exc)
            return False

        self._server = server
        self._port = int(server.server_port)

        def _serve() -> None:
            LOGGER.info("HTTP server started on http://127.0.0.1:%d", self._port)
            server.serve_forever()

        self._thread = threading.Thread(target=_serve, daemon=True, name="aite-http-server")
        self._thread.start()
        return True

    def stop(self, *, timeout: float = 3.0) -> None:
        server = self._server
        thread = self._thread
        self._server = None
        self._thread = None
        self._port = None
        if server is None:
            return
        try:
            server.shutdown()
        finally:
            server.server_close()
        if thread is not None:
            thread.join(timeout=timeout)
