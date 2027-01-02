"""Art review app: look at each asset of an `assetgen review` round and mark accept / revise / reject from a phone.

Standard library only. Binds to 127.0.0.1; `tailscale serve` puts it on the tailnet (see README.md).

    python tools/art-review/server.py [--port 8768] [--origin https://<machine>.<tailnet>.ts.net:8448] [--log FILE]
"""
import argparse
import json
import sys
import traceback
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import unquote, urlsplit

from store import FEEDBACK, Refused, Store

STATIC = Path(__file__).resolve().parent / "static"
FILES = {"/": ("index.html", "text/html; charset=utf-8"), "/app.js": ("app.js", "text/javascript; charset=utf-8"),
         "/style.css": ("style.css", "text/css; charset=utf-8")}
MAX_BODY = 32_000
CSP = "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; " \
      "base-uri 'none'; form-action 'none'; frame-ancestors 'none'"


class Server(ThreadingHTTPServer):
    allow_reuse_address = False          # on Windows a second copy could otherwise share the port
    daemon_threads = True
    request_queue_size = 128             # a page opens ~20 pictures at once; the default of 5 makes the proxy answer 502

    def __init__(self, port, store, origins=(), handler=None):      # tools/content-review brings its own handler
        super().__init__(("127.0.0.1", port), handler or Handler)
        self.store = store
        port = self.server_address[1]
        self.origins = {f"http://127.0.0.1:{port}", f"http://localhost:{port}", *(o.rstrip("/").lower() for o in origins)}
        self.hosts = {urlsplit(o).netloc for o in self.origins}


class Handler(BaseHTTPRequestHandler):
    timeout = 30
    server_version, sys_version = "art-review", ""

    def log_message(self, fmt, *args):
        pass

    def _send(self, code, body, ctype="application/json; charset=utf-8", cache="no-store"):
        data = body if isinstance(body, bytes) else json.dumps(body, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        for k, v in (("Content-Type", ctype), ("Content-Length", str(len(data))), ("Cache-Control", cache),
                     ("X-Content-Type-Options", "nosniff"), ("Referrer-Policy", "no-referrer"),
                     ("Content-Security-Policy", CSP)):
            self.send_header(k, v)
        self.end_headers()
        self.wfile.write(data)

    def _guard(self, handle):
        try:
            if (self.headers.get("Host") or "").lower() not in self.server.hosts:
                raise Refused("unknown host", 403)
            handle()
        except Refused as e:
            self._send(e.code, {"error": str(e)})
        except (ConnectionError, TimeoutError):
            pass
        except Exception:                # noqa: BLE001 - e.g. a full disk: the page must see a failed save
            traceback.print_exc()
            self._send(500, {"error": "the server could not do that (details in its log)"})

    def do_GET(self):
        self._guard(self._get)

    def do_POST(self):
        self._guard(self._post)

    def _get(self):
        path = urlsplit(self.path).path
        if path in FILES:
            name, ctype = FILES[path]
            return self._send(200, (STATIC / name).read_bytes(), ctype, "no-cache")
        if path == "/favicon.ico":
            return self._send(204, b"", "image/x-icon", "max-age=86400")
        if path == "/api/state":
            return self._send(200, self.server.store.state())
        parts = unquote(path).split("/")
        if len(parts) == 5 and parts[1] == "img":
            file = self.server.store.image(*parts[2:])
            if file:
                return self._send(200, file.read_bytes(), "image/png", "private, max-age=86400")
        raise Refused("not found", 404)

    @staticmethod
    def _actions(store):
        return {"/api/save": store.save, "/api/accept-rest": store.accept_rest, "/api/undo-rest": store.undo_rest,
                "/api/finish": store.finish, "/api/reopen": store.reopen}

    def _post(self):
        if (self.headers.get("Origin") or "").lower() not in self.server.origins:
            raise Refused("wrong origin", 403)
        if self.headers.get_content_type() != "application/json":
            raise Refused("send JSON", 415)
        length = self.headers.get("Content-Length") or ""
        if not length.isdigit():
            raise Refused("no length", 411)
        if int(length) > MAX_BODY:
            raise Refused("request too large", 413)
        action = self._actions(self.server.store).get(self.path)
        if not action:
            raise Refused("not found", 404)
        try:
            body = json.loads(self.rfile.read(int(length)).decode("utf-8"))
        except ValueError:
            raise Refused("not valid JSON") from None
        if not isinstance(body, dict):
            raise Refused("not a JSON object")
        self._send(200, {"state": action(body)})


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--port", type=int, default=8768)
    ap.add_argument("--origin", action="append", default=[], help="public address allowed besides localhost (repeatable)")
    ap.add_argument("--feedback", default=FEEDBACK, help="folder for verdicts, log and reply files (tests use another)")
    ap.add_argument("--log", help="write output and errors to this file (for a detached run)")
    args = ap.parse_args()
    if args.log:
        sys.stdout = sys.stderr = open(args.log, "a", encoding="utf-8", newline="", buffering=1)
    srv = Server(args.port, Store(feedback=args.feedback), args.origin)
    print(f"art review on http://127.0.0.1:{args.port}, also allowed: {args.origin}; verdicts in {args.feedback}", flush=True)
    srv.serve_forever()


if __name__ == "__main__":
    main()
