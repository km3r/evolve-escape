"""Content review page: every weapon, fusion, item, serum, implant and character with its job and numbers, to rate and
decide on from a phone or the PC.

Standard library only. Binds to 127.0.0.1; `tailscale serve` can put it on the tailnet (see README.md).

    python tools/content-review/review_server.py [--port 8769] [--origin https://<machine>.<tailnet>.ts.net:8450] [--log FILE]
"""
import argparse
import sys
from pathlib import Path
from urllib.parse import unquote, urlsplit

from ratings import FOLDER, SESSIONS, Ratings, Refused
from server import Handler as ReviewHandler  # tools/art-review (ratings.py adds it to the path)
from server import Server

STATIC = Path(__file__).resolve().parent / "static"
FILES = {"/": ("index.html", "text/html; charset=utf-8"), "/app.js": ("app.js", "text/javascript; charset=utf-8"),
         "/style.css": ("style.css", "text/css; charset=utf-8")}
IMAGES = {".png": "image/png", ".svg": "image/svg+xml"}


class Handler(ReviewHandler):
    server_version = "content-review"

    @staticmethod
    def _actions(store):
        return {"/api/save": store.save}

    def _get(self):
        path = unquote(urlsplit(self.path).path)
        if path in FILES:
            name, ctype = FILES[path]
            return self._send(200, (STATIC / name).read_bytes(), ctype, "no-cache")
        if path == "/favicon.ico":
            return self._send(204, b"", "image/x-icon", "max-age=86400")
        if path == "/api/state":
            return self._send(200, self.server.store.state())
        if path.startswith("/img/"):                             # only a known piece ID leads to a file
            file = self.server.store.image(path[5:])
            if file:
                return self._send(200, file.read_bytes(), IMAGES[file.suffix], "private, max-age=86400")
        raise Refused("not found", 404)


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--port", type=int, default=8769)
    ap.add_argument("--origin", action="append", default=[], help="public address allowed besides localhost (repeatable)")
    ap.add_argument("--folder", default=FOLDER, help="folder for ratings.json and log.jsonl")
    ap.add_argument("--sessions", default=SESSIONS, help="the game's playtest sessions, read for ratings given in the game")
    ap.add_argument("--log", help="write output and errors to this file (for a detached run)")
    args = ap.parse_args()
    if args.log:
        sys.stdout = sys.stderr = open(args.log, "a", encoding="utf-8", newline="", buffering=1)
    srv = Server(args.port, Ratings(args.folder, args.sessions), args.origin, Handler)
    print(f"content review on http://127.0.0.1:{args.port}, also allowed: {args.origin}; ratings in {args.folder}", flush=True)
    srv.serve_forever()


if __name__ == "__main__":
    main()
